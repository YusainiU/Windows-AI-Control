using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;

internal static class DirectoryBoundary
{
    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", ExactSpelling = true,
        CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle OpenNative(string path, uint access, uint share,
        IntPtr security, uint disposition, uint flags, IntPtr template);

    // Open the final directory itself, not its reparse target. Retain the handle
    // without delete sharing. This is not yet handle-relative ancestor traversal.
    internal static SafeFileHandle Open(string path)
    {
        // Attribute-only access does not participate in normal read/write/delete sharing checks.
        const uint readAttributes = 0x80, listDirectory = 0x1, shareReadWrite = 3, openExisting = 3;
        const uint backupSemantics = 0x02000000, openReparsePoint = 0x00200000;
        var handle = OpenNative(path, readAttributes | listDirectory | 0x20000, shareReadWrite, IntPtr.Zero,
            openExisting, backupSemantics | openReparsePoint, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            handle.Dispose();
            throw new Win32Exception(error);
        }
        try { BoundaryFixture.InspectDirectory(handle); return handle; }
        catch { handle.Dispose(); throw; }
    }

    internal static void SelfTest()
    {
        var root = Directory.CreateTempSubdirectory("wac-directory-");
        var target = Path.Combine(root.FullName, "target");
        var junction = Path.Combine(root.FullName, "junction");
        Directory.CreateDirectory(target);
        Directory.CreateDirectory(Path.Combine(target, "nested"));
        try
        {
            using (var handle = Open(target))
            {
                bool blocked = false;
                try { Directory.Move(target, Path.Combine(root.FullName, "renamed")); }
                catch (IOException) { blocked = true; }
                catch (UnauthorizedAccessException) { blocked = true; }
                if (!blocked)
                {
                    Directory.Move(Path.Combine(root.FullName, "renamed"), target);
                    throw new Exception("Open directory rename was not blocked");
                }
            }
            // Fixed command, generated local paths only. No caller-supplied shell input.
            if (root.FullName.IndexOfAny(new[] { '"', '%', '!', '\r', '\n' }) >= 0)
                throw new IOException("Unsupported fixture path");
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
            {
                UseShellExecute = false,
                Arguments = "/d /v:off /c mklink /J \"" + junction + "\" \"" + target + "\"",
                CreateNoWindow = true
            };
            using (var child = Process.Start(info) ?? throw new InvalidOperationException())
            {
                if (!child.WaitForExit(30000))
                { child.Kill(); child.WaitForExit(); throw new TimeoutException(); }
                if (child.ExitCode != 0) throw new IOException("Junction fixture creation failed");
            }
            if ((File.GetAttributes(junction) & FileAttributes.ReparsePoint) == 0)
                throw new Exception("Fixture is not a reparse point");
            bool rejected = false;
            try { using var handle = Open(junction); }
            catch (IOException) { rejected = true; }
            if (!rejected) throw new Exception("Junction accepted");
            using (var anchor = Open(root.FullName))
            {
                using var ordinary = RelativeDirectory.Open(anchor, "target");
                using var nested = RelativeDirectory.Open(ordinary, "nested");
                using var direct = Open(Path.Combine(target, "nested"));
                if (BoundaryFixture.InspectDirectory(nested) != BoundaryFixture.InspectDirectory(direct))
                    throw new Exception("Relative directory identity mismatch");
                var descriptor = HandleSecurity.Read(nested);
                var directDescriptor = HandleSecurity.Read(direct);
                if (descriptor.GetSddlForm(System.Security.AccessControl.AccessControlSections.Owner |
                    System.Security.AccessControl.AccessControlSections.Access) !=
                    directDescriptor.GetSddlForm(System.Security.AccessControl.AccessControlSections.Owner |
                    System.Security.AccessControl.AccessControlSections.Access))
                    throw new Exception("Handle security descriptor mismatch");
                if (StorageInspection.InspectDescriptor(descriptor))
                    throw new Exception("Ordinary fixture accepted as protected storage");
                RelativeDirectory.Reject(() => RelativeDirectory.Open(anchor, "junction"));
                RelativeDirectory.Reject(() => RelativeDirectory.Open(anchor, ".."));
                RelativeDirectory.Reject(() => RelativeDirectory.Open(anchor, @"target\nested"));
                RelativeDirectory.Reject(() => RelativeDirectory.Open(anchor, "missing"));
            }
            if (StoragePreflight.Inspect(new DirectoryInfo(junction))[0].Status != "Redirected")
                throw new Exception("Preflight accepted junction");
        }
        finally
        {
            if (Directory.Exists(junction)) Directory.Delete(junction, false);
            Directory.Delete(Path.Combine(target, "nested"), false);
            Directory.Delete(target, false);
            root.Delete(false);
        }
        Console.WriteLine("Native directory handle and junction rejection checks passed");
        Console.WriteLine("Handle-relative directory traversal fixture checks passed");
        Console.WriteLine("Handle-bound security descriptor fixture checks passed");
    }
}
