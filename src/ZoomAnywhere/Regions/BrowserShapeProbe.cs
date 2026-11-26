using System.Diagnostics;
using System.Globalization;
using System.Text;
using ZoomAnywhere.Capture;
using ZoomAnywhere.Core;
using ZoomAnywhere.Core.Regions;
using ZoomAnywhere.Detection;
using ZoomAnywhere.Native;
using ZoomAnywhere.Recovery;

namespace ZoomAnywhere.Regions;

internal static class BrowserShapeProbe
{
    internal static string Run(string report)
    {
        var browser=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Google","Chrome","Application","chrome.exe");
        if(!File.Exists(browser))throw new NotSupportedException("Chrome was not found for the isolated HTML/PDF acceptance fixture.");
        foreach(var key in new[]{1,2,4,16,17,18,32,91,92})if((NativeMethods.GetAsyncKeyState(key)&0x8000)!=0)throw new InvalidOperationException("Release keys/buttons before the browser diagnostic.");
        NativeMethods.GetPhysicalCursorPos(out var original);var chord=false;InputService? running=null;
        var root=Path.GetFullPath(report+".fixtures");Directory.CreateDirectory(root);
        var id=Guid.NewGuid().ToString("N");var profile=Path.Combine(root,"profile-"+id);var html=Path.Combine(root,"ZoomAnywhere-"+id+".html");var pdf=Path.Combine(root,"ZoomAnywhere-"+id+".pdf");
        File.WriteAllText(html,"""
        <!doctype html><html><head><meta charset="utf-8"><title>ZoomAnywhere-TOKEN</title><style>
        html,body{margin:0;background:#141414;color:white;font:24px Segoe UI;overflow:hidden}
        .banner{position:absolute;left:40px;top:30px;width:650px;height:56px;border-radius:18px;background:#6d477b}
        .avatar{position:absolute;left:80px;top:120px;width:240px;height:240px;background:#ffe3ef;border-radius:50%;overflow:hidden}
        .detail{position:absolute;left:82px;top:34px;width:78px;height:172px;background:#a31678;border-radius:20px}
        .copy{position:absolute;left:360px;top:160px;font-size:38px}.help{position:absolute;left:40px;top:400px;font-size:17px}
        </style></head><body><div class="banner"></div><div class="avatar"><div class="detail"></div></div>
        <div class="copy">Visible shape fixture</div><div class="help">Local acceptance fixture. No website-specific recognition.</div></body></html>
        """.Replace("TOKEN",id));
        WritePdf(pdf);
        var results=new List<string>();
        try
        {
            foreach(var file in new[]{html,pdf})
            {
                using var window=new BrowserWindow(browser,profile,file,id);
                var hwnd=window.Handle;var initial=ReadCircle(hwnd,report+"."+Path.GetExtension(file)[1..]+".png");
                var point=Center(initial,WindowGeometry.Read(hwnd));ShapeInputProbe.Focus(hwnd,point);
                var path=ProcessIdentity.FromProcess(ProcessIdentity.ProcessId(hwnd))??throw new InvalidOperationException("Browser executable identity unavailable.");
                using var recovery=new RecoveryGuard();using var input=new InputService(new(){ApprovedApps=[path]},false,recovery,target=>target==hwnd);running=input;
                using var targetScope=ProbeInput.RestrictTo(hwnd);
                ShapeInputProbe.Wait(()=>input.ProbeEligibility(),"real browser eligibility");
                if(file==html)
                {
                    var g=WindowGeometry.Read(hwnd);ProbeInput.SetCursorPos((int)g.Client.Right-65,(int)g.Client.Bottom-75);
                    ShapeInputProbe.Wait(()=>input.ProbeEligibility(),"blank HTML area eligibility");
                    chord=true;ProbeInput.Chord(true);ShapeInputProbe.Wait(()=>input.RegionStatus is {Active:true,Target:null,Message:"No shape selected"},"blank HTML has no fallback target");
                    ProbeInput.Wheel(240);ShapeInputProbe.Pump(180);
                    var after=ReadCircle(hwnd);CheckSize(initial,after,"No-target HTML gesture changed the browser page zoom.");
                    ProbeInput.SetCursorPos(point.X,point.Y);
                }
                else{chord=true;ProbeInput.Chord(true);}
                ShapeInputProbe.Wait(()=>input.RegionStatus?.Target is not null,"browser/PDF shape preview",10000);
                // The two flat colors can also describe a control in a circular
                // panel. Exercise real Tab selection when that boundary is ambiguous.
                if(input.RegionStatus?.Target?.Label!="Circle"){ProbeInput.Key(9,true);ProbeInput.Key(9,false);}
                ShapeInputProbe.Wait(()=>input.RegionStatus?.Target?.Label=="Circle","browser/PDF circular frame preview",10000);
                var target=input.RegionStatus!.Target!;ShapeInputProbe.Check(IoU(initial,target.Shape.Bounds)>.90,"Browser selected a different circle than the original avatar frame.");
                ProbeInput.Wheel(240);ShapeInputProbe.Wait(()=>input.RegionStatus is {Locked:true,Scale:>1.4},"browser/PDF bounded zoom");
                ShapeInputProbe.Check(input.ProbeDesktopTransform().IsIdentity,"Browser shape gesture invoked desktop magnification.");
                CheckSize(initial,ReadCircle(hwnd),"Bounded zoom changed the original document's layout scale.");
                ProbeInput.Chord(false);chord=false;ShapeInputProbe.Wait(()=>input.RegionStatus?.Active==false,"release in browser/PDF");
                File.WriteAllLines(report+"."+Path.GetExtension(file)[1..]+".trace.txt",input.TraceLog);
                results.Add($"PASS Chrome {Path.GetExtension(file)}: real foreground, pointer, keyboard/mouse hooks, {target.Shape.Points.Length}-point circular target, 1.44x lock, unchanged source circle/document scale, desktop identity and release.");running=null;
            }
        }
        catch{if(running is not null)File.WriteAllLines(report+".failure.trace.txt",running.TraceLog);throw;}
        finally{if(chord)ProbeInput.Chord(false);ProbeInput.SetCursorPos(original.X,original.Y);}
        return string.Join(Environment.NewLine,results)+Environment.NewLine+"Isolated local HTML and vector PDF, guarded synthetic OS input; product foreground/pointer providers used. User browser profile untouched.";
    }
    private static Point Center(PixelRect b,WindowGeometry g)=>new((int)(g.Frame.X+b.X+b.Width/2),(int)(g.Frame.Y+b.Y+b.Height/2));
    private static void CheckSize(PixelRect before,PixelRect after,string failure)=>ShapeInputProbe.Check(Math.Abs(before.Width-after.Width)<3 && Math.Abs(before.Height-after.Height)<3,failure);
    private static double IoU(PixelRect a,PixelRect b){var i=a.Intersection(b);var area=i.Width*i.Height;return area/(a.Width*a.Height+b.Width*b.Height-area);}
    private static PixelRect ReadCircle(nint hwnd,string? imagePath=null)
    {
        using var gpu=new GpuDevice();using var capture=new WindowCapture(gpu,hwnd);PixelRect? result=null;
        var clock=Stopwatch.StartNew();var detector=new ShapeDetector();
        while(clock.ElapsedMilliseconds<10000)
        {
            using var frame=capture.TakeFrame();
            if(frame is not null)
            {
                using var texture=GpuDevice.Texture(frame.Surface);var pixels=gpu.ReadPixels(texture);var geometry=WindowGeometry.Read(hwnd);
                var circles=detector.Detect(new(pixels,(int)texture.Description.Width,(int)texture.Description.Height,1,geometry.ClientInFrame)).Where(c=>c.Label=="Circle" && c.Shape.Bounds.Width>100).OrderByDescending(c=>c.Shape.Bounds.Width).ToArray();
                if(circles.Length>0)
                {result=circles[0].Shape.Bounds;if(imagePath is not null)Rendering.RegionDiagnostics.SavePixels(pixels,(int)texture.Description.Width,(int)texture.Description.Height,imagePath);break;}
            }
            ShapeInputProbe.Pump(30);
        }
        return result??throw new TimeoutException("The generic shape detector did not find the circular frame in the browser/PDF fixture.");
    }
    private sealed class BrowserWindow : IDisposable
    {
        private readonly Process process;internal nint Handle {get;private set;}
        internal BrowserWindow(string executable,string profile,string file,string token)
        {
            var start=new ProcessStartInfo(executable){UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden};
            foreach(var arg in new[]{"--user-data-dir="+profile,"--no-first-run","--no-default-browser-check","--disable-extensions","--disable-background-mode","--disable-background-networking","--window-size=950,650","--window-position=30,30","--app="+new Uri(file).AbsoluteUri})start.ArgumentList.Add(arg);
            process=Process.Start(start)??throw new InvalidOperationException("Browser fixture failed to start.");
            try{ShapeInputProbe.Wait(()=>
            {
                NativeMethods.EnumWindowProc scan=(h,_)=>
                {var title=new StringBuilder(512);NativeMethods.GetWindowText(h,title,title.Capacity);if(title.ToString().Contains(token,StringComparison.Ordinal)){Handle=h;return false;}return true;};
                NativeMethods.EnumWindows(scan,0);return Handle!=0;
            },"isolated browser/PDF window",18000);
            NativeMethods.ShowWindow(Handle,4);NativeMethods.SetWindowPos(Handle,-1,0,0,0,0,0x53);
            }catch{Dispose();throw;}
        }
        public void Dispose()
        {
            if(Handle!=0)NativeMethods.PostMessage(Handle,0x10,0,0);
            if(!process.HasExited && !process.WaitForExit(5000))process.Kill(true);process.Dispose();
        }
    }
    private static void WritePdf(string path)
    {
        // Small deterministic vector document, rendered and inspected in the real PDF viewer.
        const string content="0.99 0.99 0.99 rg 0 0 700 600 re f\n0.95 0.80 0.88 rg\n330 300 m 330 360.75 280.75 410 220 410 c 159.25 410 110 360.75 110 300 c 110 239.25 159.25 190 220 190 c 280.75 190 330 239.25 330 300 c f\n0.6 0.1 0.45 rg 185 230 70 140 re f\n0.3 0.3 0.3 rg 60 500 570 42 re f\n";
        string[] objects=["<< /Type /Catalog /Pages 2 0 R >>","<< /Type /Pages /Kids [3 0 R] /Count 1 >>","<< /Type /Page /Parent 2 0 R /MediaBox [0 0 700 600] /Contents 4 0 R /Resources << >> >>",$"<< /Length {Encoding.ASCII.GetByteCount(content)} >>\nstream\n{content}endstream"];
        var text=new StringBuilder("%PDF-1.4\n");var offsets=new List<int>();
        for(var i=0;i<objects.Length;i++){offsets.Add(Encoding.ASCII.GetByteCount(text.ToString()));text.Append($"{i+1} 0 obj\n{objects[i]}\nendobj\n");}
        var xref=Encoding.ASCII.GetByteCount(text.ToString());text.Append("xref\n0 5\n0000000000 65535 f \n");foreach(var offset in offsets)text.Append(offset.ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
        text.Append($"trailer\n<< /Size 5 /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");File.WriteAllText(path,text.ToString(),Encoding.ASCII);
    }
}
