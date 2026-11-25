namespace ZoomAnywhere.Core;

public sealed class ZoomSession : IDisposable
{
    private readonly IMagnifier magnifier;
    private readonly DesktopBounds bounds;
    private readonly double maximum;
    private bool disposed;
    public ZoomTransform Current { get; private set; } = ZoomTransform.Identity;
    public bool IsZoomed => !Current.IsIdentity;
    public string? Error { get; private set; }
    public event Action<ZoomTransform?>? OwnershipChanged;

    public ZoomSession(IMagnifier magnifier,DesktopBounds bounds,double maximum=8)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) throw new ArgumentException("Desktop must have positive dimensions.", nameof(bounds));
        if (!double.IsFinite(maximum) || maximum < 2 || maximum > 8) throw new ArgumentOutOfRangeException(nameof(maximum));
        this.magnifier = magnifier;
        this.bounds = bounds;
        this.maximum = maximum;
    }

    public bool Wheel(int delta,PointD destination)
    {
        if (disposed || delta == 0) return false;
        var scale = Math.Clamp(Current.Scale * Math.Pow(1.2, Math.Clamp(delta / 120.0, -100, 100)), 1, maximum);
        if (Math.Abs(scale - 1) < 0.0001) scale = 1;
        return Set(ZoomMath.Anchor(Current, scale, destination, bounds));
    }

    public void Pan(PointD source, DesktopBounds pointerScreen)
    {
        if (IsZoomed) Set(ZoomMath.Pan(Current, source, bounds, pointerScreen));
    }

    public void CheckOwnership()
    {
        if (!IsZoomed) return;
        try { if (!magnifier.Read().Matches(Current)) Relinquish(); }
        catch (Exception ex) { Error = ex.Message; }
    }

    public void Reset()
    {
        if (IsZoomed) Set(ZoomTransform.Identity);
    }

    public bool TryResume()
    {
        Reset();
        try
        {
            if (!magnifier.Read().IsIdentity) { Error="Another magnifier is active. Close it before resuming."; return false; }
            Current=ZoomTransform.Identity; Error=null; OwnershipChanged?.Invoke(null); return true;
        }
        catch(Exception ex) { Error=ex.Message; return false; }
    }

    private bool Set(ZoomTransform target)
    {
        try
        {
            var actual = magnifier.Read();
            if (!actual.Matches(Current)) { Relinquish(); return false; }
            if (target.Matches(Current)) return true;
            // Publish before applying, so a crash between the native call and read-back is recoverable.
            OwnershipChanged?.Invoke(target.IsIdentity ? Current : target);
            magnifier.Apply(target);
            Current = target;
            Error = null;
            OwnershipChanged?.Invoke(IsZoomed ? Current : null);
            return true;
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            OwnershipChanged?.Invoke(IsZoomed ? Current : null);
            return false;
        }
    }

    private void Relinquish()
    {
        Current = ZoomTransform.Identity;
        Error = "Another magnifier changed the display. Pause it before using ZoomAnywhere.";
        OwnershipChanged?.Invoke(null);
    }

    public void Dispose()
    {
        if (disposed) return;
        Reset();
        disposed = true;
        magnifier.Dispose();
    }
}
