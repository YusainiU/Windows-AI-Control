using System.Text;
using System.Text.Json;
using System.Diagnostics;
using System.Reflection;

internal static class HelperCommand
{
    internal static int Run(Stream input, Stream output, bool observe = false, bool plan = false)
    {
        byte[] response;
        int code;
        try
        {
            var bytes = new byte[8193];
            int count = 0;
            while (count < bytes.Length)
            {
                int n = input.Read(bytes, count, bytes.Length - count);
                if (n == 0) break;
                count += n;
            }
            response = plan ? TransactionEngine.Plan(bytes[..count]) : observe ? ReadOnlyRegistry.Observe(bytes[..count]) : HelperPlan.Preview(bytes[..count]);
            code = 0;
        }
        catch (Exception ex) when (ex is FormatException or JsonException or IOException)
        {
            response = JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, Status = "Rejected", WriteAllowed = false, Error = ex is IOException ? "InputFailure" : "InvalidRequest" });
            code = 2;
        }
        output.Write(response);
        output.WriteByte(10);
        output.Flush();
        return code;
    }
    private static void Check(string request, int expected)
    {
        var info = new ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException())
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true
        };
        if (Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "SecurityContract.dll"));
        info.ArgumentList.Add("--preview");
        using var child = Process.Start(info) ?? throw new InvalidOperationException();
        try
        {
            var read = child.StandardOutput.ReadToEndAsync();
            child.StandardInput.BaseStream.Write(Encoding.UTF8.GetBytes(request));
            child.StandardInput.Close();
            if (!child.WaitForExit(30000) || !read.Wait(30000)) throw new TimeoutException();
            using var doc = JsonDocument.Parse(read.Result);
            if (child.ExitCode != expected || doc.RootElement.GetProperty("WriteAllowed").GetBoolean())
                throw new Exception("Unexpected helper response");
            if (expected == 0 && doc.RootElement.GetProperty("Targets").GetArrayLength() != 1)
                throw new Exception("Unexpected target count");
            if (expected != 0 && doc.RootElement.GetProperty("Error").GetString() != "InvalidRequest")
                throw new Exception("Unexpected error classification");
        }
        finally { if (!child.HasExited) { child.Kill(); child.WaitForExit(); } }
    }
    internal static void SelfTest()
    {
        Check("""{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI"]}""", 0);
        Check("""{"Schema":1,"Action":"Apply","PolicyIds":["NotepadAI"]}""", 2);
        Check("""{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI"],"Path":"HKLM"}""", 2);
        Check("{", 2);
        Check(new string(' ', 8193), 2);
        Console.WriteLine("Independent read-only helper command checks passed");
    }
}
