namespace ZoomAnywhere.Core.Regions;

public readonly record struct PixelRect(double X,double Y,double Width,double Height)
{
    public double Right=>X+Width;
    public double Bottom=>Y+Height;
    public bool Contains(PointD point)=>point.X>=X && point.Y>=Y && point.X<=Right && point.Y<=Bottom;
    public bool Intersects(PixelRect other)=>X<other.Right && Right>other.X && Y<other.Bottom && Bottom>other.Y;
    public PixelRect Intersection(PixelRect other)
    {var x=Math.Max(X,other.X);var y=Math.Max(Y,other.Y);return new(x,y,Math.Max(0,Math.Min(Right,other.Right)-x),Math.Max(0,Math.Min(Bottom,other.Bottom)-y));}
    public PixelRect Translate(PointD delta)=>this with {X=X+delta.X,Y=Y+delta.Y};
}

public sealed record RegionShape
{
    public required PointD[] Points {get;init;}
    public required PixelRect Bounds {get;init;}
    public bool IsRectangle {get;init;}
    public static RegionShape Rectangle(PixelRect bounds)
    {
        if(bounds.Width<1 || bounds.Height<1) throw new ArgumentException("Selection is too small.");
        return new() {Bounds=bounds,IsRectangle=true,Points=[new(bounds.X,bounds.Y),new(bounds.Right,bounds.Y),new(bounds.Right,bounds.Bottom),new(bounds.X,bounds.Bottom)]};
    }
    public static RegionShape Freehand(IEnumerable<PointD> points)
    {
        var values=points.Distinct().Take(4096).ToArray();
        if(values.Length<3 || values.Any(p=>!double.IsFinite(p.X)||!double.IsFinite(p.Y))) throw new ArgumentException("Draw a closed area.");
        var x=values.Min(p=>p.X);var y=values.Min(p=>p.Y);var w=values.Max(p=>p.X)-x;var h=values.Max(p=>p.Y)-y;
        var area=0d; for(var i=0;i<values.Length;i++) {var a=values[i];var b=values[(i+1)%values.Length];area+=a.X*b.Y-b.X*a.Y;}
        if(w<2 || h<2 || Math.Abs(area)<8) throw new ArgumentException("Draw a larger area.");
        return new() {Bounds=new(x,y,w,h),Points=values};
    }
    public bool Contains(PointD point)
    {
        if(!Bounds.Contains(point)) return false;
        if(IsRectangle) return true;
        var inside=false;
        for(int i=0,j=Points.Length-1;i<Points.Length;j=i++)
        {var a=Points[i];var b=Points[j];if((a.Y>point.Y)!=(b.Y>point.Y) && point.X<(b.X-a.X)*(point.Y-a.Y)/(b.Y-a.Y)+a.X) inside=!inside;}
        return inside;
    }
    public RegionShape Translate(PointD delta)=>this with {Bounds=Bounds.Translate(delta),Points=Points.Select(p=>new PointD(p.X+delta.X,p.Y+delta.Y)).ToArray()};
    public RegionShape Scale(double factor)=>this with {Bounds=new(Bounds.X*factor,Bounds.Y*factor,Bounds.Width*factor,Bounds.Height*factor),Points=Points.Select(p=>new PointD(p.X*factor,p.Y*factor)).ToArray()};
    public double MaskSimilarity(RegionShape other)
    {
        var a=Bounds;var b=other.Bounds;var union=0;var intersection=0;
        for(var i=0;i<12;i++)for(var j=0;j<12;j++)
        {
            var first=Contains(new(a.X+(i+.5)*a.Width/12,a.Y+(j+.5)*a.Height/12));
            var second=other.Contains(new(b.X+(i+.5)*b.Width/12,b.Y+(j+.5)*b.Height/12));
            if(first||second)union++;if(first&&second)intersection++;
        }
        return union==0?0:intersection/(double)union;
    }
    public bool BoundaryMatches(RegionShape other,double tolerance=3)
    {
        if(ReferenceEquals(this,other))return true;
        if(!double.IsFinite(tolerance) || tolerance<=0)throw new ArgumentOutOfRangeException(nameof(tolerance));
        // Area samples can miss a deep, thin notch. Compare both complete outlines
        // as well, so a local change cannot inherit an older clipping mask.
        return Near(Points,other.Points) && Near(other.Points,Points);
        bool Near(PointD[] source,PointD[] target)
        {
            for(var i=0;i<source.Length;i++)
            {
                var a=source[i];var b=source[(i+1)%source.Length];var dx=b.X-a.X;var dy=b.Y-a.Y;
                var steps=Math.Max(1,(int)Math.Ceiling(Math.Sqrt(dx*dx+dy*dy)/tolerance));
                for(var n=0;n<steps;n++)
                {
                    var p=new PointD(a.X+dx*n/steps,a.Y+dy*n/steps);var close=false;
                    for(var j=0;j<target.Length;j++)
                    {
                        var c=target[j];var d=target[(j+1)%target.Length];var x=d.X-c.X;var y=d.Y-c.Y;var length=x*x+y*y;
                        var t=length==0?0:Math.Clamp(((p.X-c.X)*x+(p.Y-c.Y)*y)/length,0,1);
                        var ex=p.X-c.X-t*x;var ey=p.Y-c.Y-t*y;
                        if(ex*ex+ey*ey<=tolerance*tolerance){close=true;break;}
                    }
                    if(!close)return false;
                }
            }
            return true;
        }
    }
    public bool Intersects(PixelRect rectangle)
    {
        if(!Bounds.Intersects(rectangle))return false;
        if(IsRectangle || Points.Any(rectangle.Contains))return true;
        PointD[] corners=[new(rectangle.X,rectangle.Y),new(rectangle.Right,rectangle.Y),new(rectangle.Right,rectangle.Bottom),new(rectangle.X,rectangle.Bottom)];
        if(corners.Any(Contains))return true;
        static double Cross(PointD a,PointD b,PointD c)=>(b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X);
        for(var i=0;i<Points.Length;i++)for(var j=0;j<4;j++)
        {var a=Points[i];var b=Points[(i+1)%Points.Length];var c=corners[j];var d=corners[(j+1)%4];if(Cross(a,b,c)*Cross(a,b,d)<0 && Cross(c,d,a)*Cross(c,d,b)<0)return true;}
        return false;
    }
}

public static class RegionCrop
{
    public static PixelRect Zoom(PixelRect bounds,PixelRect current,double scale,PointD pointer)
    {
        scale=Math.Max(1,scale);
        var fx=Math.Clamp((pointer.X-bounds.X)/bounds.Width,0,1);var fy=Math.Clamp((pointer.Y-bounds.Y)/bounds.Height,0,1);
        var width=bounds.Width/scale;var height=bounds.Height/scale;
        return Clamp(bounds,new(current.X+fx*current.Width-fx*width,current.Y+fy*current.Height-fy*height,width,height));
    }
    public static PixelRect Pan(PixelRect bounds,PixelRect current,PointD delta)=>Clamp(bounds,current.Translate(delta));
    private static PixelRect Clamp(PixelRect bounds,PixelRect crop)=>crop with {X=Math.Clamp(crop.X,bounds.X,bounds.Right-crop.Width),Y=Math.Clamp(crop.Y,bounds.Y,bounds.Bottom-crop.Height)};
}
