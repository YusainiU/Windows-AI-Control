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
    private static void CheckEntries(string root)
    {
        CheckPath(root);
        var allowed = new HashSet<string>(StringComparer.Ordinal) { "fixture.key", "fixture.lock", "journal.json", "checkpoint.bin", "pending.tmp", "checkpoint.pending" };
        foreach (var entry in new DirectoryInfo(root).EnumerateFileSystemInfos())
            if (!allowed.Contains(entry.Name) || (entry.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                throw new IOException("Unexpected or redirected fixture entry");
    }
    private static byte[] Read(string path, int max)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Redirected file");
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
        BoundaryFixture.Inspect(stream.SafeFileHandle);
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
    private static byte[] Checkpoint(byte[] key, Guid id, long sequence, byte[] journal)
    {
        var data = id.ToByteArray().Concat(System.Security.Cryptography.SHA256.HashData(journal)).ToArray();
        return SequenceContract.Seal(key, sequence, data);
    }
    internal static int Child(string token, string expectedIdentity, bool interrupt = false, bool postReplace = false)
    {
        var root = Root(token);
        try { CheckEntries(root); }
        catch (IOException) { return 8; }
        FileStream gate;
        try { gate = new FileStream(Path.Combine(root, "fixture.lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return 6; }
        using var heldGate = gate;
        try { BoundaryFixture.Inspect(gate.SafeFileHandle); }
        catch (IOException) { return 8; }
        byte[] key;
        try { key = ProtectedData.Unprotect(Read(Path.Combine(root, "fixture.key"), 16384), null, DataProtectionScope.CurrentUser); }
        catch (CryptographicException) { return 5; }
        catch (IOException) { return 8; }
        try
        {
            if (KeyIdentity.Identify(key) != expectedIdentity) return 3;
            var id = Guid.ParseExact(token, "N");
            byte[] payload;
            try
            {
                var journal = Read(Path.Combine(root, "journal.json"), 65040);
                var checkpoint = Read(Path.Combine(root, "checkpoint.bin"), 128);
                var sequence = System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(checkpoint);
                var anchor = SequenceContract.Open(key, sequence, checkpoint);
                if (!anchor.SequenceEqual(id.ToByteArray().Concat(SHA256.HashData(journal)))) return 7;
                var envelope = SequenceContract.Open(key, sequence, journal);
                payload = JournalContract.Open(key, envelope, id);
            }
            catch (FormatException) { return 7; }
            catch (JsonException) { return 7; }
            catch (IOException) { return 7; }
            catch (ArgumentOutOfRangeException) { return 7; }
            if (interrupt)
            {
                WriteNew(Path.Combine(root, "pending.tmp"), SequenceContract.Seal(key, 3, JournalContract.Seal(key, Payload(id, "Verified"), id)));
                if (postReplace)
                {
                    var candidate = Read(Path.Combine(root, "pending.tmp"), 65040);
                    WriteNew(Path.Combine(root, "checkpoint.pending"), Checkpoint(key, id, 3, candidate));
                    File.Move(Path.Combine(root, "pending.tmp"), Path.Combine(root, "journal.json"), true);
                }
                Console.WriteLine("FIXTURE_READY");
                Console.Out.Flush();
                Thread.Sleep(Timeout.Infinite);
            }
            using var doc = JsonDocument.Parse(payload);
            return doc.RootElement.GetProperty("Rows")[0].GetProperty("Phase").GetString() == "IntentRecorded" ? 0 : 4;
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static ProcessStartInfo ChildInfo(string token, string identity, bool interrupt = false, bool postReplace = false)
    {
        var info = new ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException()) { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "SecurityContract.dll"));
        info.ArgumentList.Add(postReplace ? "--fixture-post-replace" : interrupt ? "--fixture-interrupt" : "--fixture-read");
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
    private static void Interrupt(string token, string identity, bool postReplace = false)
    {
        var info = ChildInfo(token, identity, true, postReplace);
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
    // Read-only proposal. Caller must independently establish the expected prior checkpoint.
    private static bool CandidateMatches(byte[] key, Guid id, long expected, byte[] journal, byte[] candidate)
    {
        try
        {
            var anchor = SequenceContract.Open(key, expected, candidate);
            if (!anchor.SequenceEqual(id.ToByteArray().Concat(SHA256.HashData(journal)))) return false;
            JournalContract.Open(key, SequenceContract.Open(key, expected, journal), id);
            return true;
        }
        catch (FormatException) { return false; }
        catch (JsonException) { return false; }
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
            var checkpointPath = Path.Combine(root, "checkpoint.bin");
            var checkpoint = Checkpoint(key, id, 2, current);
            WriteNew(checkpointPath, checkpoint);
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
            File.Delete(Path.Combine(root, "pending.tmp"));
            Interrupt(token, identity, true);
            if (RunChild(token, identity) != 7) throw new Exception("Post-replacement checkpoint mismatch accepted");
            var stagedCheckpoint = Path.Combine(root, "checkpoint.pending");
            var staged = Read(stagedCheckpoint, 128);
            var advanced = Read(journal, 65040);
            if (!CandidateMatches(key, id, 3, advanced, staged) ||
                CandidateMatches(key, id, 2, advanced, staged) ||
                CandidateMatches(key, Guid.NewGuid(), 3, advanced, staged))
                throw new Exception("Recovery candidate validation failed");
            staged[^1] ^= 1;
            if (CandidateMatches(key, id, 3, advanced, staged)) throw new Exception("Corrupt candidate accepted");
            File.Delete(stagedCheckpoint);
            Replace(journal, current);
            File.Delete(checkpointPath);
            if (RunChild(token, identity) != 7) throw new Exception("Missing checkpoint accepted");
            WriteNew(checkpointPath, new byte[] { 1, 2, 3 });
            if (RunChild(token, identity) != 7) throw new Exception("Corrupt checkpoint accepted");
            Replace(checkpointPath, checkpoint);
            if (RunChild(token, identity) != 0) throw new Exception("Restored fixture pair rejected");
            Replace(journal, previous);
            if (RunChild(token, identity) != 7) throw new Exception("Stale journal accepted");
            // Explicitly demonstrate residual coordinated replay: both old records authenticate.
            Replace(checkpointPath, Checkpoint(key, id, 1, previous));
            if (RunChild(token, identity) != 4) throw new Exception("Paired replay limitation fixture changed");
            Replace(journal, current);
            Replace(checkpointPath, checkpoint);
            var alias = Path.Combine(root, "pending.tmp");
            if (!BoundaryFixture.CreateHardLink(alias, journal, IntPtr.Zero))
                throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
            try { if (RunChild(token, identity) != 7) throw new Exception("Hard-linked journal accepted"); }
            finally { File.Delete(alias); }
            var unexpected = Path.Combine(root, "unexpected.txt");
            WriteNew(unexpected, new byte[] { 1 });
            try { if (RunChild(token, identity) != 8) throw new Exception("Unexpected file accepted"); }
            finally { File.Delete(unexpected); }
            Directory.CreateDirectory(unexpected);
            try { if (RunChild(token, identity) != 8) throw new Exception("Unexpected directory accepted"); }
            finally { Directory.Delete(unexpected); }
            var corrupt = (byte[])current.Clone();
            corrupt[^1] ^= 1;
            Replace(journal, corrupt);
            if (RunChild(token, identity) != 7) throw new Exception("Corrupt journal accepted");
            Replace(journal, SequenceContract.Seal(key, 2, JournalContract.Seal(key, Payload(id, "Prepared"), id)));
            Replace(checkpointPath, Checkpoint(key, id, 2, Read(journal, 65040)));
            if (RunChild(token, identity) != 4) throw new Exception("Unexpected phase accepted");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            foreach (var name in new[] { "fixture.key", "fixture.lock", "journal.json", "pending.tmp", "checkpoint.bin", "checkpoint.pending" })
                File.Delete(Path.Combine(root, name));
            Directory.Delete(root);
        }
        Console.WriteLine("Independent process persistence fixture checks passed");
        Console.WriteLine("Interrupted transaction fixture checks passed");
        Console.WriteLine("Persistent checkpoint consistency fixture checks passed");
        Console.WriteLine("Filesystem inventory and recovery candidate fixture checks passed");
    }
}