using System.Diagnostics;
using ZoomAnywhere.Core;
using ZoomAnywhere.Native;

namespace ZoomAnywhere.Regions;

// Exercises only an app-owned fixture and coordinator commands. No synthetic user input.
internal static class RegionIntegrationProbe
{
    internal static string Run()
    {
        if(!NativeMethods.GetPhysicalCursorPos(out var cursor))throw new InvalidOperationException("Cursor unavailable.");
        var screen=Screen.FromPoint(new(cursor.X,cursor.Y));
        using var source=new Form {Text="ZoomAnywhere region integration check",FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=screen.Bounds,TopMost=true,ShowInTaskbar=false};
        var pointer=new PointD(cursor.X,cursor.Y);
        source.Paint+=(_,e)=>
        {
            e.Graphics.Clear(Color.FromArgb(242,242,245));
            var local=source.PointToClient(new(cursor.X,cursor.Y));
            e.Graphics.FillRectangle(Brushes.DarkSlateBlue,Math.Max(0,local.X-160),Math.Max(0,local.Y-110),320,220);
        };
        source.Show();source.Activate();
        var focusWait=Stopwatch.StartNew();
        while(focusWait.ElapsedMilliseconds<500){Application.DoEvents();Thread.Sleep(10);}
        if(ProcessIdentity.Root(NativeMethods.GetForegroundWindow())!=source.Handle)throw new InvalidOperationException("The diagnostic could not focus its own source window.");
        var path=ProcessIdentity.FromProcess((uint)Environment.ProcessId)??throw new InvalidOperationException("Source identity unavailable.");
        using var engine=new RegionEngine(new(){ApprovedApps=[path]});
        using var timer=new System.Windows.Forms.Timer {Interval=40};
        var watch=Stopwatch.StartNew();var stage=0;Exception? failure=null;
        engine.Begin(source.Handle);
        timer.Tick+=(_,_)=>
        {
            try
            {
                var state=engine.Status;
                if(watch.ElapsedMilliseconds>14000)throw new TimeoutException($"Region integration stage {stage}: {state}");
                switch(stage)
                {
                    case 0 when state.Active && state.Message.StartsWith("Region ·",StringComparison.Ordinal):
                        engine.Wheel(240,pointer);stage++;break;
                    case 1 when state.Locked && state.Scale>1.4:
                        engine.Stop();stage++;break;
                    case 2 when !state.Active:
                        engine.Begin(source.Handle,true);stage++;break;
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
                        source.Width-=20;stage++;break;
                    case 7 when !state.Active:
                        if(!state.Message.Contains("resized",StringComparison.OrdinalIgnoreCase)&&!state.Message.Contains("dimensions",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected resize cancellation: "+state.Message);
                        timer.Stop();Application.ExitThread();break;
                }
            }
            catch(Exception ex){failure=ex;timer.Stop();Application.ExitThread();}
        };
        timer.Start();Application.Run();
        if(failure is not null)throw failure;
        return "PASS live automatic boundary detection, first-wheel lock, stop, freehand drawing, per-window shape reuse, custom-region zoom and resize cancellation on an app-owned fixture; no synthetic input.";
    }
}
