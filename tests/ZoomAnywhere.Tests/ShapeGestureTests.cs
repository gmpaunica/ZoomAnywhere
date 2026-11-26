using ZoomAnywhere.Core;

namespace ZoomAnywhere.Tests;

internal static class ShapeGestureTests
{
    internal static IEnumerable<(string,Action)> All=>new (string,Action)[]
    {
        ("accepted no-target gesture cannot become browser page zoom",()=>{var lease=new ShapeWheelLease();lease.Accept();Check.True(lease.Consume(true,true));}),
        ("capture ending retains wheel isolation until chord release",()=>{var hold=new HoldState();hold.Press(true);var lease=new ShapeWheelLease();lease.Accept();hold.ObserveSession(1,1,false);Check.False(hold.Active);Check.True(lease.Consume(true,true));Check.False(lease.Consume(false,true));}),
        ("focus or approval loss ends wheel ownership permanently for that press",()=>{var lease=new ShapeWheelLease();lease.Accept();Check.False(lease.Consume(true,false));Check.False(lease.Consume(true,true));}),
        ("unaccepted shortcut and ordinary wheel remain unchanged",()=>{var lease=new ShapeWheelLease();Check.False(lease.Consume(true,true));lease.Accept();lease.Release();Check.False(lease.Consume(true,true));}),
        ("ending a gesture preserves any already consumed click release",()=>{var lease=new ShapeWheelLease();lease.Accept();var gate=new InputGate();Check.True(gate.Button(1,true,true).Consume);lease.Release();Check.True(gate.Button(1,false,false).Consume);Check.False(gate.Button(2,true,false).Consume);})
    };
}
