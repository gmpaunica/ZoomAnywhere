namespace ZoomAnywhere.Core;

[Flags] public enum ShortcutModifiers {None=0,Alt=1,Control=2,Shift=4,Windows=8}
public enum ThemePreference {System,Light,Dark}
public enum ZoomMode {AutoRegion,Screen}
public sealed record ShortcutBinding(ShortcutModifiers Modifiers,int Key)
{
    public static ShortcutBinding DefaultActivation=>new(ShortcutModifiers.Control|ShortcutModifiers.Alt,0x20);
    public static ShortcutBinding DefaultDraw=>new(ShortcutModifiers.Control|ShortcutModifiers.Alt|ShortcutModifiers.Shift,0x44);
    public static ShortcutBinding DefaultPause=>new(ShortcutModifiers.Control|ShortcutModifiers.Alt,0x5A);
    [System.Text.Json.Serialization.JsonIgnore] public string DisplayText
    {
        get
        {
            var parts=new List<string>();
            if(Modifiers.HasFlag(ShortcutModifiers.Control))parts.Add("Ctrl");if(Modifiers.HasFlag(ShortcutModifiers.Alt))parts.Add("Alt");if(Modifiers.HasFlag(ShortcutModifiers.Shift))parts.Add("Shift");if(Modifiers.HasFlag(ShortcutModifiers.Windows))parts.Add("Win");
            parts.Add(Key==32?"Space":Key is >=48 and <=90?((char)Key).ToString():Key is >=112 and <=135?"F"+(Key-111):$"Key {Key}");return string.Join(" + ",parts);
        }
    }
    public void Validate()
    {
        if(Modifiers==ShortcutModifiers.None || (Modifiers & ~(ShortcutModifiers.Control|ShortcutModifiers.Alt|ShortcutModifiers.Shift))!=0)
            throw new ArgumentException("Use Ctrl, Alt or Shift; Windows-key combinations are reserved.");
        if(!(Key==32 || Key is >=48 and <=57 or >=65 and <=90 or >=112 and <=135) || Key==0x7B || (Modifiers==ShortcutModifiers.Alt && Key==0x73))
            throw new ArgumentException("Choose a letter, number, Space or an available function key. This binding is reserved.");
        if(Modifiers==ShortcutModifiers.Control && "ACFLOPRSTVWXYZ".Contains((char)Key))
            throw new ArgumentException("That combination is a common app shortcut. Add another modifier.");
    }
}

public sealed class SettingsTransaction
{
    private readonly Action<AppSettings> persist,runtime;
    private readonly Action<bool> startup;
    private readonly Func<Action>? startupRollback;
    public AppSettings Current {get;private set;}
    public SettingsTransaction(AppSettings initial,Action<AppSettings> persist,Action<bool> startup,Action<AppSettings> runtime,Func<Action>? startupRollback=null)
    {Current=initial;this.persist=persist;this.startup=startup;this.runtime=runtime;this.startupRollback=startupRollback;}
    public void Apply(AppSettings settings)
    {
        settings.Validate();var old=Current;
        var restore=settings.StartAtLogin!=old.StartAtLogin?startupRollback?.Invoke():null;
        try
        {
            runtime(settings);
            if(settings.StartAtLogin!=old.StartAtLogin)startup(settings.StartAtLogin);
            persist(settings);Current=settings;
        }
        catch(Exception original)
        {
            var rollback=new List<Exception>();
            try{runtime(old);}catch(Exception e){rollback.Add(e);}
            if(settings.StartAtLogin!=old.StartAtLogin)try{if(restore is not null)restore();else startup(old.StartAtLogin);}catch(Exception e){rollback.Add(e);}
            if(rollback.Count>0)throw new AggregateException("Settings were not saved and rollback needs attention. Restart ZoomAnywhere.",new[]{original}.Concat(rollback));
            throw;
        }
    }
}
