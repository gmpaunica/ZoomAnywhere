using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using ZoomAnywhere.Core;
using ZoomAnywhere.Native;
using ZoomAnywhere.Recovery;

namespace ZoomAnywhere;

internal sealed record ServiceStatus(bool Paused,bool Zoomed,double Scale,string Message,bool HotkeyAvailable);

internal sealed class InputService : IDisposable
{
    private readonly Thread thread;
    private readonly ManualResetEventSlim ready = new();
    private readonly ConcurrentQueue<Action> actions = new();
    private readonly TargetMonitor targets;
    private readonly RecoveryGuard recovery;
    private readonly InputGate gate = new();
    private AppSettings settings;
    private ZoomSession session = null!;
    private InputWindow? window;
    private NativeMethods.HookProc? mouseCallback, keyCallback;
    private NativeMethods.WinEventProc? foregroundCallback;
    private nint mouseHook,keyHook,foregroundHook;
    private bool paused,hotkey,disposed;
    private string? pauseReason;
    private Exception? startupError;
    private ServiceStatus status = new(true,false,1,"Starting…",false);
    internal ServiceStatus Status => Volatile.Read(ref status);

    internal InputService(AppSettings settings,bool startPaused,RecoveryGuard recovery)
    {
        this.settings=settings;
        this.recovery=recovery;
        paused=startPaused;
        targets=new(settings);
        thread=new(Run) { IsBackground=true,Name="ZoomAnywhere input" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!ready.Wait(8000)) { Dispose(); throw new InvalidOperationException("Input service did not start in time."); }
        if (startupError is not null) { Dispose(); throw new InvalidOperationException("Input service could not start.",startupError); }
    }

    private void Run()
    {
        try
        {
            window=new InputWindow(this);
            CreateSession();
            mouseCallback=MouseHook;
            keyCallback=KeyHook;
            foregroundCallback=(_,_,_,_,_,_,_) => { session.Reset(); targets.Invalidate(); Publish(); };
            var module=NativeMethods.GetModuleHandle(null);
            mouseHook=NativeMethods.SetWindowsHookEx(14,mouseCallback,module,0);
            keyHook=NativeMethods.SetWindowsHookEx(13,keyCallback,module,0);
            foregroundHook=NativeMethods.SetWinEventHook(3,3,0,foregroundCallback,0,0,2);
            if (mouseHook==0 || keyHook==0 || foregroundHook==0) throw new InvalidOperationException("Windows input observation could not start.");
            hotkey=NativeMethods.RegisterHotKey(window.Handle,1,0x4003,0x5A); // Ctrl + Alt + Z, no repeat.
            if (!hotkey) { paused=true; pauseReason="Ctrl + Alt + Z is used by another app. Close it and restart ZoomAnywhere."; }
            using var timer=new System.Windows.Forms.Timer { Interval=16 };
            timer.Tick+=(_,_) => Tick();
            timer.Start();
            Publish(); ready.Set();
            Application.Run();
        }
        catch (Exception ex) { startupError=ex; paused=true; pauseReason=ex.Message; Publish(); ready.Set(); }
        finally
        {
            if(mouseHook!=0) NativeMethods.UnhookWindowsHookEx(mouseHook);
            if(keyHook!=0) NativeMethods.UnhookWindowsHookEx(keyHook);
            if(foregroundHook!=0) NativeMethods.UnhookWinEvent(foregroundHook);
            if(window is not null && hotkey) NativeMethods.UnregisterHotKey(window.Handle,1);
            session?.Dispose();
            window?.Dispose();
        }
    }

    private void CreateSession()
    {
        session=new ZoomSession(new NativeMagnifier(),Bounds(),settings.MaximumZoom);
        session.OwnershipChanged+=recovery.Publish;
    }

    private static DesktopBounds Bounds() => new(NativeMethods.GetSystemMetrics(76),NativeMethods.GetSystemMetrics(77),NativeMethods.GetSystemMetrics(78),NativeMethods.GetSystemMetrics(79));
    private static bool Down(int key) => (NativeMethods.GetAsyncKeyState(key)&0x8000)!=0;
    private bool Chord() => InputGate.Matches(settings.Modifier,Down(17),Down(18),Down(16),Down(91)||Down(92));
    private static bool AnyButtonDown() => Down(1)||Down(2)||Down(4)||Down(5)||Down(6);

    private nint MouseHook(int code,nint message,nint data)
    {
        if(code<0) return NativeMethods.CallNextHookEx(mouseHook,code,message,data);
        try
        {
            var mouse=Marshal.PtrToStructure<NativeMethods.MouseData>(data);
            var msg=(int)message;
            InputDecision decision=default;
            if(msg is 0x20A or 0x20E)
            {
                var eligible=!paused && hotkey && recovery.IsAlive && !targets.OtherMagnifierRunning &&
                    (mouse.Flags&1)==0 && !AnyButtonDown() && targets.FreshEligibility(mouse.Point).Allowed;
                decision=gate.Wheel(Chord(),eligible,msg==0x20E,session.IsZoomed);
                if(decision.Reset) session.Reset();
                else if(decision.Consume)
                {
                    // With input remapping disabled, physical mouse positions are source coordinates.
                    var destination=ZoomMath.ToDestination(session.Current,new(mouse.Point.X,mouse.Point.Y));
                    session.Wheel(unchecked((short)(mouse.Data>>16)),destination);
                }
            }
            else if(msg is 0x201 or 0x202 or 0x204 or 0x205 or 0x207 or 0x208 or 0x20B or 0x20C)
            {
                var button=msg is 0x201 or 0x202 ? 1 : msg is 0x204 or 0x205 ? 2 : msg is 0x207 or 0x208 ? 3 : (int)(mouse.Data>>16)+3;
                var down=msg is 0x201 or 0x204 or 0x207 or 0x20B;
                decision=gate.Button(button,down,session.IsZoomed);
                if(decision.Reset) session.Reset();
            }
            CheckError();
            if(decision.Consume) return 1;
        }
        catch(Exception ex) { Fail(ex.Message); }
        return NativeMethods.CallNextHookEx(mouseHook,code,message,data);
    }

    private nint KeyHook(int code,nint message,nint data)
    {
        if(code<0) return NativeMethods.CallNextHookEx(keyHook,code,message,data);
        try
        {
            var key=Marshal.PtrToStructure<NativeMethods.KeyData>(data);
            var down=(int)message is 0x100 or 0x104;
            var decision=gate.Key((int)key.Key,down,session.IsZoomed,() => { session.Reset(); return !session.IsZoomed; });
            CheckError();
            if(decision.Consume) return 1;
        }
        catch(Exception ex) { Fail(ex.Message); }
        return NativeMethods.CallNextHookEx(keyHook,code,message,data);
    }

    private void Tick()
    {
        try
        {
            if(!recovery.IsAlive) { Fail("Recovery helper stopped. Restart ZoomAnywhere."); return; }
            if(session.IsZoomed)
            {
                if(paused || targets.OtherMagnifierRunning || !targets.FreshEligibility().Allowed) session.Reset();
                else if(NativeMethods.GetPhysicalCursorPos(out var p))
                {
                    var destination=ZoomMath.ToDestination(session.Current,new(p.X,p.Y));
                    var monitor=Screen.FromPoint(new((int)destination.X,(int)destination.Y)).Bounds;
                    session.Pan(new(p.X,p.Y),new(monitor.Left,monitor.Top,monitor.Width,monitor.Height));
                }
                session.CheckOwnership();
            }
            CheckError(); Publish();
        }
        catch(Exception ex) { Fail(ex.Message); }
    }

    private void CheckError()
    { if(session.Error is { } error) { paused=true; pauseReason=error; session.Reset(); } }

    private void Fail(string error)
    { paused=true; pauseReason=error; session?.Reset(); Publish(); }

    private void Publish()
    {
        var zoomed=session?.IsZoomed ?? false;
        var message=paused ? pauseReason ?? "Paused" : zoomed ? $"Inspecting at {session!.Current.Scale:0.0}×" :
            targets.OtherMagnifierRunning ? "Close Windows Magnifier before zooming" :
            settings.ApprovedApps.Length==0 ? "Approve an app to begin" : targets.Snapshot.Eligibility.Reason;
        Volatile.Write(ref status,new(paused,zoomed,session?.Current.Scale??1,message,hotkey));
    }

    internal void Reset() => Schedule(() => { session.Reset(); CheckError(); Publish(); },true);
    internal void TogglePause() => Schedule(Toggle);
    private void Toggle()
    {
        session.Reset();
        if(!hotkey || !recovery.IsAlive) { paused=true; Publish(); return; }
        if(paused && !session.TryResume()) { pauseReason=session.Error; Publish(); return; }
        paused=!paused;
        pauseReason=null;
        CheckError(); Publish();
    }

    internal void UpdateSettings(AppSettings value) => Schedule(() =>
    {
        session.Reset();
        if(session.IsZoomed) { Fail("Zoom could not reset. Restart before changing settings."); return; }
        session.Dispose(); settings=value; targets.Update(value); CreateSession(); Publish();
    },true);

    internal void ResetForSystemChange(bool displayChanged=false) => Schedule(() =>
    {
        session.Reset(); targets.Invalidate();
        if(displayChanged && !session.IsZoomed) { session.Dispose(); CreateSession(); }
        CheckError(); Publish();
    });

    private void Schedule(Action action,bool wait=false)
    {
        if(disposed || window is null) return;
        var done=wait ? new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) : null;
        actions.Enqueue(() => { try { action(); } catch(Exception ex) { Fail(ex.Message); } finally { done?.TrySetResult(); } });
        NativeMethods.PostMessage(window.Handle,0x8001,0,0);
        if(wait && !done!.Task.Wait(3000)) throw new InvalidOperationException("Zoom controls did not respond. Quit to recover the display.");
    }

    public void Dispose()
    {
        if(disposed) return;
        if(thread.IsAlive && window is not null)
        {
            Schedule(() => { session.Reset(); Application.ExitThread(); });
            thread.Join(5000);
        }
        disposed=true; targets.Dispose(); ready.Dispose();
    }

    private sealed class InputWindow : NativeWindow,IDisposable
    {
        private readonly InputService service;
        internal InputWindow(InputService service)
        {
            this.service=service;
            CreateHandle(new CreateParams { Caption="ZoomAnywhere input" });
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x8001) { while(service.actions.TryDequeue(out var action)) action(); }
            else if(m.Msg==0x312) service.Toggle();
            else if(m.Msg==0x7E) service.ResetForSystemChange(true);
            else if(m.Msg==0x218) service.ResetForSystemChange();
            base.WndProc(ref m);
        }
        public void Dispose() => DestroyHandle();
    }
}
