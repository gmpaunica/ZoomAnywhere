using ZoomAnywhere.Core;

namespace ZoomAnywhere.Tests;

internal static class InputTests
{
    internal static IEnumerable<(string, Action)> All => new (string, Action)[]
    {
        ("exact Ctrl chord matches default", () => Check.True(InputGate.Matches(ZoomModifier.Control,true,false,false,false))),
        ("extra Alt does not match default", () => Check.False(InputGate.Matches(ZoomModifier.Control,true,true,false,false))),
        ("extra Shift never starts zoom", () => Check.False(InputGate.Matches(ZoomModifier.Control,true,false,true,false))),
        ("Windows key never starts zoom", () => Check.False(InputGate.Matches(ZoomModifier.Control,true,false,false,true))),
        ("Ctrl Alt alternative requires both", () => { Check.False(InputGate.Matches(ZoomModifier.ControlAlt,true,false,false,false)); Check.True(InputGate.Matches(ZoomModifier.ControlAlt,true,true,false,false)); }),
        ("first click and release are both consumed", () => { var g=new InputGate(); Check.Equal(new InputDecision(true,true),g.Button(1,true,true)); Check.Equal(new InputDecision(true,false),g.Button(1,false,false)); }),
        ("ordinary click passes through", () => { var g=new InputGate(); Check.False(g.Button(1,true,false).Consume); Check.False(g.Button(1,false,false).Consume); }),
        ("second button after reset does not lose pending release", () => { var g=new InputGate(); g.Button(1,true,true); g.Button(2,true,false); Check.True(g.Button(1,false,false).Consume); Check.False(g.Button(2,false,false).Consume); }),
        ("escape key repeat and release are consumed", () => { var g=new InputGate(); Check.Equal(new InputDecision(true,true),g.Key(27,true,true)); Check.True(g.Key(27,true,false).Consume); Check.True(g.Key(27,false,false).Consume); }),
        ("typing exits before key passes", () => { var g=new InputGate(); Check.Equal(new InputDecision(false,true),g.Key(65,true,true)); }),
        ("failed native reset suppresses a fresh typing key and release", () =>
        {
            var m=new FakeMagnifier(); using var s=new ZoomSession(m,new(0,0,1920,1080)); s.Wheel(120,new(600,400)); m.FailApply=true;
            var g=new InputGate(); var result=g.Key(13,true,s.IsZoomed,() => {s.Reset();return !s.IsZoomed;});
            Check.True(result.Consume); Check.True(s.IsZoomed); Check.True(g.Key(13,false,s.IsZoomed).Consume);
        }),
        ("escape held before zoom keeps its forwarded release", () => { var g=new InputGate(); Check.False(g.Key(27,true,false).Consume); Check.Equal(new InputDecision(false,true),g.Key(27,true,true)); Check.False(g.Key(27,false,false).Consume); }),
        ("failed reset consumes repeat without swallowing a forwarded release", () => { var g=new InputGate(); g.Key(13,true,false); Check.True(g.Key(13,true,true,() => false).Consume); Check.False(g.Key(13,false,true).Consume); }),
        ("releasing modifier preserves zoom", () => { var g=new InputGate(); Check.Equal(new InputDecision(false,false),g.Key(17,false,true)); }),
        ("unapproved app receives original wheel", () => { var g=new InputGate(); Check.Equal(new InputDecision(false,false),g.Wheel(true,false,false,false)); }),
        ("approved chord consumes wheel without resetting", () => { var g=new InputGate(); Check.Equal(new InputDecision(true,false),g.Wheel(true,true,false,false)); }),
        ("ordinary wheel exits active inspection", () => { var g=new InputGate(); Check.Equal(new InputDecision(true,true),g.Wheel(false,true,false,true)); }),
        ("horizontal wheel exits inspection", () => { var g=new InputGate(); Check.Equal(new InputDecision(true,true),g.Wheel(true,true,true,true)); }),
        ("ineligible target cancels active inspection", () => { var g=new InputGate(); Check.Equal(new InputDecision(true,true),g.Wheel(true,false,false,true)); })
        ,("hold release restores inactive state",()=>{var h=new HoldState();Check.True(h.Press(true));h.Release();Check.False(h.Active);Check.False(h.Blocked);})
        ,("cancel prevents rearming on key repeat",()=>{var h=new HoldState();h.Press(true);h.Cancel();Check.False(h.Press(true));h.Release();Check.True(h.Press(true));})
        ,("focus cancellation while idle permits the next fresh press",()=>{var h=new HoldState();h.Cancel();Check.True(h.Press(true));})
        ,("terminal region failure returns subsequent wheel and click input",()=>{var h=new HoldState();h.Press(true);h.ObserveSession(3,3,false);Check.False(h.Active);Check.True(h.Blocked);var g=new InputGate();Check.False(g.Wheel(h.Active,true,false,h.Active).Consume);Check.False(g.Button(1,true,h.Active).Consume);h.Release();Check.True(h.Press(true));})
        ,("pending and obsolete region replies cannot cancel a fresh hold",()=>{var h=new HoldState();h.Press(true);h.ObserveSession(3,2,false);Check.True(h.Active);h.ObserveSession(3,3,true);Check.True(h.Active);})
        ,("shortcut recorder preserves bare keyboard navigation and confirmation",()=>{Check.Equal(RecorderKeyAction.Traverse,ShortcutRecorder.Route(9,ShortcutModifiers.None));Check.Equal(RecorderKeyAction.Traverse,ShortcutRecorder.Route(9,ShortcutModifiers.Shift));Check.Equal(RecorderKeyAction.Confirm,ShortcutRecorder.Route(13,ShortcutModifiers.None));Check.Equal(RecorderKeyAction.Confirm,ShortcutRecorder.Route(32,ShortcutModifiers.None));Check.Equal(RecorderKeyAction.Cancel,ShortcutRecorder.Route(27,ShortcutModifiers.None));Check.Equal(RecorderKeyAction.Record,ShortcutRecorder.Route(32,ShortcutModifiers.Control|ShortcutModifiers.Alt));})
        ,("unapproved initial press cannot arm after moving apps",()=>{var h=new HoldState();Check.False(h.Press(false));Check.False(h.Press(true));h.Release();Check.True(h.Press(true));})
    };
}
