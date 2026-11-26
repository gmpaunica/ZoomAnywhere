using ZoomAnywhere.Native;
using ZoomAnywhere.Recovery;
using ZoomAnywhere.UI;

namespace ZoomAnywhere;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if(args is ["--watchdog",var id,var started,var map] && int.TryParse(id,out var parent) && long.TryParse(started,out var ticks))
            return RecoveryGuard.Watch(parent,ticks,map);
        if(args is ["--recovery-child",var signal]) return IntegrationDiagnostics.RecoveryChild(signal);
        if(args is ["--make-icon",var iconPath]) { using var icon=AppArtwork.CreateIcon(); using var file=File.Create(iconPath); icon.Save(file); return 0; }
        if(args is [var command,var report] && command.StartsWith("--",StringComparison.Ordinal))
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            try
            {
                var result=command switch
                {
                    "--native-probe" => NativeDiagnostics.Probe(),
                    "--region-probe" => Rendering.RegionDiagnostics.Probe(report),
                    "--region-integration" => Regions.RegionIntegrationProbe.Run(),
                    "--shape-input-probe" => Regions.ShapeInputProbe.Run(report),
                    "--browser-shape-probe" => Regions.BrowserShapeProbe.Run(report),
                    "--region-child" => Regions.ForeignWindowFixture.RunChild(report),
                    "--smoke-test" => IntegrationDiagnostics.HostSmoke(),
                    "--recovery-probe" => IntegrationDiagnostics.RecoverySmoke(),
                    "--render-settings" => IntegrationDiagnostics.RenderSettings(report+".png"),
                    _ => throw new ArgumentException("Unknown diagnostic command.")
                };
                File.WriteAllText(report,result); return 0;
            }
            catch (Exception ex) { File.WriteAllText(report, ex.ToString()); return 1; }
        }
        using var instance=new SingleInstance();
        if(!instance.IsPrimary) { instance.Signal(); return 0; }
        TrayContext? context=null;
        try
        {
            using(context=new TrayContext(instance,args.Contains("--background")))
            {
                Application.ThreadException+=(_,error) =>
                {
                    context.EmergencyReset();
                    MessageBox.Show("ZoomAnywhere stopped after an unexpected error. Restart the app to continue.\n\n"+error.Exception.Message,"ZoomAnywhere",MessageBoxButtons.OK,MessageBoxIcon.Error);
                    context.ExitThread();
                };
                Application.Run(context);
            }
            return 0;
        }
        catch(Exception ex)
        {
            MessageBox.Show("ZoomAnywhere could not start.\n\n"+ex.Message,"ZoomAnywhere",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }
}
