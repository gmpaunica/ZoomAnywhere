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
        using var source=new AnimatedSource();source.Show();
        NativeMethods.SetWindowPos(source.Handle,-1,0,0,1920,1080,0x50);Application.DoEvents();
        var geometry=WindowGeometry.Read(source.Handle);
        using var gpu=new GpuDevice();
        using var capture=new WindowCapture(gpu,source.Handle);
        using var renderer=new RegionRenderer(gpu);
        var startX=geometry.ClientInFrame.X+100;var startY=geometry.ClientInFrame.Y+70;
        var shape=RegionShape.Freehand([new(startX,startY),new(startX+400,startY),new(startX+400,startY+80),new(startX+80,startY+80),new(startX+80,startY+280),new(startX,startY+280)]);
        var crop=RegionCrop.Zoom(shape.Bounds,shape.Bounds,2,new(startX+200,startY+140));
        var watch=Stopwatch.StartNew();byte[]? first=null,last=null;var frames=0;var width=0;long eventsTicks=0,renderTicks=0,readTicks=0;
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
        var sample=((int)(startY+20)*width+(int)(startX+20))*4;
        if(!first.AsSpan(sample,4).SequenceEqual(last.AsSpan(sample,4))) throw new InvalidOperationException("Captured source changed under overlay: possible feedback.");
        var fps=frames/watch.Elapsed.TotalSeconds;
        var metrics=$"{fps:0.0}fps; received={capture.Received}, painted={source.Painted}, events={eventsTicks*1000d/Stopwatch.Frequency:0}ms, rendering={renderTicks*1000d/Stopwatch.Frequency:0}ms, readback={readTicks*1000d/Stopwatch.Frequency:0}ms";
        if(fps<30) throw new InvalidOperationException("Live renderer is too slow: "+metrics);
        SavePixels(output,400,280,report+".png");renderer.Hide();
        return $"PASS WGC live window capture, freehand GPU clipping (outside alpha=0), source feedback exclusion and cleanup; {frames} frames / {watch.Elapsed.TotalSeconds:0.00}s = {fps:0.0} fps; source {width}×{first.Length/(width*4)}.";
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
            Text="ZoomAnywhere rendering check";ClientSize=new(1920,1080);FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;DoubleBuffered=true;ShowInTaskbar=false;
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
    private sealed class FrameSignal : NativeWindow,IDisposable
    {
        private readonly Action render;
        internal FrameSignal(Action render){this.render=render;CreateHandle(new CreateParams {Parent=-3});}
        internal void Post(){if(Handle!=0)NativeMethods.PostMessage(Handle,0x8005,0,0);}
        protected override void WndProc(ref Message m){if(m.Msg==0x8005)render();base.WndProc(ref m);}
        public void Dispose()=>DestroyHandle();
    }
    private sealed class TimerResolution : IDisposable
    {
        internal TimerResolution()=>timeBeginPeriod(1);
        public void Dispose()=>timeEndPeriod(1);
        [DllImport("winmm.dll")]private static extern uint timeBeginPeriod(uint period);
        [DllImport("winmm.dll")]private static extern uint timeEndPeriod(uint period);
    }
}
