#if !CONSUMER_PREVIEW
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

internal static class DevelopmentOperations
{
    internal const string ApprovalFile = "development-approval.json";
    private const long WorkerSequence = 1, BootstrapSequence = 2;
    private sealed record Build(byte[] Manifest, byte[] Signature, byte[] Digest);
    private sealed record Approval(Guid RegistryFixture, bool UseWindowsRestorePoints, byte[] PublicKey, byte[] Publisher,
        Build Worker, Build Bootstrap);

    private static Approval ReadApproval()
    {
        using var installation = InstallationLocations.OpenProgramFiles();
        using var product = RelativeDirectory.OpenExecutableDirectory(installation.Leaf,
            InstallationLocations.DevelopmentProductDirectory);
        using var file = RelativeDirectory.OpenFile(product, ApprovalFile);
        if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(file, file: true), executable: true))
            throw new UnauthorizedAccessException("Development approval is outside the protected installation");
        using var stream = new FileStream(file, FileAccess.Read);
        if (stream.Length is < 1 or > 16384) throw new InvalidDataException("Invalid development approval size");
        using var doc = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 4 });
        var root = doc.RootElement;
        if (root.GetProperty("Schema").GetInt32() != 1 ||
            !root.GetProperty("RegistryFixture").TryGetGuid(out Guid fixture) || fixture == Guid.Empty)
            throw new InvalidDataException("Invalid development approval");
        Build ReadBuild(string name)
        {
            var build = root.GetProperty(name);
            return new(build.GetProperty("Manifest").GetBytesFromBase64(),
                build.GetProperty("Signature").GetBytesFromBase64(), build.GetProperty("Digest").GetBytesFromBase64());
        }
        return new(fixture, root.GetProperty("UseWindowsRestorePoints").GetBoolean(), root.GetProperty("PublicKey").GetBytesFromBase64(),
            root.GetProperty("Publisher").GetBytesFromBase64(), ReadBuild("Worker"), ReadBuild("Bootstrap"));
    }

    private static ReleaseTrust.VerifiedRelease Open(Approval approval, long sequence, SafeFileHandle? storage = null)
    {
        Build build = sequence == BootstrapSequence ? approval.Bootstrap : approval.Worker;
        using var key = RSA.Create();
        key.ImportSubjectPublicKeyInfo(approval.PublicKey, out int consumed);
        if (consumed != approval.PublicKey.Length) throw new InvalidDataException("Invalid development manifest key");
        byte[] pin = ReleaseTrust.KeyId(key);
        var publisher = new PublisherTrust.Pin(approval.Publisher);
        return storage is null
            ? ReleaseTrust.OpenLaunchRelease(build.Manifest, build.Signature, key, pin, sequence, build.Digest, publisher, development: true)
            : ReleaseTrust.OpenInstalledRelease(storage, key, pin, sequence, build.Digest, publisher, development: true);
    }

    // The disposable installer is run from an already privileged test environment.
    // Its input binaries are data. Only protected, signed slots are later launched.
    internal static int Provision(string workerPath, string bootstrapPath, string publisherHash, bool useWindowsRestorePoints = false)
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("Provisioning requires an administrator in a disposable environment");
        if (publisherHash.Length != 64 || publisherHash.Any(c => !char.IsAsciiHexDigit(c)))
            throw new InvalidDataException("An independently reviewed development publisher pin is required");
        byte[] publisher = Convert.FromHexString(publisherHash);
        using var key = RSA.Create(3072);
        using var installation = InstallationLocations.OpenProgramFiles();
        using var product = RelativeDirectory.OpenExecutableDirectory(installation.Leaf,
            InstallationLocations.DevelopmentProductDirectory, createIfMissing: true, programFilesParent: true);
        using (var existing = RelativeDirectory.OpenFileIfPresent(product, ApprovalFile))
            if (existing is not null) throw new IOException("The disposable development profile already exists");
        Build Stage(string path, long sequence)
        {
            using var source = File.OpenRead(path);
            if (source.Length is < 1 or > 134217728) throw new InvalidDataException("Invalid signed development executable size");
            byte[] digest = SHA256.HashData(source);
            source.Position = 0;
            var (manifest, signature) = ReleaseTrust.SignFixture(key, sequence, digest);
            ReleaseTrust.StageInstalledRelease(source, manifest, signature, key, ReleaseTrust.KeyId(key),
                sequence, digest, new PublisherTrust.Pin(publisher), development: true);
            return new(manifest, signature, digest);
        }
        var worker = Stage(workerPath, WorkerSequence);
        var bootstrap = Stage(bootstrapPath, BootstrapSequence);
        if (worker.Digest.SequenceEqual(bootstrap.Digest))
            throw new InvalidDataException("Worker and native elevation bootstrap must be separate binaries");
        RelativeDirectory.PublishDevelopmentApproval(product, JsonSerializer.SerializeToUtf8Bytes(new
        {
            Schema = 1, RegistryFixture = Guid.NewGuid(), UseWindowsRestorePoints = useWindowsRestorePoints,
            PublicKey = key.ExportSubjectPublicKeyInfo(),
            Publisher = publisher, Worker = worker, Bootstrap = bootstrap
        }));
        return 0;
    }

    internal static int CheckReady()
    {
        WindowsCaller.RequireLimitedDesktop();
        var approval = ReadApproval();
        using var bootstrap = Open(approval, BootstrapSequence);
        using var worker = Open(approval, WorkerSequence);
        return 0;
    }

    [STAThread]
    internal static int Request()
    {
        WindowsCaller.RequireLimitedDesktop();
        byte[] input = new byte[8193];
        int size = Console.OpenStandardInput().ReadAtLeast(input, input.Length, false);
        byte[] request = input[..size];
        var operation = SecurityContract.ParseInstalledRequest(request);
        var approval = ReadApproval();
        using var bootstrap = Open(approval, BootstrapSequence);
        using var worker = Open(approval, WorkerSequence);
        Guid invocation = Guid.NewGuid();
        string path = ProtectedInstallation.VerifiedExecutablePath(bootstrap);
        var start = new ProcessStartInfo(path)
        {
            UseShellExecute = true, Verb = "runas", WorkingDirectory = Path.GetDirectoryName(path)!
        };
        start.ArgumentList.Add(invocation.ToString("N"));
        start.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        try
        {
            using var process = Process.Start(start) ?? throw new IOException("Windows did not return the elevation process");
            using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            var reply = OperationPipe.ExchangeThroughBootstrapAsync(invocation, process.SafeHandle, bootstrap,
                worker, request, deadline.Token).GetAwaiter().GetResult();
            Console.OpenStandardOutput().Write(reply);
            return 0;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            Console.WriteLine(JsonSerializer.Serialize(new { Schema = 1, operation.Action, Status = "Cancelled", Rows = Array.Empty<string>() }));
            return 0;
        }
    }

    internal static int StartFromNativeBootstrap(string[] args)
    {
        if (RuntimeFeature.IsDynamicCodeSupported) return 2;
        bool probe = args.Length == 3 && args[0] == "--verify-pipe";
        int offset = probe ? 1 : 0;
        if (args.Length != offset + 2 ||
            !OperationPipe.TryParseInvocation(args[offset], args[offset + 1], out var invocation, out uint callerPid)) return 2;
        var approval = ReadApproval();
        using var storage = InstallationLocations.OpenTransactionStorage(development: true);
        using var ownRelease = Open(approval, BootstrapSequence, storage.Leaf);
        using var self = Process.GetCurrentProcess();
        ProtectedInstallation.BindProcessImage(self.SafeHandle, ownRelease.Executable.SafeFileHandle);
        using var worker = Open(approval, WorkerSequence, storage.Leaf);
        if (!probe)
        {
            var caller = WindowsCaller.ExpectedInitiator();
            using var initiatingProcess = WindowsCaller.OpenInitiatingProcess(callerPid);
            if (WindowsCaller.ReadInitiatingProcess(initiatingProcess, requireLimited: true) != caller)
                throw new UnauthorizedAccessException("The elevation prompt was not approved for the initiating user's logon");
        }
        var start = ProtectedInstallation.VerifiedStartInfo(worker);
        start.CreateNoWindow = true;
        start.ArgumentList.Add(probe ? "--preview-pipe-fixture" : "--development-worker");
        start.ArgumentList.Add(invocation.ToString("N"));
        start.ArgumentList.Add(callerPid.ToString(CultureInfo.InvariantCulture));
        using var process = Process.Start(start) ?? throw new IOException("The protected development worker did not start");
        ProtectedInstallation.BindProcessImage(process.SafeHandle, worker.Executable.SafeFileHandle);
        // Keep this process alive until the pipe worker finishes so the client can verify parentage.
        process.WaitForExit();
        return process.ExitCode;
    }

    internal static int VerifyProtectedTransport()
    {
        var approval = ReadApproval();
        using var bootstrap = Open(approval, BootstrapSequence);
        using var worker = Open(approval, WorkerSequence);
        Guid invocation = Guid.NewGuid();
        var start = ProtectedInstallation.VerifiedStartInfo(bootstrap);
        start.RedirectStandardError = true;
        start.ArgumentList.Add("--verify-pipe");
        start.ArgumentList.Add(invocation.ToString("N"));
        start.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        using var process = Process.Start(start) ?? throw new IOException("The protected native bootstrap did not start");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var errors = process.StandardError.ReadToEndAsync();
        byte[] response;
        try
        {
            response = OperationPipe.ExchangeThroughBootstrapAsync(invocation, process.SafeHandle, bootstrap, worker,
                """{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI"]}"""u8.ToArray(), deadline.Token)
                .GetAwaiter().GetResult();
        }
        catch (Exception ex) when (process.HasExited && errors.Wait(TimeSpan.FromSeconds(1)))
        {
            throw new IOException($"The protected bootstrap exited with code {process.ExitCode}: {errors.Result.Trim()}", ex);
        }
        using var result = JsonDocument.Parse(response);
        if (!process.WaitForExit(10000) || process.ExitCode != 0 ||
            result.RootElement.GetProperty("Status").GetString() != "PreviewOnly" ||
            result.RootElement.GetProperty("WriteAllowed").GetBoolean())
            throw new InvalidDataException("The protected bootstrap probe did not complete");
        Console.WriteLine("Native bootstrap launched the protected worker and the client authenticated its pipe");
        return 0;
    }

    internal static int RunWorker(string invocationText, string pidText)
    {
        if (!OperationPipe.TryParseInvocation(invocationText, pidText, out var invocation, out uint pid)) return 2;
        var approval = ReadApproval();
        using var storage = InstallationLocations.OpenTransactionStorage(development: true);
        using var verifiedWorker = Open(approval, WorkerSequence, storage.Leaf);
        using var self = Process.GetCurrentProcess();
        ProtectedInstallation.BindProcessImage(self.SafeHandle, verifiedWorker.Executable.SafeFileHandle);
        using var channel = OperationPipe.Listen(invocation, pid);
        BatchExecution.RunDevelopmentOperationAsync(channel, storage.Leaf, approval.RegistryFixture,
            approval.UseWindowsRestorePoints).GetAwaiter().GetResult();
        return 0;
    }
}
#endif
