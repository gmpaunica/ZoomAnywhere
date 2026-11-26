using System.Diagnostics;
using ZoomAnywhere.Core;
using ZoomAnywhere.Core.Regions;
using ZoomAnywhere.Native;

namespace ZoomAnywhere.Regions;

// Exercises only an app-owned fixture and coordinator commands. No synthetic user input.
internal static class RegionIntegrationProbe
{
    internal static string Run()
    {
        if(!NativeMethods.GetPhysicalCursorPos(out var cursor))throw new InvalidOperationException("Cursor unavailable.");
        var screen=Screen.FromPoint(new(cursor.X,cursor.Y));
        var pointer=new PointD(screen.Bounds.Left+screen.Bounds.Width/2d,screen.Bounds.Top+screen.Bounds.Height/2d);
        using var source=new OwnedWindowHost(()=>
        {
            var form=new ProbeSource {Text="ZoomAnywhere region integration check",FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=screen.Bounds,TopMost=true,ShowInTaskbar=false};
            form.Paint+=(_,e)=>
            {
            e.Graphics.Clear(Color.FromArgb(242,242,245));
            var local=form.PointToClient(new((int)pointer.X,(int)pointer.Y));
            e.Graphics.FillRectangle(Brushes.DarkSlateBlue,Math.Max(0,local.X-160),Math.Max(0,local.Y-110),320,220);
            };return form;
        });
        var path=ProcessIdentity.FromProcess((uint)Environment.ProcessId)??throw new InvalidOperationException("Source identity unavailable.");
        var settings=new AppSettings(){ApprovedApps=[path]};
        VerifyWheelSelection(settings,screen);
        using var child=new ForeignWindowFixture(source.Handle);
        Application.DoEvents();
        var sourceHandle=source.Handle;
        NativeMethods.SetWindowPos(sourceHandle,-1,0,0,0,0,0x53);
        var guard=new WindowGuard(sourceHandle,settings,()=>sourceHandle);var client=guard.Geometry.ClientInFrame;
        var shape=RegionShape.Freehand([new(client.X+60,client.Y+60),new(client.X+460,client.Y+60),new(client.X+460,client.Y+140),new(client.X+140,client.Y+140),new(client.X+140,client.Y+340),new(client.X+60,client.Y+340)]);
        child.Show(250,170);Application.DoEvents();
        NativeMethods.SetWindowPos(sourceHandle,-1,0,0,0,0,0x53);
        var fresh=guard.Refresh();var changed=guard.ChildCoverageChanged;var allowed=guard.Allows(shape);
        if(!fresh || !changed || !allowed)throw new InvalidOperationException($"Foreign child notch fixture: fresh={fresh}, changed={changed}, allowed={allowed}, reason={guard.LastDenial}, childRoot={ProcessIdentity.Root(child.Handle)}, source={sourceHandle}.");
        var crop=RegionCrop.Zoom(shape.Bounds,shape.Bounds,2,new(client.X+420,client.Y+80));
        if(InspectionSafety.Allows(shape,crop,client,false,guard.Allows))throw new InvalidOperationException("A distinguishable unapproved child could be sampled from the freehand notch.");
        child.Show(70,180);Application.DoEvents();
        if(!guard.Refresh() || !guard.ChildCoverageChanged || guard.Allows(shape))throw new InvalidOperationException("Moving a foreign child into the outline was not rejected.");
        child.Hide();Application.DoEvents();
        using var engine=new RegionEngine(settings,()=>sourceHandle,()=>pointer);
        using var timer=new System.Windows.Forms.Timer {Interval=40};
        var watch=Stopwatch.StartNew();var stage=0;long zoomAt=0;Exception? failure=null;
        engine.Begin(source.Handle);
        timer.Tick+=(_,_)=>
        {
            try
            {
                var state=engine.Status;
                if(watch.ElapsedMilliseconds>20000)throw new TimeoutException($"Region integration stage {stage}: {state}");
                if(stage==1 && !state.Active)throw new InvalidOperationException("Static capture ended before the hold completed: "+state.Message);
                switch(stage)
                {
                    case 0 when state.Active && state.Target is not null:
                        engine.Wheel(240,pointer);zoomAt=watch.ElapsedMilliseconds;stage++;break;
                    case 1 when state.Locked && state.Scale>1.4 && watch.ElapsedMilliseconds-zoomAt>2600:
                        child.Show((int)pointer.X-screen.Bounds.X+60,(int)pointer.Y-screen.Bounds.Y+30);stage++;break;
                    case 2 when !state.Active:
                        if(!state.Message.Contains("coverage",StringComparison.OrdinalIgnoreCase)&&!state.Message.Contains("another app",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected moving-child cancellation: "+state.Message);
                        child.Hide();engine.Begin(source.Handle,true);stage++;break;
                    case 3 when state.Drawing:
                        var g=WindowGeometry.Read(source.Handle);var b=g.Client;
                        engine.DrawMode(true);engine.DrawButton(true,new(b.X,b.Y));
                        engine.DrawMove(new(b.Right,b.Y));engine.DrawMove(new(b.Right,b.Bottom));engine.DrawMove(new(b.X,b.Bottom));
                        engine.DrawButton(false,new(b.X,b.Y));stage++;break;
                    case 4 when !state.Active && state.Message=="Custom region saved":
                        engine.Begin(source.Handle);stage++;break;
                    case 5 when state.Active && state.Message.StartsWith("Custom region ·",StringComparison.Ordinal):
                        engine.Wheel(120,pointer);stage++;break;
                    case 6 when state.Locked:
                        var resized=WindowGeometry.Read(source.Handle).Frame;NativeMethods.SetWindowPos(source.Handle,0,0,0,(int)resized.Width-20,(int)resized.Height,0x16);stage++;break;
                    case 7 when !state.Active:
                        if(!state.Message.Contains("resized",StringComparison.OrdinalIgnoreCase)&&!state.Message.Contains("dimensions",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected resize cancellation: "+state.Message);
                        timer.Stop();Application.ExitThread();break;
                }
            }
            catch(Exception ex){failure=ex;timer.Stop();Application.ExitThread();}
        };
        timer.Start();Application.Run();
        if(failure is not null)throw failure;
        return "PASS live automatic detection/lock, first-wheel event-coordinate selection, static-source hold >2.6s, foreign-child notch sampling exclusion, moved/new child cancellation, freehand drawing, shape reuse, zoom and resize cancellation on owned fixtures; no synthetic input.";
    }
    private sealed class ProbeSource : Form {protected override bool ShowWithoutActivation=>true;}

    private static void VerifyWheelSelection(AppSettings settings,Screen screen)
    {
        using var source=new OwnedWindowHost(()=>
        {
            var form=new ProbeSource {FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=screen.Bounds,TopMost=true,ShowInTaskbar=false};
            form.Paint+=(_,e)=>{e.Graphics.Clear(Color.FromArgb(20,20,20));e.Graphics.FillRectangle(Brushes.LightPink,100,100,200,200);e.Graphics.FillRectangle(Brushes.LightBlue,500,100,200,200);};return form;
        });
        var geometry=WindowGeometry.Read(source.Handle);var first=new PointD(geometry.Client.X+200,geometry.Client.Y+200);
        var second=new PointD(geometry.Client.X+600,geometry.Client.Y+200);
        using var engine=new RegionEngine(settings,()=>source.Handle,()=>first);
        engine.Begin(source.Handle);ShapeInputProbe.Wait(()=>engine.Status.Target?.Shape.Contains(new(first.X-geometry.Frame.X,first.Y-geometry.Frame.Y))==true,"first wheel fixture target");
        // Leave the timer's pointer on A: only the wheel event knows it moved to B.
        engine.Wheel(120,second);ShapeInputProbe.Wait(()=>engine.Status.Locked,"immediate wheel lock");
        ShapeInputProbe.Check(engine.Status.Target?.Shape.Contains(new(second.X-geometry.Frame.X,second.Y-geometry.Frame.Y))==true,"First wheel locked the previous hover target instead of the event coordinates.");
    }
}
