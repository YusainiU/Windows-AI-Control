using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

internal static class ProtectedStorage
{
    internal const string TransactionLockFile = "transaction.lock";
    internal const string CurrentCheckpointFile = "current-checkpoint.bin";
    internal const string TransactionKeyFile = "key.bin";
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

    // Only for a new storage directory. An interrupted bootstrap leaves the directory
    // blocked if the key or authenticated empty checkpoint is missing.
    internal static void ProvisionTransactionRecords(SafeFileHandle storage)
    {
        using var gate = AcquireTransactionLock(storage);
        byte[] key = RandomNumberGenerator.GetBytes(32);
        try
        {
            RelativeDirectory.PublishProtectedFile(storage, TransactionKeyFile,
                ProtectedData.Protect(key, null, DataProtectionScope.LocalMachine));
            RelativeDirectory.PublishProtectedFile(storage, CurrentCheckpointFile, CheckpointTrust.SealEmpty(key));
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    internal static byte[] LoadTransactionKey(SafeFileHandle storage)
    {
        RequireDirectory(storage);
        using var handle = RelativeDirectory.OpenFile(storage, TransactionKeyFile);
        if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(handle, file: true)))
            throw new UnauthorizedAccessException("Unsafe transaction key permissions");
        using var stream = new FileStream(handle, FileAccess.Read);
        if (stream.Length is < 1 or > 16384) throw new InvalidDataException("Invalid transaction key record size");
        var encrypted = new byte[(int)stream.Length];
        stream.ReadExactly(encrypted);
        var key = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.LocalMachine);
        if (key.Length == 32) return key;
        CryptographicOperations.ZeroMemory(key);
        throw new InvalidDataException("Invalid transaction key size");
    }

    internal static long SequenceForNewTransaction(SafeFileHandle storage, byte[] key)
    {
        var current = ReadLocalCurrent(storage, key);
        if (current.Transaction != Guid.Empty)
        {
            var (journal, _) = ReadCheckpoint(storage, key, current);
            RequireArchivable(key, current, journal);
        }
        return current.Sequence;
    }

    private static void RequireArchivable(byte[] key, CheckpointTrust.Anchor current, byte[] journal)
    {
        if (!JournalContract.AllRowsHavePhase(key, journal, current.Transaction, "Prepared", "NoChange", "Restored"))
            throw new InvalidOperationException("The current transaction still has changes or unresolved recovery");
    }

    // Caller holds the transaction lock. Staging alone grants no authority to the new record.
    internal static void AdvanceLocalCurrent(SafeFileHandle storage, byte[] key,
        CheckpointTrust.Anchor proposed, byte[] journal, byte[] checkpoint)
    {
        var current = ReadLocalCurrent(storage, key);
        if (proposed.Sequence != checked(current.Sequence + 1))
            throw new InvalidDataException("Invalid protected checkpoint transition");
        if (CheckpointTrust.Inspect(key, proposed, journal, checkpoint) != "ConsistentOnly")
            throw new InvalidDataException("Invalid proposed checkpoint");
        bool newTransaction = current.Transaction != proposed.Transaction;
        if (current.Transaction != Guid.Empty)
        {
            var (previousJournal, _) = ReadCheckpoint(storage, key, current);
            if (JournalContract.IsSimulation(key, previousJournal, current.Transaction) !=
                JournalContract.IsSimulation(key, journal, proposed.Transaction))
                throw new InvalidDataException("A checkpoint cannot switch transaction execution modes");
            if (newTransaction) RequireArchivable(key, current, previousJournal);
        }
        if (newTransaction && !JournalContract.AllRowsHavePhase(key, journal, proposed.Transaction, "Prepared"))
            throw new InvalidDataException("A new transaction must commit its original values before mutation");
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
