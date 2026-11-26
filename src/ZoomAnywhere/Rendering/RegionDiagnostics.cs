using System.Diagnostics;
using System.Runtime.InteropServices;
using ZoomAnywhere.Capture;
using ZoomAnywhere.Core;
using ZoomAnywhere.Core.Regions;
using ZoomAnywhere.Native;

namespace ZoomAnywhere.Rendering;

internal static class RegionDiagnostics
{
    internal static string Probe(string report)
    {
        using var resolution=new TimerResolution();
        using var source=new AnimatedSourceHost();
        var geometry=WindowGeometry.Read(source.Handle);
        using var gpu=new GpuDevice();
        using var capture=new WindowCapture(gpu,source.Handle);
        using var renderer=new RegionRenderer(gpu);
        using var composed=new CaptureLease();
        var startX=geometry.ClientInFrame.X+100;var startY=geometry.ClientInFrame.Y+70;
        var shape=RegionShape.Freehand([new(startX,startY),new(startX+400,startY),new(startX+400,startY+80),new(startX+80,startY+80),new(startX+80,startY+280),new(startX,startY+280)]);
        var crop=RegionCrop.Zoom(shape.Bounds,shape.Bounds,2,new(startX+360,startY+20));
        var watch=Stopwatch.StartNew();byte[]? first=null,last=null;var frames=0;var width=0;long eventsTicks=0,renderTicks=0,readTicks=0;Task<nint>? hitProbe=null;var sourceHandle=source.Handle;
        void RenderLatest()
        {
            var step=Stopwatch.GetTimestamp();
            using var frame=capture.TakeFrame();
            if(frame is not null)
            {
                using var texture=GpuDevice.Texture(frame.Surface);
                step=Stopwatch.GetTimestamp();
                if(width==0) {width=(int)texture.Description.Width;first=gpu.ReadPixels(texture);watch.Restart();}
                if(watch.ElapsedMilliseconds>3200 && last is null) last=gpu.ReadPixels(texture);
                readTicks+=Stopwatch.GetTimestamp()-step;step=Stopwatch.GetTimestamp();
                renderer.Draw(texture,shape,crop,geometry.Origin,false);renderTicks+=Stopwatch.GetTimestamp()-step;frames++;
                composed.Value??=new WindowCapture(gpu,renderer.Handle);
                if(frames==1)
                {
                    hitProbe=Task.Factory.StartNew(()=>ProcessIdentity.Root(NativeMethods.WindowFromPoint(new(){X=(int)(geometry.Frame.X+startX+30),Y=(int)(geometry.Frame.Y+startY+30)})),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
                }
            }
        }
        using var signal=new FrameSignal(()=> {var step=Stopwatch.GetTimestamp();RenderLatest();eventsTicks+=Stopwatch.GetTimestamp()-step;});
        capture.FrameAvailable+=signal.Post;
        using var stopTimer=new System.Windows.Forms.Timer {Interval=10};
        stopTimer.Tick+=(_,_)=>{if(watch.ElapsedMilliseconds>=3500){stopTimer.Stop();Application.ExitThread();}};
        stopTimer.Start();signal.Post();Application.Run();stopTimer.Stop();capture.FrameAvailable-=signal.Post;
        if(first is null || last is null) throw new InvalidOperationException("No live capture frames arrived.");
        var output=renderer.ReadOutput();
        var outside=((260*400)+360)*4+3;var inside=(30*400+30)*4+3;
        if(output[outside]!=0 || output[inside]<250) throw new InvalidOperationException($"GPU shape mask failed: exterior alpha={output[outside]}, interior={output[inside]}.");
        var sampledNotch=(240*400+30)*4+3;
        if(output[sampledNotch]!=0)throw new InvalidOperationException("The freehand renderer revealed source pixels from the excluded notch.");
        using(var composedFrame=composed.Value?.TakeFrame())
        {
            if(composedFrame is null)throw new InvalidOperationException("Compositor output did not provide a verification frame.");
            using var texture=GpuDevice.Texture(composedFrame.Surface);var visible=gpu.ReadPixels(texture);
            var pixel=(30*(int)texture.Description.Width+30)*4;
            if(visible.Length<pixel+4 || Math.Abs(visible[pixel]-output[inside-3])>12 || Math.Abs(visible[pixel+1]-output[inside-2])>12 || Math.Abs(visible[pixel+2]-output[inside-1])>12)
                throw new InvalidOperationException("The composed layered overlay does not match its GPU output.");
        }
        var actualHit=hitProbe?.GetAwaiter().GetResult()??0;
        if(actualHit!=sourceHandle)throw new InvalidOperationException($"Cross-thread hit mismatch: hit={actualHit} pid={ProcessIdentity.ProcessId(actualHit)}, source={sourceHandle}, overlay={renderer.Handle}, overlayEnabled={NativeMethods.IsWindowEnabled(renderer.Handle)}, frame={geometry.Frame}.");
        var sample=((int)(startY+20)*width+(int)(startX+20))*4;
        if(!first.AsSpan(sample,4).SequenceEqual(last.AsSpan(sample,4))) throw new InvalidOperationException("Captured source changed under overlay: possible feedback.");
        watch.Stop();var measured=watch.Elapsed.TotalSeconds;var fps=frames/measured;
        var metrics=$"{fps:0.0}fps; received={capture.Received}, painted={source.Painted}, events={eventsTicks*1000d/Stopwatch.Frequency:0}ms, rendering={renderTicks*1000d/Stopwatch.Frequency:0}ms, readback={readTicks*1000d/Stopwatch.Frequency:0}ms";
        if(fps<30) throw new InvalidOperationException("Live renderer is too slow: "+metrics);
        SavePixels(output,400,280,report+".png");
        var circleFrame=capture.TakeFrame();var circleWait=Stopwatch.StartNew();
        while(circleFrame is null && circleWait.ElapsedMilliseconds<1000){Thread.Sleep(5);circleFrame=capture.TakeFrame();}
        using(circleFrame)
        {
            if(circleFrame is null)throw new InvalidOperationException("No circle verification frame.");
            using var texture=GpuDevice.Texture(circleFrame.Surface);
            var circle=RegionShape.Freehand(Enumerable.Range(0,96).Select(i=>{var a=i*Math.PI/48;return new PointD(startX+100+100*Math.Cos(a),startY+100+100*Math.Sin(a));}));
            renderer.CaptureNextOutputForProbe=true;
            renderer.Draw(texture,circle,RegionCrop.Zoom(circle.Bounds,circle.Bounds,2,new(startX+100,startY+100)),geometry.Origin,false);
            var circular=renderer.ReadOutput();var corner=(3*200+3)*4+3;var center=(100*200+100)*4+3;
            SavePixels(circular,200,200,report+".circle.png");
            if(circular[corner]!=0 || circular[center]<250)throw new InvalidOperationException($"Circle output invalid: corner alpha={circular[corner]}, center alpha={circular[center]}, bytes={circular.Length}, bounds={circle.Bounds}.");
        }
        renderer.Hide();
        return $"PASS live WGC, exact concave and circle masks (exterior alpha=0), composed output, cross-thread hit testing, source independence and cleanup; {frames} frames / {measured:0.00}s = {fps:0.0} fps; source {width}×{first.Length/(width*4)}.";
    }

    internal static void SavePixels(byte[] bytes,int width,int height,string path)
    {
        using var bitmap=new Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var data=bitmap.LockBits(new(0,0,width,height),System.Drawing.Imaging.ImageLockMode.WriteOnly,bitmap.PixelFormat);
        try {for(var row=0;row<height;row++)Marshal.Copy(bytes,row*width*4,data.Scan0+row*data.Stride,width*4);}
        finally {bitmap.UnlockBits(data);}
        bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png);
    }

    private sealed class AnimatedSource : Form
    {
        private readonly System.Windows.Forms.Timer timer=new() {Interval=8};private int frame;
        internal int Painted {get;private set;}
        internal AnimatedSource()
        {
            Text="ZoomAnywhere rendering check";ClientSize=new(1920,1080);FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;DoubleBuffered=true;ShowInTaskbar=false;TopMost=true;
            timer.Tick+=(_,_)=>{frame++;Invalidate();};timer.Start();
        }
        protected override bool ShowWithoutActivation=>true;
        protected override void OnPaint(PaintEventArgs e)
        {
            Painted++;
            for(var x=0;x<ClientSize.Width;x+=40)
            {using var brush=new SolidBrush(Color.FromArgb(Math.Min(255,30+x/5),80,145));e.Graphics.FillRectangle(brush,x,0,40,ClientSize.Height);}
            using var moving=new SolidBrush(Color.LimeGreen);e.Graphics.FillRectangle(moving,(frame*9)%700,ClientSize.Height-45,70,30);
        }
        protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
    }
    private sealed class AnimatedSourceHost : IDisposable
    {
        private readonly Thread thread;
        private readonly ManualResetEventSlim ready=new();
        private AnimatedSource? form;
        private Exception? failure;
        internal nint Handle {get;private set;}
        internal int Painted=>form?.Painted??0;
        internal AnimatedSourceHost()
        {
            thread=new(()=>
            {
                try
                {
                    using var window=new AnimatedSource();form=window;window.Show();Handle=window.Handle;
                    NativeMethods.SetWindowPos(Handle,-1,0,0,1920,1080,0x50);ready.Set();Application.Run(window);
                }
                catch(Exception ex){failure=ex;ready.Set();}
            }){IsBackground=true,Name="ZoomAnywhere animated fixture"};thread.SetApartmentState(ApartmentState.STA);thread.Start();
            if(!ready.Wait(5000))throw new TimeoutException("Animated fixture did not start.");
            if(failure is not null)throw new InvalidOperationException("Animated fixture failed.",failure);
        }
        public void Dispose(){if(Handle!=0)NativeMethods.PostMessage(Handle,0x10,0,0);thread.Join(3000);ready.Dispose();}
    }
    private sealed class FrameSignal : NativeWindow,IDisposable
    {
        private readonly Action render;
        internal FrameSignal(Action render){this.render=render;CreateHandle(new CreateParams {Parent=-3});}
        internal void Post(){if(Handle!=0)NativeMethods.PostMessage(Handle,0x8005,0,0);}
        protected override void WndProc(ref Message m){if(m.Msg==0x8005)render();base.WndProc(ref m);}
        public void Dispose()=>DestroyHandle();
    }
    private sealed class CaptureLease : IDisposable
    {internal WindowCapture? Value;public void Dispose()=>Value?.Dispose();}
    private sealed class TimerResolution : IDisposable
    {
        internal TimerResolution()=>timeBeginPeriod(1);
        public void Dispose()=>timeEndPeriod(1);
        [DllImport("winmm.dll")]private static extern uint timeBeginPeriod(uint period);
        [DllImport("winmm.dll")]private static extern uint timeEndPeriod(uint period);
    }
}
