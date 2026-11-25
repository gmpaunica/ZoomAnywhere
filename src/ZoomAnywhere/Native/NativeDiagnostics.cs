using ZoomAnywhere.Core;

namespace ZoomAnywhere.Native;

public static class NativeDiagnostics
{
    public static string Probe()
    {
        using var magnifier = new NativeMagnifier();
        var before = magnifier.Read();
        if (!before.IsIdentity) throw new InvalidOperationException("Native probe skipped: another full-screen magnifier is active.");
        var bounds = new Rectangle(NativeMethods.GetSystemMetrics(76), NativeMethods.GetSystemMetrics(77),
            NativeMethods.GetSystemMetrics(78), NativeMethods.GetSystemMetrics(79));
        if (!NativeMethods.GetPhysicalCursorPos(out var point)) throw new InvalidOperationException("Cannot read physical cursor.");
        var probe = new ZoomTransform(1.05, (int)Math.Round(point.X * (1 - 1 / 1.05)), (int)Math.Round(point.Y * (1 - 1 / 1.05)));
        try
        {
            magnifier.Apply(probe);
            if (!magnifier.Read().Matches(probe)) throw new InvalidOperationException("Native transform read-back differs.");
            NativeMethods.GetPhysicalCursorPos(out var zoomedPoint);
            return $"PASS native transform/read-back/reset; virtual desktop {bounds}; cursor before ({point.X},{point.Y}), zoomed ({zoomedPoint.X},{zoomedPoint.Y}); monitors {Screen.AllScreens.Length}";
        }
        finally
        {
            if (magnifier.Read().Matches(probe)) magnifier.Apply(ZoomTransform.Identity);
            if (!magnifier.Read().IsIdentity) throw new InvalidOperationException("Native probe did not return to 1x.");
        }
    }
}
