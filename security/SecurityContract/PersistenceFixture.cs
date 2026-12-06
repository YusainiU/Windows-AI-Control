using System.Security.Cryptography;
using System.Text.Json;
using System.Diagnostics;
using System.Reflection;

internal static class PersistenceFixture
{
    // Test-only storage. Never use this directory or identity for privileged operations.
    private static byte[] Protect(byte[] key) => ProtectedData.Protect(key, null, DataProtectionScope.CurrentUser);
    private static void CheckPath(string path)
    {
        for (DirectoryInfo? d = new(path); d != null; d = d.Parent)
            if (!d.Exists || (d.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Missing or redirected directory");
    }
    private static byte[] Read(string path, int max)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Redirected file");
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
        if (stream.Length <= 0 || stream.Length > max) throw new IOException("Invalid file length");
        var data = new byte[(int)stream.Length];
        stream.ReadExactly(data);
        return data;
    }
    private static void WriteNew(string path, byte[] bytes)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        stream.Write(bytes);
        stream.Flush(true);
    }
    private static void Replace(string path, byte[] bytes)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        WriteNew(temp, bytes);
        try { File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    private static string Root(string token)
    {
        if (!Guid.TryParseExact(token, "N", out var id) || id == Guid.Empty) throw new FormatException("Invalid fixture token");
        return Path.Combine(Path.GetTempPath(), "wac-persistence-" + id.ToString("N"));
    }
    private static byte[] Payload(Guid id, string phase) => JsonSerializer.SerializeToUtf8Bytes(new {
        Schema = 1, Id = id, SimulationOnly = true,
        Rows = new[] { new { PolicyId = "NotepadAI", Before = new { Exists = false, Kind = (string?)null, Value = (int?)null }, Phase = phase } }
    });
    internal static int Child(string token, string expectedIdentity, bool interrupt = false)
    {
        var root = Root(token);
        CheckPath(root);
        FileStream gate;
        try { gate = new FileStream(Path.Combine(root, "fixture.lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return 6; }
        using var heldGate = gate;
        byte[] key;
        try { key = ProtectedData.Unprotect(Read(Path.Combine(root, "fixture.key"), 16384), null, DataProtectionScope.CurrentUser); }
        catch (CryptographicException) { return 5; }
        try
        {
            if (KeyIdentity.Identify(key) != expectedIdentity) return 3;
            var id = Guid.ParseExact(token, "N");
            byte[] payload;
            try
            {
                var envelope = SequenceContract.Open(key, 2, Read(Path.Combine(root, "journal.json"), 65040));
                payload = JournalContract.Open(key, envelope, id);
            }
            catch (FormatException) { return 7; }
            catch (JsonException) { return 7; }
            if (interrupt)
            {
                WriteNew(Path.Combine(root, "pending.tmp"), SequenceContract.Seal(key, 3, JournalContract.Seal(key, Payload(id, "Verified"), id)));
                Console.WriteLine("FIXTURE_READY");
                Console.Out.Flush();
                Thread.Sleep(Timeout.Infinite);
            }
            using var doc = JsonDocument.Parse(payload);
            return doc.RootElement.GetProperty("Rows")[0].GetProperty("Phase").GetString() == "IntentRecorded" ? 0 : 4;
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static ProcessStartInfo ChildInfo(string token, string identity, bool interrupt = false)
    {
        var info = new ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException()) { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            info.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        info.ArgumentList.Add(interrupt ? "--fixture-interrupt" : "--fixture-read");
        info.ArgumentList.Add(token);
        info.ArgumentList.Add(identity);
        return info;
    }
    private static int RunChild(string token, string identity)
    {
        using var process = Process.Start(ChildInfo(token, identity)) ?? throw new InvalidOperationException("Child start failed");
        if (!process.WaitForExit(30000)) { process.Kill(true); process.WaitForExit(); throw new TimeoutException(); }
        return process.ExitCode;
    }
    private static void Interrupt(string token, string identity)
    {
        var info = ChildInfo(token, identity, true);
        info.RedirectStandardOutput = true;
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Child start failed");
        try
        {
            var ready = process.StandardOutput.ReadLineAsync();
            if (!ready.Wait(30000) || ready.Result != "FIXTURE_READY" || process.HasExited)
                throw new Exception("Interruption fixture did not reach checkpoint");
            if (RunChild(token, identity) != 6) throw new Exception("Interrupted writer did not hold lock");
        }
        finally
        {
            if (!process.HasExited) process.Kill();
            if (!process.WaitForExit(30000)) throw new TimeoutException("Child did not exit");
        }
    }
    internal static void SelfTest()
    {
        var id = Guid.NewGuid();
        var token = id.ToString("N");
        var root = Root(token);
        if (Directory.Exists(root)) throw new IOException("Fixture already exists");
        Directory.CreateDirectory(root);
        var key = RandomNumberGenerator.GetBytes(32);
        try
        {
            CheckPath(root);
            var identity = KeyIdentity.Identify(key);
            var journal = Path.Combine(root, "journal.json");
            var keyPath = Path.Combine(root, "fixture.key");
            WriteNew(keyPath, Protect(key));
            WriteNew(Path.Combine(root, "fixture.lock"), new byte[] { 0 });
            var previous = SequenceContract.Seal(key, 1, JournalContract.Seal(key, Payload(id, "Prepared"), id));
            var current = SequenceContract.Seal(key, 2, JournalContract.Seal(key, Payload(id, "IntentRecorded"), id));
            WriteNew(journal, previous);
            Replace(journal, current);
            if (RunChild(token, identity) != 0) throw new Exception("Independent process recovery failed");
            var wrong = RandomNumberGenerator.GetBytes(32);
            try { Replace(keyPath, Protect(wrong)); if (RunChild(token, identity) != 3) throw new Exception("Key substitution accepted"); }
            finally { CryptographicOperations.ZeroMemory(wrong); }
            Replace(keyPath, new byte[] { 1, 2, 3 });
            if (RunChild(token, identity) != 5) throw new Exception("Corrupt protected key accepted");
            Replace(keyPath, Protect(key));
            using (var gate = new FileStream(Path.Combine(root, "fixture.lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                if (RunChild(token, identity) != 6) throw new Exception("Concurrent reader acquired lock");
            Interrupt(token, identity);
            if (!File.Exists(Path.Combine(root, "pending.tmp")) || !Read(journal, 65040).SequenceEqual(current))
                throw new Exception("Interrupted replacement changed committed journal");
            if (RunChild(token, identity) != 0) throw new Exception("Post-termination recovery failed");
            Replace(journal, previous);
            if (RunChild(token, identity) != 7) throw new Exception("Stale journal accepted");
            var corrupt = (byte[])current.Clone();
            corrupt[^1] ^= 1;
            Replace(journal, corrupt);
            if (RunChild(token, identity) != 7) throw new Exception("Corrupt journal accepted");
            Replace(journal, SequenceContract.Seal(key, 2, JournalContract.Seal(key, Payload(id, "Prepared"), id)));
            if (RunChild(token, identity) != 4) throw new Exception("Unexpected phase accepted");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            foreach (var name in new[] { "fixture.key", "fixture.lock", "journal.json", "pending.tmp" })
                File.Delete(Path.Combine(root, name));
            Directory.Delete(root);
        }
        Console.WriteLine("Independent process persistence fixture checks passed");
        Console.WriteLine("Interrupted transaction fixture checks passed");
    }
}