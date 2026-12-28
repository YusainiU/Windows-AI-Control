using System.Globalization;
#if !CONSUMER_PREVIEW
using System.Management;
#endif

internal static class RestorePointPrerequisite
{
    internal sealed record Point(uint Sequence, string Description, string CreationTime);

    private static string Description(Guid transaction) => $"Windows AI Control {transaction:N}";

    internal static void Validate(Point point, Guid transaction)
    {
        var stamp = point.CreationTime;
        if (transaction == Guid.Empty || point.Sequence == 0 || point.Description != Description(transaction) ||
            stamp is null || stamp.Length != 25 || stamp[14] != '.' || stamp[21] is not ('+' or '-') ||
            !stamp.AsSpan(0, 14).ContainsOnlyAsciiDigits() ||
            !stamp.AsSpan(15, 6).ContainsOnlyAsciiDigits() || !stamp.AsSpan(22, 3).ContainsOnlyAsciiDigits() ||
            !DateTime.TryParseExact(stamp[..14], "yyyyMMddHHmmss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out _))
            throw new InvalidDataException("The transaction has no valid restore-point identity");
    }

    private static bool ContainsOnlyAsciiDigits(this ReadOnlySpan<char> text) =>
        text.IndexOfAnyExceptInRange('0', '9') == -1;

#if !CONSUMER_PREVIEW
    private const uint ModifySettings = 12, Begin = 100, End = 101;

    internal static Point CreateAndVerify(Guid transaction)
    {
        if (transaction == Guid.Empty) throw new ArgumentException("Transaction is missing");
        string description = Description(transaction);
        var scope = Connect();
        if (Find(scope, description).Count != 0)
            throw new InvalidOperationException("The transaction already has a restore point");
        DateTime started = DateTime.UtcNow;
        using var provider = new ManagementClass(scope, new ManagementPath("SystemRestore"), null);
        Invoke(provider, description, Begin);
        Invoke(provider, description, End);
        var points = Find(scope, description);
        if (points.Count != 1)
            throw new InvalidOperationException("Windows did not provide a new restore point for this transaction");
        var point = points[0];
        Validate(point, transaction);
        var created = ManagementDateTimeConverter.ToDateTime(point.CreationTime).ToUniversalTime();
        if (created < started.AddSeconds(-1) || created > DateTime.UtcNow.AddSeconds(1))
            throw new InvalidOperationException("The restore point could not be confirmed as fresh");
        return point;
    }

    internal static void VerifyReuse(Point point, Guid transaction)
    {
        Validate(point, transaction);
        var found = Find(Connect(), point.Description);
        if (found.Count != 1 || found[0] != point)
            throw new InvalidOperationException("The original restore point is missing or has changed");
    }

    private static ManagementScope Connect()
    {
        // The host and namespace are fixed. Nothing in a pipe request selects a WMI destination.
        var scope = new ManagementScope(@"\\.\root\default", new ConnectionOptions
        {
            Impersonation = ImpersonationLevel.Impersonate,
            Timeout = TimeSpan.FromSeconds(15)
        });
        scope.Connect();
        return scope;
    }

    private static void Invoke(ManagementClass provider, string description, uint phase)
    {
        using var parameters = provider.GetMethodParameters("CreateRestorePoint");
        parameters["Description"] = description;
        parameters["RestorePointType"] = ModifySettings;
        parameters["EventType"] = phase;
        using var result = provider.InvokeMethod("CreateRestorePoint", parameters,
            new InvokeMethodOptions { Timeout = TimeSpan.FromSeconds(30) });
        if (result?["ReturnValue"] is not uint status || status != 0)
            throw new InvalidOperationException("Windows did not complete the restore-point request");
    }

    private static List<Point> Find(ManagementScope scope, string description)
    {
        // Only generated or validated descriptions reach this query.
        var query = new ObjectQuery(
            $"SELECT SequenceNumber, Description, CreationTime, RestorePointType FROM SystemRestore WHERE Description = '{description}'");
        using var search = new ManagementObjectSearcher(scope, query, new System.Management.EnumerationOptions
        { ReturnImmediately = true, Rewindable = false, Timeout = TimeSpan.FromSeconds(15) });
        using var results = search.Get();
        var points = new List<Point>();
        foreach (ManagementObject row in results)
        {
            using (row)
            {
                if (row["Description"] is not string name || name != description ||
                    row["SequenceNumber"] is not uint sequence || row["CreationTime"] is not string time ||
                    row["RestorePointType"] is not uint type || type != ModifySettings)
                    throw new InvalidOperationException("Windows returned an invalid restore-point record");
                points.Add(new(sequence, name, time));
                if (points.Count > 1) break;
            }
        }
        return points;
    }
#endif
}
