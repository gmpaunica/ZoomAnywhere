using ZoomAnywhere.Core;
using ZoomAnywhere.Storage;

namespace ZoomAnywhere.Tests;

internal static class SettingsTests
{
    internal static IEnumerable<(string, Action)> All => new (string, Action)[]
    {
        ("first launch has no approved applications", () => InFolder(path => { var loaded=new SettingsStore(path).Load(); Check.True(loaded.FirstRun); Check.Equal(0,loaded.Settings.ApprovedApps.Length); Check.Equal<string?>(null,loaded.Error); })),
        ("approved apps and controls roundtrip atomically", () => InFolder(path => { var store=new SettingsStore(path); store.Save(new() {ApprovedApps=[@"C:\Apps\browser.exe"],Modifier=ZoomModifier.ControlAlt,MaximumZoom=4}); var loaded=store.Load(); Check.False(loaded.FirstRun); Check.Equal(ZoomModifier.ControlAlt,loaded.Settings.Modifier); Check.Equal(@"C:\Apps\browser.exe",loaded.Settings.ApprovedApps.Single()); Check.Near(4,loaded.Settings.MaximumZoom); Check.Equal(1,Directory.GetFiles(Path.GetDirectoryName(path)!).Length); })),
        ("overwriting settings produces valid updated data", () => InFolder(path => { var store=new SettingsStore(path); store.Save(new()); store.Save(new() {MaximumZoom=3}); Check.Near(3,store.Load().Settings.MaximumZoom); })),
        ("corrupt settings fail closed with explanation", () => InFolder(path => { File.WriteAllText(path,"{broken"); var loaded=new SettingsStore(path).Load(); Check.True(loaded.Error is not null); Check.Equal(0,loaded.Settings.ApprovedApps.Length); Check.False(loaded.FirstRun); })),
        ("unknown settings version fails closed", () => InFolder(path => { File.WriteAllText(path,"{\"Version\":99,\"ApprovedApps\":[\"C:\\\\Apps\\\\browser.exe\"]}"); Check.True(new SettingsStore(path).Load().Error is not null); })),
        ("invalid zoom limit fails closed", () => InFolder(path => { File.WriteAllText(path,"{\"MaximumZoom\":100}"); Check.True(new SettingsStore(path).Load().Error is not null); })),
        ("invalid executable paths cannot be saved", () => InFolder(path => Check.Throws<ArgumentException>(() => new SettingsStore(path).Save(new() {ApprovedApps=["relative.exe"]})))),
        ("game folder approval cannot be saved", () => InFolder(path => Check.Throws<ArgumentException>(() => new SettingsStore(path).Save(new() {ApprovedApps=[@"D:\Steam\steamapps\common\Game\game.exe"]})))),
        ("recovery leaves another magnifier alone", () => Check.False(RecoveryPolicy.ShouldReset(true,new(2,100,200),new(3,50,70)))),
        ("recovery resets only the recorded owned transform", () => Check.True(RecoveryPolicy.ShouldReset(true,new(2,100,200),new(2,100,200)))),
        ("recovery never resets an unowned transform", () => Check.False(RecoveryPolicy.ShouldReset(false,new(2,100,200),new(2,100,200)))),
        ("recovery does not claim neutral display", () => Check.False(RecoveryPolicy.ShouldReset(true,ZoomTransform.Identity,ZoomTransform.Identity)))
    };

    private static void InFolder(Action<string> test)
    {
        var root=Path.Combine(Path.GetTempPath(),"ZoomAnywhere-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try { test(Path.Combine(root,"settings.json")); }
        finally { foreach(var file in Directory.GetFiles(root)) File.Delete(file); Directory.Delete(root); }
    }
}
