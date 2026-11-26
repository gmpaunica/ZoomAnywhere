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
        ("ordinary panel retains a distinct concave control",()=>
        {
            using var image=Canvas();Cv2.Rectangle(image,new Rect(40,40,700,500),new Scalar(75,75,75,255),-1);
            Cv2.FillPoly(image,[new OpenCvSharp.Point[]{new(100,100),new(400,100),new(400,160),new(160,160),new(160,380),new(100,380)}],new Scalar(180,180,180,255));
            var candidates=Detect(image);var s=new RegionSession();s.Begin();s.Update(candidates,new(120,300));
            Check.True(s.Selected is not null && IoU(s.Selected.Shape.Bounds,new(100,100,300,280))>.94);
            Check.False(s.Selected!.Shape.Contains(new(300,300)));
        }),
        ("flat circular panel retains a nested geometric control",()=>
        {
            using var image=Canvas();Cv2.Circle(image,new(300,280),180,new Scalar(180,180,180,255),-1);
            Cv2.Rectangle(image,new Rect(250,230,100,100),new Scalar(80,80,80,255),-1);
            var candidates=Detect(image);Check.True(candidates.Any(c=>c.Label=="Rectangle" && !c.ExplicitOnly));
            var s=new RegionSession();s.Begin();s.Update(candidates,new(300,280));Check.Equal("Rectangle",s.Selected!.Label);s.Cycle(false);Check.Equal("Circle",s.Selected!.Label);
        }),
        ("rounded picture frame outranks texture while detail remains reachable by Tab",()=>
        {
            using var image=Canvas();var color=new Scalar(100,100,100,255);
            Cv2.Rectangle(image,new Rect(140,100,320,300),color,-1);Cv2.Rectangle(image,new Rect(100,140,400,220),color,-1);
            foreach(var p in new[]{new OpenCvSharp.Point(140,140),new(460,140),new(140,360),new(460,360)})Cv2.Circle(image,p,40,color,-1);
            for(var y=150;y<350;y+=16)for(var x=150;x<450;x+=16)
                Cv2.Rectangle(image,new Rect(x,y,16,16),new Scalar((x*7+y)%220+25,(x+y*3)%220+25,(x*3+y*7)%220+25,255),-1);
            Cv2.Rectangle(image,new Rect(210,200,100,100),new Scalar(240,240,240,255),-1);
            var candidates=Detect(image);var s=new RegionSession();s.Begin();s.Update(candidates,new(260,250));
            Check.True(s.Selected is not null && IoU(s.Selected.Shape.Bounds,new(100,100,400,300))>.94);
            Check.True(candidates.Any(c=>IoU(c.Shape.Bounds,new(210,200,100,100))>.9));
            var reached=false;for(var i=0;i<s.CandidateCount;i++){s.Cycle(false);if(IoU(s.Selected!.Shape.Bounds,new(210,200,100,100))>.9)reached=true;}
            Check.True(reached);
        }),
        ("near whole client boundary is never an automatic target",()=>
        {using var image=Canvas();Cv2.Rectangle(image,new Rect(3,3,794,594),new Scalar(220,220,220,255),2);Check.Equal(0,Detect(image).Count);}),
        ("large inset ellipse is not confused with the client perimeter",()=>
        {
            using var image=Canvas();Cv2.Ellipse(image,new(400,300),new(382,275),0,0,360,new Scalar(210,210,210,255),-1);
            Check.True(Detect(image).Any(c=>c.Label=="Ellipse" && IoU(c.Shape.Bounds,new(18,25,764,550))>.94));
        }),
        ("equal luminance colors retain their visible circular boundary",()=>
        {
            using var image=new Mat(600,800,MatType.CV_8UC4,new Scalar(0,130,0,255));
            Cv2.Circle(image,new(300,280),120,new Scalar(0,0,255,255),-1);
            Check.True(Detect(image).Any(c=>c.Label=="Circle" && IoU(c.Shape.Bounds,new(180,160,240,240))>.94));
        }),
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
        ("hover selects a distinct child nearly as large as its parent",()=>
        {
            var parent=new RegionCandidate(RegionShape.Rectangle(new(100,100,200,200)),.95,"Panel");
            var child=new RegionCandidate(RegionShape.Rectangle(new(104,105,192,190)),.95,"Panel");
            var s=new RegionSession();s.Begin();s.Update([parent,child],new(101,101));Check.Equal(parent,s.Selected);
            s.Update([parent,child],new(200,200));Check.Equal(child,s.Selected);
        }),
        ("Tab preference ends when the pointer leaves its target group",()=>
        {
            var parent=new RegionCandidate(RegionShape.Rectangle(new(100,100,200,200)),.95,"Panel");
            var child=new RegionCandidate(RegionShape.Rectangle(new(140,140,100,100)),.95,"Panel");
            var other=parent with{Shape=parent.Shape.Translate(new(300,0))};
            var inner=child with{Shape=child.Shape.Translate(new(300,0))};
            var s=new RegionSession();s.Begin();s.Update([parent,child,other,inner],new(180,180));s.Cycle(false);Check.Equal(parent,s.Selected);
            s.Update([parent,child,other,inner],new(401,101));Check.Equal(other,s.Selected);
            s.Update([parent,child,other,inner],new(480,180));Check.Equal(inner,s.Selected);
        }),
        ("different masks with identical bounds are different targets",()=>
        {
            var triangle=new RegionCandidate(RegionShape.Freehand([new(100,100),new(300,100),new(200,250)]),.95,"Outline");
            var diamond=new RegionCandidate(RegionShape.Freehand([new(200,100),new(300,175),new(200,250),new(100,175)]),.95,"Outline");
            var s=new RegionSession();s.Begin();s.Update([triangle],new(200,175));s.Update([diamond],new(200,175));Check.Equal(diamond,s.Selected);
        }),
        ("deep narrow boundary changes replace the preview mask",()=>
        {
            var plain=new RegionCandidate(RegionShape.Freehand([new(100,100),new(400,100),new(400,400),new(100,400)]),.95,"Outline");
            var notch=plain with{Shape=RegionShape.Freehand([new(100,100),new(400,100),new(400,120),new(300,120),new(300,128),new(400,128),new(400,400),new(100,400)])};
            var s=new RegionSession();s.Begin();s.Update([plain],new(200,250));s.Update([notch],new(200,250));
            Check.Equal(notch,s.Selected);Check.False(s.Selected!.Shape.Contains(new(350,124)));
        }),
        ("detector retains a deeply notched outline beside a similar rectangle",()=>
        {
            using var image=Canvas();Cv2.Rectangle(image,new Rect(100,100,301,301),new Scalar(240,240,240,255),1);
            Cv2.FillPoly(image,[new OpenCvSharp.Point[]{new(104,104),new(396,104),new(396,121),new(296,121),new(296,129),new(396,129),new(396,396),new(104,396)}],new Scalar(140,140,140,255));
            Check.True(Detect(image).Any(c=>IoU(c.Shape.Bounds,new(104,104,292,292))>.94 && !c.Shape.Contains(new(350,125))));
        })
    };
    private static Mat Canvas()=>new(600,800,MatType.CV_8UC4,new Scalar(20,20,20,255));
    private static IReadOnlyList<RegionCandidate> Detect(Mat image)
    {var bytes=new byte[image.Rows*image.Cols*4];Marshal.Copy(image.Data,bytes,0,bytes.Length);return new BoxDetector().Detect(new(bytes,image.Cols,image.Rows,1,new(0,0,image.Cols,image.Rows)));}
    private static double IoU(PixelRect a,PixelRect b){var i=a.Intersection(b);var n=i.Width*i.Height;return n/(a.Width*a.Height+b.Width*b.Height-n);}
}
