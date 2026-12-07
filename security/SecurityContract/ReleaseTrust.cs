using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;

internal static class ReleaseTrust
{
    internal const string FileName = "WindowsAIControl.Helper.exe";
    private const string Domain = "WindowsAIControl:ReleaseManifest:v2\0";
    internal sealed record Finding(string Status, bool WriteAllowed = false);
    internal static byte[] KeyId(RSA key) => SHA256.HashData(key.ExportSubjectPublicKeyInfo());

    // Both pin and minimum sequence must come from an independent trusted source.
    internal static Finding Verify(SafeFileHandle directory, byte[] payload, byte[] signature,
        RSA key, byte[] pin, long minimumSequence)
    {
        if (minimumSequence < 1 || pin.Length != 32 || key.KeySize is < 3072 or > 8192 ||
            !CryptographicOperations.FixedTimeEquals(KeyId(key), pin))
            return new("TrustUnavailable");
        if (payload.Length is < 1 or > 4096 || signature.Length != key.KeySize / 8 ||
            !key.VerifyData(Encoding.UTF8.GetBytes(Domain).Concat(payload).ToArray(),
                signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss))
            return new("InvalidSignature");
        try
        {
            using var doc = JsonDocument.Parse(payload, new JsonDocumentOptions { MaxDepth = 4 });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return new("InvalidManifest");
            var fields = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in root.EnumerateObject())
                if (!fields.Add(field.Name) || field.Name is not ("Schema" or "Sequence" or "File" or "Sha256" or "KeyId"))
                    return new("InvalidManifest");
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
                return new("InvalidManifest");
            var digest = Convert.FromHexString(hex);
            if (sequence < minimumSequence) return new("OlderRelease");
            return new(InstallationReadiness.MatchDigest(directory, FileName, digest)
                ? "IntegrityVerifiedOnly" : "DigestMismatch");
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        { return new("InvalidManifest"); }
        catch (Exception ex) when (ex is IOException or Win32Exception or UnauthorizedAccessException)
        { return new("FileRejected"); }
    }

    // Path-based inventory is a fixture diagnostic, not a trusted handle enumeration.
    internal static bool InventoryFixture(DirectoryInfo directory)
    {
        var entries = directory.GetFileSystemInfos();
        return entries.Length == 1 && entries[0].Name == FileName &&
            (entries[0].Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0;
    }

    internal static void SelfTest()
    {
        using var key = RSA.Create(3072);
        using var other = RSA.Create(3072);
        var pin = KeyId(key);
        var root = Directory.CreateTempSubdirectory("wac-release-");
        string file = Path.Combine(root.FullName, FileName);
        string extra = Path.Combine(root.FullName, "unexpected.dll");
        byte[] bytes = [1, 2, 3];
        byte[] Payload(long sequence) => JsonSerializer.SerializeToUtf8Bytes(new {
            Schema = 2, Sequence = sequence, File = FileName,
            Sha256 = Convert.ToHexString(SHA256.HashData(bytes)), KeyId = Convert.ToHexString(pin) });
        byte[] Sign(byte[] payload) => key.SignData(Encoding.UTF8.GetBytes(Domain).Concat(payload).ToArray(),
            HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        try
        {
            File.WriteAllBytes(file, bytes);
            using var directory = DirectoryBoundary.Open(root.FullName);
            void Check(byte[] payload, byte[] signature, RSA signer, byte[] expectedPin, long floor, string status)
            {
                var result = Verify(directory, payload, signature, signer, expectedPin, floor);
                if (result.Status != status || result.WriteAllowed) throw new Exception("Release verification: " + result.Status);
            }
            var current = Payload(2);
            var signature = Sign(current);
            Check(current, signature, key, pin, 2, "IntegrityVerifiedOnly");
            Check(current, signature, key, pin, 3, "OlderRelease");
            Check(current, signature, other, pin, 2, "TrustUnavailable");
            Check(current, signature, key, pin, 0, "TrustUnavailable");
            var altered = (byte[])current.Clone();
            altered[0] ^= 1;
            Check(altered, signature, key, pin, 2, "InvalidSignature");
            var duplicate = Encoding.UTF8.GetBytes("""{"Schema":2,"Schema":2}""");
            Check(duplicate, Sign(duplicate), key, pin, 2, "InvalidManifest");
            if (!InventoryFixture(root)) throw new Exception("Valid inventory rejected");
            File.WriteAllBytes(extra, bytes);
            if (InventoryFixture(root)) throw new Exception("Unexpected inventory accepted");
            File.Delete(extra);
            File.WriteAllBytes(file, [4, 5, 6]);
            Check(current, signature, key, pin, 2, "DigestMismatch");
            File.Delete(file);
            Check(current, signature, key, pin, 2, "FileRejected");
        }
        finally { File.Delete(extra); File.Delete(file); root.Delete(); }
        Console.WriteLine("Integrated release trust and inventory fixture checks passed");
    }
}
