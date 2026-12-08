using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.ComponentModel;
using Microsoft.Win32.SafeHandles;

internal static class HandleSecurity
{
    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern uint GetSecurityInfo(SafeFileHandle handle, uint objectType,
        uint securityInformation, out IntPtr owner, out IntPtr group,
        out IntPtr dacl, out IntPtr sacl, out IntPtr descriptor);
    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern uint GetSecurityDescriptorLength(IntPtr descriptor);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr LocalFree(IntPtr memory);

    internal static RawSecurityDescriptor Read(SafeFileHandle handle, bool file = false)
    {
        if (file) BoundaryFixture.Inspect(handle);
        else BoundaryFixture.InspectDirectory(handle);
        IntPtr descriptor = IntPtr.Zero;
        try
        {
            // SE_FILE_OBJECT, OWNER_SECURITY_INFORMATION | DACL_SECURITY_INFORMATION.
            uint error = GetSecurityInfo(handle, 1, 5, out _, out _, out _, out _, out descriptor);
            if (error != 0) throw new Win32Exception((int)error);
            if (descriptor == IntPtr.Zero) throw new IOException("Missing security descriptor");
            uint length = GetSecurityDescriptorLength(descriptor);
            if (length < 20 || length > 262144) throw new IOException("Invalid security descriptor length");
            byte[] bytes = new byte[(int)length];
            Marshal.Copy(descriptor, bytes, 0, bytes.Length);
            var result = new RawSecurityDescriptor(bytes, 0);
            if ((result.ControlFlags & ControlFlags.SelfRelative) == 0 ||
                (result.ControlFlags & ControlFlags.DiscretionaryAclPresent) == 0 ||
                result.Owner is null || result.DiscretionaryAcl is null)
                throw new IOException("Incomplete security descriptor");
            return result;
        }
        finally { if (descriptor != IntPtr.Zero) LocalFree(descriptor); }
    }
}
