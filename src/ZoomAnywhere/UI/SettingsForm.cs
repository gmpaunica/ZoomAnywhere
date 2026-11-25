using ZoomAnywhere.Core;
using ZoomAnywhere.Native;

namespace ZoomAnywhere.UI;

internal sealed class SettingsForm : Form
{
    private static readonly Color Ink=Color.FromArgb(26,42,53), Muted=Color.FromArgb(91,106,119), Accent=Color.FromArgb(20,91,99);
    private readonly ListBox approved=new(),blocked=new();
    private readonly ComboBox modifier=new() { DropDownStyle=ComboBoxStyle.DropDownList };
    private readonly NumericUpDown maximum=new() { Minimum=2,Maximum=8,DecimalPlaces=0,Width=80 };
    private readonly CheckBox startup=new() { Text="Start at sign-in",AutoSize=true };
    private readonly Label liveStatus=new() { AutoSize=true,ForeColor=Ink,Font=new("Segoe UI Semibold",11) };
    private readonly Label feedback=new() { AutoSize=true,ForeColor=Muted };
    private readonly Button pause=new() { AutoSize=true,Text="Pause" };
    private readonly System.Windows.Forms.Timer statusTimer=new() { Interval=200 };
    private readonly Func<ServiceStatus> getStatus;
    private readonly Action<AppSettings> save;
    private readonly Action togglePause;

    internal SettingsForm(AppSettings settings,Func<ServiceStatus> getStatus,Action<AppSettings> save,Action togglePause,string? loadError=null)
    {
        this.getStatus=getStatus; this.save=save; this.togglePause=togglePause;
        Text="ZoomAnywhere"; Icon=AppArtwork.CreateIcon();
        Font=new("Segoe UI",10); ForeColor=Ink; BackColor=Color.FromArgb(246,248,250);
        AutoScaleMode=AutoScaleMode.Dpi; AutoScaleDimensions=new(96,96);
        ClientSize=new(900,850); MinimumSize=new(780,650); StartPosition=FormStartPosition.CenterScreen;
        var viewport=new Panel { Dock=DockStyle.Fill,AutoScroll=true };
        var root=new TableLayoutPanel { Dock=DockStyle.Top,MinimumSize=new(0,820),Height=850,ColumnCount=1,RowCount=6,Padding=new(24),BackColor=BackColor };
        root.ColumnStyles.Add(new(SizeType.Percent,100));
        root.RowStyles.Add(new(SizeType.AutoSize)); root.RowStyles.Add(new(SizeType.AutoSize));
        root.RowStyles.Add(new(SizeType.Percent,100)); root.RowStyles.Add(new(SizeType.AutoSize));
        root.RowStyles.Add(new(SizeType.Absolute,180)); root.RowStyles.Add(new(SizeType.AutoSize));
        viewport.Controls.Add(root); Controls.Add(viewport);
        viewport.Resize+=(_,_) => root.Height=Math.Max(root.MinimumSize.Height,viewport.ClientSize.Height);

        var header=new TableLayoutPanel { AutoSize=true,Dock=DockStyle.Top,ColumnCount=1,Margin=new(0,0,0,18) };
        header.Controls.Add(new Label { Text="A closer look. Anywhere.",AutoSize=true,Font=new("Segoe UI Semibold",23),Margin=new(0,0,0,5) });
        header.Controls.Add(new Label { Text="Screen zoom for the apps you choose.",AutoSize=true,ForeColor=Muted,Margin=new(1,0,0,0) });
        root.Controls.Add(header,0,0);

        var statusCard=new TableLayoutPanel { AutoSize=true,Dock=DockStyle.Top,ColumnCount=1,BackColor=Color.FromArgb(227,239,238),Padding=new(14,10,14,12),Margin=new(0,0,0,16) };
        statusCard.Controls.Add(new Label { Text="ZOOM STATUS",AutoSize=true,ForeColor=Accent,Font=new("Segoe UI Semibold",8),Margin=new(0,0,0,3) });
        statusCard.Controls.Add(liveStatus); root.Controls.Add(statusCard,0,1);

        var tabs=new TabControl { Dock=DockStyle.Fill,MinimumSize=new(0,205),Margin=new(0,0,0,14) };
        tabs.TabPages.Add(AppListPage("Approved apps",approved,false));
        tabs.TabPages.Add(AppListPage("Blocked apps",blocked,true));
        root.Controls.Add(tabs,0,2);
        foreach(var path in settings.ApprovedApps) approved.Items.Add(path);
        foreach(var path in settings.BlockedApps) blocked.Items.Add(path);

        var controls=new TableLayoutPanel { AutoSize=true,Dock=DockStyle.Top,ColumnCount=4,Padding=new(0,0,0,6),Margin=new(0,0,0,12) };
        controls.ColumnStyles.Add(new(SizeType.AutoSize)); controls.ColumnStyles.Add(new(SizeType.Percent,100)); controls.ColumnStyles.Add(new(SizeType.AutoSize)); controls.ColumnStyles.Add(new(SizeType.AutoSize));
        modifier.Items.AddRange(["Ctrl + scroll","Ctrl + Alt + scroll"]); modifier.SelectedIndex=(int)settings.Modifier; modifier.Dock=DockStyle.Fill;
        maximum.Value=(decimal)settings.MaximumZoom;
        controls.Controls.Add(new Label { Text="Zoom shortcut",AutoSize=true,Anchor=AnchorStyles.Left,Margin=new(0,6,12,6) },0,0);
        controls.Controls.Add(modifier,1,0);
        controls.Controls.Add(new Label { Text="Maximum zoom",AutoSize=true,Anchor=AnchorStyles.Left,Margin=new(24,6,12,6) },2,0);
        controls.Controls.Add(maximum,3,0);
        startup.Checked=settings.StartAtLogin; startup.Margin=new(0,12,0,0);
        controls.Controls.Add(startup,0,1); controls.SetColumnSpan(startup,4);
        root.Controls.Add(controls,0,3);

        var help=new Label
        {
            AutoSize=false,Dock=DockStyle.Fill,ForeColor=Muted,Padding=new(12),BackColor=Color.White,Margin=new(0,0,0,14),
            Text="HOW TO USE\nCtrl + scroll to zoom • Move the mouse to pan • Esc or the first click to return to normal\nCtrl + Alt + Z pauses/resumes. All displays zoom together. Mouse and keyboard only.\n\nGAMES\nUnapproved apps and known game folders are excluded. Pause for browser games, and close or minimize other visible games. Game detection is not universal. Use one magnifier at a time."
        };
        root.Controls.Add(help,0,4);
        var footer=new TableLayoutPanel { AutoSize=true,Dock=DockStyle.Top,ColumnCount=2,Margin=new(0) };
        footer.ColumnStyles.Add(new(SizeType.Percent,100)); footer.ColumnStyles.Add(new(SizeType.AutoSize));
        feedback.Text=loadError ?? "Changes take effect when saved."; feedback.MaximumSize=new(420,0); feedback.Anchor=AnchorStyles.Left;
        footer.Controls.Add(feedback,0,0);
        var buttons=new FlowLayoutPanel { AutoSize=true,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,Margin=new(0) };
        StyleButton(pause,false); pause.Click+=(_,_) => { this.togglePause(); UpdateStatus(); };
        var saveButton=new Button { Text="Save changes",AutoSize=true,Padding=new(12,6,12,6) }; StyleButton(saveButton,true); saveButton.Click+=(_,_) => SaveChanges();
        var closeButton=new Button { Text="Close",AutoSize=true,Padding=new(8,6,8,6) }; StyleButton(closeButton,false); closeButton.Click+=(_,_) => Close();
        buttons.Controls.AddRange([pause,saveButton,closeButton]); footer.Controls.Add(buttons,1,0); root.Controls.Add(footer,0,5);
        AcceptButton=saveButton; CancelButton=closeButton;
        statusTimer.Tick+=(_,_) => UpdateStatus(); statusTimer.Start(); UpdateStatus();
        Shown+=(_,_) =>
        {
            FitToWorkArea(); CenterToScreen();
        };
        DpiChanged+=(_,_) => BeginInvoke((Action)FitToWorkArea);
    }

    private void FitToWorkArea()
    {
        var work=Screen.FromControl(this).WorkingArea;
        if(Height>work.Height-24) Height=work.Height-24;
        if(Width>work.Width-24) Width=work.Width-24;
        Location=new(Math.Clamp(Left,work.Left+12,Math.Max(work.Left+12,work.Right-Width-12)),
            Math.Clamp(Top,work.Top+12,Math.Max(work.Top+12,work.Bottom-Height-12)));
    }

    private TabPage AppListPage(string name,ListBox list,bool isBlocked)
    {
        var page=new TabPage(name) { Padding=new(12),BackColor=Color.White };
        var table=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=1,RowCount=3 };
        table.ColumnStyles.Add(new(SizeType.Percent,100));
        table.RowStyles.Add(new(SizeType.AutoSize)); table.RowStyles.Add(new(SizeType.Percent,100)); table.RowStyles.Add(new(SizeType.AutoSize));
        table.Controls.Add(new Label { Text=isBlocked ? "Blocked apps always take priority over approvals." : "Only these apps can start zoom. Approve your browser or PDF reader to begin.",AutoSize=true,ForeColor=Muted,Margin=new(0,0,0,10) },0,0);
        list.Dock=DockStyle.Fill; list.HorizontalScrollbar=true; list.IntegralHeight=false; list.BorderStyle=BorderStyle.FixedSingle; list.AccessibleName=name;
        table.Controls.Add(list,0,1);
        var actions=new FlowLayoutPanel { AutoSize=true,Dock=DockStyle.Top,Margin=new(0,10,0,0) };
        var open=new Button { Text="Choose open app…",AutoSize=true };
        var browse=new Button { Text="Browse .exe…",AutoSize=true };
        var remove=new Button { Text="Remove",AutoSize=true };
        foreach(var button in new[]{open,browse,remove}) StyleButton(button,false);
        open.Click+=(_,_) => ChooseOpenApp(list,isBlocked);
        browse.Click+=(_,_) =>
        {
            using var dialog=new OpenFileDialog { Title=isBlocked?"Block an app":"Approve an app",Filter="Windows applications (*.exe)|*.exe",CheckFileExists=true,Multiselect=false };
            if(dialog.ShowDialog(this)==DialogResult.OK) AddPath(list,dialog.FileName,isBlocked);
        };
        remove.Click+=(_,_) => { if(list.SelectedIndex>=0) { list.Items.RemoveAt(list.SelectedIndex); feedback.Text="Unsaved changes."; } };
        actions.Controls.AddRange([open,browse,remove]); table.Controls.Add(actions,0,2); page.Controls.Add(table); return page;
    }

    private void ChooseOpenApp(ListBox list,bool isBlocked)
    {
        var apps=ProcessIdentity.OpenWindows();
        using var dialog=new Form { Text="Choose an open app",ClientSize=new(650,350),StartPosition=FormStartPosition.CenterParent,Font=Font,MinimizeBox=false,MaximizeBox=false };
        var choices=new ListBox { Dock=DockStyle.Fill,DisplayMember=nameof(OpenApp.Title),IntegralHeight=false };
        foreach(var app in apps) choices.Items.Add(app);
        choices.DisplayMember="";
        var choose=new Button { Text="Choose app",Dock=DockStyle.Bottom,Height=42,DialogResult=DialogResult.OK };
        dialog.Controls.Add(choices); dialog.Controls.Add(choose); dialog.AcceptButton=choose;
        choices.DoubleClick+=(_,_) => { if(choices.SelectedItem is not null) dialog.DialogResult=DialogResult.OK; };
        if(dialog.ShowDialog(this)==DialogResult.OK && choices.SelectedItem is OpenApp selected) AddPath(list,selected.Path,isBlocked);
    }

    private void AddPath(ListBox list,string path,bool isBlocked)
    {
        var canonical=ProcessIdentity.CanonicalExecutable(path);
        if(canonical is null) { MessageBox.Show(this,"This executable could not be read. Choose a regular desktop app.","App unavailable",MessageBoxButtons.OK,MessageBoxIcon.Information); return; }
        if(!isBlocked && (AppPolicy.IsGamePath(path)||AppPolicy.IsGamePath(canonical))) { MessageBox.Show(this,"Apps in known game folders cannot be approved.","Game excluded",MessageBoxButtons.OK,MessageBoxIcon.Information); return; }
        if(!list.Items.Cast<string>().Contains(canonical,StringComparer.OrdinalIgnoreCase)) list.Items.Add(canonical);
        feedback.Text="Unsaved changes.";
    }

    private void SaveChanges()
    {
        try
        {
            var value=new AppSettings { ApprovedApps=approved.Items.Cast<string>().ToArray(),BlockedApps=blocked.Items.Cast<string>().ToArray(),Modifier=(ZoomModifier)modifier.SelectedIndex,MaximumZoom=(double)maximum.Value,StartAtLogin=startup.Checked };
            value.Validate(); save(value); feedback.Text="Saved. Close this window and try zoom in an approved app.";
        }
        catch(Exception ex) { feedback.Text="Not saved: "+ex.Message; }
    }

    private void UpdateStatus()
    { var value=getStatus(); liveStatus.Text=value.Message; liveStatus.MaximumSize=new(Math.Max(200,ClientSize.Width-100),0); pause.Text=value.Paused?"Resume":"Pause"; }

    private static void StyleButton(Button button,bool primary)
    {
        button.FlatStyle=FlatStyle.Flat; button.FlatAppearance.BorderColor=Color.FromArgb(203,213,220);
        button.BackColor=primary?Accent:Color.White; button.ForeColor=primary?Color.White:Ink;
        button.Cursor=Cursors.Hand; button.Padding=new(8,4,8,4); button.Margin=new(0,0,8,0);
    }

    protected override void Dispose(bool disposing)
    { if(disposing) { statusTimer.Dispose(); Icon?.Dispose(); } base.Dispose(disposing); }
}
