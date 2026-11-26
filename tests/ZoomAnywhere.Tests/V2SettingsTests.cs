using ZoomAnywhere.Core;
using ZoomAnywhere.Storage;

namespace ZoomAnywhere.Tests;

internal static class V2SettingsTests
{
    private const string Legacy="""{"Version":1,"ApprovedApps":["C:\\Apps\\browser.exe"],"BlockedApps":["C:\\Apps\\game.exe"],"Modifier":0,"MaximumZoom":4,"StartAtLogin":false}""";
    internal static IEnumerable<(string,Action)> All=>new (string,Action)[]
    {
        ("v1 migration preserves approvals and exclusions",()=>WithPath(path=> {File.WriteAllText(path,Legacy);var loaded=new SettingsStore(path).Load();Check.Equal(2,loaded.Settings.Version);Check.Equal(@"C:\Apps\game.exe",loaded.Settings.BlockedApps.Single());Check.Equal(@"C:\Apps\browser.exe",loaded.Settings.ApprovedApps.Single());Check.Near(4,loaded.Settings.MaximumZoom);})),
        ("v1 migration backs up original document before saving",()=>WithPath(path=> {File.WriteAllText(path,Legacy);var store=new SettingsStore(path);store.Save(store.Load().Settings);Check.Equal(Legacy,File.ReadAllText(path+".v1.bak"));})),
        ("enabled startup migration points at new executable before v2 persists",()=>{var command="old.exe";SettingsUpgrade.Save(new(){StartAtLogin=true},_=>Check.Equal("new.exe",command),()=>{var old=command;return ()=>command=old;},_=>command="new.exe");Check.Equal("new.exe",command);}),
        ("failed migration restores exact previous startup command",()=>{var command="old.exe --custom";Check.Throws<IOException>(()=>SettingsUpgrade.Save(new(){StartAtLogin=true},_=>{Check.Equal("new.exe",command);throw new IOException("disk");},()=>{var old=command;return ()=>command=old;},_=>command="new.exe"));Check.Equal("old.exe --custom",command);}),
        ("same-schema app upgrade refreshes enabled startup path",()=>{var command="v0.2.exe";var changed=SettingsUpgrade.RefreshStartup(new(){StartAtLogin=true},command,"v0.3.exe",()=>{var old=command;return ()=>command=old;},_=>command="v0.3.exe");Check.True(changed);Check.Equal("v0.3.exe",command);}),
        ("disabled or already-current startup is untouched",()=>{var calls=0;Check.False(SettingsUpgrade.RefreshStartup(new(),"old","new",()=>()=>{},_=>calls++));Check.False(SettingsUpgrade.RefreshStartup(new(){StartAtLogin=true},"current","current",()=>()=>{},_=>calls++));Check.Equal(0,calls);}),
        ("failed app-version startup refresh restores exact registration",()=>{var command="old.exe --background";Check.Throws<IOException>(()=>SettingsUpgrade.RefreshStartup(new(){StartAtLogin=true},command,"new.exe",()=>{var old=command;return ()=>command=old;},_=>{command="partial";throw new IOException("registry");}));Check.Equal("old.exe --background",command);}),
        ("v2 appearance and shortcuts roundtrip",()=>WithPath(path=> {var store=new SettingsStore(path);store.Save(new() {Version=2,Theme=ThemePreference.Dark,Mode=ZoomMode.Screen,Activation=new(ShortcutModifiers.Control|ShortcutModifiers.Shift,0x47)});var value=store.Load().Settings;Check.Equal(ThemePreference.Dark,value.Theme);Check.Equal(ZoomMode.Screen,value.Mode);Check.Equal(0x47,value.Activation.Key);})),
        ("reserved Alt F4 binding is rejected",()=>Check.Throws<ArgumentException>(()=>new ShortcutBinding(ShortcutModifiers.Alt,0x73).Validate())),
        ("Windows and F12 bindings are rejected",()=> {Check.Throws<ArgumentException>(()=>new ShortcutBinding(ShortcutModifiers.Windows,0x47).Validate());Check.Throws<ArgumentException>(()=>new ShortcutBinding(ShortcutModifiers.Control,0x7B).Validate());}),
        ("duplicate command bindings are rejected",()=> {var value=new AppSettings();Check.Throws<ArgumentException>(()=>(value with {Draw=value.Activation}).Validate());}),
        ("shortcut display names explain the held chord",()=>Check.Equal("Ctrl + Alt + Space",ShortcutBinding.DefaultActivation.DisplayText)),
        ("failed save rolls back startup and live settings",()=> {var old=new AppSettings();var live=old;var startup=false;var tx=new SettingsTransaction(old,_=>throw new IOException("disk"),v=>startup=v,v=>live=v);Check.Throws<IOException>(()=>tx.Apply(old with {MaximumZoom=4,StartAtLogin=true}));Check.False(startup);Check.Near(8,live.MaximumZoom);Check.Equal(old,tx.Current);}),
        ("failed settings save restores exact startup registration",()=>{var old=new AppSettings(){StartAtLogin=true};string? command="old.exe --custom";var tx=new SettingsTransaction(old,_=>throw new IOException("disk"),enabled=>command=enabled?"new.exe":null,_=>{},()=>{var previous=command;return ()=>command=previous;});Check.Throws<IOException>(()=>tx.Apply(old with{StartAtLogin=false}));Check.Equal("old.exe --custom",command);}),
        ("failed runtime change does not persist settings",()=> {var old=new AppSettings();var written=false;var tx=new SettingsTransaction(old,_=>written=true,_=>{},v=>{if(v.MaximumZoom==4)throw new InvalidOperationException("runtime");});Check.Throws<InvalidOperationException>(()=>tx.Apply(old with {MaximumZoom=4}));Check.False(written);Check.Equal(old,tx.Current);}),
        ("successful transaction commits all settings",()=> {var old=new AppSettings();AppSettings? saved=null;var startup=false;var tx=new SettingsTransaction(old,v=>saved=v,v=>startup=v,_=>{});var next=old with{StartAtLogin=true,MaximumZoom=3};tx.Apply(next);Check.Equal(next,saved);Check.True(startup);Check.Equal(next,tx.Current);})
    };
    private static void WithPath(Action<string> test)
    {
        var root=Path.Combine(Path.GetTempPath(),"ZoomAnywhere-v2-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{test(Path.Combine(root,"settings.json"));}finally{foreach(var file in Directory.GetFiles(root))File.Delete(file);Directory.Delete(root);}
    }
}
