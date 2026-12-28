using System.Text.Json;
using System.Security.Cryptography;

internal static class SecurityContract
{
    private static readonly HashSet<string> Allowed = new(StringComparer.Ordinal)
    { "NotepadAI", "PaintCreator", "PaintCocreator", "PaintGenerativeFill" };

    internal static string[] ParsePreview(byte[] input) => ParsePolicyRequest(input, "Preview");

    internal sealed record InstalledRequest(string Action, string[] PolicyIds, Guid TransactionId);

    internal static InstalledRequest ParseInstalledRequest(byte[] input)
    {
        if (input.Length is 0 or > 8192) throw new FormatException("Request size");
        using var doc = JsonDocument.Parse(input, new JsonDocumentOptions { MaxDepth = 8 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("Action", out var action) ||
            action.ValueKind != JsonValueKind.String)
            throw new FormatException("Unknown installed operation");
        switch (action.GetString())
        {
            case "Apply": return new("Apply", ParsePolicyRequest(input, "Apply"), Guid.Empty);
            case "Rollback": return new("Rollback", [], ParseRollback(input));
            case "RecoveryStatus":
                ParseRecoveryStatus(input);
                return new("RecoveryStatus", [], Guid.Empty);
            default: throw new FormatException("Unknown installed operation");
        }
    }

    internal static void ParseRecoveryStatus(byte[] input)
    {
        if (input.Length is 0 or > 8192) throw new FormatException("Request size");
        using var doc = JsonDocument.Parse(input, new JsonDocumentOptions { MaxDepth = 2 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 2 ||
            !root.TryGetProperty("Schema", out var schema) || schema.ValueKind != JsonValueKind.Number ||
            !schema.TryGetInt32(out int version) || version != 1 ||
            !root.TryGetProperty("Action", out var action) || action.ValueKind != JsonValueKind.String ||
            action.GetString() != "RecoveryStatus")
            throw new FormatException("Invalid recovery status request");
    }

    internal static Guid ParseRollback(byte[] input)
    {
        if (input.Length is 0 or > 8192) throw new FormatException("Request size");
        using var doc = JsonDocument.Parse(input, new JsonDocumentOptions { MaxDepth = 4 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new FormatException("Object required");
        var fields = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in root.EnumerateObject())
            if (!fields.Add(field.Name) || field.Name is not ("Schema" or "Action" or "TransactionId"))
                throw new FormatException("Unexpected or duplicate rollback field");
        if (fields.Count != 3 || root.GetProperty("Schema").ValueKind != JsonValueKind.Number ||
            !root.GetProperty("Schema").TryGetInt32(out int schema) || schema != 1 ||
            root.GetProperty("Action").ValueKind != JsonValueKind.String || root.GetProperty("Action").GetString() != "Rollback" ||
            root.GetProperty("TransactionId").ValueKind != JsonValueKind.String ||
            !Guid.TryParseExact(root.GetProperty("TransactionId").GetString(), "D", out var id) || id == Guid.Empty)
            throw new FormatException("Invalid rollback request");
        return id;
    }

    internal static string[] ParsePolicyRequest(byte[] input, string action)
    {
        if (input.Length is 0 or > 8192) throw new FormatException("Request size");
        using var doc = JsonDocument.Parse(input, new JsonDocumentOptions { MaxDepth = 8 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new FormatException("Object required");
        var fields = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in root.EnumerateObject())
            if (!fields.Add(field.Name) || field.Name is not ("Schema" or "Action" or "PolicyIds"))
                throw new FormatException("Unexpected or duplicate field");
        if (fields.Count != 3 || root.GetProperty("Schema").ValueKind != JsonValueKind.Number ||
            !root.GetProperty("Schema").TryGetInt32(out int schema) || schema != 1 ||
            root.GetProperty("Action").ValueKind != JsonValueKind.String ||
            root.GetProperty("Action").GetString() != action)
            throw new FormatException("Unsupported request");
        var ids = root.GetProperty("PolicyIds");
        if (ids.ValueKind != JsonValueKind.Array || ids.GetArrayLength() is < 1 or > 4)
            throw new FormatException("Selection size");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>();
        foreach (var item in ids.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || item.GetString() is not string id ||
                !Allowed.Contains(id) || !seen.Add(id)) throw new FormatException("Invalid policy");
            result.Add(id);
        }
        return result.ToArray();
    }

    internal static byte[] Authenticate(byte[] key, byte[] payload)
    {
        if (key.Length != 32 || payload.Length is 0 or > 65536) throw new FormatException("Invalid envelope");
        return HMACSHA256.HashData(key, payload);
    }

    internal static bool Verify(byte[] key, byte[] payload, byte[] tag) =>
        tag.Length == 32 && CryptographicOperations.FixedTimeEquals(Authenticate(key, payload), tag);
}

internal static class Program
{
#if !CONSUMER_PREVIEW
    private static void Reject(string json)
    {
        try { SecurityContract.ParsePreview(System.Text.Encoding.UTF8.GetBytes(json)); }
        catch (FormatException) { return; }
        catch (JsonException) { return; }
        throw new Exception("Invalid request accepted");
    }
#endif
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--plan") return HelperCommand.Run(Console.OpenStandardInput(), Console.OpenStandardOutput(), false, true);
        if (args.Length == 1 && args[0] == "--observe") return HelperCommand.Run(Console.OpenStandardInput(), Console.OpenStandardOutput(), true);
        if (args.Length == 1 && args[0] == "--preview") return HelperCommand.Run(Console.OpenStandardInput(), Console.OpenStandardOutput());
#if CONSUMER_PREVIEW
        return 2;
#else
#if WAC_DEVELOPMENT
        if (args.Length > 0 && args[0].StartsWith("--development-", StringComparison.Ordinal))
        {
            try
            {
                return args switch
                {
                    ["--development-ready"] => DevelopmentOperations.CheckReady(),
                    ["--development-request"] => DevelopmentOperations.Request(),
                    ["--development-verify-pipe"] => DevelopmentOperations.VerifyProtectedTransport(),
                    ["--development-worker", var invocation, var pid] => DevelopmentOperations.RunWorker(invocation, pid),
                    ["--development-provision", var worker, var bootstrap, var pin] =>
                        DevelopmentOperations.Provision(worker, bootstrap, pin),
                    ["--development-provision", var worker, var bootstrap, var pin, "--windows-restore-points"] =>
                        DevelopmentOperations.Provision(worker, bootstrap, pin, useWindowsRestorePoints: true),
                    _ => 2
                };
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 3;
            }
        }
#endif
        if (args.Length == 3 && args[0] == "--preview-pipe-fixture") return OperationPipe.PreviewFixture(args[1], args[2]);
        if (args.Length == 4 && args[0] == "--signed-operation-fixture") return BatchExecution.SignedOperationChild(args[1], args[2], args[3]);
        if (args.Length == 2 && args[0] == "--restart-writer-fixture") return BatchExecution.RestartWriter(args[1]);
        if (args.Length == 2 && args[0] == "--protected-read-fixture") return BatchExecution.ProtectedReadChild(args[1]);
        if (args.Length == 2 && args[0] == "--protected-rollback-fixture") return BatchExecution.ProtectedRollbackChild(args[1]);
        if (args.Length == 3 && args[0] == "--signed-install-fixture") return ReleaseTrust.SignedInstallationFixture(args[1], args[2]);
        if (args.Length == 3 && args[0] == "--fixture-post-replace") return PersistenceFixture.Child(args[1], args[2], true, true);
        if (args.Length == 3 && args[0] == "--fixture-interrupt") return PersistenceFixture.Child(args[1], args[2], true);
        if (args.Length == 3 && args[0] == "--fixture-read") return PersistenceFixture.Child(args[1], args[2]);
        if (args.Length == 1 && args[0] == "--installation-readiness") return InstallationLocations.Report();
        if (args.Length == 1 && args[0] == "--registry-fixture-test") { BatchExecution.RegistrySelfTest(); BatchExecution.PersistentRegistrySelfTest(); BatchExecution.RestartSelfTest(); return 0; }
        if (args.Length == 1 && args[0] == "--protected-storage-test") { ProtectedStorage.SelfTest(); ProtectedInstallation.SelfTest(); BatchExecution.ProtectedRecoverySelfTest(); return 0; }
        if (args.Length != 1 || args[0] != "--self-test") return 2;
        var valid = """{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI","PaintCreator"]}""";
        var payload = System.Text.Encoding.UTF8.GetBytes(valid);
        if (SecurityContract.ParsePreview(payload).Length != 2) throw new Exception("Valid request rejected");
        Reject("""{"Schema":1,"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI"]}""");
        Reject("""{"Schema":1,"Action":"Apply","PolicyIds":["NotepadAI"]}""");
        Reject("""{"Schema":1,"Action":"Preview","PolicyIds":["Recall"]}""");
        Reject("""{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI","NotepadAI"]}""");
        Reject("""{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI"],"Path":"HKLM"}""");
        Reject("""[{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI"]}]""");
        var discovery = SecurityContract.ParseInstalledRequest("""{"Schema":1,"Action":"RecoveryStatus"}"""u8.ToArray());
        var apply = SecurityContract.ParseInstalledRequest("""{"Schema":1,"Action":"Apply","PolicyIds":["NotepadAI"]}"""u8.ToArray());
        var rollback = SecurityContract.ParseInstalledRequest(
            """{"Schema":1,"Action":"Rollback","TransactionId":"e63f8868-c8af-4c47-9537-372769ef4542"}"""u8.ToArray());
        if (discovery.Action != "RecoveryStatus" || !apply.PolicyIds.SequenceEqual(new[] { "NotepadAI" }) ||
            rollback.TransactionId != Guid.Parse("e63f8868-c8af-4c47-9537-372769ef4542"))
            throw new Exception("An installed operation lost its scope during parsing");
        foreach (string invalid in new[]
        {
            """{"Schema":1,"Action":"RecoveryStatus","TransactionId":"e63f8868-c8af-4c47-9537-372769ef4542"}""",
            """{"Schema":1,"Schema":1,"Action":"RecoveryStatus"}""",
            """{"Schema":1,"Action":"Rollback"}""",
            """{"Schema":1,"Action":"RecoveryStatus","Action":"Apply","PolicyIds":["NotepadAI"]}""",
            """{"Schema":1,"Action":"Apply","PolicyIds":["Recall"]}"""
        })
        {
            try { SecurityContract.ParseInstalledRequest(System.Text.Encoding.UTF8.GetBytes(invalid)); }
            catch (FormatException) { continue; }
            throw new Exception("Unexpected recovery status request accepted");
        }
        var key = RandomNumberGenerator.GetBytes(32);
        try
        {
            var tag = SecurityContract.Authenticate(key, payload);
            if (!SecurityContract.Verify(key, payload, tag)) throw new Exception("Authentication failed");
            payload[0] ^= 1;
            if (SecurityContract.Verify(key, payload, tag)) throw new Exception("Tampering accepted");
            payload[0] ^= 1;
            tag[0] ^= 1;
            if (SecurityContract.Verify(key, payload, tag)) throw new Exception("Tag tampering accepted");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
        JournalContract.SelfTest();
        StorageInspection.SelfTest();
        KeyIdentity.SelfTest();
        PersistenceFixture.SelfTest();
        SequenceContract.SelfTest();
        BoundaryFixture.SelfTest();
        HelperPlan.SelfTest();
        HelperCommand.SelfTest();
        StoragePreflight.SelfTest();
        RecoveryDecision.SelfTest();
        DirectoryBoundary.SelfTest();
        InstallationReadiness.SelfTest();
        InstallationLocations.SelfTest();
        InstallationManifest.SelfTest();
        ReleaseTrust.SelfTest();
        CheckpointTrust.SelfTest();
        ReadOnlyRegistry.SelfTest();
        TransactionEngine.SelfTest();
        OperationConsent.SelfTest();
        OperationPipe.SelfTest();
        PolicyCompatibility.SelfTest();
        BatchExecution.SelfTest();
        Console.WriteLine("Security contract self-tests passed (no privileged operations)");
        return 0;
#endif
    }
}
