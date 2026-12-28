using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Buffers.Binary;
using System.Diagnostics;

internal static class ReleaseTrust
{
    internal const string FileName = "WindowsAIControl.Helper.exe";
    internal const string AcceptedReleaseFile = "accepted-release.bin";
    private const int ManifestLimit = 4096, SignatureLimit = 1024, RecordHeaderSize = 8;
    private const string Domain = "WindowsAIControl:ReleaseManifest:v2\0";
    internal sealed record Finding(string Status, bool WriteAllowed = false);

    internal sealed class VerifiedRelease(FileStream executable, InstallationReadiness.DirectoryChain chain) : IDisposable
    {
        internal FileStream Executable { get; } = executable;

        public void Dispose()
        {
            try { Executable.Dispose(); }
            finally { chain.Dispose(); }
        }
    }

    internal static byte[] KeyId(RSA key) => SHA256.HashData(key.ExportSubjectPublicKeyInfo());

    // The publisher pin and release floor come from independent trust state.
    private static string? ValidateManifest(byte[] payload, byte[] signature,
        RSA key, byte[] pin, long minimumSequence, byte[] floorDigest, out byte[]? executableDigest,
        bool requireApprovedSequence = false)
    {
        executableDigest = null;
        if (minimumSequence < 1 || floorDigest.Length != 32 || pin.Length != 32 || key.KeySize is < 3072 or > 8192 ||
            !CryptographicOperations.FixedTimeEquals(KeyId(key), pin))
            return "TrustUnavailable";
        if (payload.Length is < 1 or > ManifestLimit || signature.Length != key.KeySize / 8 ||
            !key.VerifyData(Encoding.UTF8.GetBytes(Domain).Concat(payload).ToArray(),
                signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss))
            return "InvalidSignature";
        try
        {
            using var doc = JsonDocument.Parse(payload, new JsonDocumentOptions { MaxDepth = 4 });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return "InvalidManifest";
            var fields = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in root.EnumerateObject())
                if (!fields.Add(field.Name) || field.Name is not ("Schema" or "Sequence" or "File" or "Sha256" or "KeyId"))
                    return "InvalidManifest";
            if (fields.Count != 5 || root.GetProperty("Schema").ValueKind != JsonValueKind.Number ||
                !root.GetProperty("Schema").TryGetInt32(out int schema) || schema != 2 ||
                root.GetProperty("Sequence").ValueKind != JsonValueKind.Number ||
                !root.GetProperty("Sequence").TryGetInt64(out long sequence) || sequence < 1 ||
                root.GetProperty("File").ValueKind != JsonValueKind.String ||
                root.GetProperty("File").GetString() != FileName ||
                root.GetProperty("KeyId").ValueKind != JsonValueKind.String ||
                root.GetProperty("KeyId").GetString() != Convert.ToHexString(pin) ||
                root.GetProperty("Sha256").ValueKind != JsonValueKind.String ||
                root.GetProperty("Sha256").GetString() is not string hex || hex.Length != 64)
                return "InvalidManifest";
            var digest = Convert.FromHexString(hex);
            if (sequence < minimumSequence) return "OlderRelease";
            if (requireApprovedSequence && sequence > minimumSequence) return "ReleaseNotApproved";
            if (sequence == minimumSequence && !CryptographicOperations.FixedTimeEquals(digest, floorDigest))
                return "ReleaseSequenceConflict";
            executableDigest = digest;
            return null;
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        { return "InvalidManifest"; }
    }

    internal static void RecordInitialRelease(SafeFileHandle storage, string anchorPath,
        IReadOnlyList<string> directories, byte[] payload, byte[] signature,
        RSA key, byte[] pin, long minimumSequence, byte[] floorDigest, PublisherTrust.Pin publisher)
    {
        ArgumentNullException.ThrowIfNull(publisher);
        RecordInitialReleaseCore(storage, anchorPath, directories, payload, signature, key, pin, minimumSequence,
            floorDigest, publisher);
    }

    internal static void RecordInitialReleaseFixture(SafeFileHandle storage, string anchorPath,
        IReadOnlyList<string> directories, byte[] payload, byte[] signature,
        RSA key, byte[] pin, long minimumSequence, byte[] floorDigest) =>
        RecordInitialReleaseCore(storage, anchorPath, directories, payload, signature, key, pin, minimumSequence,
            floorDigest, null);

    private static void RecordInitialReleaseCore(SafeFileHandle storage, string anchorPath,
        IReadOnlyList<string> directories, byte[] payload, byte[] signature,
        RSA key, byte[] pin, long minimumSequence, byte[] floorDigest, PublisherTrust.Pin? publisher)
    {
        RequireProtectedStorage(storage);
        payload = (byte[])payload.Clone();
        signature = (byte[])signature.Clone();
        using var verified = OpenProtectedRelease(anchorPath, directories, payload, signature,
            key, pin, minimumSequence, floorDigest, publisher);
        RelativeDirectory.PublishProtectedFile(storage, AcceptedReleaseFile, EncodeRecord(payload, signature));
    }

    private static byte[] EncodeRecord(byte[] payload, byte[] signature)
    {
        var record = new byte[RecordHeaderSize + payload.Length + signature.Length];
        BinaryPrimitives.WriteInt32LittleEndian(record, payload.Length);
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(4), signature.Length);
        payload.CopyTo(record, RecordHeaderSize);
        signature.CopyTo(record, RecordHeaderSize + payload.Length);
        return record;
    }

    internal static VerifiedRelease OpenRecordedRelease(SafeFileHandle storage,
        string anchorPath, IReadOnlyList<string> directories, RSA key, byte[] pin, long minimumSequence,
        byte[] floorDigest, PublisherTrust.Pin publisher)
    {
        ArgumentNullException.ThrowIfNull(publisher);
        return OpenRecordedReleaseCore(storage, anchorPath, directories, key, pin, minimumSequence, floorDigest, publisher);
    }

    internal static VerifiedRelease OpenRecordedReleaseFixture(SafeFileHandle storage,
        string anchorPath, IReadOnlyList<string> directories, RSA key, byte[] pin, long minimumSequence,
        byte[] floorDigest) =>
        OpenRecordedReleaseCore(storage, anchorPath, directories, key, pin, minimumSequence, floorDigest, null);

    private static VerifiedRelease OpenRecordedReleaseCore(SafeFileHandle storage,
        string anchorPath, IReadOnlyList<string> directories, RSA key, byte[] pin, long minimumSequence,
        byte[] floorDigest, PublisherTrust.Pin? publisher)
    {
        RequireProtectedStorage(storage);
        using var stream = OpenRecord(storage, AcceptedReleaseFile);
        var (payload, signature) = ReadRecord(stream);
        return OpenProtectedRelease(anchorPath, directories, payload, signature, key, pin, minimumSequence, floorDigest,
            publisher);
    }

    private static FileStream OpenRecord(SafeFileHandle storage, string name)
    {
        var handle = RelativeDirectory.OpenFile(storage, name);
        try
        {
            if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(handle, file: true)))
                throw new UnauthorizedAccessException("Unsafe accepted release record permissions");
            return new FileStream(handle, FileAccess.Read);
        }
        catch { handle.Dispose(); throw; }
    }

    private static (byte[] Payload, byte[] Signature) ReadRecord(FileStream stream)
    {
        if (stream.Length is < RecordHeaderSize or > RecordHeaderSize + ManifestLimit + SignatureLimit)
            throw new InvalidDataException("Invalid accepted release record size");
        Span<byte> header = stackalloc byte[RecordHeaderSize];
        stream.ReadExactly(header);
        int manifestLength = BinaryPrimitives.ReadInt32LittleEndian(header);
        int signatureLength = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
        if (manifestLength is < 1 or > ManifestLimit || signatureLength is < 1 or > SignatureLimit ||
            stream.Length != RecordHeaderSize + manifestLength + signatureLength)
            throw new InvalidDataException("Invalid accepted release record");
        var payload = new byte[manifestLength];
        var signature = new byte[signatureLength];
        stream.ReadExactly(payload);
        stream.ReadExactly(signature);
        return (payload, signature);
    }

    // The installer provides the signed package stream and an independently approved
    // release. This entry point stages protected files only and never starts them.
    internal static void StageInstalledRelease(Stream source, byte[] payload, byte[] signature,
        RSA key, byte[] pin, long sequence, byte[] digest, PublisherTrust.Pin publisher, bool development = false)
    {
        ArgumentNullException.ThrowIfNull(publisher);
        RequireApprovedManifest(payload, signature, key, pin, sequence, digest);
        using var installation = InstallationLocations.OpenProgramFiles();
        using var storage = InstallationLocations.OpenTransactionStorage(provision: true, development: development);
        StageInstalledReleaseCore(storage.Leaf, installation, source, payload, signature, key, pin, sequence, digest,
            publisher, programFilesParent: true, development: development);
    }

    internal static VerifiedRelease OpenInstalledRelease(SafeFileHandle storage, RSA key, byte[] pin,
        long sequence, byte[] digest, PublisherTrust.Pin publisher, bool development = false)
    {
        ArgumentNullException.ThrowIfNull(publisher);
        return OpenInstalledReleaseCore(storage, InstallationLocations.OpenProgramFiles(), key, pin, sequence, digest,
            publisher, development);
    }

    // The standard-user launcher uses a detached manifest and its independently approved
    // release identity. The elevated helper separately checks its protected release record.
    internal static VerifiedRelease OpenLaunchRelease(byte[] payload, byte[] signature, RSA key, byte[] pin,
        long sequence, byte[] digest, PublisherTrust.Pin publisher, bool development = false)
    {
        ArgumentNullException.ThrowIfNull(publisher);
        return OpenLaunchReleaseCore(InstallationLocations.OpenProgramFiles(), payload, signature, key, pin,
            sequence, digest, publisher, development);
    }

    private static VerifiedRelease OpenLaunchReleaseCore(InstallationReadiness.DirectoryChain installation,
        byte[] payload, byte[] signature, RSA key, byte[] pin, long sequence, byte[] digest, PublisherTrust.Pin publisher, bool development = false)
    {
        try
        {
            digest = (byte[])digest.Clone();
            RequireApprovedManifest(payload, signature, key, pin, sequence, digest);
            return OpenVerifiedSlot(installation, Slot(sequence, digest), digest, publisher, development);
        }
        catch { installation.Dispose(); throw; }
    }

    private static string Slot(long sequence, byte[] digest)
    {
        if (sequence < 1 || digest.Length != 32) throw new InvalidDataException("Invalid independently approved release");
        return $"release-{sequence:X16}-{Convert.ToHexString(digest)}";
    }

    private static void StageInstalledReleaseCore(SafeFileHandle storage, InstallationReadiness.DirectoryChain installation,
        Stream source, byte[] payload, byte[] signature, RSA key, byte[] pin, long sequence, byte[] digest,
        PublisherTrust.Pin? publisher, bool programFilesParent, bool development = false)
    {
        RequireProtectedStorage(storage);
        using var locked = ProtectedStorage.AcquireTransactionLock(storage);
        var transactionKey = ProtectedStorage.LoadTransactionKey(storage);
        try
        {
            var current = ProtectedStorage.ReadLocalCurrent(storage, transactionKey);
            if (current.Transaction != Guid.Empty)
                ProtectedStorage.ReadCheckpoint(storage, transactionKey, current);
        }
        finally { CryptographicOperations.ZeroMemory(transactionKey); }
        payload = (byte[])payload.Clone();
        signature = (byte[])signature.Clone();
        digest = (byte[])digest.Clone();
        RequireApprovedManifest(payload, signature, key, pin, sequence, digest);
        string name = Slot(sequence, digest);
        using var product = RelativeDirectory.OpenExecutableDirectory(installation.Leaf,
            development ? InstallationLocations.DevelopmentProductDirectory : InstallationLocations.ProductDirectory,
            createIfMissing: true, programFilesParent);
        using var slot = RelativeDirectory.OpenExecutableDirectory(product, name, createIfMissing: true);
        using (var existing = RelativeDirectory.OpenFileIfPresent(slot, FileName))
        {
            if (existing is null) RelativeDirectory.PublishExecutable(product, slot, source, digest);
        }
        using var verified = OpenCheckedExecutable(slot, digest, publisher, executableAcl: true);
        string record = name + ".bin";
        using (var existing = RelativeDirectory.OpenFileIfPresent(storage, record))
        {
            if (existing is null)
            {
                RelativeDirectory.PublishProtectedFile(storage, record, EncodeRecord(payload, signature));
                return;
            }
        }
        using var stored = OpenRecord(storage, record);
        var (storedPayload, storedSignature) = ReadRecord(stored);
        RequireApprovedManifest(storedPayload, storedSignature, key, pin, sequence, digest);
    }

    private static VerifiedRelease OpenInstalledReleaseCore(SafeFileHandle storage,
        InstallationReadiness.DirectoryChain installation, RSA key, byte[] pin, long sequence, byte[] digest,
        PublisherTrust.Pin? publisher, bool development = false)
    {
        try
        {
            RequireProtectedStorage(storage);
            digest = (byte[])digest.Clone();
            string name = Slot(sequence, digest);
            using var record = OpenRecord(storage, name + ".bin");
            var (payload, signature) = ReadRecord(record);
            RequireApprovedManifest(payload, signature, key, pin, sequence, digest);
            return OpenVerifiedSlot(installation, name, digest, publisher, development);
        }
        catch { installation.Dispose(); throw; }
    }

    private static VerifiedRelease OpenVerifiedSlot(InstallationReadiness.DirectoryChain installation,
        string name, byte[] digest, PublisherTrust.Pin? publisher, bool development)
    {
        var product = RelativeDirectory.OpenExecutableDirectory(installation.Leaf,
            development ? InstallationLocations.DevelopmentProductDirectory : InstallationLocations.ProductDirectory);
        installation.Retain(product);
        var slot = RelativeDirectory.OpenExecutableDirectory(product, name);
        installation.Retain(slot);
        return new VerifiedRelease(OpenCheckedExecutable(slot, digest, publisher, executableAcl: true,
            cacheOnly: true), installation);
    }

    private static void RequireApprovedManifest(byte[] payload, byte[] signature, RSA key, byte[] pin,
        long sequence, byte[] digest)
    {
        string? rejection = ValidateManifest(payload, signature, key, pin, sequence, digest, out _,
            requireApprovedSequence: true);
        if (rejection is not null) throw new InvalidDataException(rejection);
    }

    internal static void InstalledReleaseFixture(DirectoryInfo root)
    {
        using var signer = RSA.Create(3072);
        byte[] pin = KeyId(signer);
        byte[] initial = [10, 11, 12], update = [20, 21, 22];
        byte[] initialDigest = SHA256.HashData(initial), updateDigest = SHA256.HashData(update);
        string initialSlot = Slot(1, initialDigest), updateSlot = Slot(2, updateDigest);
        string product = Path.Combine(root.FullName, InstallationLocations.ProductDirectory);
        using var storage = DirectoryBoundary.Open(root.FullName);
        RelativeDirectory.CreateProtectedFile(storage, ProtectedStorage.TransactionLockFile).Dispose();
        InstallationReadiness.DirectoryChain OpenRoot()
        {
            var chain = new InstallationReadiness.DirectoryChain();
            chain.Retain(DirectoryBoundary.Open(root.FullName));
            return chain;
        }
        void Stage(byte[] source, long sequence, byte[] digest)
        {
            var (manifest, signature) = SignFixture(signer, sequence, digest);
            using var input = new MemoryStream(source);
            using var installation = OpenRoot();
            StageInstalledReleaseCore(storage, installation, input, manifest, signature, signer, pin, sequence, digest,
                publisher: null, programFilesParent: true);
        }
        void Check(long sequence, byte[] digest, byte firstByte)
        {
            using var installed = OpenInstalledReleaseCore(storage, OpenRoot(), signer, pin, sequence, digest,
                publisher: null);
            if (installed.Executable.ReadByte() != firstByte) throw new IOException("Wrong installed release");
        }
        try
        {
            try
            {
                Stage(initial, 1, initialDigest);
                throw new InvalidOperationException("A release was staged without provisioned transaction storage");
            }
            catch (IOException) { }
            if (Directory.Exists(product))
                throw new IOException("Staging altered the installation before validating transaction storage");
            ProtectedStorage.ProvisionTransactionRecords(storage);
            Stage(initial, 1, initialDigest);
            Check(1, initialDigest, initial[0]);
            try
            {
                Stage(initial, 2, updateDigest);
                throw new InvalidOperationException("Update with the wrong bytes was staged");
            }
            catch (InvalidDataException) { }
            Stage(update, 2, updateDigest);
            File.Delete(Path.Combine(root.FullName, updateSlot + ".bin"));
            Check(1, initialDigest, initial[0]);
            try
            {
                Check(2, updateDigest, update[0]);
                throw new InvalidOperationException("A slot without the approved manifest was accepted");
            }
            catch (IOException) { }
            Stage([], 2, updateDigest);
            Check(2, updateDigest, update[0]);
        }
        finally
        {
            foreach (string slot in new[] { initialSlot, updateSlot })
            {
                string path = Path.Combine(product, slot);
                if (Directory.Exists(path))
                {
                    File.Delete(Path.Combine(path, FileName));
                    Directory.Delete(path);
                }
                File.Delete(Path.Combine(root.FullName, slot + ".bin"));
            }
            if (Directory.Exists(product)) Directory.Delete(product);
            File.Delete(Path.Combine(root.FullName, ProtectedStorage.TransactionLockFile));
            File.Delete(Path.Combine(root.FullName, ProtectedStorage.TransactionKeyFile));
            File.Delete(Path.Combine(root.FullName, ProtectedStorage.CurrentCheckpointFile));
        }
        Console.WriteLine("Protected side-by-side installation and interrupted publication recovery passed");
    }

    internal const string SignedFixtureStorage = "transaction-storage";

    internal static string SignedFixturePath(Guid id) =>
        Path.Combine(Path.GetTempPath(), $"wac-signed-install-{id:N}");

    internal static int SignedInstallationFixture(string token, string certificateHash)
    {
        if (!Guid.TryParseExact(token, "N", out var id) || id == Guid.Empty || certificateHash.Length != 64 ||
            certificateHash.Any(c => !char.IsAsciiHexDigit(c)))
            return 2;
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        if (!new System.Security.Principal.WindowsPrincipal(identity).IsInRole(
            System.Security.Principal.WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("Signed installation acceptance requires a disposable administrator runner");
        using var inputDirectory = DirectoryBoundary.Open(Path.Combine(Path.GetTempPath(), "wac-signed-input-" + id.ToString("N")));
        using var source = new FileStream(RelativeDirectory.OpenFile(inputDirectory, "candidate.exe"), FileAccess.Read);
        if (source.Length is < 1 or > 134217728) return 2;
        byte[] digest = SHA256.HashData(source);
        source.Position = 0;
        var publisher = new PublisherTrust.Pin(Convert.FromHexString(certificateHash));
        using var signer = RSA.Create(3072);
        var (manifest, signature) = SignFixture(signer, 1, digest);
        byte[] pin = KeyId(signer);
        var root = new DirectoryInfo(SignedFixturePath(id));
        if (root.Exists) throw new IOException("Signed installation fixture already exists");
        var acl = new System.Security.AccessControl.DirectorySecurity();
        acl.SetSecurityDescriptorSddlForm(InstallationLocations.StorageSddl);
        root.Create(acl);
        string slot = Slot(1, digest);
        string product = Path.Combine(root.FullName, InstallationLocations.ProductDirectory);
        string install = Path.Combine(product, slot);
        InstallationReadiness.DirectoryChain OpenRoot()
        {
            var chain = new InstallationReadiness.DirectoryChain();
            chain.Retain(DirectoryBoundary.Open(root.FullName));
            return chain;
        }
        try
        {
            using var fixtureRoot = DirectoryBoundary.Open(root.FullName);
            using var storage = RelativeDirectory.OpenProtectedStorageDirectory(fixtureRoot, SignedFixtureStorage, provision: true);
            using (var reopened = RelativeDirectory.OpenProtectedStorageDirectory(fixtureRoot, SignedFixtureStorage, provision: false))
            {
                if (BoundaryFixture.InspectDirectory(storage) != BoundaryFixture.InspectDirectory(reopened))
                    throw new IOException("Reopened storage differs from provisioned directory");
            }
            using (var anchor = OpenRoot())
                StageInstalledReleaseCore(storage, anchor, source, manifest, signature, signer, pin, 1, digest,
                    publisher, programFilesParent: true);
            try
            {
                using var wrongRelease = OpenLaunchReleaseCore(OpenRoot(), manifest, signature, signer, pin, 2, digest, publisher);
                throw new InvalidOperationException("The launcher accepted a stale signed manifest");
            }
            catch (InvalidDataException) { }
            using var verified = OpenLaunchReleaseCore(OpenRoot(), manifest, signature, signer, pin, 1, digest, publisher);
            using var installed = OpenInstalledReleaseCore(storage, OpenRoot(), signer, pin, 1, digest, publisher);
            if (BoundaryFixture.Inspect(installed.Executable.SafeFileHandle) !=
                BoundaryFixture.Inspect(verified.Executable.SafeFileHandle))
                throw new IOException("The launcher and protected release record selected different files");
            byte[] Exchange(byte[] request, string mode, string? fixtureToken = null)
            {
                var invocation = Guid.NewGuid();
                var info = ProtectedInstallation.VerifiedStartInfo(verified);
                info.ArgumentList.Add(mode);
                if (fixtureToken is not null)
                {
                    info.ArgumentList.Add(fixtureToken);
                    info.Environment["TEMP"] = Path.GetTempPath();
                }
                info.ArgumentList.Add(invocation.ToString("N"));
                info.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                using var process = Process.Start(info) ?? throw new IOException("Signed installed helper did not start");
                try
                {
                    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                    var reply = OperationPipe.ExchangeVerifiedAsync(invocation, process.SafeHandle, verified, request,
                        deadline.Token).GetAwaiter().GetResult();
                    if (!process.WaitForExit(30000) || process.ExitCode != 0)
                        throw new IOException("Signed installed helper did not complete");
                    return reply;
                }
                finally
                {
                    if (!process.HasExited) { process.Kill(); process.WaitForExit(); }
                }
            }
            using var response = JsonDocument.Parse(Exchange(
                """{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI"]}"""u8.ToArray(), "--preview-pipe-fixture"));
            var result = response.RootElement;
            if (result.GetProperty("Status").GetString() != "PreviewOnly" || result.GetProperty("WriteAllowed").GetBoolean() ||
                result.GetProperty("Rows").GetArrayLength() != 1 ||
                result.GetProperty("Rows")[0].GetProperty("PolicyId").GetString() != "NotepadAI")
                throw new InvalidDataException("Invalid response from the signed installed preview");
#if !CONSUMER_PREVIEW
            BatchExecution.SignedOperationFixture(id, request => Exchange(request, "--signed-operation-fixture", token));
#endif
        }
        finally
        {
            if (Directory.Exists(install))
            {
                File.Delete(Path.Combine(install, FileName));
                Directory.Delete(install);
            }
            if (Directory.Exists(product)) Directory.Delete(product);
            string storagePath = Path.Combine(root.FullName, SignedFixtureStorage);
            if (Directory.Exists(storagePath))
            {
                foreach (var journal in new DirectoryInfo(storagePath).EnumerateFiles("journal-*.bin"))
                    journal.Delete();
                File.Delete(Path.Combine(storagePath, slot + ".bin"));
                File.Delete(Path.Combine(storagePath, ProtectedStorage.TransactionLockFile));
                File.Delete(Path.Combine(storagePath, ProtectedStorage.TransactionKeyFile));
                File.Delete(Path.Combine(storagePath, ProtectedStorage.CurrentCheckpointFile));
                Directory.Delete(storagePath);
            }
            root.Delete();
        }
        Console.WriteLine("Isolated publisher, protected launch and authenticated cross-process pipe acceptance passed");
        return 0;
    }

    private static void RequireProtectedStorage(SafeFileHandle storage)
    {
        BoundaryFixture.InspectDirectory(storage);
        if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(storage)))
            throw new UnauthorizedAccessException("Unsafe accepted release storage permissions");
    }

    private static VerifiedRelease OpenProtectedRelease(string anchorPath, IReadOnlyList<string> directories,
        byte[] payload, byte[] signature,
        RSA key, byte[] pin, long minimumSequence, byte[] floorDigest, PublisherTrust.Pin? publisher)
    {
        string? rejection = ValidateManifest(payload, signature, key, pin, minimumSequence, floorDigest, out byte[]? digest,
            requireApprovedSequence: publisher is not null);
        if (rejection is not null || digest is null)
            throw new InvalidDataException(rejection ?? "InvalidManifest");
        var chain = InstallationReadiness.OpenProtectedChain(anchorPath, directories);
        FileStream? executable = null;
        try
        {
            executable = OpenCheckedExecutable(chain.Leaf, digest, publisher, executableAcl: false);
            return new VerifiedRelease(executable, chain);
        }
        catch
        {
            try { executable?.Dispose(); }
            finally { chain.Dispose(); }
            throw;
        }
    }

    private static FileStream OpenCheckedExecutable(SafeFileHandle slot, byte[] digest,
        PublisherTrust.Pin? publisher, bool executableAcl, bool cacheOnly = false)
    {
        var executable = ProtectedInstallation.OpenVerifiedExecutable(slot, digest, executableAcl);
        try
        {
            if (publisher is not null)
            {
                PublisherTrust.Verify(executable.SafeFileHandle, publisher, cacheOnly);
                if (!InstallationReadiness.MatchDigest(executable, digest))
                    throw new IOException("Executable digest did not match after Authenticode verification");
            }
            return executable;
        }
        catch { executable.Dispose(); throw; }
    }

    private static Finding Verify(SafeFileHandle directory, byte[] payload, byte[] signature,
        RSA key, byte[] pin, long minimumSequence, byte[] floorDigest)
    {
        string? rejection = ValidateManifest(payload, signature, key, pin, minimumSequence, floorDigest, out byte[]? digest);
        if (rejection is not null || digest is null)
            return new(rejection ?? "InvalidManifest");
        try
        {
            return new(InstallationReadiness.MatchDigest(directory, FileName, digest)
                ? "IntegrityVerifiedOnly" : "DigestMismatch");
        }
        catch (Exception ex) when (ex is IOException or Win32Exception or UnauthorizedAccessException)
        { return new("FileRejected"); }
    }

    internal static (byte[] Payload, byte[] Signature) SignFixture(RSA key, long sequence, byte[] digest)
    {
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new {
            Schema = 2, Sequence = sequence, File = FileName,
            Sha256 = Convert.ToHexString(digest), KeyId = Convert.ToHexString(KeyId(key)) });
        return (payload, SignFixturePayload(key, payload));
    }

    private static byte[] SignFixturePayload(RSA key, byte[] payload) =>
        key.SignData(Encoding.UTF8.GetBytes(Domain).Concat(payload).ToArray(),
            HashAlgorithmName.SHA256, RSASignaturePadding.Pss);

    internal static void SelfTest()
    {
        using var key = RSA.Create(3072);
        using var other = RSA.Create(3072);
        var pin = KeyId(key);
        var root = Directory.CreateTempSubdirectory("wac-release-");
        string file = Path.Combine(root.FullName, FileName);
        string extra = Path.Combine(root.FullName, "unexpected.dll");
        byte[] bytes = [1, 2, 3];
        byte[] floorDigest = SHA256.HashData(bytes);
        try
        {
            File.WriteAllBytes(file, bytes);
            using var directory = DirectoryBoundary.Open(root.FullName);
            void Check(byte[] payload, byte[] signature, RSA signer, byte[] expectedPin, long floor, string status)
            {
                var result = Verify(directory, payload, signature, signer, expectedPin, floor, floorDigest);
                if (result.Status != status || result.WriteAllowed) throw new Exception("Release verification: " + result.Status);
            }
            var (current, signature) = SignFixture(key, 2, floorDigest);
            Check(current, signature, key, pin, 2, "IntegrityVerifiedOnly");
            using (var unsigned = RelativeDirectory.OpenFile(directory, FileName))
            {
                bool rejected = false;
                try { PublisherTrust.Verify(unsigned, new(new byte[32])); }
                catch (InvalidDataException ex) when (ex.Message.StartsWith("Windows rejected Authenticode trust:", StringComparison.Ordinal))
                { rejected = true; }
                if (!rejected) throw new InvalidOperationException("Unsigned executable accepted by Windows trust");
            }
            Check(current, signature, key, pin, 3, "OlderRelease");
            Check(current, signature, other, pin, 2, "TrustUnavailable");
            Check(current, signature, key, pin, 0, "TrustUnavailable");
            byte[] replacement = [4, 5, 6];
            byte[] replacementDigest = SHA256.HashData(replacement);
            File.WriteAllBytes(file, replacement);
            var reused = SignFixture(key, 2, replacementDigest);
            Check(reused.Payload, reused.Signature, key, pin, 2, "ReleaseSequenceConflict");
            var newer = SignFixture(key, 3, replacementDigest);
            Check(newer.Payload, newer.Signature, key, pin, 2, "IntegrityVerifiedOnly");
            if (ValidateManifest(newer.Payload, newer.Signature, key, pin, 2, floorDigest, out _, true) != "ReleaseNotApproved")
                throw new InvalidOperationException("A new release without independent approval was accepted");
            File.WriteAllBytes(file, bytes);
            var altered = (byte[])current.Clone();
            altered[0] ^= 1;
            Check(altered, signature, key, pin, 2, "InvalidSignature");
            var duplicate = Encoding.UTF8.GetBytes("""{"Schema":2,"Schema":2}""");
            Check(duplicate, SignFixturePayload(key, duplicate), key, pin, 2, "InvalidManifest");
            if (!RelativeDirectory.ContainsOnly(directory, FileName)) throw new Exception("Valid inventory rejected");
            File.WriteAllBytes(extra, bytes);
            if (RelativeDirectory.ContainsOnly(directory, FileName)) throw new Exception("Unexpected inventory accepted");
            File.Delete(extra);
            if (!RelativeDirectory.ContainsOnly(directory, FileName)) throw new Exception("Inventory did not restart");
            File.WriteAllBytes(file, [4, 5, 6]);
            Check(current, signature, key, pin, 2, "DigestMismatch");
            File.Delete(file);
            Check(current, signature, key, pin, 2, "FileRejected");
        }
        finally { File.Delete(extra); File.Delete(file); root.Delete(); }
        Console.WriteLine("Integrated release trust and inventory fixture checks passed");
    }
}
