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
        ("first scroll locks a region against detection changes",()=>{var s=new RegionSession();s.Begin();s.Update([Small],new(150,150));Check.True(s.Wheel(120,new(150,150),8));s.Update([Large],new(150,150));Check.Equal(Small,s.Selected);Check.True(s.Locked);}),
        ("release clears overlay state",()=>{var s=new RegionSession();s.Begin();s.Update([Small],new(150,150));s.Wheel(120,new(150,150),8);s.End();Check.False(s.Active);Check.Equal<RegionCandidate?>(null,s.Selected);Check.Near(1,s.Scale);}),
        ("remembered manual shape has priority",()=> {var manual=Large with{Manual=true};var s=new RegionSession();s.Begin();s.Update([Small,manual],new(150,150));Check.Equal(manual,s.Selected);}),
        ("shape cache reuses matching window geometry",()=> {var c=new ShapeCache();c.Store(new(1,2,3),Small.Shape,800,600);Check.True(c.TryGet(new(1,2,3),800,600,out _));}),
        ("shape cache invalidates resized window",()=> {var c=new ShapeCache();c.Store(new(1,2,3),Small.Shape,800,600);Check.False(c.TryGet(new(1,2,3),900,600,out _));Check.False(c.TryGet(new(1,2,3),800,600,out _));}),
        ("shape cache does not reuse a recycled process",()=> {var c=new ShapeCache();c.Store(new(1,2,3),Small.Shape,800,600);Check.False(c.TryGet(new(1,2,4),800,600,out _));}),
        ("closed window clears its remembered shape",()=> {var c=new ShapeCache();c.Store(new(1,2,3),Small.Shape,800,600);c.RemoveWindow(1);Check.False(c.TryGet(new(1,2,3),800,600,out _));}),
        ("concave shape can exclude foreign child rectangle",()=> {var s=RegionShape.Freehand([new(0,0),new(100,0),new(100,30),new(30,30),new(30,100),new(0,100)]);Check.False(s.Intersects(new(50,50,20,20)));Check.True(s.Intersects(new(10,50,20,20)));}),
        ("detector recognizes nested light panels",()=>DetectFixture(false)),
        ("detector recognizes nested dark panels",()=>DetectFixture(true)),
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
