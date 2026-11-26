namespace ZoomAnywhere.Core.Regions;

public sealed record RegionCandidate(RegionShape Shape,double Confidence,string Label,bool ExplicitOnly=false,bool Manual=false);
public sealed record DetectionFrame(byte[] Bgra,int Width,int Height,long FrameId,PixelRect Client);
public interface IRegionDetector {IReadOnlyList<RegionCandidate> Detect(DetectionFrame frame);}
public readonly record struct WindowToken(nint Handle,uint Process,long Started);

public sealed class RegionSession
{
    private RegionCandidate[] candidates=[];
    private bool cycled;
    public bool Active {get;private set;}
    public bool Locked {get;private set;}
    public double Scale {get;private set;}=1;
    public RegionCandidate? Selected {get;private set;}
    public PixelRect Crop {get;private set;}
    public int CandidateCount=>candidates.Length;
    public void Begin(){End();Active=true;}
    public void Update(IEnumerable<RegionCandidate> values,PointD pointer)
    {
        if(!Active || Locked)return;
        candidates=values.Where(c=>c.Shape.Contains(pointer)).OrderByDescending(c=>c.Manual).ThenBy(c=>c.ExplicitOnly).ThenBy(c=>c.Shape.Bounds.Width*c.Shape.Bounds.Height).ThenByDescending(c=>c.Confidence).ToArray();
        var keep=Selected is not null && Selected.Shape.Contains(pointer)?candidates.FirstOrDefault(c=>Same(c,Selected)):null;
        var best=candidates.FirstOrDefault(c=>!c.ExplicitOnly);
        if(keep is null)cycled=false;
        // Stabilize a matching boundary, not its entire enclosing parent. Entering a
        // new nested target must update the preview before the first scroll.
        if(keep is null || (!cycled && best is not null && !Same(best,keep) &&
            (best.Manual || (!keep.Manual && best.Shape.Bounds.Width*best.Shape.Bounds.Height<keep.Shape.Bounds.Width*keep.Shape.Bounds.Height))))
            Selected=best;
        if(Selected is not null)Crop=Selected.Shape.Bounds;
    }
    public void Cycle(bool backwards)
    {
        if(!Active || Locked || candidates.Length==0)return;
        var current=Selected is null?-1:Array.FindIndex(candidates,c=>Same(c,Selected));
        var next=current<0?(backwards?candidates.Length-1:0):(current+(backwards?-1:1)+candidates.Length)%candidates.Length;
        Selected=candidates[next];Crop=Selected.Shape.Bounds;cycled=true;
    }
    public bool Wheel(int delta,PointD pointer,double maximum)
    {
        if(!Active || Selected is null || (!Locked && !Selected.Shape.Contains(pointer)))return false;
        Locked=true;
        Scale=Math.Clamp(Scale*Math.Pow(1.2,Math.Clamp(delta/120d,-100,100)),1,maximum);
        Crop=RegionCrop.Zoom(Selected.Shape.Bounds,Crop,Scale,pointer);return true;
    }
    public void Pan(PointD pointer)
    {
        if(!Locked || Scale<=1 || Selected is null || !Selected.Shape.Contains(pointer))return;
        var b=Selected.Shape.Bounds;var margin=Math.Min(32,Math.Min(b.Width,b.Height)/6);
        var dx=pointer.X<b.X+margin?pointer.X-b.X-margin:pointer.X>b.Right-margin?pointer.X-b.Right+margin:0;
        var dy=pointer.Y<b.Y+margin?pointer.Y-b.Y-margin:pointer.Y>b.Bottom-margin?pointer.Y-b.Bottom+margin:0;
        Crop=RegionCrop.Pan(b,Crop,new(dx/Scale,dy/Scale));
    }
    public void End(){Active=false;Locked=false;Selected=null;Scale=1;Crop=default;candidates=[];cycled=false;}
    private static bool Same(RegionCandidate a,RegionCandidate b)
    {
        if(a.Manual!=b.Manual || a.ExplicitOnly!=b.ExplicitOnly || a.Shape.IsRectangle!=b.Shape.IsRectangle)return false;
        var x=a.Shape.Bounds;var y=b.Shape.Bounds;
        if(Math.Abs(x.X-y.X)>=3 || Math.Abs(x.Y-y.Y)>=3 || Math.Abs(x.Width-y.Width)>=3 || Math.Abs(x.Height-y.Height)>=3)return false;
        if(a.Shape.IsRectangle)return true;
        return a.Shape.MaskSimilarity(b.Shape)>.90 && a.Shape.BoundaryMatches(b.Shape);
    }
}

public sealed class ShapeCache
{
    private readonly Dictionary<WindowToken,(RegionShape Shape,double Width,double Height)> shapes=[];
    public void Store(WindowToken window,RegionShape shape,double width,double height)
    {RemoveWindow(window.Handle);if(shapes.Count>=32)shapes.Remove(shapes.Keys.First());shapes[window]=(shape,width,height);}
    public bool TryGet(WindowToken window,double width,double height,out RegionShape? shape)
    {
        shape=null;if(!shapes.TryGetValue(window,out var entry))return false;
        if(Math.Abs(entry.Width-width)>1 || Math.Abs(entry.Height-height)>1){shapes.Remove(window);return false;}
        shape=entry.Shape;return true;
    }
    public void RemoveWindow(nint window){foreach(var key in shapes.Keys.Where(k=>k.Handle==window).ToArray())shapes.Remove(key);}
}
