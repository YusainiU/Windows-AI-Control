using System;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try { return DevelopmentOperations.StartFromNativeBootstrap(args); }
        catch (Exception) { return 3; }
    }
}
