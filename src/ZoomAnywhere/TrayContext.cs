using Microsoft.Win32;
using ZoomAnywhere.Core;
using ZoomAnywhere.Recovery;
using ZoomAnywhere.Storage;
using ZoomAnywhere.UI;

namespace ZoomAnywhere;

internal sealed class TrayContext : ApplicationContext
{
    private readonly SingleInstance instance;
    private readonly SettingsStore store;
    private readonly RecoveryGuard recovery;
    private readonly InputService input;
    private readonly Icon icon;
    private readonly NotifyIcon tray;
    private readonly ToolStripMenuItem pauseItem,statusItem;
    private readonly System.Windows.Forms.Timer timer;
    private AppSettings settings;
    private readonly string? loadError;
    private SettingsWindow? form;
    private readonly SettingsTransaction transaction;
    private bool migrationPending;
    private bool disposed;

    internal TrayContext(SingleInstance instance,bool background)
    {
        this.instance=instance;
        store=new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZoomAnywhere","settings.json"));
        var loaded=store.Load(); settings=loaded.Settings; loadError=loaded.Error;
        recovery=new();
        try { input=new(settings,loaded.Error is not null,recovery); }
        catch { recovery.Dispose(); throw; }
        migrationPending=loaded.Migrated;
        transaction=new(settings,Persist,StartupRegistration.Set,input.UpdateSettings,StartupRegistration.CaptureRollback);
        if(loaded.Migrated)
        {
            try { Persist(settings); loadError="Hold "+settings.Activation.DisplayText+" and point at a visible shape. Scroll inside its highlighted outline; release to restore. Your previous settings were backed up."; }
            catch(Exception ex) { loadError="Your settings were migrated in memory. Saving the backup failed: "+ex.Message; }
        }
        icon=AppArtwork.CreateIcon();
        var menu=new ContextMenuStrip();
        statusItem=new("ZoomAnywhere") { Enabled=false };
        menu.Items.Add(statusItem); menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Reset zoom",null,(_,_) => input.Reset());
        pauseItem=new("Pause",null,(_,_) => input.TogglePause()); menu.Items.Add(pauseItem);
        menu.Items.Add("Settings…",null,(_,_) => ShowSettings()); menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit",null,(_,_) => ExitThread());
        tray=new NotifyIcon { Icon=icon,Text="ZoomAnywhere",ContextMenuStrip=menu,Visible=true };
        tray.DoubleClick+=(_,_) => ShowSettings();
        timer=new() { Interval=200 };
        timer.Tick+=(_,_) =>
        {
            var state=input.Status;
            statusItem.Text=state.Message;
            pauseItem.Text=state.Paused?"Resume":"Pause";
            var text="ZoomAnywhere — "+state.Message;
            tray.Text=text[..Math.Min(text.Length,120)];
            if(instance.ShowSignal.WaitOne(0)) ShowSettings();
        };
        timer.Start();
        SystemEvents.SessionSwitch+=OnSession;
        SystemEvents.PowerModeChanged+=OnPower;
        SystemEvents.DisplaySettingsChanged+=OnDisplay;
        if(!migrationPending)
            try{StartupRegistration.Refresh(settings);}catch(Exception ex){loadError="Startup path could not be updated: "+ex.Message;}
        if(loaded.FirstRun || !background) ShowSettings();
    }

    private void ShowSettings()
    {
        input.Reset();
        if(form is null)
        {
            form=new(settings,() => input.Status,Save,input.TogglePause,input.SetRecording,input.CheckBinding,loadError);
            form.Closed+=(_,_) => form=null;
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(form);
            form.Show();
        }
        else { if(form.WindowState==System.Windows.WindowState.Minimized) form.WindowState=System.Windows.WindowState.Normal; form.Show(); form.Activate(); }
    }

    private void Save(AppSettings value)
    {
        transaction.Apply(value); settings=transaction.Current;
    }
    private void Persist(AppSettings value)
    {
        if(migrationPending){SettingsUpgrade.Save(value,store.Save,StartupRegistration.CaptureRollback,StartupRegistration.Set);migrationPending=false;}
        else store.Save(value);
    }

    private void OnSession(object sender,SessionSwitchEventArgs args) => input.ResetForSystemChange();
    private void OnPower(object sender,PowerModeChangedEventArgs args) => input.ResetForSystemChange();
    private void OnDisplay(object? sender,EventArgs args) => input.ResetForSystemChange(true);
    internal void EmergencyReset() => input.Reset();

    protected override void ExitThreadCore()
    { input.Reset(); base.ExitThreadCore(); }

    protected override void Dispose(bool disposing)
    {
        if(disposing && !disposed)
        {
            disposed=true; timer.Stop(); timer.Dispose();
            SystemEvents.SessionSwitch-=OnSession; SystemEvents.PowerModeChanged-=OnPower; SystemEvents.DisplaySettingsChanged-=OnDisplay;
            form?.Close();
            input.Dispose(); recovery.Dispose();
            tray.Visible=false; tray.ContextMenuStrip?.Dispose(); tray.Dispose(); icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
