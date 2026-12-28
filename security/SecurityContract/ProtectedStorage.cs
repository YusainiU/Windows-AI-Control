using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

internal static class ProtectedStorage
{
    internal const string TransactionLockFile = "transaction.lock";
    internal const string CurrentCheckpointFile = "current-checkpoint.bin";
    private const int CheckpointLength = 120, MaximumJournalLength = 100000;

    internal static string CheckpointName(CheckpointTrust.Anchor anchor)
    {
        if (anchor.Transaction == Guid.Empty || anchor.Sequence < 1 ||
            anchor.Digest.Length != 32 || anchor.KeyId.Length != 32)
            throw new InvalidDataException("Independent checkpoint state is invalid");
        return $"journal-{anchor.Sequence:X16}-{Convert.ToHexString(anchor.Digest)}.bin";
    }

    internal static void StageCheckpoint(SafeFileHandle storage, byte[] key, CheckpointTrust.Anchor proposed,
        byte[] journal, byte[] checkpoint)
    {
        RequireDirectory(storage);
        if (CheckpointTrust.Inspect(key, proposed, journal, checkpoint) != "ConsistentOnly")
            throw new InvalidDataException("The staged checkpoint does not match its proposed state");
        byte[] record = new byte[checkpoint.Length + journal.Length];
        checkpoint.CopyTo(record, 0);
        journal.CopyTo(record, checkpoint.Length);
        RelativeDirectory.PublishProtectedFile(storage, CheckpointName(proposed), record);
    }

    // An independent authority provides the only acceptable checkpoint. A
    // staged successor on disk cannot become current by being newer or validly signed.
    internal static (byte[] Journal, byte[] Checkpoint) ReadCheckpoint(SafeFileHandle storage, byte[] key,
        CheckpointTrust.Anchor? trusted)
    {
        if (trusted is null) throw new InvalidDataException("Independent checkpoint state is unavailable");
        RequireDirectory(storage);
        using var file = RelativeDirectory.OpenFile(storage, CheckpointName(trusted));
        if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(file, file: true)))
            throw new UnauthorizedAccessException("Unsafe checkpoint record permissions");
        using var stream = new FileStream(file, FileAccess.Read);
        long length = stream.Length;
        if (length <= CheckpointLength || length > CheckpointLength + MaximumJournalLength)
            throw new InvalidDataException("Invalid checkpoint record size");
        var checkpoint = new byte[CheckpointLength];
        var journal = new byte[(int)length - CheckpointLength];
        stream.ReadExactly(checkpoint);
        stream.ReadExactly(journal);
        if (CheckpointTrust.Inspect(key, trusted, journal, checkpoint) != "ConsistentOnly")
            throw new InvalidDataException("The persisted checkpoint does not match independent state");
        return (journal, checkpoint);
    }

    internal static CheckpointTrust.Anchor ReadLocalCurrent(SafeFileHandle storage, byte[] key)
    {
        RequireDirectory(storage);
        using var file = RelativeDirectory.OpenFile(storage, CurrentCheckpointFile);
        if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(file, file: true)))
            throw new UnauthorizedAccessException("Unsafe current checkpoint permissions");
        using var stream = new FileStream(file, FileAccess.Read);
        if (stream.Length != CheckpointLength)
            throw new InvalidDataException("Invalid current checkpoint length");
        var pointer = new byte[CheckpointLength];
        stream.ReadExactly(pointer);
        return CheckpointTrust.OpenLocalPointer(key, pointer);
    }

    // Caller holds the transaction lock. Initialization is create-only and is reserved for
    // freshly provisioned storage. A missing pointer in existing storage must fail closed.
    internal static void InitializeLocalCurrent(SafeFileHandle storage, byte[] key,
        CheckpointTrust.Anchor initial, byte[] journal, byte[] checkpoint)
    {
        if (initial.Sequence != 1) throw new InvalidDataException("Invalid initial checkpoint");
        StageCheckpoint(storage, key, initial, journal, checkpoint);
        RelativeDirectory.PublishProtectedFile(storage, CurrentCheckpointFile, checkpoint);
    }

    // Caller holds the transaction lock. Staging alone grants no authority to the new record.
    internal static void AdvanceLocalCurrent(SafeFileHandle storage, byte[] key,
        CheckpointTrust.Anchor proposed, byte[] journal, byte[] checkpoint)
    {
        var current = ReadLocalCurrent(storage, key);
        if (current.Transaction != proposed.Transaction || proposed.Sequence != checked(current.Sequence + 1))
            throw new InvalidDataException("Invalid protected checkpoint transition");
        ReadCheckpoint(storage, key, current);
        if (CheckpointTrust.Inspect(key, proposed, journal, checkpoint) != "ConsistentOnly")
            throw new InvalidDataException("Invalid proposed checkpoint");
        bool staged;
        using (var existing = RelativeDirectory.OpenFileIfPresent(storage, CheckpointName(proposed)))
            staged = existing is not null;
        if (staged) ReadCheckpoint(storage, key, proposed);
        else StageCheckpoint(storage, key, proposed, journal, checkpoint);
        RelativeDirectory.ReplaceProtectedCheckpoint(storage, checkpoint);
    }

    private static void RequireDirectory(SafeFileHandle storage)
    {
        if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(storage)))
            throw new UnauthorizedAccessException("Unsafe protected record directory");
    }

    internal static SafeFileHandle AcquireTransactionLock(SafeFileHandle storage)
    {
        RequireDirectory(storage);
        var gate = RelativeDirectory.OpenFile(storage, TransactionLockFile, exclusive: true);
        try
        {
            if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(gate, file: true)) ||
                RandomAccess.GetLength(gate) != 0)
                throw new UnauthorizedAccessException("Invalid protected transaction lock");
            return gate;
        }
        catch { gate.Dispose(); throw; }
    }

    // Explicit CI-only acceptance command. No production paths or caller paths.
    internal static void SelfTest()
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("Protected storage acceptance requires an elevated disposable runner");
        var root = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "wac-protected-" + Guid.NewGuid().ToString("N")));
        if (root.Exists) throw new IOException("Fixture exists");
        var acl = new DirectorySecurity();
        acl.SetSecurityDescriptorSddlForm(InstallationLocations.StorageSddl);
        root.Create(acl);
        byte[] key = RandomNumberGenerator.GetBytes(32);
        try
        {
            using var handle = DirectoryBoundary.Open(root.FullName);
            if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(handle)))
                throw new IOException("Protected fixture ACL rejected");
            string file = Path.Combine(root.FullName, "key.bin");
            byte[] encrypted = ProtectedData.Protect(key, null, DataProtectionScope.LocalMachine);
            using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(encrypted);
                stream.Flush(true);
            }
            using var opened = RelativeDirectory.OpenFile(handle, "key.bin");
            using var input = new FileStream(opened, FileAccess.Read);
            if (input.Length is < 1 or > 16384) throw new IOException("Invalid key size");
            byte[] data = new byte[(int)input.Length];
            input.ReadExactly(data);
            byte[] recovered = ProtectedData.Unprotect(data, null, DataProtectionScope.LocalMachine);
            try
            {
                if (!CryptographicOperations.FixedTimeEquals(key, recovered))
                    throw new Exception("Protected key round trip failed");
            }
            finally { CryptographicOperations.ZeroMemory(recovered); }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            File.Delete(Path.Combine(root.FullName, "key.bin"));
            root.Delete(false);
        }
        Console.WriteLine("Administrator-only storage ACL and machine DPAPI key acceptance passed");
    }
}
