using ZoomAnywhere.Native;

namespace ZoomAnywhere;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args is ["--native-probe", var report])
        {
            try { File.WriteAllText(report, NativeDiagnostics.Probe()); return 0; }
            catch (Exception ex) { File.WriteAllText(report, ex.ToString()); return 1; }
        }
        return 0;
    }
}
