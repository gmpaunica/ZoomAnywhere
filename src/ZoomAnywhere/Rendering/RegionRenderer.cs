using System.Numerics;
using Vortice;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.Mathematics;
using ZoomAnywhere.Capture;
using ZoomAnywhere.Core;
using ZoomAnywhere.Core.Regions;
using ZoomAnywhere.Native;
using AlphaMode=Vortice.DCommon.AlphaMode;

namespace ZoomAnywhere.Rendering;

internal interface IRegionRenderer : IDisposable
{
    void Draw(ID3D11Texture2D source,RegionShape region,PixelRect crop,PointD frameOrigin,bool preview);
    void Hide();
}

internal sealed class RegionRenderer : IRegionRenderer
{
    private readonly GpuDevice gpu;
    private readonly OverlayWindow window=new();
    private readonly ID2D1Factory1 factory;
    private readonly ID2D1Device device;
    private readonly ID2D1DeviceContext context;
    private readonly IDCompositionDevice composition;
    private readonly IDCompositionTarget target;
    private readonly IDCompositionVisual visual;
    private IDXGISwapChain1? swap;
    private ID2D1Bitmap1? output;
    private ID2D1Bitmap1? clippedSource;
    private uint clippedWidth,clippedHeight;
    private ID2D1PathGeometry? mask;
    private RegionShape? shape;
    private int width,height;
    private Rectangle lastWindowBounds;
    private bool visible;
    private byte[]? probeOutput;
    internal bool CaptureNextOutputForProbe {get;set;}
    internal nint Handle=>window.Handle;
    internal long Presented {get;private set;}

    internal RegionRenderer(GpuDevice gpu)
    {
        this.gpu=gpu;
        factory=D2D1.D2D1CreateFactory<ID2D1Factory1>(FactoryType.MultiThreaded);
        device=factory.CreateDevice(gpu.Dxgi);context=device.CreateDeviceContext(DeviceContextOptions.None);
        composition=DComp.DCompositionCreateDevice<IDCompositionDevice>(gpu.Dxgi);
        composition.CreateTargetForHwnd(window.Handle,true,out target).CheckError();
        visual=composition.CreateVisual();target.SetRoot(visual).CheckError();
    }

    public void Draw(ID3D11Texture2D source,RegionShape region,PixelRect crop,PointD frameOrigin,bool preview)
    {
        var w=Math.Max(1,(int)Math.Ceiling(region.Bounds.Width));var h=Math.Max(1,(int)Math.Ceiling(region.Bounds.Height));
        if(w!=width || h!=height || swap is null) Resize(w,h);
        if(!ReferenceEquals(shape,region)) BuildMask(region);
        using var surface=source.QueryInterface<IDXGISurface>();
        using var bitmap=context.CreateBitmapFromDxgiSurface(surface,new BitmapProperties1(new(Format.B8G8R8A8_UNorm,AlphaMode.Premultiplied),96,96,BitmapOptions.None));
        ID2D1Bitmap1 image=bitmap;
        var imageOrigin=new PointD(0,0);
        if(!preview && !region.IsRectangle)
        {
            var sourceX=(int)Math.Floor(region.Bounds.X);var sourceY=(int)Math.Floor(region.Bounds.Y);
            var sourceW=(int)Math.Ceiling(region.Bounds.Right)-sourceX;var sourceH=(int)Math.Ceiling(region.Bounds.Bottom)-sourceY;
            if(clippedSource is null || clippedWidth!=sourceW || clippedHeight!=sourceH)
            {
                clippedSource?.Dispose();clippedWidth=(uint)sourceW;clippedHeight=(uint)sourceH;
                clippedSource=context.CreateBitmap(new SizeI(sourceW,sourceH),0,0,new BitmapProperties1(new(Format.B8G8R8A8_UNorm,AlphaMode.Premultiplied),96,96,BitmapOptions.Target));
            }
            // Clear excluded source texels before filtering/scaling. A destination mask alone
            // could reveal pixels from a concave notch, including through linear filter taps.
            context.Target=clippedSource;context.BeginDraw();context.Clear(new Color4(0,0,0,0));
            context.PushLayer(new LayerParameters1 {ContentBounds=new(0,0,sourceW,sourceH),GeometricMask=mask,MaskAntialiasMode=AntialiasMode.Aliased,MaskTransform=Matrix3x2.CreateTranslation((float)region.Bounds.X-sourceX,(float)region.Bounds.Y-sourceY),Opacity=1},null!);
            context.DrawBitmap(bitmap,new RawRectF(0,0,sourceW,sourceH),1,InterpolationMode.NearestNeighbor,new RawRectF(sourceX,sourceY,sourceX+sourceW,sourceY+sourceH),null);
            context.PopLayer();context.EndDraw().CheckError();context.Target=output;image=clippedSource;imageOrigin=new(sourceX,sourceY);
        }
        context.BeginDraw();context.Clear(new Color4(0,0,0,0));
        context.PushLayer(new LayerParameters1 {ContentBounds=new(0,0,w,h),GeometricMask=mask,MaskAntialiasMode=AntialiasMode.PerPrimitive,MaskTransform=Matrix3x2.Identity,Opacity=1},null!);
        if(preview)
        {
            using var tint=context.CreateSolidColorBrush(new Color4(.35f,.39f,.45f,.16f));
            context.FillRectangle(new RawRectF(0,0,w,h),tint);
        }
        else context.DrawBitmap(image,new RawRectF(0,0,w,h),1,InterpolationMode.Linear,new RawRectF((float)(crop.X-imageOrigin.X),(float)(crop.Y-imageOrigin.Y),(float)(crop.Right-imageOrigin.X),(float)(crop.Bottom-imageOrigin.Y)),null);
        context.PopLayer();
        using(var border=context.CreateSolidColorBrush(new Color4(.10f,.66f,1f,.95f))) context.DrawGeometry(mask!,border,2.2f);
        context.EndDraw().CheckError();
        probeOutput=null;
        if(CaptureNextOutputForProbe)
        {
            using var drawn=swap!.GetBuffer<ID3D11Texture2D>(0);probeOutput=gpu.ReadPixels(drawn);CaptureNextOutputForProbe=false;
        }
        swap!.Present(0,PresentFlags.None).CheckError();Presented++;
        var bounds=new Rectangle((int)Math.Round(frameOrigin.X+region.Bounds.X),(int)Math.Round(frameOrigin.Y+region.Bounds.Y),w,h);
        if(!visible || bounds!=lastWindowBounds)
        {NativeMethods.SetWindowPos(window.Handle,-1,bounds.X,bounds.Y,w,h,0x50);lastWindowBounds=bounds;visible=true;}
    }

    private void Resize(int w,int h)
    {
        context.Target=null;output?.Dispose();swap?.Dispose();output=null;swap=null;
        using var adapter=gpu.Dxgi.GetAdapter();using var dxgiFactory=adapter.GetParent<IDXGIFactory2>();
        swap=dxgiFactory.CreateSwapChainForComposition(gpu.Device,new SwapChainDescription1 {Width=(uint)w,Height=(uint)h,Format=Format.B8G8R8A8_UNorm,BufferCount=2,BufferUsage=Usage.RenderTargetOutput,SampleDescription=new(1,0),SwapEffect=SwapEffect.FlipSequential,Scaling=Scaling.Stretch,AlphaMode=Vortice.DXGI.AlphaMode.Premultiplied},null);
        using var back=swap.GetBuffer<IDXGISurface>(0);
        output=context.CreateBitmapFromDxgiSurface(back,new BitmapProperties1(new(Format.B8G8R8A8_UNorm,AlphaMode.Premultiplied),96,96,BitmapOptions.Target|BitmapOptions.CannotDraw));
        context.Target=output;visual.SetContent(swap).CheckError();composition.Commit().CheckError();width=w;height=h;
    }

    private void BuildMask(RegionShape region)
    {
        mask?.Dispose();mask=factory.CreatePathGeometry();
        using var sink=mask.Open();sink.SetFillMode(Vortice.Direct2D1.FillMode.Alternate);
        var points=region.Points.Select(p=>new Vector2((float)(p.X-region.Bounds.X),(float)(p.Y-region.Bounds.Y))).ToArray();
        sink.BeginFigure(points[0],FigureBegin.Filled);sink.AddLines(points[1..]);sink.EndFigure(FigureEnd.Closed);sink.Close();shape=region;
    }

    internal byte[] ReadOutput()
    {if(probeOutput is not null)return probeOutput;if(swap is null)return [];using var back=swap.GetBuffer<ID3D11Texture2D>(0);return gpu.ReadPixels(back);}
    public void Hide(){NativeMethods.SetWindowPos(window.Handle,0,0,0,0,0,0x97);visible=false;}
    public void Dispose()
    {Hide();context.Target=null;mask?.Dispose();clippedSource?.Dispose();output?.Dispose();swap?.Dispose();visual.Dispose();target.Dispose();composition.Dispose();context.Dispose();device.Dispose();factory.Dispose();window.Dispose();}

    private sealed class OverlayWindow : NativeWindow,IDisposable
    {
        internal OverlayWindow()
        {
            CreateHandle(new CreateParams {Caption="ZoomAnywhere region",Style=unchecked((int)0x88000000),ExStyle=0x082800A0});
            if(!NativeMethods.SetLayeredWindowAttributes(Handle,0,255,2))throw new InvalidOperationException("Transparent input overlay could not initialize.");
        }
        protected override void WndProc(ref Message m)
        {if(m.Msg==0x84){m.Result=-1;return;}if(m.Msg==0x21){m.Result=3;return;}base.WndProc(ref m);}
        public void Dispose()=>DestroyHandle();
    }
}
