namespace ZoomAnywhere.Core;

public readonly record struct PointD(double X, double Y);
public readonly record struct DesktopBounds(double Left,double Top,double Width,double Height)
{
    public double Right => Left+Width;
    public double Bottom => Top+Height;
}
public static class ZoomMath
{
    public static ZoomTransform Anchor(ZoomTransform current,double scale,PointD destination,DesktopBounds bounds)
    {
        if (scale <= 1) return ZoomTransform.Identity;
        var source = ToSource(current, destination);
        return Clamp(scale, source.X - destination.X / scale, source.Y - destination.Y / scale, bounds);
    }

    public static ZoomTransform Pan(ZoomTransform current,PointD source,DesktopBounds bounds,DesktopBounds pointerScreen)
    {
        if (current.IsIdentity) return current;
        var destination = ToDestination(current, source);
        var margin = Math.Min(48, Math.Min(pointerScreen.Width, pointerScreen.Height) / 4);
        var x = Math.Clamp(destination.X, pointerScreen.Left + margin, pointerScreen.Right - margin);
        var y = Math.Clamp(destination.Y, pointerScreen.Top + margin, pointerScreen.Bottom - margin);
        return Clamp(current.Scale, source.X - x / current.Scale, source.Y - y / current.Scale, bounds);
    }

    public static PointD ToSource(ZoomTransform current,PointD destination) =>
        new(current.X + destination.X / current.Scale, current.Y + destination.Y / current.Scale);

    public static PointD ToDestination(ZoomTransform current,PointD source) =>
        new((source.X - current.X) * current.Scale, (source.Y - current.Y) * current.Scale);

    private static ZoomTransform Clamp(double scale, double x, double y, DesktopBounds bounds)
    {
        var factor = 1 - 1 / scale;
        return new(scale,
            (int)Math.Round(Math.Clamp(x, bounds.Left * factor, bounds.Right * factor)),
            (int)Math.Round(Math.Clamp(y, bounds.Top * factor, bounds.Bottom * factor)));
    }
}
