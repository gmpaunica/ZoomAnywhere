namespace ZoomAnywhere.Core;

public readonly record struct ZoomTransform(double Scale, int X, int Y)
{
    public static ZoomTransform Identity => new(1, 0, 0);
    public bool IsIdentity => Math.Abs(Scale - 1) < 0.0001 && X == 0 && Y == 0;
    public bool Matches(ZoomTransform other) =>
        Math.Abs(Scale - other.Scale) < 0.0001 && X == other.X && Y == other.Y;
}

public interface IMagnifier : IDisposable
{
    ZoomTransform Read();
    void Apply(ZoomTransform transform);
}
