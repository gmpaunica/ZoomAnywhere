using System.Runtime.InteropServices;
using ZoomAnywhere.Core;
using ZoomAnywhere.Core.Regions;

namespace ZoomAnywhere.Native;

internal sealed record WindowGeometry(nint Handle,PixelRect Frame,PixelRect Client,uint Dpi)
{
    internal PointD Origin=>new(Frame.X,Frame.Y);
    internal PixelRect ClientInFrame=>Client.Translate(new(-Frame.X,-Frame.Y));
    internal static WindowGeometry Read(nint hwnd)
    {
        if(hwnd==0 || !NativeMethods.IsWindow(hwnd) || NativeMethods.IsIconic(hwnd)) throw new InvalidOperationException("The source window is unavailable.");
        if(NativeMethods.DwmGetWindowAttribute(hwnd,9,out var frame,Marshal.SizeOf<NativeMethods.Rect>())<0 && !NativeMethods.GetWindowRect(hwnd,out frame))
            throw new InvalidOperationException("Cannot read source window bounds.");
        if(!NativeMethods.GetClientRect(hwnd,out var client)) throw new InvalidOperationException("Cannot read source client bounds.");
        var origin=new NativeMethods.Point();NativeMethods.ClientToScreen(hwnd,ref origin);
        return new(hwnd,new(frame.Left,frame.Top,frame.Right-frame.Left,frame.Bottom-frame.Top),new(origin.X,origin.Y,client.Right,client.Bottom),Math.Max(96,NativeMethods.GetDpiForWindow(hwnd)));
    }
}

internal static partial class NativeMethods
{
    [StructLayout(LayoutKind.Sequential)] internal struct Rect {public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] internal static extern bool GetWindowRect(nint hwnd,out Rect rect);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] internal static extern bool GetClientRect(nint hwnd,out Rect rect);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] internal static extern bool ClientToScreen(nint hwnd,ref Point point);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] internal static extern bool IsWindow(nint hwnd);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] internal static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("dwmapi.dll")] internal static extern int DwmGetWindowAttribute(nint hwnd,int attribute,out Rect value,int bytes);
}
