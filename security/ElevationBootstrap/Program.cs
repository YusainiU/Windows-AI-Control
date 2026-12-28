using System;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try { return DevelopmentOperations.StartFromNativeBootstrap(args); }
        catch (Exception ex)
        {
            if (args.Length > 0 && args[0] == "--verify-pipe") Console.Error.WriteLine(ex.Message);
            return 3;
        }
    }
}
