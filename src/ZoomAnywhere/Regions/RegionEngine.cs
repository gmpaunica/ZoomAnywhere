using System.Collections.Concurrent;
using System.Diagnostics;
using Vortice.Direct3D11;
using Windows.Graphics.Capture;
using ZoomAnywhere.Capture;
using ZoomAnywhere.Core;
using ZoomAnywhere.Core.Regions;
using ZoomAnywhere.Detection;
using ZoomAnywhere.Native;
using ZoomAnywhere.Rendering;

namespace ZoomAnywhere.Regions;

internal sealed record RegionEngineStatus(bool Active,bool Drawing,bool Locked,double Scale,string Message,bool Available=true,long RequestId=0,RegionCandidate? Target=null,nint Source=0);

internal sealed class RegionEngine : IDisposable
{
    private readonly Thread thread;
    private readonly ManualResetEventSlim ready=new();
    private readonly ConcurrentQueue<Action> commands=new();
    private readonly ConcurrentQueue<PointD> drawnPoints=new();
    private readonly RegionSession session=new();
    private readonly ShapeCache shapes=new();
    private readonly ShapeDetector detector=new();
    private readonly Func<nint>? foreground;
    private readonly Func<PointD>? pointerProvider;
    private AppSettings settings;
    private EngineWindow? window;
    private GpuDevice? gpu;
    private IRegionRenderer? renderer;
    private RegionHud? hud;
    private WindowCapture? capture;
    private Direct3D11CaptureFrame? latest;
    private WindowGuard? guard;
    private IReadOnlyList<RegionCandidate> detected=[];
    private Task<IReadOnlyList<RegionCandidate>>? detection;
    private readonly Stopwatch detectionClock=Stopwatch.StartNew(),safetyClock=Stopwatch.StartNew(),captureClock=new();
    private long generation,frameId;
    private long requested,activeRequest;
    private bool drawing,dragging,freehand,disposed;
    private readonly List<PointD> path=[];
    private PointD drawStart;
    private RegionShape? drawingShape;
    private RegionEngineStatus status=new(false,false,false,1,"Ready");
    internal RegionEngineStatus Status=>Volatile.Read(ref status);
    internal nint HudHandle=>hud is {IsHandleCreated:true}?hud.Handle:0;

    internal RegionEngine(AppSettings settings,Func<nint>? foreground=null,Func<PointD>? pointerProvider=null)
    {
        this.settings=settings;this.foreground=foreground;this.pointerProvider=pointerProvider;thread=new(Run) {IsBackground=true,Name="ZoomAnywhere regions"};thread.SetApartmentState(ApartmentState.STA);thread.Start();
        if(!ready.Wait(10000))throw new InvalidOperationException("Region renderer did not start.");
    }
    private void Run()
    {
        try
        {
            window=new EngineWindow(this);
            try{gpu=new();renderer=new RegionRenderer(gpu);hud=new();hud.ModeChanged+=v=>{freehand=v;path.Clear();dragging=false;drawingShape=null;};hud.Cleared+=()=>{if(guard is not null)shapes.RemoveWindow(guard.Token.Handle);StopCore("Selection cleared");};hud.Cancelled+=()=>StopCore("Drawing cancelled");}
            catch(Exception ex){Publish("Region capture unavailable: "+ex.Message,false);}
            using var timer=new System.Windows.Forms.Timer {Interval=16};timer.Tick+=(_,_)=>Protect(Tick);timer.Start();ready.Set();Application.Run();
        }
        catch(Exception ex){Publish(ex.Message,false);ready.Set();}
        finally{StopCore("Stopped");hud?.Dispose();renderer?.Dispose();gpu?.Dispose();window?.Dispose();}
    }
    internal long Begin(nint source,bool draw=false)
    {
        var request=Interlocked.Increment(ref requested);Post(()=>
        {
        StopCore("Ready");activeRequest=request;if(gpu is null || renderer is null)throw new NotSupportedException("Window capture is unavailable. Select Screen mode to use desktop magnification.");
        guard=new(source,settings,foreground);if(!guard.Refresh())throw new InvalidOperationException("Focus the approved source app first.");
        capture=new(gpu,source);capture.FrameAvailable+=FrameReady;captureClock.Restart();
        drawing=draw;dragging=false;drawingShape=null;path.Clear();session.Begin();detected=[];generation++;Publish(draw?"Draw an area · R rectangle · F freehand":"Finding regions…");Render();
        });return request;
    }
    internal void Stop()=>Post(()=>StopCore("Ready"));
    internal void Update(AppSettings value)=>Post(()=>{StopCore("Ready");settings=value;});
    internal void RemoveWindow(nint hwnd)=>Post(()=>{shapes.RemoveWindow(hwnd);if(guard?.Token.Handle==hwnd)StopCore("Window closed");});
    internal void Wheel(int delta,PointD screen)=>Post(()=>
    {
        if(guard is null || drawing)return;
        if(!session.Locked)
        {
            Render();if(guard is null)return;
            UpdateCandidates(ToFrame(screen));
        }
        session.Wheel(delta,ToFrame(screen),settings.MaximumZoom);Render();
    });
    internal void Cycle(bool reverse)=>Post(()=>{session.Cycle(reverse);Render();});
    internal void DrawMode(bool value)=>Post(()=>{freehand=value;dragging=false;path.Clear();drawingShape=null;});
    internal void DrawMove(PointD screen){if(Status.Drawing && drawnPoints.Count<4096){drawnPoints.Enqueue(screen);FrameReady();}}
    internal void DrawButton(bool down,PointD screen)=>Post(()=>
    {
        if(!drawing || guard is null)return;
        var point=Clamp(ToFrame(screen));
        if(down){dragging=true;drawStart=point;path.Clear();path.Add(point);drawingShape=null;}
        else if(dragging)
        {
            DrainPoints();AddPoint(point);dragging=false;
            if(drawingShape is not null && guard.Allows(drawingShape))
            {
                var logical=drawingShape.Translate(new(-guard.Geometry.ClientInFrame.X,-guard.Geometry.ClientInFrame.Y)).Scale(96d/guard.Geometry.Dpi);
                shapes.Store(guard.Token,logical,guard.LogicalWidth,guard.LogicalHeight);StopCore("Custom region saved");
            }
            else {drawingShape=null;path.Clear();Publish("Draw a larger area inside the approved window");}
        }
        Render();
    });

    private void Tick()
    {
        if(guard is null)return;
        DrainPoints();
        if(capture?.Closed==true){StopCore("Source capture ended");return;}
        if(InspectionSafety.CaptureExpired(latest is not null,captureClock.Elapsed)){StopCore("This window did not provide capture frames");return;}
        if(gpu?.Device.DeviceRemovedReason.Failure==true){StopCore("Graphics device lost; restart ZoomAnywhere");Publish("Graphics device lost; restart ZoomAnywhere",false);return;}
        if(!TryPointer(out var mouse))return;
        var p=ToFrame(mouse);
        if(!drawing)
        {
            if(!guard.Geometry.ClientInFrame.Contains(p)){StopCore("Pointer left the source window");return;}
            if(!session.Locked)UpdateCandidates(p);else session.Pan(p);
        }
        Render();
    }

    private void UpdateCandidates(PointD pointer)
    {
        if(guard is null)return;
        var values=detected.Where(c=>guard.Allows(c.Shape)).ToList();
        if(shapes.TryGet(guard.Token,guard.LogicalWidth,guard.LogicalHeight,out var saved) && saved is not null)
        {
            var mapped=saved.Scale(guard.Geometry.Dpi/96d).Translate(new(guard.Geometry.ClientInFrame.X,guard.Geometry.ClientInFrame.Y));
            if(guard.Allows(mapped))values.Insert(0,new(mapped,1,"Custom region",false,true));
        }
        session.Update(values,pointer);
    }

    private void Render()
    {
        if(capture is null || gpu is null || renderer is null || guard is null)return;
        var before=guard.Geometry;
        if(!guard.Refresh()){StopCore("Source app changed");return;}
        if(latest is not null && guard.ChildCoverageChanged){StopCore("Embedded app coverage changed; select the area again");return;}
        if(Math.Abs(before.Frame.Width-guard.Geometry.Frame.Width)>1 || Math.Abs(before.Frame.Height-guard.Geometry.Frame.Height)>1)
        {shapes.TryGet(guard.Token,guard.LogicalWidth,guard.LogicalHeight,out _);StopCore("Window resized; select the area again");return;}
        var incoming=capture.TakeFrame();
        if(incoming is not null){latest?.Dispose();latest=incoming;frameId++;captureClock.Restart();}
        if(latest is null){Publish(drawing?"Draw an area":"Finding regions…");return;}
        if(latest.ContentSize.Width<1 || latest.ContentSize.Height<1)return;
        using var texture=GpuDevice.Texture(latest.Surface);
        if(!InspectionSafety.FrameMatches(guard.Geometry.Frame,latest.ContentSize.Width,latest.ContentSize.Height,(int)texture.Description.Width,(int)texture.Description.Height)){StopCore("Window capture dimensions changed");return;}
        if(!drawing && !session.Locked && detection is null && detectionClock.ElapsedMilliseconds>=100)
        {
            detectionClock.Restart();var pixels=gpu.ReadPixels(texture);var epoch=generation;
            var frame=new DetectionFrame(pixels,(int)texture.Description.Width,(int)texture.Description.Height,frameId,guard.Geometry.ClientInFrame);
            detection=Task.Run(()=>detector.Detect(frame));
            _=detection.ContinueWith(task=>Post(()=>
            {
                if(epoch!=generation)return;
                detection=null;
                if(task.IsCompletedSuccessfully)detected=task.Result;
                else{StopCore("Region detection failed; restart ZoomAnywhere");return;}
                if(TryPointer(out var p))UpdateCandidates(ToFrame(p));Render();
            }),TaskScheduler.Default);
        }
        var selected=drawing?(drawingShape??RegionShape.Rectangle(guard.Geometry.ClientInFrame)):session.Selected?.Shape;
        if(selected is null){renderer.Hide();ShowHud("No shape selected · Point at a boundary or draw an area",false);Publish("No shape selected");return;}
        if(!InspectionSafety.Allows(selected,session.Crop,guard.Geometry.ClientInFrame,drawing || session.Scale<=1.0001,guard.Allows)){if(drawing){renderer.Hide();Publish("That area includes another app");}else StopCore("Region or sampled source includes another app");return;}
        renderer.Draw(texture,selected,drawing?selected.Bounds:session.Crop,guard.Geometry.Origin,drawing || session.Scale<=1.0001);
        if(drawing)ShowHud(freehand?"Freehand":"Rectangle",true);
        else if(session.Scale<=1.0001)ShowHud($"{session.Selected!.Label} · Scroll to zoom · Tab: change area",false);
        else hud?.Hide();
        Publish(drawing?"Drawing custom region":session.Selected is null?"Finding regions…":$"{session.Selected.Label} · {session.Scale:0.0}×");
    }

    private void ShowHud(string text,bool draw)
    {
        if(guard is null || hud is null)return;
        var client=guard.Geometry.Client;
        var location=new Point((int)client.X+12,(int)client.Y+10);
        if(!draw)
        {
            if(session.Selected is {} selected)location=new((int)(guard.Geometry.Frame.X+selected.Shape.Bounds.X),(int)(guard.Geometry.Frame.Y+selected.Shape.Bounds.Bottom+10));
            else if(TryPointer(out var p))location=new((int)p.X+18,(int)p.Y+24);
        }
        hud.Present(text,location,draw,settings.Theme);
    }
    private PointD ToFrame(PointD screen)=>new(screen.X-guard!.Geometry.Frame.X,screen.Y-guard.Geometry.Frame.Y);
    private bool TryPointer(out PointD point)
    {
        if(pointerProvider is not null){point=pointerProvider();return true;}
        if(NativeMethods.GetPhysicalCursorPos(out var native)){point=new(native.X,native.Y);return true;}
        point=default;return false;
    }
    private PointD Clamp(PointD p){var b=guard!.Geometry.ClientInFrame;return new(Math.Clamp(p.X,b.X,b.Right),Math.Clamp(p.Y,b.Y,b.Bottom));}
    private void DrainPoints(){while(drawnPoints.TryDequeue(out var p))if(drawing && dragging)AddPoint(Clamp(ToFrame(p)));}
    private void AddPoint(PointD p)
    {
        if(path.Count>0 && Math.Abs(path[^1].X-p.X)+Math.Abs(path[^1].Y-p.Y)<2)return;
        if(path.Count<4096)path.Add(p);
        try
        {
            drawingShape=freehand?RegionShape.Freehand(path):RegionShape.Rectangle(new(Math.Min(drawStart.X,p.X),Math.Min(drawStart.Y,p.Y),Math.Abs(p.X-drawStart.X),Math.Abs(p.Y-drawStart.Y)));
        }
        catch(ArgumentException){drawingShape=null;}
    }
    private void StopCore(string message)
    {
        generation++;session.End();drawing=false;dragging=false;path.Clear();drawingShape=null;detected=[];detection=null;
        renderer?.Hide();hud?.Hide();latest?.Dispose();latest=null;
        if(capture is not null){capture.FrameAvailable-=FrameReady;capture.Dispose();capture=null;}guard=null;
        while(drawnPoints.TryDequeue(out _)){}Publish(message);
    }
    private void Publish(string message,bool available=true)=>Volatile.Write(ref status,new(session.Active,drawing,session.Locked,session.Scale,message,available&&gpu is not null&&renderer is not null,activeRequest,session.Selected,guard?.Token.Handle??0));
    private void Protect(Action action){try{action();}catch(Exception ex){StopCore(ex.Message);}}
    private void FrameReady(){if(window?.Handle is { } h && h!=0)NativeMethods.PostMessage(h,0x8008,0,0);}
    private void Post(Action action)
    {if(disposed)return;commands.Enqueue(action);if(window?.Handle is { } h && h!=0)NativeMethods.PostMessage(h,0x8007,0,0);}
    public void Dispose()
    {
        if(disposed)return;Post(()=>{StopCore("Stopped");Application.ExitThread();});thread.Join(5000);disposed=true;ready.Dispose();
    }
    private sealed class EngineWindow : NativeWindow,IDisposable
    {
        private readonly RegionEngine engine;
        internal EngineWindow(RegionEngine engine){this.engine=engine;CreateHandle(new CreateParams {Parent=-3});}
        protected override void WndProc(ref Message m)
        {if(m.Msg==0x8007)while(engine.commands.TryDequeue(out var action))engine.Protect(action);else if(m.Msg==0x8008)engine.Protect(engine.Render);base.WndProc(ref m);}
        public void Dispose()=>DestroyHandle();
    }
}
