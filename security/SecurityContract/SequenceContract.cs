using System.Security.Cryptography;
using System.Buffers.Binary;

internal static class SequenceContract
{
    // Expected sequence must originate outside the replayable envelope.
    internal static byte[] Seal(byte[] key, long sequence, byte[] journal)
    {
        if (sequence < 1 || journal.Length is < 1 or > 65000) throw new FormatException("Invalid sequence or journal");
        var data = new byte[8 + journal.Length];
        BinaryPrimitives.WriteInt64BigEndian(data, sequence);
        journal.CopyTo(data, 8);
        var tag = SecurityContract.Authenticate(key, Domain(data));
        return data.Concat(tag).ToArray();
    }
    private static byte[] Domain(byte[] data) =>
        System.Text.Encoding.UTF8.GetBytes("WindowsAIControl:SequenceFixture:v1\0").Concat(data).ToArray();
    internal static byte[] Open(byte[] key, long expected, byte[] envelope)
    {
        if (expected < 1 || envelope.Length is < 41 or > 65040) throw new FormatException("Invalid sequence envelope");
        var data = envelope[..^32];
        if (!SecurityContract.Verify(key, Domain(data), envelope[^32..]) ||
            BinaryPrimitives.ReadInt64BigEndian(data) != expected) throw new FormatException("Authentication or sequence mismatch");
        return data[8..];
    }
    internal static void SelfTest()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        try
        {
            var journal = new byte[] { 1, 2, 3 };
            var old = Seal(key, 1, journal);
            var current = Seal(key, 2, journal);
            if (!Open(key, 2, current).SequenceEqual(journal)) throw new Exception("Sequence round trip failed");
            Reject(() => Open(key, 2, old));
            Reject(() => Open(key, 1, current));
            current[7] ^= 1;
            Reject(() => Open(key, 2, current));
        }
        finally { CryptographicOperations.ZeroMemory(key); }
        Console.WriteLine("Authenticated sequence fixture checks passed");
    }
    private static void Reject(Action action)
    {
        try { action(); } catch (FormatException) { return; }
        throw new Exception("Invalid sequence accepted");
    }
}