using ZoomAnywhere.Core;

namespace ZoomAnywhere.Native;

public static class NativeDiagnostics
{
    public static string Probe()
    {
        using var magnifier = new NativeMagnifier();
        var before = magnifier.Read();
        if (!before.IsIdentity) throw new InvalidOperationException("Native probe skipped: another full-screen magnifier is active.");
        var bounds = new Rectangle(NativeMethods.GetSystemMetrics(76), NativeMethods.GetSystemMetrics(77),
            NativeMethods.GetSystemMetrics(78), NativeMethods.GetSystemMetrics(79));
        using var window=new LandmarkWindow();
        var work=Screen.PrimaryScreen!.WorkingArea;
        window.Location=new(work.Left+100,work.Top+100); window.Show(); Application.DoEvents();
        NativeMethods.SetWindowPos(window.Handle,-1,0,0,0,0,0x53); NativeMethods.DwmFlush();
        var source=window.RightLandmark.PointToScreen(new(window.RightLandmark.Width/2,window.RightLandmark.Height/2));
        var destination=window.LeftLandmark.PointToScreen(new(window.LeftLandmark.Width/2,window.LeftLandmark.Height/2));
        var sourcePoint=new NativeMethods.Point {X=source.X,Y=source.Y};
        var destinationPoint=new NativeMethods.Point {X=destination.X,Y=destination.Y};
        if(ProcessIdentity.PointerWindow(sourcePoint)!=window.RightLandmark.Handle)
            throw new InvalidOperationException($"Hit test mismatch: actual={ProcessIdentity.PointerWindow(sourcePoint)}, actual PID={ProcessIdentity.ProcessId(ProcessIdentity.PointerWindow(sourcePoint))}, ours={Environment.ProcessId}, root={ProcessIdentity.Root(ProcessIdentity.PointerWindow(sourcePoint))}, child={window.RightLandmark.Handle}, left={window.LeftLandmark.Handle}, parent={window.Handle}, visible={NativeMethods.IsWindowVisible(window.Handle)}, source={source}, window={window.Bounds}.");
        if (!NativeMethods.GetPhysicalCursorPos(out var point)) throw new InvalidOperationException("Cannot read physical cursor.");
        var scale=1.1;
        var probe=new ZoomTransform(scale,(int)Math.Round(source.X-destination.X/scale),(int)Math.Round(source.Y-destination.Y/scale));
        var projected=ZoomMath.ToDestination(probe,new(point.X,point.Y));
        if(Math.Abs(projected.X-point.X)+Math.Abs(projected.Y-point.Y)<20)
        {
            scale=1.2;
            probe=new(scale,(int)Math.Round(source.X-destination.X/scale),(int)Math.Round(source.Y-destination.Y/scale));
            projected=ZoomMath.ToDestination(probe,new(point.X,point.Y));
        }
        try
        {
            magnifier.Apply(probe);
            NativeMethods.DwmFlush();
            if (!magnifier.Read().Matches(probe)) throw new InvalidOperationException("Native transform read-back differs.");
            NativeMethods.GetPhysicalCursorPos(out var zoomedPoint);
            if(Math.Abs(zoomedPoint.X-point.X)>3 || Math.Abs(zoomedPoint.Y-point.Y)>3)
                throw new InvalidOperationException("Mouse moved during coordinate probe; retry without moving it.");
            if(ProcessIdentity.PointerWindow(sourcePoint)!=window.RightLandmark.Handle ||
                ProcessIdentity.PointerWindow(destinationPoint)!=window.LeftLandmark.Handle)
                throw new InvalidOperationException("Native hit testing no longer uses source coordinates.");
            return $"PASS native transform/read-back/reset and raw child-window hit testing; virtual desktop {bounds}; source cursor ({zoomedPoint.X},{zoomedPoint.Y}) stayed distinct from projected destination ({projected.X:0},{projected.Y:0}); monitors {Screen.AllScreens.Length}";
        }
        finally
        {
            if (magnifier.Read().Matches(probe)) magnifier.Apply(ZoomTransform.Identity);
            if (!magnifier.Read().IsIdentity) throw new InvalidOperationException("Native probe did not return to 1x.");
        }
    }

    private sealed class LandmarkWindow : Form
    {
        internal Button LeftLandmark {get;}=new() {Text="B",Location=new(40,40),Size=new(70,50)};
        internal Button RightLandmark {get;}=new() {Text="A",Location=new(180,40),Size=new(70,50)};
        internal LandmarkWindow()
        {
            Text="ZoomAnywhere coordinate check"; ClientSize=new(320,160); StartPosition=FormStartPosition.Manual;
            TopMost=true; ShowInTaskbar=false; FormBorderStyle=FormBorderStyle.FixedToolWindow;
            Controls.AddRange([LeftLandmark,RightLandmark]);
        }
        protected override bool ShowWithoutActivation=>true;
    }
}
