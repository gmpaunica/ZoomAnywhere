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
        using var form=new SettingsForm(new(),() => new(false,false,1,"Approve an app to begin",true),_ => {},() => {});
        form.Show(); Application.DoEvents(); form.PerformLayout();
        if(!form.Controls.Cast<Control>().Any(c => c.Visible)) throw new InvalidOperationException("Settings render has no visible child controls: the form has not been shown.");
        var clipped=Clipped(form).ToArray();
        if(clipped.Length>0) throw new InvalidOperationException("Settings controls clipped: "+string.Join(", ",clipped.Take(8)));
        var original=form.Size;
        form.Size=form.MinimumSize; Application.DoEvents(); form.PerformLayout();
        clipped=Clipped(form).ToArray();
        if(clipped.Length>0) throw new InvalidOperationException("Settings controls clipped at minimum size: "+string.Join(", ",clipped.Take(8)));
        form.Size=original; Application.DoEvents(); form.PerformLayout();
        if(Screen.AllScreens.FirstOrDefault(s => !s.Primary) is { } secondary)
        {
            form.Location=new(secondary.WorkingArea.Left+20,secondary.WorkingArea.Top+20); Application.DoEvents();
            if(form.Height>secondary.WorkingArea.Height || form.Width>secondary.WorkingArea.Width)
                throw new InvalidOperationException($"Settings window does not fit the secondary display after DPI scaling: bounds={form.Bounds}, minimum={form.MinimumSize}, work={secondary.WorkingArea}, dpi={form.DeviceDpi}.");
            clipped=Clipped(form).ToArray();
            if(clipped.Length>0) throw new InvalidOperationException("Settings controls clipped after DPI change: "+string.Join(", ",clipped.Take(8)));
            form.Location=new(Screen.PrimaryScreen!.WorkingArea.Left+30,Screen.PrimaryScreen.WorkingArea.Top+30); Application.DoEvents();
        }
        form.Size=original; Application.DoEvents(); form.PerformLayout();
        clipped=Clipped(form).ToArray();
        if(clipped.Length>0) throw new InvalidOperationException("Settings controls clipped after returning to primary: "+string.Join(", ",clipped.Take(8)));
        using var bitmap=new Bitmap(form.Width,form.Height);
        File.WriteAllLines(path+".layout.txt",LayoutDetails(form));
        form.DrawToBitmap(bitmap,new(0,0,bitmap.Width,bitmap.Height));
        bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png);
        return $"PASS settings rendered: {bitmap.Width}×{bitmap.Height}";
    }

    private static IEnumerable<string> Clipped(Control parent)
    {
        foreach(Control child in parent.Controls)
        {
            if(!child.Visible) continue;
            var canScroll=parent is ScrollableControl { AutoScroll:true };
            if(!canScroll && (child.Right>parent.ClientSize.Width+2 || child.Left< -2 || child.Bottom>parent.ClientSize.Height+2 || child.Top< -2)) yield return child.GetType().Name+" "+child.Text;
            if(child is Label && child.Height==0 && !string.IsNullOrEmpty(child.Text)) yield return "Collapsed label "+child.Text;
            foreach(var nested in Clipped(child)) yield return nested;
        }
    }

    private static IEnumerable<string> LayoutDetails(Control parent,int depth=0)
    {
        yield return new string(' ',depth)+parent.GetType().Name+" "+parent.Text.Replace("\n"," ")[..Math.Min(parent.Text.Length,35)]+$" bounds={parent.Bounds} visible={parent.Visible} max={parent.MaximumSize} pref={parent.PreferredSize} font={parent.Font.Size}";
        foreach(Control child in parent.Controls) foreach(var line in LayoutDetails(child,depth+1)) yield return line;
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
