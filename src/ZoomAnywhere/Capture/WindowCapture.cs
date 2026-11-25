using System.Runtime.InteropServices;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using WinRT;

namespace ZoomAnywhere.Capture;

internal sealed class WindowCapture : IDisposable
{
    private readonly Direct3D11CaptureFramePool pool;
    private readonly GraphicsCaptureSession session;
    private readonly GraphicsCaptureItem item;
    private Direct3D11CaptureFrame? pending;
    private readonly object frameGate=new();
    private bool disposed;
    internal int Width=>item.Size.Width;
    internal int Height=>item.Size.Height;
    private volatile bool closed;
    internal bool Closed=>closed;
    internal long Received {get;private set;}
    internal event Action? FrameAvailable;

    internal WindowCapture(GpuDevice device,nint hwnd)
    {
        if(!GraphicsCaptureSession.IsSupported()) throw new NotSupportedException("This computer does not support window capture.");
        item=ForWindow(hwnd);
        item.Closed+=OnClosed;
        pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device.WinRtDevice,DirectXPixelFormat.B8G8R8A8UIntNormalized,2,item.Size);
        pool.FrameArrived+=OnFrame;
        session=pool.CreateCaptureSession(item);
        session.IsCursorCaptureEnabled=false;
        session.StartCapture();
    }
    private void OnClosed(GraphicsCaptureItem sender,object args)=>closed=true;
    private void OnFrame(Direct3D11CaptureFramePool sender,object args)
    {
        try
        {
            var frame=sender.TryGetNextFrame();
            if(frame is null) return;
            lock(frameGate)
            {
                if(disposed){frame.Dispose();return;}
                Interlocked.Exchange(ref pending,frame)?.Dispose();Received++;
            }
            FrameAvailable?.Invoke();
        }
        catch {closed=true;}
    }
    internal Direct3D11CaptureFrame? TakeFrame()=>Interlocked.Exchange(ref pending,null);
    public void Dispose()
    {
        lock(frameGate){if(disposed)return;disposed=true;Interlocked.Exchange(ref pending,null)?.Dispose();}
        pool.FrameArrived-=OnFrame;item.Closed-=OnClosed;session.Dispose();pool.Dispose();
    }
    private static unsafe GraphicsCaptureItem ForWindow(nint window)
    {
        const string name="Windows.Graphics.Capture.GraphicsCaptureItem";
        Marshal.ThrowExceptionForHR(WindowsCreateString(name,name.Length,out var text));
        nint factory=0,raw=0;
        try
        {
            var interopId=new Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(text,ref interopId,out factory));
            var iid=new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
            var create=(delegate* unmanaged[Stdcall]<nint,nint,Guid*,nint*,int>)(*(nint**)factory)[3];
            Marshal.ThrowExceptionForHR(create(factory,window,&iid,&raw));
            return MarshalInspectable<GraphicsCaptureItem>.FromAbi(raw);
        }
        finally {if(raw!=0)Marshal.Release(raw);if(factory!=0)Marshal.Release(factory);WindowsDeleteString(text);}
    }
    [DllImport("combase.dll",CharSet=CharSet.Unicode)] private static extern int WindowsCreateString(string source,int length,out nint result);
    [DllImport("combase.dll")] private static extern int WindowsDeleteString(nint text);
    [DllImport("combase.dll")] private static extern int RoGetActivationFactory(nint name,ref Guid iid,out nint factory);
}
