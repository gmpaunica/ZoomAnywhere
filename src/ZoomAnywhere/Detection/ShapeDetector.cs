using OpenCvSharp;
using ZoomAnywhere.Core;
using ZoomAnywhere.Core.Regions;
using Point=OpenCvSharp.Point;

namespace ZoomAnywhere.Detection;

public sealed class ShapeDetector : IRegionDetector
{
    public IReadOnlyList<RegionCandidate> Detect(DetectionFrame frame)
    {
        if(frame.Width<1 || frame.Height<1 || frame.Bgra.Length!=checked(frame.Width*frame.Height*4))throw new ArgumentException("Invalid source frame.");
        using var input=Mat.FromPixelData(frame.Height,frame.Width,MatType.CV_8UC4,frame.Bgra);
        using var color=new Mat();using var gray=new Mat();using var scaled=new Mat();using var edges=new Mat();
        Cv2.CvtColor(input,color,ColorConversionCodes.BGRA2BGR);
        var scale=Math.Min(1,1280d/Math.Max(frame.Width,frame.Height));
        Cv2.Resize(color,scaled,new(Math.Max(1,(int)(frame.Width*scale)),Math.Max(1,(int)(frame.Height*scale))),0,0,InterpolationFlags.Area);
        Cv2.GaussianBlur(scaled,scaled,new(3,3),.6);Cv2.CvtColor(scaled,gray,ColorConversionCodes.BGR2GRAY);Cv2.Canny(gray,edges,10,30);
        var channels=Cv2.Split(scaled);
        try
        {
            using var chromaEdges=new Mat();
            foreach(var channel in channels){Cv2.Canny(channel,chromaEdges,10,30);Cv2.BitwiseOr(edges,chromaEdges,edges);}
        }
        finally{foreach(var channel in channels)channel.Dispose();}
        using(var kernel=Cv2.GetStructuringElement(MorphShapes.Rect,new(3,3)))Cv2.MorphologyEx(edges,edges,MorphTypes.Close,kernel);
        Cv2.FindContours(edges,out Point[][] contours,out _,RetrievalModes.Tree,ContourApproximationModes.ApproxSimple);
        var glyphBoxes=contours.Select(Cv2.BoundingRect).Where(r=>r.Height>=8*scale && r.Width>=2*scale && r.Width<=r.Height*1.4).ToArray();
        var found=new List<RegionCandidate>();
        foreach(var contour in contours)
        {
            var rect=Cv2.BoundingRect(contour);var area=Math.Abs(Cv2.ContourArea(contour));var perimeter=Cv2.ArcLength(contour,true);
            if(rect.Width<24*scale || rect.Height<24*scale || area<180*scale*scale || perimeter<=0)continue;
            if(Math.Max(rect.Width/(double)rect.Height,rect.Height/(double)rect.Width)>24)continue;
            if(IsTextCluster(rect,glyphBoxes))continue;
            var bounds=new PixelRect(rect.X/scale,rect.Y/scale,rect.Width/scale,rect.Height/scale);
            if(bounds.Intersection(frame.Client) is var visible && visible.Width*visible.Height<bounds.Width*bounds.Height*.995)continue;
            var extent=area/(rect.Width*(double)rect.Height);
            using var hull=InputArray.Create(Cv2.ConvexHull(contour));var hullArea=Math.Abs(Cv2.ContourArea(hull));
            if(extent<.20 || hullArea<1 || area/hullArea<.40)continue;
            var coarse=Cv2.ApproxPolyDP(contour,.012*perimeter,true);
            var fine=Cv2.ApproxPolyDP(contour,Math.Max(.5,.0015*perimeter),true);
            if(fine.Length<3 || fine.Length>256)continue;
            var label="Outline";var confidence=.75;
            if(IsEllipse(contour,area))
            {
                var ellipse=Cv2.FitEllipse(contour);var ratio=Math.Max(ellipse.Size.Width,ellipse.Size.Height)/Math.Min(ellipse.Size.Width,ellipse.Size.Height);
                label=ratio<1.10?"Circle":"Ellipse";confidence=.97;
            }
            else if(extent>.78 && Cv2.IsContourConvex(coarse) && Aligned(coarse)>=.45)
            {label=coarse.Length==4 && fine.Length<=8 && extent>.96?"Rectangle":"Rounded rectangle";confidence=.94;}
            else if(coarse.Length>16 || extent<.25 || area/(perimeter*perimeter)<.010)continue;
            var points=fine.Select(p=>new PointD(p.X/scale,p.Y/scale)).ToArray();
            RegionShape shape;
            try{shape=RegionShape.Freehand(points);}catch(ArgumentException){continue;}
            // Only an outline following the actual client perimeter is its border.
            // Large curved shapes can share those bounds without following its edges.
            if(bounds.Width>=frame.Client.Width*.94 && bounds.Height>=frame.Client.Height*.90 &&
                shape.BoundaryMatches(RegionShape.Rectangle(frame.Client),Math.Max(4/scale,Math.Min(frame.Client.Width,frame.Client.Height)*.02)))continue;
            if(found.Any(c=>Overlap(c.Shape.Bounds,shape.Bounds)>.92 && c.Shape.MaskSimilarity(shape)>.90 && c.Shape.BoundaryMatches(shape,3/scale)))continue;
            found.Add(new(shape,confidence,label));
        }
        // Retain nested controls. Multicolor picture detail is ambiguous, so prefer
        // its enclosing frame automatically while leaving every outline on Tab.
        var pictureFrames=found.Where(parent=>parent.Label!="Outline" && found.Any(c=>Encloses(parent,c)) && HasPictureDetail(parent.Shape,frame)).ToArray();
        return found.Select(c=>pictureFrames.Any(parent=>Encloses(parent,c))?c with{ExplicitOnly=true}:c)
            .OrderBy(c=>c.ExplicitOnly).ThenByDescending(c=>c.Confidence).Take(128).ToArray();
    }

    private static bool Encloses(RegionCandidate parent,RegionCandidate c)=>!ReferenceEquals(parent,c) &&
            parent.Shape.Bounds.Width*parent.Shape.Bounds.Height>c.Shape.Bounds.Width*c.Shape.Bounds.Height*1.15 &&
            c.Shape.Points.All(parent.Shape.Contains);

    private static bool HasPictureDetail(RegionShape shape,DetectionFrame frame)
    {
        var colors=new Dictionary<int,int>();var samples=0;var b=shape.Bounds;
        var step=Math.Max(1,Math.Min(b.Width,b.Height)/64);
        for(var y=b.Y+3;y<b.Bottom-3;y+=step)for(var x=b.X+3;x<b.Right-3;x+=step)
        {
            if(!shape.Contains(new(x,y)) || !shape.Contains(new(x-3,y)) || !shape.Contains(new(x+3,y)) ||
                !shape.Contains(new(x,y-3)) || !shape.Contains(new(x,y+3)))continue;
            var index=((int)y*frame.Width+(int)x)*4;var pixels=frame.Bgra;
            var key=(pixels[index]>>5)|((pixels[index+1]>>5)<<3)|((pixels[index+2]>>5)<<6);
            colors[key]=colors.GetValueOrDefault(key)+1;samples++;
        }
        var substantial=colors.Where(c=>c.Value>=Math.Max(2,samples/500)).Select(c=>c.Key).ToArray();
        var colorful=substantial.Count(c=>Math.Max(c&7,Math.Max((c>>3)&7,(c>>6)&7))-Math.Min(c&7,Math.Min((c>>3)&7,(c>>6)&7))>=1);
        return substantial.Length>=3 && (substantial.Length>=8 || colorful>=1);
    }

    private static bool IsEllipse(Point[] contour,double area)
    {
        if(contour.Length<8)return false;
        var e=Cv2.FitEllipse(contour);var a=e.Size.Width/2d;var b=e.Size.Height/2d;
        if(a<1 || b<1 || Math.Max(a/b,b/a)>8 || Math.Abs(area/(Math.PI*a*b)-1)>.08)return false;
        var angle=e.Angle*Math.PI/180;var cos=Math.Cos(angle);var sin=Math.Sin(angle);var error=0d;
        foreach(var point in contour)
        {
            var dx=point.X-e.Center.X;var dy=point.Y-e.Center.Y;var x=(dx*cos+dy*sin)/a;var y=(-dx*sin+dy*cos)/b;
            error+=Math.Abs(Math.Sqrt(x*x+y*y)-1);
        }
        return error/contour.Length<.035;
    }
    private static bool IsTextCluster(Rect candidate,Rect[] boxes)
    {
        var row=boxes.Where(b=>b.Height>=candidate.Height*.70 && b.Height<=candidate.Height*1.30 &&
            Math.Abs((b.Y+b.Height/2d)-(candidate.Y+candidate.Height/2d))<candidate.Height*.25 &&
            b.Right>=candidate.X-candidate.Height*4 && b.X<=candidate.Right+candidate.Height*4)
            .OrderByDescending(b=>b.Width*b.Height).Take(100);
        var distinct=new List<Rect>();
        foreach(var box in row)
        {
            if(distinct.Any(other=>
            {var i=box.Intersect(other);return i.Width*i.Height>Math.Min(box.Width*box.Height,other.Width*other.Height)*.5;}))continue;
            distinct.Add(box);
        }
        return distinct.Count>=3 && distinct.Count(b=>b.Width<b.Height*.85)>=2;
    }
    private static double Aligned(Point[] points)
    {
        var aligned=0;
        for(var i=0;i<points.Length;i++){var a=points[i];var b=points[(i+1)%points.Length];var dx=Math.Abs(a.X-b.X);var dy=Math.Abs(a.Y-b.Y);if(dx<Math.Max(4,dy*.08)||dy<Math.Max(4,dx*.08))aligned++;}
        return aligned/(double)points.Length;
    }
    private static double Overlap(PixelRect a,PixelRect b){var i=a.Intersection(b);var n=i.Width*i.Height;return n/(a.Width*a.Height+b.Width*b.Height-n);}
}
