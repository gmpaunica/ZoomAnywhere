using System.Diagnostics;
using ZoomAnywhere.Native;

namespace ZoomAnywhere.Regions;

// Distinct executable identity, used only by the app-owned native policy diagnostic.
internal sealed class ForeignWindowFixture : IDisposable
{
    private readonly string executable,report;
    private readonly Process process;
    internal nint Handle {get;}
    internal ForeignWindowFixture(nint parent)
    {
        var id=Guid.NewGuid().ToString("N");
        executable=Path.Combine(AppContext.BaseDirectory,"ZoomAnywhere.ForeignProbe-"+id+".exe");report=Path.Combine(Path.GetTempPath(),"ZoomAnywhere-child-"+id+".txt");
        File.Copy(Environment.ProcessPath!,executable);
        var start=new ProcessStartInfo(executable){UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden};start.ArgumentList.Add("--region-child");start.ArgumentList.Add(report);
        process=Process.Start(start)??throw new InvalidOperationException("Foreign child fixture failed to start.");
        var watch=Stopwatch.StartNew();
        while(!File.Exists(report)&&!process.HasExited&&watch.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
        if(!File.Exists(report)||!long.TryParse(File.ReadAllText(report),out var handle)){Dispose();throw new InvalidOperationException("Foreign child fixture did not provide a window.");}
        Handle=(nint)handle;NativeMethods.SetParent(Handle,parent);NativeMethods.SetWindowLongPtr(Handle,-16,(nint)0x40000000);Hide();
    }
    internal void Show(int x,int y)=>NativeMethods.SetWindowPos(Handle,0,x,y,40,40,0x54);
    internal void Hide()=>NativeMethods.ShowWindow(Handle,0);
    internal static string RunChild(string report)
    {
        using var form=new ChildForm();form.Shown+=(_,_)=>File.WriteAllText(report,form.Handle.ToInt64().ToString(System.Globalization.CultureInfo.InvariantCulture));Application.Run(form);return "Child fixture exited";
    }
    private sealed class ChildForm : Form
    {
        internal ChildForm(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new(-30000,-30000);ClientSize=new(40,40);BackColor=Color.Magenta;}
        protected override bool ShowWithoutActivation=>true;
        protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000000;return p;}}
    }
    public void Dispose()
    {
        if(!process.HasExited){process.Kill();process.WaitForExit(3000);}process.Dispose();
        if(File.Exists(executable))File.Delete(executable);if(File.Exists(report))File.Delete(report);
    }
}
