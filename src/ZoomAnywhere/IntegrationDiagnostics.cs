using System.Diagnostics;
using ZoomAnywhere.Core;
using ZoomAnywhere.Native;
using ZoomAnywhere.Recovery;
using ZoomAnywhere.UI;

namespace ZoomAnywhere;

public static class IntegrationDiagnostics
{
    public static string HostSmoke()
    {
        using var guard=new RecoveryGuard();
        using(var service=new InputService(new(),false,guard))
        {
            if(!service.Status.HotkeyAvailable) throw new InvalidOperationException("Pause hotkey unavailable during smoke test.");
            service.TogglePause(); WaitFor(() => service.Status.Paused,"pause");
            service.TogglePause(); WaitFor(() => !service.Status.Paused,"resume");
            service.UpdateSettings(new() { MaximumZoom=2 }); service.Reset();
        }
        // A second start proves the first released hooks/hotkey and message-loop resources.
        using(var service=new InputService(new(),true,guard))
            if(!service.Status.HotkeyAvailable) throw new InvalidOperationException("Hotkey was not released after shutdown.");
        var name=@"Local\ZoomAnywhere.Smoke."+Guid.NewGuid().ToString("N");
        using var first=new SingleInstance(name); using var second=new SingleInstance(name);
        if(!first.IsPrimary || second.IsPrimary) throw new InvalidOperationException("Single-instance gate failed.");
        second.Signal();
        if(!first.ShowSignal.WaitOne(1000)) throw new InvalidOperationException("Second-launch signal was lost.");
        return "PASS host startup, recovery readiness, pause/resume, settings update, cleanup, hotkey re-registration and single-instance signaling";
    }

    public static string RenderSettings(string path)
    {
        var reports=new List<string>();
        foreach(var theme in new[]{ThemePreference.Light,ThemePreference.Dark})
        {
            var form=new SettingsWindow(new(){Theme=theme},()=>new(false,false,1,"Approve an app to begin",true),_=>{},()=>{});
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(form);
            try
            {
                form.Show();Pump();
                foreach(var section in new[]{"Zoom & Regions","General","Shortcuts","Applications"})
                {
                    form.SelectSection(section);Pump();
                    var suffix=theme+"-"+section.Replace(" & ","-");
                    Snapshot(form,path+"."+suffix+".png");
                }
                form.SelectSection("Zoom & Regions");form.Width=form.MinWidth;form.Height=form.MinHeight;Pump();Snapshot(form,path+"."+theme+"-minimum.png");
                foreach(var screen in Screen.AllScreens)
                {
                    var handle=new System.Windows.Interop.WindowInteropHelper(form).Handle;
                    NativeMethods.SetWindowPos(handle,0,screen.WorkingArea.X+10,screen.WorkingArea.Y+10,0,0,0x15);Pump();
                    var dpi=System.Windows.Media.VisualTreeHelper.GetDpi(form);
                    if(form.ActualWidth*dpi.DpiScaleX>screen.WorkingArea.Width+1 || form.ActualHeight*dpi.DpiScaleY>screen.WorkingArea.Height+1)
                        throw new InvalidOperationException("Settings exceed monitor work area at "+dpi.PixelsPerDip);
                    reports.Add($"{theme} monitor={screen.DeviceName} dpi={dpi.PixelsPerDip:0.00} fit={form.ActualWidth:0}x{form.ActualHeight:0}");
                }
            }
            finally{form.Close();Pump();}
        }
        var contrast=new SettingsWindow(new(),()=>new(false,false,1,"Ready",true),_=>{},()=>{},highContrastOverride:true);
        try{contrast.Show();Pump();Snapshot(contrast,path+".high-contrast.png");}finally{contrast.Close();Pump();}
        return "PASS light/dark settings, all sections, minimum size, system-color contrast rendering and available monitor DPI fit\n"+string.Join("\n",reports);
    }

    private static void Snapshot(System.Windows.Window form,string path)
    {
        form.UpdateLayout();
        var root=(System.Windows.FrameworkElement)form.Content;
        if(root.ActualWidth<100 || root.ActualHeight<100)throw new InvalidOperationException("Settings layout is empty.");
        var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth),(int)Math.Ceiling(root.ActualHeight),96,96,System.Windows.Media.PixelFormats.Pbgra32);
        image.Render(root);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        using var output=File.Create(path);encoder.Save(output);
    }
    private static void Pump()
    {
        var deadline=Stopwatch.StartNew();
        while(deadline.ElapsedMilliseconds<180){Application.DoEvents();Thread.Sleep(10);}
    }

    public static string RecoverySmoke()
    {
        using var magnifier=new NativeMagnifier();
        if(!magnifier.Read().IsIdentity) throw new InvalidOperationException("Recovery probe skipped: another magnifier is active.");
        var name=@"Local\ZoomAnywhere.CrashProbe."+Guid.NewGuid().ToString("N");
        using var ready=new EventWaitHandle(false,EventResetMode.AutoReset,name);
        using var child=Process.Start(RecoveryGuard.ChildStart("--recovery-child",name)) ?? throw new InvalidOperationException("Probe child failed.");
        try
        {
            if(!ready.WaitOne(10000)) throw new InvalidOperationException("Probe child did not zoom in time.");
            var active=magnifier.Read();
            if(active.IsIdentity) throw new InvalidOperationException("Probe child did not apply zoom.");
            child.Kill(); child.WaitForExit(3000);
            WaitFor(() => magnifier.Read().IsIdentity,"watchdog reset",8000);
            return "PASS controlled process-kill recovery restored 1×";
        }
        finally
        {
            if(!child.HasExited) { child.Kill(); child.WaitForExit(3000); }
            var current=magnifier.Read();
            if(current.Matches(new(1.05,0,0))) magnifier.Apply(ZoomTransform.Identity);
        }
    }

    internal static int RecoveryChild(string name)
    {
        using var ready=EventWaitHandle.OpenExisting(name);
        using var guard=new RecoveryGuard();
        using var magnifier=new NativeMagnifier();
        var transform=new ZoomTransform(1.05,0,0);
        if(!magnifier.Read().IsIdentity) return 1;
        guard.Publish(transform); magnifier.Apply(transform); guard.Publish(transform); ready.Set();
        Thread.Sleep(30000); magnifier.Apply(ZoomTransform.Identity); guard.Publish(null); return 0;
    }

    private static void WaitFor(Func<bool> condition,string operation,int timeout=3000)
    {
        var watch=Stopwatch.StartNew();
        while(!condition() && watch.ElapsedMilliseconds<timeout) Thread.Sleep(20);
        if(!condition()) throw new InvalidOperationException("Timed out waiting for "+operation+".");
    }
}
