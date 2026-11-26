using System.Diagnostics;
using ZoomAnywhere.Core;
using ZoomAnywhere.Native;
using ZoomAnywhere.Recovery;

namespace ZoomAnywhere.Regions;

internal static class ShapeInputProbe
{
    internal static string Run(string report)
    {
        if(!NativeMethods.GetPhysicalCursorPos(out var original))throw new InvalidOperationException("Cursor unavailable.");
        foreach(var key in new[]{1,2,4,16,17,18,32,91,92})if((NativeMethods.GetAsyncKeyState(key)&0x8000)!=0)throw new InvalidOperationException("Release held keys/buttons before running the native input diagnostic.");
        var monitor=Screen.FromPoint(new(original.X,original.Y)).WorkingArea;
        var wheels=0;var spaces=0;var chord=false;
        using var source=new OwnedWindowHost(()=>
        {
            var form=new ProbeForm {Text="ZoomAnywhere native shortcut fixture",ClientSize=new(1000,700),Location=new(monitor.X+20,monitor.Y+20)};
            form.MouseWheel+=(_,_)=>Interlocked.Increment(ref wheels);form.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Space)Interlocked.Increment(ref spaces);};
            form.Paint+=(_,e)=>
            {
                e.Graphics.Clear(Color.FromArgb(20,20,20));using var fill=new SolidBrush(Color.LightPink);e.Graphics.FillEllipse(fill,120,150,264,264);
                e.Graphics.FillRectangle(Brushes.Purple,210,190,90,170);e.Graphics.FillEllipse(Brushes.Black,226,230,12,12);e.Graphics.FillEllipse(Brushes.Black,270,230,12,12);
                using var font=new Font("Segoe UI",20);e.Graphics.DrawString("Native window",font,Brushes.White,24,25);
            };return form;
        });
        var hwnd=source.Handle;var geometry=WindowGeometry.Read(hwnd);var center=new Point((int)geometry.Client.X+252,(int)geometry.Client.Y+282);
        var blank=new Point((int)geometry.Client.X+800,(int)geometry.Client.Y+550);
        using var child=new ForeignWindowFixture(hwnd);
        InputService? service=null;
        try
        {
            Focus(hwnd,center);
            var path=ProcessIdentity.FromProcess((uint)Environment.ProcessId)??throw new InvalidOperationException("Fixture executable unavailable.");
            using var recovery=new RecoveryGuard();using var input=new InputService(new(){ApprovedApps=[path]},false,recovery,root=>root==hwnd);service=input;
            using var targetScope=ProbeInput.RestrictTo(hwnd);
            ProbeInput.SetCursorPos(blank.X,blank.Y);Wait(()=>input.ProbeEligibility(),"approved fixture eligibility");
            chord=true;ProbeInput.Chord(true);Wait(()=>input.RegionStatus is {Active:true,Target:null,Message:"No shape selected"},"no-target preview");
            ProbeInput.Wheel(120);Pump(160);Check(wheels==0,"No-target gesture reached the original application.");
            ProbeInput.SetCursorPos(center.X,center.Y);Wait(()=>input.RegionStatus?.Target?.Label=="Circle","circle selected by hover");
            var corner=new Point((int)geometry.Client.X+124,(int)geometry.Client.Y+154);ProbeInput.SetCursorPos(corner.X,corner.Y);
            Wait(()=>input.RegionStatus is {Active:true,Target:null},"circle bounding-box corner is not selected");
            ProbeInput.SetCursorPos(center.X,center.Y);Wait(()=>input.RegionStatus?.Target?.Label=="Circle","circle selected again");
            ProbeInput.Wheel(240);Wait(()=>input.RegionStatus is {Locked:true,Scale:>1.4},"native wheel locks and zooms circle");
            Check(input.ProbeDesktopTransform().IsIdentity,"Shape gesture changed the desktop transform.");
            Check(wheels==0 && spaces==0,"Zoom shortcut leaked to the source window.");
            ProbeInput.Key(27,true);ProbeInput.Key(27,false);Wait(()=>input.RegionStatus?.Active==false,"Esc cancellation");
            ProbeInput.Wheel(120);Pump(160);Check(wheels==0,"Wheel after Esc became page zoom while the chord was held.");
            ProbeInput.Chord(false);chord=false;Pump(120);ProbeInput.Wheel(120);Wait(()=>Volatile.Read(ref wheels)==1,"normal scrolling after release");
            chord=true;ProbeInput.Chord(true);Wait(()=>input.RegionStatus?.Target is not null,"new gesture");
            var frame=WindowGeometry.Read(hwnd).Frame;NativeMethods.SetWindowPos(hwnd,0,0,0,(int)frame.Width-20,(int)frame.Height,0x16);
            Wait(()=>input.RegionStatus?.Active==false,"capture/geometry cancellation");ProbeInput.Wheel(120);Pump(160);
            Check(wheels==1,"Capture cancellation leaked the held gesture to page zoom.");ProbeInput.Chord(false);chord=false;Pump(120);
            var passedBefore=input.TraceLog.Count(t=>t.Contains("wheel-passed-through"));
            chord=true;ProbeInput.Chord(true);Wait(()=>input.RegionStatus?.Target is not null,"context-loss gesture");
            child.Show(780,530);ProbeInput.SetCursorPos(blank.X,blank.Y);Pump(200);
            child.Hide();ProbeInput.SetCursorPos(center.X,center.Y);Wait(()=>input.ProbeEligibility(),"return after pointer context loss");
            ProbeInput.Wheel(120);Pump(120);
            var timerRestored=input.TraceLog.Count(t=>t.Contains("wheel-passed-through"))>passedBefore;
            ProbeInput.Chord(false);chord=false;Pump(120);
            passedBefore=input.TraceLog.Count(t=>t.Contains("wheel-passed-through"));
            child.Show(780,530);Pump(100);
            chord=true;ProbeInput.Chord(true);Wait(()=>input.RegionStatus?.Target is not null,"immediate context-loss gesture");
            ProbeInput.SetCursorPos(blank.X,blank.Y);ProbeInput.Wheel(120);Pump(120);
            var hookRestored=input.TraceLog.Count(t=>t.Contains("wheel-passed-through"))>passedBefore;
            child.Hide();ProbeInput.SetCursorPos(center.X,center.Y);ProbeInput.Chord(false);chord=false;Pump(120);
            Check(timerRestored && hookRestored,$"Approval loss failed to restore wheel input: timer-before-wheel={timerRestored}, wheel-before-timer={hookRestored}.");
            input.UpdateSettings(new());Pump(180);var before=spaces;var wheelBefore=wheels;chord=true;ProbeInput.Chord(true);ProbeInput.Wheel(120);Pump(160);ProbeInput.Chord(false);chord=false;
            Check(spaces>before && wheels==wheelBefore+1,"Unapproved context did not retain ordinary keyboard/wheel input.");
            File.WriteAllLines(report+".trace.txt",input.TraceLog);
            return "PASS real Windows low-level hook routing on an owned native window: no-target isolation, hover circle/exterior hit, bounded zoom, desktop identity, Esc/release, capture-failure isolation, pointer approval loss in both event orders and unapproved key/wheel pass-through. Diagnostic uses guarded synthetic OS input; no foreground/pointer providers are substituted.";
        }
        catch{if(service is not null)File.WriteAllLines(report+".trace.txt",service.TraceLog);throw;}
        finally{if(chord)ProbeInput.Chord(false);ProbeInput.SetCursorPos(original.X,original.Y);}
    }
    internal static void Focus(nint hwnd,Point point)
    {
        ProbeInput.SetCursorPos(point.X,point.Y);
        if(ProcessIdentity.Root(NativeMethods.WindowFromPoint(new(){X=point.X,Y=point.Y}))!=hwnd)throw new InvalidOperationException("Owned fixture is covered; no diagnostic input was sent.");
        ProbeInput.Click(hwnd);Wait(()=>ProcessIdentity.Root(NativeMethods.GetForegroundWindow())==hwnd,"owned fixture focus");
    }
    internal static void Wait(Func<bool> predicate,string operation,int timeout=7000)
    {var clock=Stopwatch.StartNew();while(!predicate()&&clock.ElapsedMilliseconds<timeout)Pump(20);if(!predicate())throw new TimeoutException("Timed out waiting for "+operation);}
    internal static void Pump(int milliseconds){var clock=Stopwatch.StartNew();while(clock.ElapsedMilliseconds<milliseconds){Application.DoEvents();Thread.Sleep(5);}}
    internal static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    private sealed class ProbeForm : Form
    {
        internal ProbeForm(){FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;TopMost=true;ShowInTaskbar=false;DoubleBuffered=true;}
        protected override bool ShowWithoutActivation=>true;
    }
}
