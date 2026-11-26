using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using ZoomAnywhere.Core;
using ZoomAnywhere.Native;
using ZoomAnywhere.Recovery;
using ZoomAnywhere.Regions;

namespace ZoomAnywhere;

internal sealed record ServiceStatus(bool Paused,bool Zoomed,double Scale,string Message,bool HotkeyAvailable);

internal sealed class InputService : IDisposable
{
    private readonly Thread thread;
    private readonly ManualResetEventSlim ready=new();
    private readonly ConcurrentQueue<Action> actions=new();
    private readonly TargetMonitor targets;
    private readonly RecoveryGuard recovery;
    private readonly InputGate gate=new();
    private readonly HoldState hold=new();
    private readonly ShapeWheelLease shapeWheel=new();
    private readonly Func<nint,bool>? diagnosticInputTarget;
    private readonly ConcurrentQueue<string> trace=[];
    private nint acceptedRoot;
    private uint acceptedSourcePid,acceptedPointerPid;
    private readonly HashSet<int> pressed=[];
    private readonly HashSet<int> hudButtons=[];
    private AppSettings settings;
    private NativeMagnifier native=null!;
    private ZoomSession session=null!;
    private RegionEngine? regions;
    private InputWindow? window;
    private NativeMethods.HookProc? mouseCallback,keyCallback;
    private NativeMethods.WinEventProc? foregroundCallback,destroyCallback;
    private nint mouseHook,keyHook,foregroundHook,destroyHook;
    private bool paused,hotkey,recording,disposed,displayNeutral=true;
    private int hotkeyId=1;
    private long regionRequest;
    private string? pauseReason;
    private Exception? startupError;
    private ServiceStatus status=new(true,false,1,"Starting…",false);
    internal ServiceStatus Status=>Volatile.Read(ref status);
    internal RegionEngineStatus? RegionStatus=>regions?.Status;
    internal string[] TraceLog=>trace.ToArray();

    internal InputService(AppSettings settings,bool startPaused,RecoveryGuard recovery,Func<nint,bool>? diagnosticInputTarget=null)
    {
        this.settings=settings;this.recovery=recovery;this.diagnosticInputTarget=diagnosticInputTarget;paused=startPaused;targets=new(settings);
        thread=new(Run){IsBackground=true,Name="ZoomAnywhere input"};thread.SetApartmentState(ApartmentState.STA);thread.Start();
        if(!ready.Wait(15000)){Dispose();throw new InvalidOperationException("Input service did not start in time.");}
        if(startupError is not null){Dispose();throw new InvalidOperationException("Input service could not start.",startupError);}
    }
    private void Run()
    {
        try
        {
            window=new(this);CreateSession();regions=new(settings);
            mouseCallback=MouseHook;keyCallback=KeyHook;
            foregroundCallback=(_,_,_,_,_,_,_)=>{Cancel(true);targets.Invalidate();Publish();};
            destroyCallback=(_,_,hwnd,obj,child,_,_)=>{if(obj==0 && child==0)regions.RemoveWindow(hwnd);};
            var module=NativeMethods.GetModuleHandle(null);
            mouseHook=NativeMethods.SetWindowsHookEx(14,mouseCallback,module,0);keyHook=NativeMethods.SetWindowsHookEx(13,keyCallback,module,0);
            foregroundHook=NativeMethods.SetWinEventHook(3,3,0,foregroundCallback,0,0,2);destroyHook=NativeMethods.SetWinEventHook(0x8001,0x8001,0,destroyCallback,0,0,2);
            if(mouseHook==0 || keyHook==0 || foregroundHook==0 || destroyHook==0)throw new InvalidOperationException("Windows input observation could not start.");
            hotkey=NativeMethods.RegisterHotKey(window.Handle,hotkeyId,(uint)settings.Pause.Modifiers|0x4000,(uint)settings.Pause.Key);
            if(!hotkey){paused=true;pauseReason="Pause shortcut is used by another app. Choose another in Shortcuts.";}
            using var timer=new System.Windows.Forms.Timer{Interval=16};timer.Tick+=(_,_)=>Tick();timer.Start();Publish();ready.Set();Application.Run();
        }
        catch(Exception ex){startupError=ex;paused=true;pauseReason=ex.Message;Publish();ready.Set();}
        finally
        {
            if(mouseHook!=0)NativeMethods.UnhookWindowsHookEx(mouseHook);if(keyHook!=0)NativeMethods.UnhookWindowsHookEx(keyHook);
            if(foregroundHook!=0)NativeMethods.UnhookWinEvent(foregroundHook);if(destroyHook!=0)NativeMethods.UnhookWinEvent(destroyHook);
            if(window is not null && hotkey)NativeMethods.UnregisterHotKey(window.Handle,hotkeyId);
            regions?.Dispose();session?.Dispose();window?.Dispose();
        }
    }
    private void CreateSession(){native=new();session=new(native,new(NativeMethods.GetSystemMetrics(76),NativeMethods.GetSystemMetrics(77),NativeMethods.GetSystemMetrics(78),NativeMethods.GetSystemMetrics(79)),settings.MaximumZoom);session.OwnershipChanged+=recovery.Publish;}
    private static bool Down(int key)=>(NativeMethods.GetAsyncKeyState(key)&0x8000)!=0;
    private static bool AnyButton()=>Down(1)||Down(2)||Down(4)||Down(5)||Down(6);
    private bool KeyDownNow(int key,int changed=-1,bool down=false)=>key==changed?down:pressed.Contains(key)||Down(key);
    private ShortcutModifiers Modifiers(int changed=-1,bool down=false)
    {
        var m=ShortcutModifiers.None;
        if(KeyDownNow(162,changed,down)||KeyDownNow(163,changed,down)||(changed==17&&down))m|=ShortcutModifiers.Control;
        if(KeyDownNow(164,changed,down)||KeyDownNow(165,changed,down)||(changed==18&&down))m|=ShortcutModifiers.Alt;
        if(KeyDownNow(160,changed,down)||KeyDownNow(161,changed,down)||(changed==16&&down))m|=ShortcutModifiers.Shift;
        if(KeyDownNow(91,changed,down)||KeyDownNow(92,changed,down))m|=ShortcutModifiers.Windows;
        return m;
    }
    private bool Held()=>pressed.Contains(settings.Activation.Key)&&(Modifiers()&settings.Activation.Modifiers)==settings.Activation.Modifiers;
    private bool Eligible(NativeMethods.Point? point=null)=>!paused&&!recording&&hotkey&&recovery.IsAlive&&displayNeutral&&!targets.OtherMagnifierRunning&&targets.FreshEligibility(point).Allowed;
    private void Cancel(bool releaseWheel=false){hold.Cancel();if(releaseWheel)shapeWheel.Release();session?.Reset();regions?.Stop();}
    private bool OriginalShapeContext(NativeMethods.Point point)
    {
        var front=ProcessIdentity.Root(NativeMethods.GetForegroundWindow());var hit=ProcessIdentity.PointerWindow(point);var pid=ProcessIdentity.ProcessId(hit);
        return front==acceptedRoot && front!=0 && ProcessIdentity.ProcessId(front)==acceptedSourcePid && ProcessIdentity.Root(hit)==front &&
            (pid==acceptedSourcePid || pid==acceptedPointerPid || targets.FreshEligibility(point).Allowed);
    }
    private void Note(string operation)
    {
        if(diagnosticInputTarget is null)return;
        var state=regions?.Status;
        var front=ProcessIdentity.Root(NativeMethods.GetForegroundWindow());var hit=ProcessIdentity.PointerWindow();
        trace.Enqueue($"{Environment.TickCount64} {operation}; mode={settings.Mode}; hold={hold.Active}; wheelLease={shapeWheel.Owned}; chord={Held()}; front={front}; hit={hit}; hitRoot={ProcessIdentity.Root(hit)}; accepted={acceptedRoot}; target={state?.Target?.Label??"none"}; bounds={state?.Target?.Shape.Bounds}; points={state?.Target?.Shape.Points.Length??0}; scale={state?.Scale:0.00}; source={state?.Source}; status={state?.Message}");
        while(trace.Count>128)trace.TryDequeue(out _);
    }
    internal bool ProbeEligibility(){var value=false;Schedule(()=>value=Eligible(),true);return value;}
    internal ZoomTransform ProbeDesktopTransform(){var value=ZoomTransform.Identity;Schedule(()=>value=native.Read(),true);return value;}
    private nint KeyHook(int code,nint message,nint data)
    {
        if(code<0)return NativeMethods.CallNextHookEx(keyHook,code,message,data);
        try
        {
            var raw=Marshal.PtrToStructure<NativeMethods.KeyData>(data);var key=(int)raw.Key;var down=(int)message is 0x100 or 0x104;
            ReconcileRegionHold();
            if(down)pressed.Add(key);else pressed.Remove(key);
            if(!down && (key==settings.Activation.Key || (Modifiers(key,false)&settings.Activation.Modifiers)!=settings.Activation.Modifiers))shapeWheel.Release();
            if(!down && hold.Active && (key==settings.Activation.Key || (Modifiers(key,false)&settings.Activation.Modifiers)!=settings.Activation.Modifiers))Cancel();
            if(!down && key==settings.Activation.Key)hold.Release();
            if(gate.HasConsumedKey(key)){gate.Key(key,down,false);return 1;}
            if(!recording && down && ((raw.Flags&0x10)==0 || diagnosticInputTarget?.Invoke(ProcessIdentity.Root(NativeMethods.GetForegroundWindow()))==true) && !gate.HasForwardedKey(key))
            {
                var modifiers=Modifiers(key,true);
                if(key==settings.Draw.Key && modifiers==settings.Draw.Modifiers && Eligible() && !AnyButton() && Probe(settings.Draw) is null)
                {gate.ConsumeKeyDown(key);Cancel();regions!.Begin(ProcessIdentity.Root(NativeMethods.GetForegroundWindow()),true);return 1;}
                if(regions?.Status.Drawing==true)
                {
                    if(key is 0x52 or 0x46 or 27){gate.ConsumeKeyDown(key);if(key==27)Cancel();else regions.DrawMode(key==0x46);return 1;}
                    if(!IsModifier(key))Cancel();
                }
                if(key==settings.Activation.Key && modifiers==settings.Activation.Modifiers)
                {
                    var allowed=Eligible()&&!AnyButton()&&(settings.Mode==ZoomMode.Screen||regions?.Status.Available==true)&&Probe(settings.Activation) is null;
                    if(hold.Press(allowed))
                    {
                        gate.ConsumeKeyDown(key);
                        if(settings.Mode==ZoomMode.AutoRegion)
                        {acceptedRoot=ProcessIdentity.Root(NativeMethods.GetForegroundWindow());acceptedSourcePid=ProcessIdentity.ProcessId(acceptedRoot);acceptedPointerPid=ProcessIdentity.ProcessId(ProcessIdentity.PointerWindow());shapeWheel.Accept();regionRequest=regions!.Begin(acceptedRoot);}
                        Note("activation-accepted");Publish();return 1;
                    }
                    Note("activation-rejected");
                }
                if(hold.Active && key==9 && settings.Mode==ZoomMode.AutoRegion && regions?.Status.Locked!=true)
                {gate.ConsumeKeyDown(key);regions!.Cycle(modifiers.HasFlag(ShortcutModifiers.Shift));return 1;}
            }
            var owned=hold.Active || session?.IsZoomed==true || regions?.Status.Drawing==true;
            var decision=gate.Key(key,down,owned,()=>{Cancel();return session?.IsZoomed!=true;});
            CheckError();if(decision.Consume)return 1;
        }
        catch(Exception ex){Fail(ex.Message);}
        return NativeMethods.CallNextHookEx(keyHook,code,message,data);
    }
    private nint MouseHook(int code,nint message,nint data)
    {
        if(code<0)return NativeMethods.CallNextHookEx(mouseHook,code,message,data);
        try
        {
            var mouse=Marshal.PtrToStructure<NativeMethods.MouseData>(data);var msg=(int)message;var p=new PointD(mouse.Point.X,mouse.Point.Y);
            ReconcileRegionHold();
            var drawing=regions?.Status.Drawing==true;
            if(msg==0x200 && drawing){regions!.DrawMove(p);return NativeMethods.CallNextHookEx(mouseHook,code,message,data);}
            if(msg is 0x20A or 0x20E)
            {
                if(drawing)return 1;
                if(settings.Mode==ZoomMode.AutoRegion && shapeWheel.Owned)
                {
                    if(!shapeWheel.Consume(Held(),OriginalShapeContext(mouse.Point)))
                    {Cancel(true);Note("shape-context-lost-in-hook");}
                    else
                    {
                        if(hold.Active)
                        {
                            if(msg==0x20E || paused || recording || !recovery.IsAlive || !displayNeutral || targets.OtherMagnifierRunning)Cancel();
                            else regions!.Wheel(unchecked((short)(mouse.Data>>16)),p);
                        }
                        Note("shape-wheel-consumed");return 1;
                    }
                }
                if(hold.Active)
                {
                    if(msg==0x20E || !Eligible(mouse.Point)){Cancel();return 1;}
                    var delta=unchecked((short)(mouse.Data>>16));
                    if(settings.Mode==ZoomMode.Screen)session.Wheel(delta,ZoomMath.ToDestination(session.Current,p));else regions!.Wheel(delta,p);
                    CheckError();return 1;
                }
                if(session.IsZoomed){Cancel();return 1;}
                Note("wheel-passed-through");
            }
            if(msg is 0x201 or 0x202 or 0x204 or 0x205 or 0x207 or 0x208 or 0x20B or 0x20C)
            {
                var button=msg is 0x201 or 0x202?1:msg is 0x204 or 0x205?2:msg is 0x207 or 0x208?3:(int)(mouse.Data>>16)+3;
                var down=msg is 0x201 or 0x204 or 0x207 or 0x20B;
                if(!down && hudButtons.Remove(button))return NativeMethods.CallNextHookEx(mouseHook,code,message,data);
                var hud=regions?.HudHandle??0;
                if(drawing && hud!=0 && !gate.HasConsumedButton(button) && ProcessIdentity.Root(NativeMethods.WindowFromPoint(mouse.Point))==hud)
                {if(down)hudButtons.Add(button);return NativeMethods.CallNextHookEx(mouseHook,code,message,data);}
                var owned=hold.Active||session.IsZoomed||drawing;
                var decision=gate.Button(button,down,owned);
                if(drawing){if(button==1)regions!.DrawButton(down,p);else if(down)Cancel();return 1;}
                if(decision.Reset)Cancel();if(decision.Consume)return 1;
            }
        }
        catch(Exception ex){Fail(ex.Message);}
        return NativeMethods.CallNextHookEx(mouseHook,code,message,data);
    }
    private static bool IsModifier(int key)=>key is 16 or 17 or 18 or 91 or 92 or >=160 and <=165;
    private void Tick()
    {
        try
        {
            if(!recovery.IsAlive){Fail("Recovery helper stopped. Restart ZoomAnywhere.");return;}
            if(shapeWheel.Owned && (!Held() || !NativeMethods.GetPhysicalCursorPos(out var pointer) || !OriginalShapeContext(pointer)))
            {Cancel(true);Note("shape-context-lost-in-timer");}
            ReconcileRegionHold();
            displayNeutral=session.IsZoomed||native.Read().IsIdentity;
            if(hold.Active && (!Held()||!Eligible()))Cancel();
            if(session.IsZoomed)
            {
                if(paused||!targets.FreshEligibility().Allowed)session.Reset();
                else if(NativeMethods.GetPhysicalCursorPos(out var p))
                {var dest=ZoomMath.ToDestination(session.Current,new(p.X,p.Y));var monitor=Screen.FromPoint(new((int)dest.X,(int)dest.Y)).Bounds;session.Pan(new(p.X,p.Y),new(monitor.X,monitor.Y,monitor.Width,monitor.Height));}
                session.CheckOwnership();
            }
            CheckError();Publish();
        }
        catch(Exception ex){Fail(ex.Message);}
    }
    private void CheckError(){if(session?.Error is {} error){paused=true;pauseReason=error;Cancel();}}
    private void ReconcileRegionHold()
    {if(settings.Mode==ZoomMode.AutoRegion && regions?.Status is {} state)hold.ObserveSession(regionRequest,state.RequestId,state.Active);}
    private void Fail(string error){paused=true;pauseReason=error;Cancel();Publish();}
    private void Publish()
    {
        var r=regions?.Status;var zoomed=session?.IsZoomed==true || r?.Active==true;
        var text=recording?"Recording shortcut…":paused?pauseReason??"Paused":zoomed?(session?.IsZoomed==true?$"Screen · {session.Current.Scale:0.0}×":r!.Message):
            !displayNeutral||targets.OtherMagnifierRunning?"Close the other magnifier before zooming":settings.ApprovedApps.Length==0?"Approve an app to begin":r is {Available:false}?r.Message:targets.Snapshot.Eligibility.Reason;
        Volatile.Write(ref status,new(paused,zoomed,session?.IsZoomed==true?session.Current.Scale:r?.Scale??1,text,hotkey));
    }
    internal void Reset()=>Schedule(()=>{Cancel(true);CheckError();Publish();},true);
    internal void TogglePause()=>Schedule(Toggle);
    private void Toggle(){Cancel(true);if(!hotkey||!recovery.IsAlive){paused=true;Publish();return;}if(paused&&!session.TryResume()){pauseReason=session.Error;Publish();return;}paused=!paused;pauseReason=null;CheckError();Publish();}
    private string? Probe(ShortcutBinding binding)
    {
        if(hotkey && binding==settings.Pause)return null;
        if(!NativeMethods.RegisterHotKey(window!.Handle,900,(uint)binding.Modifiers|0x4000,(uint)binding.Key))return "That shortcut is registered by another app.";
        NativeMethods.UnregisterHotKey(window.Handle,900);return null;
    }
    internal string? CheckBinding(ShortcutBinding binding)
    {string? result=null;Schedule(()=>{try{binding.Validate();result=Probe(binding);}catch(ArgumentException ex){result=ex.Message;}},true);return result;}
    private void ReservePause(ShortcutBinding next,bool force=false)
    {
        if(recording&&!force)return;if(hotkey && next==settings.Pause)return;
        var nextId=hotkeyId==1?2:1;
        if(!NativeMethods.RegisterHotKey(window!.Handle,nextId,(uint)next.Modifiers|0x4000,(uint)next.Key))throw new InvalidOperationException("Pause shortcut is used by another app.");
        if(hotkey)NativeMethods.UnregisterHotKey(window.Handle,hotkeyId);hotkeyId=nextId;hotkey=true;
    }
    internal void SetRecording(bool value)=>Schedule(()=>
    {
        Cancel(true);recording=value;
        if(value){if(hotkey)NativeMethods.UnregisterHotKey(window!.Handle,hotkeyId);hotkey=false;}
        else ReservePause(settings.Pause);
        Publish();
    },true);
    internal void UpdateSettings(AppSettings next)=>Schedule(()=>
    {
        next.Validate();Cancel(true);if(session.IsZoomed)throw new InvalidOperationException("Display could not reset; restart before changing settings.");
        foreach(var binding in new[]{next.Activation,next.Draw,next.Pause})if(Probe(binding) is {} conflict)throw new ArgumentException(conflict);
        ReservePause(next.Pause,true);session.Dispose();settings=next;targets.Update(next);CreateSession();regions!.Update(next);Publish();
    },true);
    internal void ResetForSystemChange(bool displayChanged=false)=>Schedule(()=>
    {Cancel(true);targets.Invalidate();if(!displayChanged){pressed.Clear();hold.Release();gate.Clear();}if(!session.IsZoomed){session.Dispose();CreateSession();}CheckError();Publish();});
    private void Schedule(Action action,bool wait=false)
    {
        if(disposed||window is null)return;
        var completion=wait?new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously):null;
        actions.Enqueue(()=>{try{action();completion?.TrySetResult();}catch(Exception ex){Fail(ex.Message);completion?.TrySetException(ex);}});
        NativeMethods.PostMessage(window.Handle,0x8001,0,0);
        if(wait)completion!.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
    }
    public void Dispose()
    {if(disposed)return;if(thread.IsAlive && window is not null){Schedule(()=>{Cancel();Application.ExitThread();});thread.Join(7000);}disposed=true;targets.Dispose();ready.Dispose();}
    private sealed class InputWindow : NativeWindow,IDisposable
    {
        private readonly InputService owner;
        internal InputWindow(InputService owner){this.owner=owner;CreateHandle(new CreateParams{Caption="ZoomAnywhere input"});}
        protected override void WndProc(ref Message m)
        {if(m.Msg==0x8001){while(owner.actions.TryDequeue(out var action))action();}else if(m.Msg==0x312)owner.Toggle();else if(m.Msg==0x7E)owner.ResetForSystemChange(true);else if(m.Msg==0x218)owner.ResetForSystemChange();base.WndProc(ref m);}
        public void Dispose()=>DestroyHandle();
    }
}
