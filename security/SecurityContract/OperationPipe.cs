using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

internal sealed class OperationPipe : IDisposable
{
    private const int MaxMessageBytes = 8192;
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(20);
    // Confirmation, restore-point creation and revalidation can all precede the reply.
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromMinutes(4);
    private readonly NamedPipeServerStream server;
    private readonly OperationConsent.Caller initiator;
    private readonly uint initiatingPid;
    private readonly SafeProcessHandle initiatingProcess;
    private readonly bool requireLimited;
    private int received, replied;
    private bool authenticated;

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        internal uint Size;
        internal IntPtr Descriptor;
        internal int Inherit;
    }

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafePipeHandle CreateNamedPipeW(string name, uint openMode, uint pipeMode, uint maxInstances,
        uint outBufferSize, uint inBufferSize, uint timeout, in SecurityAttributes security);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint pid);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint pid);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekNamedPipe(SafePipeHandle pipe, IntPtr buffer, uint bufferSize, IntPtr bytesRead,
        out uint bytesAvailable, IntPtr bytesLeftInMessage);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern uint GetProcessId(SafeProcessHandle process);

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        internal IntPtr ExitStatus, Peb, Affinity, BasePriority;
        internal UIntPtr ProcessId, ParentProcessId;
    }

    [DllImport("ntdll.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int NtQueryInformationProcess(SafeProcessHandle process, int informationClass,
        out ProcessBasicInformation information, uint length, out uint returned);

    private static string Name(Guid invocation) => invocation == Guid.Empty
        ? throw new ArgumentException("Invocation identifier is missing")
        : $"WindowsAIControl-{invocation:N}";

    internal static OperationPipe Listen(Guid invocation, uint initiatingPid) =>
        Create(invocation, initiatingPid, WindowsCaller.ExpectedInitiator(), requireLimited: true);

    private static OperationPipe Create(Guid invocation, uint pid, OperationConsent.Caller caller, bool requireLimited = false)
    {
        var process = WindowsCaller.OpenInitiatingProcess(pid);
        try
        {
            if (requireLimited && WindowsCaller.ReadInitiatingProcess(process, requireLimited: true) != caller)
                throw new UnauthorizedAccessException("The initiating process does not have the helper's linked UAC logon");
            return new OperationPipe(invocation, pid, caller, process, requireLimited);
        }
        catch { process.Dispose(); throw; }
    }

    // The signed CI fixture shares a process token with its launcher. The production
    // listener above still requires an interactive linked UAC token.
    internal static OperationPipe ListenFixture(Guid invocation, uint pid, OperationConsent.Caller fixtureCaller) =>
        Create(invocation, pid, fixtureCaller);

    internal static bool TryParseInvocation(string invocationText, string pidText, out Guid invocation, out uint pid)
    {
        bool validPid = uint.TryParse(pidText, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out pid);
        return Guid.TryParseExact(invocationText, "N", out invocation) && invocation != Guid.Empty && validPid && pid != 0;
    }

    internal static int PreviewFixture(string invocationText, string pidText)
    {
        if (!TryParseInvocation(invocationText, pidText, out var invocation, out uint pid)) return 2;
        using var identity = WindowsIdentity.GetCurrent(TokenAccessLevels.Query);
        using var pipe = ListenFixture(invocation, pid, WindowsCaller.Read(identity));
        var request = pipe.ReceiveAsync().GetAwaiter().GetResult();
        pipe.RequireAuthorizedClient();
        pipe.ReplyAsync(TransactionEngine.Plan(request.Payload)).GetAwaiter().GetResult();
        return 0;
    }

    private OperationPipe(Guid invocation, uint initiatingPid, OperationConsent.Caller initiator,
        SafeProcessHandle initiatingProcess, bool requireLimited)
    {
        this.initiatingPid = initiatingPid;
        this.initiator = initiator;
        this.initiatingProcess = initiatingProcess;
        this.requireLimited = requireLimited;
        // Identify the connected client again from its token before using its request.
        var acl = new RawSecurityDescriptor($"D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GRGW;;;{initiator.Sid.Value})");
        var descriptor = new byte[acl.BinaryLength];
        acl.GetBinaryForm(descriptor, 0);
        var pinned = GCHandle.Alloc(descriptor, GCHandleType.Pinned);
        SafePipeHandle handle;
        try
        {
            var security = new SecurityAttributes { Size = (uint)Marshal.SizeOf<SecurityAttributes>(),
                Descriptor = pinned.AddrOfPinnedObject() };
            const uint duplexOverlappedFirstInstance = 0x40080003;
            const uint messageReadModeRejectRemote = 0xE;
            handle = CreateNamedPipeW(@"\\.\pipe\" + Name(invocation), duplexOverlappedFirstInstance,
                messageReadModeRejectRemote, 1, MaxMessageBytes, MaxMessageBytes, 0, security);
        }
        finally { pinned.Free(); }
        try
        {
            if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
            server = new NamedPipeServerStream(PipeDirection.InOut, isAsync: true, isConnected: false, handle);
        }
        catch { handle.Dispose(); throw; }
    }

    internal async Task<(OperationConsent.Caller Initiator, OperationConsent.Caller Peer, byte[] Payload)> ReceiveAsync()
    {
        if (Interlocked.Exchange(ref received, 1) != 0)
            throw new InvalidOperationException("The operation pipe has already received a request");
        using var timeout = new CancellationTokenSource(ConnectTimeout);
        await server.WaitForConnectionAsync(timeout.Token).ConfigureAwait(false);
        server.ReadMode = PipeTransmissionMode.Message;
        RequireClientProcess();
        byte[] payload = await ReadMessageAsync(server, timeout.Token).ConfigureAwait(false);
        OperationConsent.Caller? peer = null;
        server.RunAsClient(() =>
        {
            using var identity = WindowsIdentity.GetCurrent(ifImpersonating: true);
            if (identity is null) throw new UnauthorizedAccessException("The pipe client token is missing");
            peer = WindowsCaller.Read(identity);
        });
        RequireClientProcess();
        if (peer != initiator) throw new UnauthorizedAccessException("The pipe client is outside the initiating logon");
        authenticated = true;
        return (initiator, peer, payload);
    }

    internal async Task ReplyAsync(ReadOnlyMemory<byte> response)
    {
        if (!authenticated || Interlocked.Exchange(ref replied, 1) != 0)
            throw new InvalidOperationException("The operation pipe cannot send this response");
        using var timeout = new CancellationTokenSource(ConnectTimeout);
        CheckMessageSize(response.Length);
        await server.WriteAsync(response, timeout.Token).ConfigureAwait(false);
    }

    internal void RequireAuthorizedClient()
    {
        if (!authenticated) throw new UnauthorizedAccessException("The operation client was not authenticated");
        RequireClientProcess();
        if (!PeekNamedPipe(server.SafePipeHandle, IntPtr.Zero, 0, IntPtr.Zero, out uint available, IntPtr.Zero))
            throw new UnauthorizedAccessException("The authenticated operation pipe is unavailable");
        if (available != 0)
            throw new UnauthorizedAccessException("Only one operation request is allowed per invocation");
    }

    internal static Task<byte[]> ExchangeVerifiedAsync(Guid invocation, SafeProcessHandle launchedHelper,
        ReleaseTrust.VerifiedRelease release, ReadOnlyMemory<byte> request, CancellationToken cancellation)
    {
        ProtectedInstallation.BindProcessImage(launchedHelper, release.Executable.SafeFileHandle);
        return ExchangeAsync(invocation, launchedHelper, request, cancellation);
    }

    internal static Task<byte[]> ExchangeThroughBootstrapAsync(Guid invocation, SafeProcessHandle bootstrap,
        ReleaseTrust.VerifiedRelease verifiedBootstrap, ReleaseTrust.VerifiedRelease verifiedWorker,
        ReadOnlyMemory<byte> request, CancellationToken cancellation)
    {
        ProtectedInstallation.BindProcessImage(bootstrap, verifiedBootstrap.Executable.SafeFileHandle);
        return ExchangeAsync(invocation, bootstrap, request, cancellation, verifiedWorker);
    }

    private static async Task<byte[]> ExchangeAsync(Guid invocation, SafeProcessHandle launchedHelper,
        ReadOnlyMemory<byte> request, CancellationToken cancellation, ReleaseTrust.VerifiedRelease? worker = null)
    {
        CheckMessageSize(request.Length);
        using var client = new NamedPipeClientStream(".", Name(invocation), PipeDirection.InOut,
            PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        bool retained = false;
        try
        {
            launchedHelper.DangerousAddRef(ref retained);
            uint expectedPid = GetProcessId(launchedHelper);
            if (expectedPid == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
            using var connect = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            connect.CancelAfter(ConnectTimeout);
            await client.ConnectAsync(connect.Token).ConfigureAwait(false);
            if (!GetNamedPipeServerProcessId(client.SafePipeHandle, out uint observedPid))
                throw new UnauthorizedAccessException("The operation pipe server is not the launched helper");
            using var child = worker is null ? null : VerifyWorker(launchedHelper, expectedPid, observedPid, worker);
            if (child is null && observedPid != expectedPid)
                throw new UnauthorizedAccessException("The operation pipe server is not the launched helper");
            client.ReadMode = PipeTransmissionMode.Message;
            await client.WriteAsync(request, connect.Token).ConfigureAwait(false);
            using var reply = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            reply.CancelAfter(ReplyTimeout);
            return await ReadMessageAsync(client, reply.Token).ConfigureAwait(false);
        }
        finally { if (retained) launchedHelper.DangerousRelease(); }
    }

    private static SafeProcessHandle VerifyWorker(SafeProcessHandle bootstrap, uint bootstrapPid, uint serverPid,
        ReleaseTrust.VerifiedRelease worker)
    {
        var child = WindowsCaller.OpenInitiatingProcess(serverPid);
        try
        {
            WindowsCaller.RequireLiveProcess(bootstrap);
            WindowsCaller.RequireLiveProcess(child);
            uint size = (uint)Marshal.SizeOf<ProcessBasicInformation>();
            if (NtQueryInformationProcess(child, 0, out var info, size, out uint returned) != 0 ||
                returned != size || info.ProcessId.ToUInt64() != serverPid ||
                info.ParentProcessId.ToUInt64() != bootstrapPid)
                throw new UnauthorizedAccessException("The pipe server is not the verified bootstrap's worker");
            ProtectedInstallation.BindProcessImage(child, worker.Executable.SafeFileHandle);
            WindowsCaller.RequireLiveProcess(bootstrap);
            return child;
        }
        catch { child.Dispose(); throw; }
    }

    private void RequireClientProcess()
    {
        if (!GetNamedPipeClientProcessId(server.SafePipeHandle, out uint pid) || pid != initiatingPid)
            throw new UnauthorizedAccessException("The pipe client is not the initiating process");
        if (WindowsCaller.ReadInitiatingProcess(initiatingProcess, requireLimited) != initiator)
            throw new UnauthorizedAccessException("The initiating process token does not match the authorized logon");
    }

    private static async Task<byte[]> ReadMessageAsync(PipeStream pipe, CancellationToken cancellation)
    {
        byte[] message = new byte[MaxMessageBytes + 1];
        int count = await pipe.ReadAsync(message, cancellation).ConfigureAwait(false);
        CheckMessageSize(count);
        if (!pipe.IsMessageComplete) throw new InvalidDataException("The operation pipe message is incomplete");
        return message[..count];
    }

    private static void CheckMessageSize(int length)
    {
        if (length is < 1 or > MaxMessageBytes)
            throw new InvalidDataException("The operation pipe message is outside the size limit");
    }

    public void Dispose()
    {
        try { server.Dispose(); }
        finally { initiatingProcess.Dispose(); }
    }

    internal static void SelfTest()
    {
        using var identity = WindowsIdentity.GetCurrent(TokenAccessLevels.Query);
        var caller = WindowsCaller.Read(identity);
        using var process = Process.GetCurrentProcess();
        if (caller.SessionId != process.SessionId) throw new InvalidOperationException("Token session did not match the process");
        using (var ownImage = File.OpenHandle(Environment.ProcessPath ?? throw new IOException("Missing test process image")))
            ProtectedInstallation.BindProcessImage(process.SafeHandle, ownImage);
        Guid invocation = Guid.NewGuid();
        using var pipe = Create(invocation, (uint)process.Id, caller);
        byte[] request = [1, 2, 3];
        var receive = pipe.ReceiveAsync();
        var exchange = ExchangeAsync(invocation, process.SafeHandle, request, CancellationToken.None);
        var accepted = receive.GetAwaiter().GetResult();
        if (accepted.Initiator != caller || accepted.Peer != caller || !accepted.Payload.SequenceEqual(request))
            throw new InvalidOperationException("The operation pipe did not return the authenticated request");
        pipe.RequireAuthorizedClient();
        byte[] response = [4, 5, 6];
        pipe.ReplyAsync(response).GetAwaiter().GetResult();
        if (!exchange.GetAwaiter().GetResult().SequenceEqual(response))
            throw new InvalidOperationException("The authenticated response was lost");

        void Reject<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new InvalidOperationException("Unexpected operation pipe success");
        }
        Reject<InvalidOperationException>(() => pipe.ReceiveAsync().GetAwaiter().GetResult());
        Reject<InvalidOperationException>(() => pipe.ReplyAsync(response).GetAwaiter().GetResult());
        Reject<InvalidDataException>(() => ExchangeAsync(Guid.NewGuid(), process.SafeHandle,
            new byte[MaxMessageBytes + 1], CancellationToken.None).GetAwaiter().GetResult());

        Guid mismatchedLogon = Guid.NewGuid();
        using var rejectedPipe = Create(mismatchedLogon, (uint)process.Id, caller with { LogonId = caller.LogonId ^ 1 });
        using var client = new NamedPipeClientStream(".", Name(mismatchedLogon), PipeDirection.InOut,
            PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        var denied = rejectedPipe.ReceiveAsync();
        client.Connect((int)ConnectTimeout.TotalMilliseconds);
        client.Write(request);
        Reject<UnauthorizedAccessException>(() => denied.GetAwaiter().GetResult());
        Reject<InvalidOperationException>(() => rejectedPipe.ReplyAsync(response).GetAwaiter().GetResult());

        Guid repeatedRequest = Guid.NewGuid();
        using var singleRequestPipe = Create(repeatedRequest, (uint)process.Id, caller);
        using (var singleRequestClient = new NamedPipeClientStream(".", Name(repeatedRequest), PipeDirection.InOut,
            PipeOptions.Asynchronous, TokenImpersonationLevel.Identification))
        {
            var acceptedRequest = singleRequestPipe.ReceiveAsync();
            singleRequestClient.Connect((int)ConnectTimeout.TotalMilliseconds);
            singleRequestClient.Write(request);
            acceptedRequest.GetAwaiter().GetResult();
            singleRequestPipe.RequireAuthorizedClient();
            singleRequestClient.Write(request);
            Reject<UnauthorizedAccessException>(singleRequestPipe.RequireAuthorizedClient);
        }

        Guid abandonedRequest = Guid.NewGuid();
        using var abandonedPipe = Create(abandonedRequest, (uint)process.Id, caller);
        using (var abandonedClient = new NamedPipeClientStream(".", Name(abandonedRequest), PipeDirection.InOut,
            PipeOptions.Asynchronous, TokenImpersonationLevel.Identification))
        {
            var acceptedRequest = abandonedPipe.ReceiveAsync();
            abandonedClient.Connect((int)ConnectTimeout.TotalMilliseconds);
            abandonedClient.Write(request);
            acceptedRequest.GetAwaiter().GetResult();
        }
        Reject<UnauthorizedAccessException>(abandonedPipe.RequireAuthorizedClient);
        Console.WriteLine("Bounded local operation pipe and Windows token checks passed");
    }
}
