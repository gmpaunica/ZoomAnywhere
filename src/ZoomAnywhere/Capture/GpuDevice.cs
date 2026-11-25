using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace ZoomAnywhere.Capture;

internal sealed class GpuDevice : IDisposable
{
    internal ID3D11Device Device {get;}
    internal ID3D11DeviceContext Context {get;}
    internal IDXGIDevice Dxgi {get;}
    internal IDirect3DDevice WinRtDevice {get;}

    internal GpuDevice()
    {
        Device=D3D11.D3D11CreateDevice(DriverType.Hardware,DeviceCreationFlags.BgraSupport);
        Context=Device.ImmediateContext;
        using(var multithread=Device.QueryInterface<ID3D11Multithread>()) multithread.SetMultithreadProtected(true);
        Dxgi=Device.QueryInterface<IDXGIDevice>();
        Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(Dxgi.NativePointer,out var raw));
        try { WinRtDevice=MarshalInterface<IDirect3DDevice>.FromAbi(raw); }
        finally {Marshal.Release(raw);}
    }

    internal static ID3D11Texture2D Texture(IDirect3DSurface surface)
    {
        var access=surface.As<IDirect3DDxgiInterfaceAccess>();
        var iid=typeof(ID3D11Texture2D).GUID;
        return new(access.GetInterface(ref iid));
    }

    internal byte[] ReadPixels(ID3D11Texture2D texture)
    {
        var desc=texture.Description;
        desc.Usage=ResourceUsage.Staging;desc.BindFlags=BindFlags.None;desc.CPUAccessFlags=CpuAccessFlags.Read;desc.MiscFlags=ResourceOptionFlags.None;
        using var staging=Device.CreateTexture2D(desc);
        Context.CopyResource(staging,texture);
        var map=Context.Map(staging,0,MapMode.Read,Vortice.Direct3D11.MapFlags.None);
        try
        {
            var width=checked((int)desc.Width);var height=checked((int)desc.Height);var bytes=new byte[width*height*4];
            for(var y=0;y<height;y++) Marshal.Copy(map.DataPointer+y*(int)map.RowPitch,bytes,y*width*4,width*4);
            return bytes;
        }
        finally {Context.Unmap(staging,0);}
    }

    public void Dispose() { (WinRtDevice as IDisposable)?.Dispose();Dxgi.Dispose();Context.Dispose();Device.Dispose(); }
    [DllImport("d3d11.dll",ExactSpelling=true)] private static extern int CreateDirect3D11DeviceFromDXGIDevice(nint device,out nint result);
    [ComImport,Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDirect3DDxgiInterfaceAccess {nint GetInterface(ref Guid iid);}
}
