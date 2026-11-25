using ZoomAnywhere.Core.Regions;
using OpenCvSharp;
using Point=OpenCvSharp.Point;

namespace ZoomAnywhere.Detection;

public sealed class BoxDetector : IRegionDetector
{
    public IReadOnlyList<RegionCandidate> Detect(DetectionFrame frame)
    {
        if(frame.Width<1 || frame.Height<1 || frame.Bgra.Length!=checked(frame.Width*frame.Height*4))throw new ArgumentException("Invalid source frame.");
        using var input=Mat.FromPixelData(frame.Height,frame.Width,MatType.CV_8UC4,frame.Bgra);
        using var gray=new Mat();using var scaled=new Mat();using var edges=new Mat();
        Cv2.CvtColor(input,gray,ColorConversionCodes.BGRA2GRAY);
        var scale=Math.Min(1,1280d/Math.Max(frame.Width,frame.Height));
        Cv2.Resize(gray,scaled,new(Math.Max(1,(int)(frame.Width*scale)),Math.Max(1,(int)(frame.Height*scale))),0,0,InterpolationFlags.Area);
        Cv2.GaussianBlur(scaled,scaled,new(3,3),.6);
        Cv2.Canny(scaled,edges,10,30);
        using(var kernel=Cv2.GetStructuringElement(MorphShapes.Rect,new(3,3)))Cv2.MorphologyEx(edges,edges,MorphTypes.Close,kernel);
        Cv2.FindContours(edges,out Point[][] contours,out _,RetrievalModes.Tree,ContourApproximationModes.ApproxSimple);
        var found=new List<RegionCandidate>();
        foreach(var contour in contours)
        {
            var rect=Cv2.BoundingRect(contour);
            if(rect.Width<40*scale || rect.Height<28*scale || rect.Width/(double)rect.Height>35 || rect.Height/(double)rect.Width>35)continue;
            var extent=Math.Abs(Cv2.ContourArea(contour))/(rect.Width*(double)rect.Height);
            if(extent<.80)continue;
            var poly=Cv2.ApproxPolyDP(contour,.018*Cv2.ArcLength(contour,true),true);
            if(poly.Length<4 || poly.Length>12 || !Cv2.IsContourConvex(poly))continue;
            var aligned=0;
            for(var i=0;i<poly.Length;i++)
            {
                var a=poly[i];var b=poly[(i+1)%poly.Length];var dx=Math.Abs(a.X-b.X);var dy=Math.Abs(a.Y-b.Y);
                // Rounded corners can move approximated endpoints away from an exact axis.
                if(dx<Math.Max(4,dy*.08) || dy<Math.Max(4,dx*.08))aligned++;
            }
            if(aligned/(double)poly.Length<.45)continue;
            var bounds=new PixelRect(rect.X/scale,rect.Y/scale,rect.Width/scale,rect.Height/scale);
            var clipped=bounds.Intersection(frame.Client);
            if(clipped.Width*clipped.Height<bounds.Width*bounds.Height*.98)continue;
            bounds=clipped;
            var full=bounds.Width*bounds.Height>=frame.Client.Width*frame.Client.Height*.94;
            var confidence=Math.Clamp(.6+(extent-.8)*1.2+aligned/(double)poly.Length*.15,0,.99);
            var candidate=new RegionCandidate(RegionShape.Rectangle(bounds),confidence,"Region",full);
            if(found.Any(c=>Overlap(c.Shape.Bounds,bounds)>.92))continue;
            found.Add(candidate);
        }
        return found.OrderByDescending(c=>c.Confidence).Take(128).ToArray();
    }
    private static double Overlap(PixelRect a,PixelRect b)
    {var i=a.Intersection(b);var area=i.Width*i.Height;return area/(a.Width*a.Height+b.Width*b.Height-area);}
}
