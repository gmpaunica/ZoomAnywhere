using OpenCvSharp;
using System.Runtime.InteropServices;
using ZoomAnywhere.Core;
using ZoomAnywhere.Core.Regions;
using ZoomAnywhere.Detection;

namespace ZoomAnywhere.Tests;

internal static class ShapeDetectionTests
{
    internal static IEnumerable<(string,Action)> All=>new (string,Action)[]
    {
        ("circular avatar selects its outer circle instead of picture detail",()=>
        {
            using var image=Canvas();Cv2.Circle(image,new(230,300),132,new Scalar(235,225,255,255),-1);
            Cv2.Rectangle(image,new Rect(195,205,70,165),new Scalar(100,20,180,255),-1);
            Cv2.Circle(image,new(213,285),8,new Scalar(15,15,15,255),-1);
            var candidates=Detect(image);var session=new RegionSession();session.Begin();session.Update(candidates,new(230,300));
            Check.True(session.Selected is not null);Check.Equal("Circle",session.Selected!.Label);Check.False(session.Selected.Shape.IsRectangle);
            Check.True(session.Selected.Shape.Contains(new(230,300)));Check.False(session.Selected.Shape.Contains(new(105,175)));
            Check.True(IoU(session.Selected.Shape.Bounds,new(98,168,264,264))>.94);
        }),
        ("rotated elliptical boundary retains its actual mask",()=>
        {
            using var image=Canvas();Cv2.Ellipse(image,new(360,280),new(150,80),25,0,360,new Scalar(210,180,100,255),-1);
            var region=Detect(image).FirstOrDefault(c=>c.Label=="Ellipse");Check.True(region is not null);Check.False(region!.Shape.IsRectangle);
            Check.True(region.Shape.Contains(new(360,280)));Check.False(region.Shape.Contains(new(region.Shape.Bounds.X+2,region.Shape.Bounds.Y+2)));
        }),
        ("rounded card does not select bounding box corners",()=>
        {
            using var image=Canvas();var color=new Scalar(100,100,100,255);
            Cv2.Rectangle(image,new Rect(140,100,320,300),color,-1);Cv2.Rectangle(image,new Rect(100,140,400,220),color,-1);
            foreach(var p in new[]{new OpenCvSharp.Point(140,140),new(460,140),new(140,360),new(460,360)})Cv2.Circle(image,p,40,color,-1);
            var region=Detect(image).FirstOrDefault(c=>IoU(c.Shape.Bounds,new(100,100,400,300))>.94);Check.True(region is not null);
            Check.Equal("Rounded rectangle",region!.Label);
            Check.False(region!.Shape.Contains(new(103,103)));Check.True(region.Shape.Contains(new(300,105)));
        }),
        ("concave visible boundary preserves its notch",()=>
        {
            using var image=Canvas();Cv2.FillPoly(image,[new OpenCvSharp.Point[]{new(100,100),new(400,100),new(400,160),new(160,160),new(160,380),new(100,380)}],new Scalar(180,180,180,255));
            var region=Detect(image).FirstOrDefault(c=>IoU(c.Shape.Bounds,new(100,100,300,280))>.94);Check.True(region is not null);
            Check.True(region!.Shape.Contains(new(120,300)));Check.False(region.Shape.Contains(new(300,300)));
        }),
        ("near whole client boundary is never an automatic target",()=>
        {using var image=Canvas();Cv2.Rectangle(image,new Rect(3,3,794,594),new Scalar(220,220,220,255),2);Check.Equal(0,Detect(image).Count);}),
        ("large text does not turn glyph holes into UI shapes",()=>
        {using var image=Canvas();Cv2.PutText(image,"CONTENT 123",new(40,100),HersheyFonts.HersheySimplex,1.6,new Scalar(240,240,240,255),2);Check.Equal(0,Detect(image).Count);}),
        ("a row of circular buttons is not mistaken for text",()=>
        {using var image=Canvas();foreach(var x in new[]{150,250,350})Cv2.Circle(image,new(x,250),32,new Scalar(180,180,180,255),-1);Check.Equal(3,Detect(image).Count(c=>c.Label=="Circle"));}),
        ("circle and square with nearly identical bounds remain distinct",()=>
        {using var image=Canvas();Cv2.Rectangle(image,new Rect(100,100,260,260),new Scalar(220,220,220,255),2);Cv2.Circle(image,new(230,230),128,new Scalar(160,160,160,255),-1);Check.True(Detect(image).Any(c=>c.Label=="Circle"));}),
        ("hover moves from a parent frame into a newly containing child",()=>
        {
            var parent=new RegionCandidate(RegionShape.Rectangle(new(0,0,700,500)),.95,"Panel");var child=new RegionCandidate(RegionShape.Rectangle(new(200,100,200,200)),.95,"Panel");
            var s=new RegionSession();s.Begin();s.Update([parent,child],new(30,30));Check.Equal(parent,s.Selected);s.Update([parent,child],new(300,200));Check.Equal(child,s.Selected);
        }),
        ("different masks with identical bounds are different targets",()=>
        {
            var triangle=new RegionCandidate(RegionShape.Freehand([new(100,100),new(300,100),new(200,250)]),.95,"Outline");
            var diamond=new RegionCandidate(RegionShape.Freehand([new(200,100),new(300,175),new(200,250),new(100,175)]),.95,"Outline");
            var s=new RegionSession();s.Begin();s.Update([triangle],new(200,175));s.Update([diamond],new(200,175));Check.Equal(diamond,s.Selected);
        })
    };
    private static Mat Canvas()=>new(600,800,MatType.CV_8UC4,new Scalar(20,20,20,255));
    private static IReadOnlyList<RegionCandidate> Detect(Mat image)
    {var bytes=new byte[image.Rows*image.Cols*4];Marshal.Copy(image.Data,bytes,0,bytes.Length);return new BoxDetector().Detect(new(bytes,image.Cols,image.Rows,1,new(0,0,image.Cols,image.Rows)));}
    private static double IoU(PixelRect a,PixelRect b){var i=a.Intersection(b);var n=i.Width*i.Height;return n/(a.Width*a.Height+b.Width*b.Height-n);}
}
