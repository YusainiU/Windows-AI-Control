using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

internal static class WindowsCaller
{
    private const int Statistics = 10, SessionId = 12, ElevationType = 18, LinkedToken = 19, IsAppContainer = 29;
    private const int FullElevation = 2, LimitedElevation = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct TokenStatistics
    {
        internal long TokenId, AuthenticationId, ExpirationTime;
        internal uint TokenType, ImpersonationLevel, DynamicCharged, DynamicAvailable, GroupCount, PrivilegeCount;
        internal long ModifiedId;
    }

    [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetTokenInformation(SafeAccessTokenHandle token, int informationClass,
        IntPtr information, uint length, out uint needed);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint pid);

    [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);

    internal static SafeProcessHandle OpenInitiatingProcess(uint pid)
    {
        const uint queryLimited = 0x1000, synchronize = 0x100000;
        if (pid == 0) throw new ArgumentException("Initiating process identifier is missing");
        var process = OpenProcess(queryLimited | synchronize, false, pid);
        if (!process.IsInvalid) return process;
        int error = Marshal.GetLastWin32Error();
        process.Dispose();
        throw new Win32Exception(error);
    }

    internal static void RequireLiveProcess(SafeProcessHandle process)
    {
        const uint stillRunning = 258;
        if (WaitForSingleObject(process, 0) != stillRunning)
            throw new UnauthorizedAccessException("The initiating process is unavailable");
    }

    internal static OperationConsent.Caller ReadInitiatingProcess(SafeProcessHandle process, bool requireLimited)
    {
        RequireLiveProcess(process);
        const uint tokenQuery = 8;
        if (!OpenProcessToken(process, tokenQuery, out var token))
        {
            int error = Marshal.GetLastWin32Error();
            token.Dispose();
            throw new Win32Exception(error);
        }
        using (token)
        {
            if (requireLimited && Query<int>(token, ElevationType) != LimitedElevation)
                throw new UnauthorizedAccessException("The caller does not have a limited UAC token");
            using var identity = new WindowsIdentity(token.DangerousGetHandle());
            var caller = Read(identity);
            RequireLiveProcess(process);
            return caller;
        }
    }

    internal static OperationConsent.Caller Read(WindowsIdentity identity)
    {
        var token = identity.AccessToken;
        int session = Query<int>(token, SessionId);
        long logon = Query<TokenStatistics>(token, Statistics).AuthenticationId;
        var sid = identity.User;
        if (session < 0 || logon == 0 || sid is null ||
            identity.Groups?.Any(group => group is SecurityIdentifier identifier &&
                identifier.IsWellKnown(WellKnownSidType.AuthenticatedUserSid)) != true ||
            Query<int>(token, IsAppContainer) != 0)
            throw new UnauthorizedAccessException("The token does not identify an authenticated Windows caller");
        return new(sid, session, logon);
    }

    internal static OperationConsent.Caller ExpectedInitiator()
    {
        using var impersonated = WindowsIdentity.GetCurrent(ifImpersonating: true);
        using var elevated = WindowsIdentity.GetCurrent(TokenAccessLevels.Query);
        if (impersonated is not null || !Environment.UserInteractive ||
            Query<int>(elevated.AccessToken, ElevationType) != FullElevation ||
            !new WindowsPrincipal(elevated).IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("An interactive administrator consent token is required");

        var elevatedCaller = Read(elevated);
        using var limited = new SafeAccessTokenHandle(Query<IntPtr>(elevated.AccessToken, LinkedToken));
        if (limited.IsInvalid || Query<int>(limited, ElevationType) != LimitedElevation)
            throw new UnauthorizedAccessException("The helper has no linked standard-user token");
        using var linkedIdentity = new WindowsIdentity(limited.DangerousGetHandle());
        var initiator = Read(linkedIdentity);
        if (!initiator.Sid.Equals(elevatedCaller.Sid) || initiator.SessionId <= 0 ||
            initiator.SessionId != elevatedCaller.SessionId)
            throw new UnauthorizedAccessException("The linked caller differs from the helper user or session");
        return initiator;
    }

    internal static void RequireLimitedDesktop()
    {
        using var impersonated = WindowsIdentity.GetCurrent(ifImpersonating: true);
        using var identity = WindowsIdentity.GetCurrent(TokenAccessLevels.Query);
        if (impersonated is not null || !Environment.UserInteractive ||
            Query<int>(identity.AccessToken, ElevationType) != LimitedElevation || Read(identity).SessionId <= 0)
            throw new UnauthorizedAccessException("Start development operations from the limited token of an interactive administrator account");
    }

    private static T Query<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors |
        DynamicallyAccessedMemberTypes.NonPublicConstructors)] T>(SafeAccessTokenHandle token, int informationClass)
        where T : struct
    {
        uint size = (uint)Marshal.SizeOf<T>();
        IntPtr buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (!GetTokenInformation(token, informationClass, buffer, size, out uint returned))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            if (returned != size) throw new InvalidDataException("Unexpected Windows token information size");
            return Marshal.PtrToStructure<T>(buffer);
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
}
