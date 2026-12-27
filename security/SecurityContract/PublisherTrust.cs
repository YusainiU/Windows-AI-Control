using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Win32.SafeHandles;

internal static class PublisherTrust
{
    private const string CodeSigningEku = "1.3.6.1.5.5.7.3.3";
    private const string ArtifactSigningPublicTrustEku = "1.3.6.1.4.1.311.97.1.0";
    private const string ArtifactSigningIdentityPrefix = "1.3.6.1.4.1.311.97.";

    // With no identity EKU, the pin identifies the leaf certificate. For a
    // rotating Artifact Signing identity it identifies the issuing public key.
    internal sealed record Pin(byte[] Sha256, string? ArtifactIdentityEku = null);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInfo
    {
        internal uint Size;
        internal IntPtr Path, File, KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        internal uint Size;
        internal IntPtr PolicyData, SipData;
        internal uint UIChoice, RevocationChecks, SubjectChoice;
        internal IntPtr Subject;
        internal uint StateAction;
        internal IntPtr State, UrlReference;
        internal uint ProviderFlags, UIContext;
        internal IntPtr SignatureSettings;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProviderCertificate
    {
        internal uint Size;
        internal IntPtr Context;
    }

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder path,
        uint capacity, uint flags);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int WinVerifyTrust(IntPtr window, in Guid action, ref TrustData data);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr WTHelperProvDataFromStateData(IntPtr state);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr WTHelperGetProvSignerFromChain(IntPtr provider, uint index,
        [MarshalAs(UnmanagedType.Bool)] bool counterSigner, uint counterSignerIndex);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr WTHelperGetProvCertFromChain(IntPtr signer, uint index);

    internal static void Verify(SafeFileHandle file, Pin expectedPublisher, bool cacheOnly = false)
    {
        var pin = (byte[])expectedPublisher.Sha256.Clone();
        string? identityEku = expectedPublisher.ArtifactIdentityEku;
        if (pin.Length != 32 || (identityEku is not null && !IsArtifactIdentityEku(identityEku)))
            throw new InvalidDataException("Trusted publisher identity is unavailable");
        var identity = BoundaryFixture.Inspect(file);
        var path = new StringBuilder(32768);
        uint length = GetFinalPathNameByHandleW(file, path, (uint)path.Capacity, 0);
        if (length == 0 || length >= path.Capacity)
            throw new IOException("Cannot resolve the verified publisher file handle");
        IntPtr pathPointer = IntPtr.Zero, filePointer = IntPtr.Zero;
        bool retained = false;
        var action = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
        var trust = new TrustData { Size = (uint)Marshal.SizeOf<TrustData>(), UIChoice = 2,
            RevocationChecks = 1, SubjectChoice = 1, StateAction = 1,
            ProviderFlags = 0x2080 }; // WTD_DISABLE_MD2_MD4 | WTD_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT
        if (cacheOnly) trust.ProviderFlags |= 0x1000; // WTD_CACHE_ONLY_URL_RETRIEVAL
        IntPtr noWindow = new(-1);
        try
        {
            file.DangerousAddRef(ref retained);
            pathPointer = Marshal.StringToHGlobalUni(path.ToString());
            var info = new FileInfo { Size = (uint)Marshal.SizeOf<FileInfo>(), Path = pathPointer,
                File = file.DangerousGetHandle() };
            filePointer = Marshal.AllocHGlobal(Marshal.SizeOf<FileInfo>());
            Marshal.StructureToPtr(info, filePointer, false);
            trust.Subject = filePointer;
            int status = WinVerifyTrust(noWindow, action, ref trust);
            if (status != 0) throw new InvalidDataException($"Windows rejected Authenticode trust: 0x{status:X8}");

            IntPtr provider = WTHelperProvDataFromStateData(trust.State);
            if (provider == IntPtr.Zero) throw new InvalidDataException("Missing Authenticode trust state");
            IntPtr signer = WTHelperGetProvSignerFromChain(provider, 0, false, 0);
            if (signer == IntPtr.Zero) throw new InvalidDataException("Missing verified Authenticode signer");
            using var leaf = GetCertificate(signer, 0);
            if (!HasEku(leaf, CodeSigningEku))
                throw new InvalidDataException("The verified signer lacks the code-signing purpose");
            if (identityEku is null)
            {
                if (!CryptographicOperations.FixedTimeEquals(leaf.GetCertHash(HashAlgorithmName.SHA256), pin))
                    throw new InvalidDataException("The verified publisher certificate did not match the pin");
            }
            else
            {
                using var issuer = GetCertificate(signer, 1);
                if (!HasEku(leaf, ArtifactSigningPublicTrustEku) || !HasEku(leaf, identityEku) ||
                    !CryptographicOperations.FixedTimeEquals(
                        SHA256.HashData(issuer.PublicKey.ExportSubjectPublicKeyInfo()), pin))
                    throw new InvalidDataException("The verified Artifact Signing identity did not match the pin");
            }
            if (BoundaryFixture.Inspect(file) != identity)
                throw new IOException("Publisher file identity changed during verification");
        }
        finally
        {
            if (trust.State != IntPtr.Zero)
            {
                trust.StateAction = 2;
                WinVerifyTrust(noWindow, action, ref trust);
            }
            Marshal.FreeHGlobal(filePointer);
            Marshal.FreeHGlobal(pathPointer);
            if (retained) file.DangerousRelease();
        }
    }

    private static X509Certificate2 GetCertificate(IntPtr signer, uint index)
    {
        IntPtr native = WTHelperGetProvCertFromChain(signer, index);
        if (native == IntPtr.Zero) throw new InvalidDataException("Missing verified certificate");
        IntPtr context = Marshal.PtrToStructure<ProviderCertificate>(native).Context;
        if (context == IntPtr.Zero) throw new InvalidDataException("Missing verified certificate context");
        return new X509Certificate2(context);
    }

    private static bool HasEku(X509Certificate2 certificate, string oid) =>
        certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().Any(extension =>
            extension.EnhancedKeyUsages.Cast<Oid>().Any(usage => usage.Value == oid));

    private static bool IsArtifactIdentityEku(string oid) =>
        oid.Length > ArtifactSigningIdentityPrefix.Length && oid.Length <= 128 &&
        oid != ArtifactSigningPublicTrustEku &&
        oid.StartsWith(ArtifactSigningIdentityPrefix, StringComparison.Ordinal) &&
        oid[ArtifactSigningIdentityPrefix.Length..].Split('.').All(
            segment => segment.Length > 0 && segment.All(char.IsAsciiDigit));
}
