using ZoomAnywhere.Core;

namespace ZoomAnywhere.Tests;

internal static class ZoomTests
{
    private static readonly DesktopBounds Bounds = new(0, 0, 1920, 1080);
    internal static IEnumerable<(string, Action)> All => new (string, Action)[]
    {
        ("zoom anchors the pointer", () => { var t = ZoomMath.Anchor(ZoomTransform.Identity, 2, new(600,400), Bounds); Check.Equal(new ZoomTransform(2,300,200), t); }),
        ("subsequent zoom preserves the source point", () => { var t = ZoomMath.Anchor(new(2,300,200), 4, new(600,400), Bounds); Check.Equal(new ZoomTransform(4,450,300),t); }),
        ("negative origin clamp stays inside desktop", () => { var t = ZoomMath.Anchor(ZoomTransform.Identity, 2, new(-1920,-1080), new(-1920,-1080,3840,2160)); Check.Equal(new ZoomTransform(2,-960,-540),t); }),
        ("zoom reset removes offsets", () => Check.Equal(ZoomTransform.Identity, ZoomMath.Anchor(new(2,300,200),1,new(600,400),Bounds))),
        ("fractional wheel input is not lost", () => { using var s = New(out _); for(var i=0;i<4;i++) s.Wheel(30,new(600,400)); Check.Near(1.2,s.Current.Scale); }),
        ("zoom never exceeds configured maximum", () => { using var s = New(out _); s.Wheel(24000,new(600,400)); Check.Near(8,s.Current.Scale); }),
        ("zoom never goes below one", () => { using var s = New(out _); s.Wheel(-24000,new(600,400)); Check.Equal(ZoomTransform.Identity,s.Current); }),
        ("wheel down at one does not claim ownership", () => { using var s = New(out var m); s.Wheel(-120,new(600,400)); Check.Equal(0,m.Writes.Count); Check.False(s.IsZoomed); }),
        ("reset writes identity after owned zoom", () => { using var s = New(out var m); s.Wheel(120,new(600,400)); s.Reset(); Check.Equal(ZoomTransform.Identity,m.Value); Check.False(s.IsZoomed); }),
        ("another magnifier is never overwritten at startup", () => { var m=new FakeMagnifier {Value=new(3,100,100)}; using var s=new ZoomSession(m,Bounds); Check.False(s.Wheel(120,new(600,400))); Check.Equal(0,m.Writes.Count); }),
        ("external transform takeover relinquishes ownership", () => { using var s=New(out var m); s.Wheel(120,new(600,400)); m.Value=new(3,50,70); s.Reset(); Check.Equal(new ZoomTransform(3,50,70),m.Value); Check.False(s.IsZoomed); }),
        ("native failure reports error without claiming zoom", () => { using var s=New(out var m); m.FailApply=true; Check.False(s.Wheel(120,new(600,400))); Check.False(s.IsZoomed); Check.True(s.Error is not null); }),
        ("resume recovers after a transient native failure", () => { using var s=New(out var m); m.FailApply=true; s.Wheel(120,new(600,400)); m.FailApply=false; Check.True(s.TryResume()); Check.Equal<string?>(null,s.Error); Check.True(s.Wheel(120,new(600,400))); }),
        ("resume refuses an unrelated magnifier", () => { using var s=New(out var m); m.Value=new(3,100,200); Check.False(s.TryResume()); Check.Equal(0,m.Writes.Count); }),
        ("pan keeps cursor inside edge margin", () => { var t=ZoomMath.Pan(new(2,300,200),new(1250,400),Bounds,Bounds); Check.Equal(314,t.X); }),
        ("pan clamps at desktop boundary", () => { var t=ZoomMath.Pan(new(2,960,540),new(1919,1079),Bounds,Bounds); Check.Equal(new ZoomTransform(2,960,540),t); }),
        ("source destination mapping roundtrips negative coordinates", () => { var t=new ZoomTransform(2,-600,-100); var d=ZoomMath.ToDestination(t,new(-400,50)); Check.Equal(new PointD(400,300),d); Check.Equal(new PointD(-400,50),ZoomMath.ToSource(t,d)); })
    };

    private static ZoomSession New(out FakeMagnifier m) { m=new(); return new(m,Bounds); }
}

internal sealed class FakeMagnifier : IMagnifier
{
    internal ZoomTransform Value = ZoomTransform.Identity;
    internal bool FailApply;
    internal readonly List<ZoomTransform> Writes=[];
    public ZoomTransform Read() => Value;
    public void Apply(ZoomTransform transform) { if(FailApply) throw new InvalidOperationException("simulated native failure"); Value=transform; Writes.Add(transform); }
    public void Dispose() { }
}
