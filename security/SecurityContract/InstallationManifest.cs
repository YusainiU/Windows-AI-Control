using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static class InstallationManifest
{
    internal static byte[] Verify(byte[] payload, byte[] signature, RSA trustedKey)
    {
        if (payload.Length is < 1 or > 4096 || trustedKey.KeySize < 3072 ||
            signature.Length != trustedKey.KeySize / 8)
            throw new FormatException("Invalid manifest envelope");
        byte[] domain = Encoding.UTF8.GetBytes("WindowsAIControl:InstallationManifest:v1\0");
        if (!trustedKey.VerifyData(domain.Concat(payload).ToArray(), signature,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pss))
            throw new CryptographicException("Manifest signature invalid");
        using var doc = JsonDocument.Parse(payload, new JsonDocumentOptions { MaxDepth = 4 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new FormatException("Manifest object required");
        var fields = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in root.EnumerateObject())
            if (!fields.Add(field.Name) || field.Name is not ("Schema" or "File" or "Sha256"))
                throw new FormatException("Unexpected manifest field");
        if (fields.Count != 3 || root.GetProperty("Schema").ValueKind != JsonValueKind.Number ||
            !root.GetProperty("Schema").TryGetInt32(out int schema) || schema != 1 ||
            root.GetProperty("File").ValueKind != JsonValueKind.String ||
            root.GetProperty("File").GetString() != "WindowsAIControl.Helper.exe" ||
            root.GetProperty("Sha256").ValueKind != JsonValueKind.String ||
            root.GetProperty("Sha256").GetString() is not string hex || hex.Length != 64)
            throw new FormatException("Invalid manifest");
        return Convert.FromHexString(hex);
    }
    internal static void SelfTest()
    {
        using var key = RSA.Create(3072);
        using var other = RSA.Create(3072);
        var digest = SHA256.HashData(new byte[] { 1, 2, 3 });
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1,
            File = "WindowsAIControl.Helper.exe", Sha256 = Convert.ToHexString(digest) });
        byte[] Sign(byte[] bytes) => key.SignData(Encoding.UTF8.GetBytes(
            "WindowsAIControl:InstallationManifest:v1\0").Concat(bytes).ToArray(),
            HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        var signature = Sign(payload);
        if (!Verify(payload, signature, key).SequenceEqual(digest))
            throw new Exception("Manifest digest mismatch");
        void Reject(Action action)
        {
            try { action(); }
            catch (Exception ex) when (ex is FormatException or CryptographicException or JsonException) { return; }
            throw new Exception("Invalid manifest accepted");
        }
        Reject(() => Verify(payload, signature, other));
        var changed = (byte[])payload.Clone();
        changed[0] ^= 1;
        Reject(() => Verify(changed, signature, key));
        var duplicate = Encoding.UTF8.GetBytes("""{"Schema":1,"Schema":1,"File":"WindowsAIControl.Helper.exe","Sha256":"00"}""");
        Reject(() => Verify(duplicate, Sign(duplicate), key));
        var foreign = JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, File = "other.exe", Sha256 = Convert.ToHexString(digest) });
        Reject(() => Verify(foreign, Sign(foreign), key));
        Console.WriteLine("Signed installation manifest fixture checks passed");
    }
}
