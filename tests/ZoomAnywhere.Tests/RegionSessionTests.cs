using ZoomAnywhere.Core;
using ZoomAnywhere.Core.Regions;
using ZoomAnywhere.Detection;
using OpenCvSharp;
using System.Runtime.InteropServices;

namespace ZoomAnywhere.Tests;

internal static class RegionSessionTests
{
    private static readonly RegionCandidate Small=new(RegionShape.Rectangle(new(100,100,200,150)),.95,"Panel");
    private static readonly RegionCandidate Large=new(RegionShape.Rectangle(new(20,20,600,400)),.95,"Panel");
    internal static IEnumerable<(string,Action)> All=>new (string,Action)[]
    {
        ("preview chooses nested content and cycles outward",()=> {var s=new RegionSession();s.Begin();s.Update([Large,Small],new(150,150));Check.Equal(Small,s.Selected);s.Cycle(false);Check.Equal(Large,s.Selected);s.Cycle(true);Check.Equal(Small,s.Selected);}),
        ("window candidate requires explicit cycling",()=>{var s=new RegionSession();s.Begin();var window=Large with {ExplicitOnly=true};s.Update([window],new(150,150));Check.Equal<RegionCandidate?>(null,s.Selected);s.Cycle(false);Check.Equal(window,s.Selected);}),
        ("small edge jitter preserves preview boundary",()=>{var s=new RegionSession();s.Begin();s.Update([Small,Large],new(150,150));var jitter=Small with{Shape=RegionShape.Rectangle(new(102,101,199,150)),Confidence=.89};s.Update([Large,jitter],new(150,150));Check.Equal(Small,s.Selected);s.Update([Large],new(500,300));Check.Equal(Large,s.Selected);}),
        ("first scroll locks a region against detection changes",()=>{var s=new RegionSession();s.Begin();s.Update([Small],new(150,150));Check.True(s.Wheel(120,new(150,150),8));s.Update([Large],new(150,150));Check.Equal(Small,s.Selected);Check.True(s.Locked);}),
        ("first scroll cannot lock a stale target outside its outline",()=>{var s=new RegionSession();s.Begin();s.Update([Small],new(150,150));Check.False(s.Wheel(120,new(500,300),8));Check.False(s.Locked);Check.Near(1,s.Scale);}),
        ("release clears overlay state",()=>{var s=new RegionSession();s.Begin();s.Update([Small],new(150,150));s.Wheel(120,new(150,150),8);s.End();Check.False(s.Active);Check.Equal<RegionCandidate?>(null,s.Selected);Check.Near(1,s.Scale);}),
        ("remembered manual shape has priority",()=> {var manual=Large with{Manual=true};var s=new RegionSession();s.Begin();s.Update([Small,manual],new(150,150));Check.Equal(manual,s.Selected);}),
        ("shape cache reuses matching window geometry",()=> {var c=new ShapeCache();c.Store(new(1,2,3),Small.Shape,800,600);Check.True(c.TryGet(new(1,2,3),800,600,out _));}),
        ("shape cache invalidates resized window",()=> {var c=new ShapeCache();c.Store(new(1,2,3),Small.Shape,800,600);Check.False(c.TryGet(new(1,2,3),900,600,out _));Check.False(c.TryGet(new(1,2,3),800,600,out _));}),
        ("shape cache does not reuse a recycled process",()=> {var c=new ShapeCache();c.Store(new(1,2,3),Small.Shape,800,600);Check.False(c.TryGet(new(1,2,4),800,600,out _));}),
        ("closed window clears its remembered shape",()=> {var c=new ShapeCache();c.Store(new(1,2,3),Small.Shape,800,600);c.RemoveWindow(1);Check.False(c.TryGet(new(1,2,3),800,600,out _));}),
        ("concave shape can exclude foreign child rectangle",()=> {var s=RegionShape.Freehand([new(0,0),new(100,0),new(100,30),new(30,30),new(30,100),new(0,100)]);Check.False(s.Intersects(new(50,50,20,20)));Check.True(s.Intersects(new(10,50,20,20)));}),
        ("zoom sampling cannot expose a blocked child in a freehand notch",()=>
        {var s=RegionShape.Freehand([new(0,0),new(100,0),new(100,20),new(20,20),new(20,100),new(0,100)]);var crop=RegionCrop.Zoom(s.Bounds,s.Bounds,2,new(90,10));Check.False(InspectionSafety.Allows(s,crop,new(0,0,100,100),false,area=>!area.Intersects(new(45,45,10,10))));}),
        ("source filtering footprint also excludes neighboring blocked pixels",()=>
        {var s=RegionShape.Rectangle(new(0,0,100,100));Check.False(InspectionSafety.Allows(s,new(25,25,50,50),s.Bounds,false,area=>!area.Intersects(new(75.2,30,.5,5)) || area.Bounds==s.Bounds));}),
        ("static capture remains usable after initial frame",()=>Check.False(InspectionSafety.CaptureExpired(true,TimeSpan.FromSeconds(3)))),
        ("initial capture still has a bounded deadline",()=>Check.True(InspectionSafety.CaptureExpired(false,TimeSpan.FromSeconds(3)))),
        ("pooled texture cannot hide changed frame content size",()=>Check.False(InspectionSafety.FrameMatches(new(0,0,100,100),80,90,100,100))),
        ("detector recognizes nested light panels",()=>DetectFixture(false)),
        ("detector recognizes nested dark panels",()=>DetectFixture(true)),
        ("detector recognizes rounded panel among text and line noise",()=>
        {
            using var image=new Mat(600,800,MatType.CV_8UC4,new Scalar(245,245,245,255));var fill=new Scalar(45,45,48,255);
            Cv2.Rectangle(image,new Rect(138,130,364,260),fill,-1);Cv2.Rectangle(image,new Rect(120,148,400,224),fill,-1);
            foreach(var point in new[]{new OpenCvSharp.Point(138,148),new(502,148),new(138,372),new(502,372)})Cv2.Circle(image,point,18,fill,-1);
            Cv2.PutText(image,"Document 123",new(30,60),HersheyFonts.HersheySimplex,1,new Scalar(30,30,30,255),2);
            for(var n=0;n<8;n++)Cv2.Line(image,new(40,440+n*16),new(600-n*35,440+n*16),new Scalar(180,180,180,255));
            Check.True(new BoxDetector().Detect(Frame(image)).Any(c=>IoU(c.Shape.Bounds,new(120,130,400,260))>.9));
        }),
        ("uniform image does not invent a target",()=> {using var image=new Mat(500,700,MatType.CV_8UC4,new Scalar(245,245,245,255));Check.Equal(0,new BoxDetector().Detect(Frame(image)).Count);})
    };

    private static void DetectFixture(bool dark)
    {
        using var image=new Mat(600,800,MatType.CV_8UC4,dark?new Scalar(22,22,22,255):new Scalar(246,246,246,255));
        Cv2.Rectangle(image,new Rect(40,40,700,500),dark?new Scalar(55,55,55,255):new Scalar(205,205,205,255),2);
        Cv2.Rectangle(image,new Rect(120,130,400,260),dark?new Scalar(95,95,95,255):new Scalar(40,40,40,255),-1);
        var found=new BoxDetector().Detect(Frame(image));
        Check.True(found.Any(c=>IoU(c.Shape.Bounds,new(120,130,400,260))>.9));
        Check.True(found.Any(c=>IoU(c.Shape.Bounds,new(40,40,700,500))>.9));
    }
    private static DetectionFrame Frame(Mat image)
    {var bytes=new byte[image.Rows*image.Cols*4];Marshal.Copy(image.Data,bytes,0,bytes.Length);return new(bytes,image.Cols,image.Rows,1,new(0,0,image.Cols,image.Rows));}
    private static double IoU(PixelRect a,PixelRect b)
    {var i=a.Intersection(b);return i.Width*i.Height/(a.Width*a.Height+b.Width*b.Height-i.Width*i.Height);}
}
