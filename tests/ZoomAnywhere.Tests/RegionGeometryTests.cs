using ZoomAnywhere.Core;
using ZoomAnywhere.Core.Regions;

namespace ZoomAnywhere.Tests;

internal static class RegionGeometryTests
{
    internal static IEnumerable<(string,Action)> All => new (string,Action)[]
    {
        ("rectangle includes interior but excludes exterior",()=> {var s=RegionShape.Rectangle(new(100,50,300,200));Check.True(s.Contains(new(200,100)));Check.False(s.Contains(new(99,100)));}),
        ("freehand clipping preserves concave exterior",()=> {var s=RegionShape.Freehand([new(0,0),new(100,0),new(100,30),new(30,30),new(30,100),new(0,100)]);Check.True(s.Contains(new(15,80)));Check.False(s.Contains(new(80,80)));}),
        ("shape move preserves its local boundary",()=> {var s=RegionShape.Rectangle(new(100,50,300,200)).Translate(new(-500,200));Check.Equal(new PixelRect(-400,250,300,200),s.Bounds);Check.True(s.Contains(new(-300,300)));}),
        ("degenerate freehand shape is rejected",()=>Check.Throws<ArgumentException>(()=>RegionShape.Freehand([new(0,0),new(10,0),new(20,0)]))),
        ("region crop anchors at the pointer",()=> {var c=RegionCrop.Zoom(new(100,50,400,200),new(100,50,400,200),2,new(200,100));Check.Equal(new PixelRect(150,75,200,100),c);}),
        ("region crop never samples outside selected bounds",()=> {var c=RegionCrop.Zoom(new(100,50,400,200),new(100,50,400,200),2,new(499,249));Check.Equal(new PixelRect(299.5,149.5,200,100),c);}),
        ("pan clamps crop to region boundaries",()=> {var c=RegionCrop.Pan(new(100,50,400,200),new(300,150,200,100),new(1000,1000));Check.Equal(new PixelRect(300,150,200,100),c);}),
        ("edge touching is not policy overlap",()=>Check.False(new PixelRect(0,0,100,100).Intersects(new(100,0,50,50)))),
        ("intersection clips a proposed region",()=>Check.Equal(new PixelRect(50,25,50,75),new PixelRect(0,0,100,100).Intersection(new(50,25,100,100))))
    };
}
