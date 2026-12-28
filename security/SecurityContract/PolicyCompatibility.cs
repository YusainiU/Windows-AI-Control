using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;

internal static class PolicyCompatibility
{
    internal sealed record Finding(string PolicyId, string Status, string? AppVersion);
    private sealed record WindowsBuild(string? Edition, int Build, int? Revision);
    private static readonly Version MinimumNotepad = new(11, 2503, 16, 0);

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int GetPackagesByPackageFamily(string family, ref uint count, IntPtr names,
        ref uint characters, IntPtr buffer);

    private static WindowsBuild ReadWindowsBuild()
    {
        try
        {
            using var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (key?.GetValue("CurrentBuildNumber") is string buildText &&
                int.TryParse(buildText, NumberStyles.None, CultureInfo.InvariantCulture, out int build))
                return new(key.GetValue("EditionID") as string, build, key.GetValue("UBR") as int?);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        return new(null, 0, null);
    }

    private static Version? ReadPackageVersion(string name)
    {
        const string publisher = "8wekyb3d8bbwe";
        const int insufficientBuffer = 122;
        string family = name + "_" + publisher;
        uint count = 0, characters = 0;
        if (GetPackagesByPackageFamily(family, ref count, IntPtr.Zero, ref characters, IntPtr.Zero) != insufficientBuffer ||
            count is 0 or > 64 || characters is 0 or > 32768)
            return null;
        int entries = (int)count, bytes = checked((int)characters * sizeof(char));
        IntPtr names = Marshal.AllocHGlobal(entries * IntPtr.Size);
        IntPtr buffer = IntPtr.Zero;
        try
        {
            buffer = Marshal.AllocHGlobal(bytes);
            if (GetPackagesByPackageFamily(family, ref count, names, ref characters, buffer) != 0 ||
                count > entries || characters > bytes / sizeof(char))
                return null;
            Version? found = null;
            for (int index = 0; index < count; index++)
            {
                long offset = Marshal.ReadIntPtr(names, index * IntPtr.Size).ToInt64() - buffer.ToInt64();
                if (offset < 0 || offset % sizeof(char) != 0 || offset >= characters * sizeof(char))
                    return null;
                var start = IntPtr.Add(buffer, (int)offset);
                int available = (int)characters - (int)offset / sizeof(char);
                int length = 0;
                while (length < available && Marshal.ReadInt16(start, length * sizeof(char)) != 0) length++;
                if (length == available || length > 255) return null;
                var parts = Marshal.PtrToStringUni(start, length).Split('_');
                if (parts.Length != 5 || parts[0] != name || parts[4] != publisher) return null;
                if (parts[3].Length != 0) continue; // Resource or bundle entry.
                if (!Version.TryParse(parts[1], out var version) || version.Revision < 0 ||
                    (found is not null && found != version)) return null;
                found = version;
            }
            return found;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
            Marshal.FreeHGlobal(names);
        }
    }

    private static string Screen(string id, WindowsBuild os, Version? app)
    {
        if (os.Edition is not ("Professional" or "ProfessionalEducation" or "ProfessionalWorkstation" or
            "Enterprise" or "EnterpriseS" or "Education" or "IoTEnterprise" or "IoTEnterpriseS"))
            return "EditionUnverified";
        if (os.Build < 22621) return "WindowsBuildUnsupported";
        if (id != "NotepadAI" &&
            (os.Revision is null || (os.Build is 22621 or 22631 && os.Revision < 4870) ||
             (os.Build == 26100 && os.Revision < 3360)))
            return "WindowsUpdateRequired";
        if (app is null) return "ApplicationVersionUnavailable";
        if (id != "NotepadAI") return "PaintApplicabilityUnverified";
        return app < MinimumNotepad ? "NotepadUpdateRequired" : "DocumentedMinimumsMet";
    }

    internal static Finding[] Inspect(IEnumerable<string> ids)
    {
        var os = ReadWindowsBuild();
        Version? notepad = null, paint = null;
        bool readNotepad = false, readPaint = false;
        return ids.Select(id =>
        {
            HelperPlan.Resolve(id);
            if (id == "NotepadAI" && !readNotepad)
            {
                notepad = ReadPackageVersion("Microsoft.WindowsNotepad");
                readNotepad = true;
            }
            else if (id != "NotepadAI" && !readPaint)
            {
                paint = ReadPackageVersion("Microsoft.Paint");
                readPaint = true;
            }
            var app = id == "NotepadAI" ? notepad : paint;
            return new Finding(id, Screen(id, os, app), app?.ToString());
        }).ToArray();
    }

    internal static void SelfTest()
    {
        var pro = new WindowsBuild("Professional", 26100, 3360);
        if (Screen("NotepadAI", pro, MinimumNotepad) != "DocumentedMinimumsMet" ||
            Screen("NotepadAI", pro with { Edition = "CoreSingleLanguage" }, MinimumNotepad) != "EditionUnverified" ||
            Screen("NotepadAI", pro, new(11, 2503, 15, 0)) != "NotepadUpdateRequired" ||
            Screen("PaintCreator", pro with { Revision = 3359 }, new(11, 1, 0, 0)) != "WindowsUpdateRequired" ||
            Screen("PaintCreator", new("Professional", 22631, 4869), new(11, 1, 0, 0)) != "WindowsUpdateRequired" ||
            Screen("PaintCreator", pro, new(11, 1, 0, 0)) != "PaintApplicabilityUnverified" ||
            Screen("NotepadAI", pro, null) != "ApplicationVersionUnavailable")
            throw new InvalidOperationException("Native compatibility screening failed");
        Console.WriteLine("Native compatibility screening passed");
    }
}
