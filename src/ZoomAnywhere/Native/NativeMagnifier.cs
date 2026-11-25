using System.ComponentModel;
using System.Runtime.InteropServices;
using ZoomAnywhere.Core;

namespace ZoomAnywhere.Native;

public sealed class NativeMagnifier : IMagnifier
{
    private bool disposed;

    public NativeMagnifier()
    {
        if (!NativeMethods.MagInitialize()) throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows magnification could not start.");
    }

    public ZoomTransform Read()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!NativeMethods.MagGetFullscreenTransform(out var scale, out var x, out var y))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not read Windows magnification.");
        return new(scale, x, y);
    }

    public void Apply(ZoomTransform transform)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!NativeMethods.MagSetFullscreenTransform((float)transform.Scale, transform.X, transform.Y))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows could not change zoom.");
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        // Uninitializing can clear a global transform. Never do so while an unrelated
        // magnifier (or an owned transform awaiting recovery) is still active.
        if (NativeMethods.MagGetFullscreenTransform(out var scale,out var x,out var y) &&
            new ZoomTransform(scale,x,y).IsIdentity) NativeMethods.MagUninitialize();
    }
}
