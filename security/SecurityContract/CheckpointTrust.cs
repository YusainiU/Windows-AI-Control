using System.Security.Cryptography;
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

internal static class CheckpointTrust
{
    internal sealed record Anchor(Guid Transaction, long Sequence, byte[] Digest, byte[] KeyId);
    private static byte[] Tag(byte[] key, byte[] body) =>
        HMACSHA256.HashData(key, Encoding.UTF8.GetBytes("WindowsAIControl:Checkpoint:v2\0").Concat(body).ToArray());

    internal static byte[] SealEmpty(byte[] key)
    {
        if (key.Length != 32) throw new FormatException("Invalid checkpoint key");
        byte[] body = new byte[88];
        SHA256.HashData(key).CopyTo(body, 56);
        return body.Concat(Tag(key, body)).ToArray();
    }
    internal static byte[] Seal(byte[] key, Guid id, long sequence, byte[] journal)
    {
        if (key.Length != 32 || id == Guid.Empty || sequence < 1 || journal.Length is < 1 or > 100000)
            throw new FormatException("Invalid checkpoint");
        JournalContract.Open(key, journal, id);
        byte[] body = new byte[88];
        id.ToByteArray().CopyTo(body, 0);
        BinaryPrimitives.WriteInt64BigEndian(body.AsSpan(16, 8), sequence);
        SHA256.HashData(journal).CopyTo(body, 24);
        SHA256.HashData(key).CopyTo(body, 56);
        return body.Concat(Tag(key, body)).ToArray();
    }
    internal static string Inspect(byte[] key, Anchor? anchor, byte[] journal, byte[] checkpoint)
    {
        if (anchor is null || key.Length != 32 || anchor.Transaction == Guid.Empty ||
            anchor.Sequence < 1 || anchor.Digest.Length != 32 || anchor.KeyId.Length != 32 ||
            !CryptographicOperations.FixedTimeEquals(SHA256.HashData(key), anchor.KeyId))
            return "TrustUnavailable";
        if (checkpoint.Length != 120 || journal.Length is < 1 or > 100000 ||
            !CryptographicOperations.FixedTimeEquals(Tag(key, checkpoint[..88]), checkpoint[88..]))
            return "AuthenticationFailed";
        if (new Guid(checkpoint[..16]) != anchor.Transaction ||
            !CryptographicOperations.FixedTimeEquals(checkpoint[56..88], anchor.KeyId))
            return "IdentityConflict";
        long sequence = BinaryPrimitives.ReadInt64BigEndian(checkpoint.AsSpan(16, 8));
        if (sequence < anchor.Sequence) return "ReplayConflict";
        if (sequence != anchor.Sequence) return "SequenceConflict";
        if (!CryptographicOperations.FixedTimeEquals(checkpoint[24..56], anchor.Digest) ||
            !CryptographicOperations.FixedTimeEquals(SHA256.HashData(journal), anchor.Digest))
            return "IntegrityConflict";
        try { JournalContract.Open(key, journal, anchor.Transaction); }
        catch (Exception ex) when (ex is FormatException or JsonException or InvalidDataException) { return "InvalidJournal"; }
        return "ConsistentOnly";
    }

    internal static Anchor OpenLocalPointer(byte[] key, byte[] checkpoint)
    {
        if (key.Length != 32 || checkpoint.Length != 120 ||
            !CryptographicOperations.FixedTimeEquals(Tag(key, checkpoint[..88]), checkpoint[88..]) ||
            !CryptographicOperations.FixedTimeEquals(SHA256.HashData(key), checkpoint[56..88]))
            throw new InvalidDataException("Invalid protected current checkpoint");
        var id = new Guid(checkpoint[..16]);
        long sequence = BinaryPrimitives.ReadInt64BigEndian(checkpoint.AsSpan(16, 8));
        if (id == Guid.Empty && sequence == 0 && checkpoint.AsSpan(24, 32).IndexOfAnyExcept((byte)0) == -1)
            return new Anchor(id, sequence, checkpoint[24..56], checkpoint[56..88]);
        if (id == Guid.Empty || sequence < 1)
            throw new InvalidDataException("Invalid protected checkpoint identity");
        return new Anchor(id, sequence, checkpoint[24..56], checkpoint[56..88]);
    }
    internal static void SelfTest()
    {
        byte[] key = RandomNumberGenerator.GetBytes(32);
        try
        {
            var id = Guid.NewGuid();
            byte[] Journal(string phase) => JournalContract.Seal(key,
                JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, Id = id, SimulationOnly = true,
                    Rows = new[] { new { PolicyId = "NotepadAI", Before = new { Exists = false,
                        Kind = (string?)null, Value = (int?)null }, Phase = phase } } }), id);
            var old = Journal("Prepared");
            var current = Journal("Verified");
            var checkpoint = Seal(key, id, 2, current);
            var anchor = new Anchor(id, 2, SHA256.HashData(current), SHA256.HashData(key));
            void Check(Anchor? a, byte[] j, byte[] c, string expected)
            {
                if (Inspect(key, a, j, c) != expected) throw new Exception("Checkpoint expected " + expected);
            }
            Check(anchor, current, checkpoint, "ConsistentOnly");
            Check(null, current, checkpoint, "TrustUnavailable");
            Check(anchor, old, Seal(key, id, 1, old), "ReplayConflict");
            Check(anchor, current, Seal(key, id, 3, current), "SequenceConflict");
            Check(anchor, old, checkpoint, "IntegrityConflict");
            Check(anchor with { Transaction = Guid.NewGuid() }, current, checkpoint, "IdentityConflict");
            checkpoint[119] ^= 1;
            Check(anchor, current, checkpoint, "AuthenticationFailed");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
        Console.WriteLine("Independent checkpoint anchor and coordinated replay fixture checks passed");
    }
}
