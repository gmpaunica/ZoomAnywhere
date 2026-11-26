using Microsoft.Win32;
using ZoomAnywhere.Core;
using ZoomAnywhere.Native;
using W=System.Windows;
using C=System.Windows.Controls;
using P=System.Windows.Controls.Primitives;
using M=System.Windows.Media;
using K=System.Windows.Input;

namespace ZoomAnywhere.UI;

internal sealed class SettingsWindow : W.Window
{
    private AppSettings current;
    private readonly Func<ServiceStatus> getStatus;
    private readonly Action<AppSettings> apply;
    private readonly Action togglePause;
    private readonly Action<bool> recording;
    private readonly Func<ShortcutBinding,string?> checkBinding;
    private readonly System.Windows.Threading.DispatcherTimer timer=new() {Interval=TimeSpan.FromMilliseconds(300)};
    private C.StackPanel page=null!;
    private C.TextBlock feedback=null!,statusText=null!;
    private C.Button pause=null!;
    private string section="Zoom & Regions",notice="Changes save automatically.";
    private bool closed;
    private readonly bool? highContrastOverride;

    internal SettingsWindow(AppSettings settings,Func<ServiceStatus> getStatus,Action<AppSettings> apply,Action togglePause,Action<bool>? recording=null,Func<ShortcutBinding,string?>? checkBinding=null,string? message=null,bool? highContrastOverride=null)
    {
        current=settings;this.getStatus=getStatus;this.apply=apply;this.togglePause=togglePause;this.recording=recording??(_=>{});this.checkBinding=checkBinding??(_=>null);this.highContrastOverride=highContrastOverride;
        if(message is not null)notice=message;
        Title="ZoomAnywhere";Width=940;Height=730;MinWidth=790;MinHeight=590;WindowStartupLocation=W.WindowStartupLocation.CenterScreen;
        FontFamily=new("Segoe UI Variable");FontSize=13;UseLayoutRounding=true;SnapsToDevicePixels=true;
        using(var icon=AppArtwork.CreateIcon())Icon=W.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,W.Int32Rect.Empty,W.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
        Build();Loaded+=(_,_)=>Fit();SourceInitialized+=(_,_)=>SetTitleTheme();
        timer.Tick+=(_,_)=>RefreshStatus();timer.Start();
        SystemEvents.UserPreferenceChanged+=OnPreference;
        Closed+=(_,_)=>{closed=true;timer.Stop();SystemEvents.UserPreferenceChanged-=OnPreference;};
    }
    internal void SelectSection(string name){section=name;Build();}
    private M.Brush Brush(string key)=>(M.Brush)Resources[key];
    private C.TextBlock Text(string text,double size=13,bool secondary=false)=>new() {Text=text,FontSize=size,Foreground=Brush(secondary?"Secondary":"Text"),TextWrapping=W.TextWrapping.Wrap,VerticalAlignment=W.VerticalAlignment.Center};
    private C.Button Button(string text,Action click,bool primary=false)
    {var b=new C.Button {Content=text,Style=(W.Style)Resources[primary?"PrimaryButton":"QuietButton"],MinHeight=32,Padding=new W.Thickness(12,6,12,6)};W.Automation.AutomationProperties.SetName(b,text);b.Click+=(_,_)=>click();return b;}

    private void Build()
    {
        Content=null;Resources=ThemeResources(Appearance.IsDark(current.Theme),highContrastOverride??SystemInformation.HighContrast);Background=Brush("Root");Foreground=Brush("Text");
        var root=new C.Grid {Background=Brush("Root")};root.ColumnDefinitions.Add(new(){Width=new W.GridLength(202)});root.ColumnDefinitions.Add(new(){Width=new W.GridLength(1,W.GridUnitType.Star)});
        var side=new C.Grid {Background=Brush("Sidebar"),Margin=new W.Thickness(0)};
        side.RowDefinitions.Add(new(){Height=W.GridLength.Auto});side.RowDefinitions.Add(new(){Height=new W.GridLength(1,W.GridUnitType.Star)});side.RowDefinitions.Add(new(){Height=W.GridLength.Auto});
        var brand=new C.StackPanel {Margin=new W.Thickness(22,25,16,25)};var name=Text("ZoomAnywhere",18);name.FontWeight=W.FontWeights.SemiBold;brand.Children.Add(name);brand.Children.Add(Text("A closer look, in place.",11,true));side.Children.Add(brand);
        var nav=new C.StackPanel {Margin=new W.Thickness(12,0,12,0)};
        foreach(var item in new[]{("◉","General"),("⌕","Zoom & Regions"),("⌘","Shortcuts"),("▦","Applications")})
        {
            var destination=item.Item2;var b=Button(item.Item1+"   "+destination,()=>{section=destination;Build();});b.HorizontalContentAlignment=W.HorizontalAlignment.Left;b.Margin=new W.Thickness(0,0,0,5);b.MinHeight=39;
            if(section==destination){b.Background=Brush("Selected");b.FontWeight=W.FontWeights.SemiBold;}nav.Children.Add(b);
        }
        C.Grid.SetRow(nav,1);side.Children.Add(nav);
        var bottom=new C.StackPanel {Margin=new W.Thickness(18,20,18,20)};statusText=Text("Ready",11,true);statusText.TextTrimming=W.TextTrimming.CharacterEllipsis;statusText.TextWrapping=W.TextWrapping.NoWrap;statusText.Margin=new W.Thickness(0,0,0,9);bottom.Children.Add(statusText);
        pause=Button("Pause",()=>this.togglePause());pause.HorizontalContentAlignment=W.HorizontalAlignment.Center;bottom.Children.Add(pause);var version=Text("VERSION "+typeof(SettingsWindow).Assembly.GetName().Version?.ToString(2),10,true);version.Margin=new W.Thickness(1,16,0,0);bottom.Children.Add(version);C.Grid.SetRow(bottom,2);side.Children.Add(bottom);root.Children.Add(side);
        var main=new C.Grid {Margin=new W.Thickness(32,25,30,20)};
        main.RowDefinitions.Add(new(){Height=W.GridLength.Auto});main.RowDefinitions.Add(new(){Height=W.GridLength.Auto});main.RowDefinitions.Add(new(){Height=new W.GridLength(1,W.GridUnitType.Star)});main.RowDefinitions.Add(new(){Height=W.GridLength.Auto});
        var heading=Text(section,25);heading.FontWeight=W.FontWeights.SemiBold;main.Children.Add(heading);
        var intro=Text(section switch {"General"=>"Set up a quieter way to inspect your screen.","Shortcuts"=>"Choose the keys that fit your workflow.","Applications"=>"Choose where zoom is available.",_=>"Hold your shortcut, point at an area, and scroll."},12,true);intro.Margin=new W.Thickness(0,7,0,22);C.Grid.SetRow(intro,1);main.Children.Add(intro);
        page=new C.StackPanel();var scroll=new C.ScrollViewer {Content=page,VerticalScrollBarVisibility=C.ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=C.ScrollBarVisibility.Disabled,Padding=new W.Thickness(0,0,7,0)};C.Grid.SetRow(scroll,2);main.Children.Add(scroll);
        feedback=Text(notice,11,true);feedback.Margin=new W.Thickness(0,15,0,0);C.Grid.SetRow(feedback,3);main.Children.Add(feedback);
        C.Grid.SetColumn(main,1);root.Children.Add(main);Content=root;
        switch(section){case "General":General();break;case "Shortcuts":Shortcuts();break;case "Applications":Applications();break;default:Zoom();break;}
        RefreshStatus();SetTitleTheme();
    }

    private void Group(string title,params W.UIElement[] rows)
    {
        if(title.Length>0){var label=Text(title.ToUpperInvariant(),10,true);label.Margin=new W.Thickness(3,0,0,8);label.FontWeight=W.FontWeights.SemiBold;page.Children.Add(label);}
        var stack=new C.StackPanel();for(var i=0;i<rows.Length;i++){stack.Children.Add(rows[i]);if(i<rows.Length-1)stack.Children.Add(new C.Border{Background=Brush("Line"),Height=1,Margin=new W.Thickness(15,0,15,0)});}
        page.Children.Add(new C.Border {Background=Brush("Card"),BorderBrush=Brush("Line"),BorderThickness=new W.Thickness(1),CornerRadius=new W.CornerRadius(10),Child=stack,Margin=new W.Thickness(0,0,0,22)});
    }
    private W.UIElement Row(string title,string? hint,W.FrameworkElement control)
    {
        var grid=new C.Grid {Margin=new W.Thickness(16,14,16,14)};grid.ColumnDefinitions.Add(new(){Width=new W.GridLength(1,W.GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=W.GridLength.Auto});
        var copy=new C.StackPanel {VerticalAlignment=W.VerticalAlignment.Center,Margin=new W.Thickness(0,0,18,0)};copy.Children.Add(Text(title));if(hint is not null){var help=Text(hint,11,true);help.Margin=new W.Thickness(0,4,0,0);copy.Children.Add(help);}grid.Children.Add(copy);control.VerticalAlignment=W.VerticalAlignment.Center;C.Grid.SetColumn(control,1);grid.Children.Add(control);return grid;
    }
    private P.ToggleButton Switch(string name,bool value,Action<bool> changed)
    {
        var toggle=new P.ToggleButton {Style=(W.Style)Resources["Switch"],IsChecked=value,ToolTip=name};W.Automation.AutomationProperties.SetName(toggle,name);
        toggle.Checked+=(_,_)=>changed(true);toggle.Unchecked+=(_,_)=>changed(false);return toggle;
    }
    private C.StackPanel Choices<T>(IEnumerable<(string Label,T Value)> values,T currentValue,Action<T> changed)
    {
        var panel=new C.StackPanel {Orientation=C.Orientation.Horizontal};
        foreach(var value in values){var b=Button(value.Label,()=>changed(value.Value));b.Margin=new W.Thickness(3,0,0,0);if(EqualityComparer<T>.Default.Equals(value.Value,currentValue))b.Background=Brush("Selected");panel.Children.Add(b);}return panel;
    }
    private bool Save(AppSettings value,bool rebuild=false)
    {
        try{value.Validate();apply(value);current=value;notice="Saved automatically.";feedback.Text=notice;feedback.Foreground=Brush("Secondary");if(rebuild)Build();return true;}
        catch(Exception ex){notice="Not saved: "+ex.Message;Build();feedback.Foreground=Brush("Error");return false;}
    }
    private void General()
    {
        Group("Appearance",Row("Theme",null,Choices(new[]{("System",ThemePreference.System),("Light",ThemePreference.Light),("Dark",ThemePreference.Dark)},current.Theme,v=>Save(current with{Theme=v},true))));
        Group("Startup",Row("Start at sign-in","Keep ZoomAnywhere available in the tray.",Switch("Start at sign-in",current.StartAtLogin,v=>Save(current with{StartAtLogin=v}))));
        var details=new C.StackPanel {Margin=new W.Thickness(16)};details.Children.Add(Text("Made for quick inspection",14));var body=Text("Release your held shortcut to restore the original view. Esc or the first click also exits zoom. Content stays live; clicks are never forwarded through the enlarged picture.",12,true);body.Margin=new W.Thickness(0,8,0,0);details.Children.Add(body);Group("",details);
    }
    private void Zoom()
    {
        var mode=Choices(new[]{("Shapes",ZoomMode.AutoRegion),("Screen",ZoomMode.Screen)},current.Mode,v=>Save(current with{Mode=v},true));
        C.Button maximum=null!;
        maximum=Button($"{current.MaximumZoom:0.#}×  ▾",()=>
        {
            var menu=new C.ContextMenu {Background=Brush("Card"),Foreground=Brush("Text"),PlacementTarget=maximum};
            foreach(var n in Enumerable.Range(2,7))
            {var amount=n;var item=new C.MenuItem {Header=n+"×",IsCheckable=true,IsChecked=Math.Abs(n-current.MaximumZoom)<.01};item.Click+=(_,_)=>Save(current with{MaximumZoom=amount},true);menu.Items.Add(item);}
            menu.IsOpen=true;
        });maximum.Width=88;
        Group("Zoom",Row("Zoom mode",current.Mode==ZoomMode.AutoRegion?"Recognize visual boundaries in any approved app.":"Magnify all displays together.",mode),Row("Maximum zoom","Scroll gradually up to this limit.",maximum));
        Group("Regions",Row("Preview and choose","Hold the activation shortcut. Tab cycles nested areas before zoom starts.",Keycap(current.Activation.DisplayText)),Row("Draw your own area","Rectangle or freehand. Press R or F while drawing.",Button("Draw shortcut…",()=>{section="Shortcuts";Build();})),Row("Remembered shapes","One per window. Follows moves; clears when resized or closed.",Text("On",12,true)));
        var hint=Text("Recognition follows circles, ellipses, rounded cards and other visible closed boundaries across approved apps. Only the highlighted shape zooms. If no shape is selected, draw your own area.",12,true);hint.Margin=new W.Thickness(3,0,4,10);page.Children.Add(hint);
    }
    private W.FrameworkElement Keycap(string text)=>new C.Border {Child=Text(text,12),Background=Brush("Root"),CornerRadius=new W.CornerRadius(6),BorderBrush=Brush("Line"),BorderThickness=new W.Thickness(1),Padding=new W.Thickness(10,6,10,6)};
    private void Shortcuts()
    {
        Group("Controls",BindingRow("Hold to zoom","Hold, then scroll. Release to restore.",current.Activation,v=>current with{Activation=v}),BindingRow("Draw a region","Opens the rectangle and freehand selection tool.",current.Draw,v=>current with{Draw=v}),BindingRow("Pause / resume","Available even outside approved apps.",current.Pause,v=>current with{Pause=v}));
        var help=Text("Registered global conflicts and reserved keys are checked before saving. App-specific shortcuts cannot all be detected; test your chosen keys in the apps you use.",12,true);help.Margin=new W.Thickness(3,0,4,0);page.Children.Add(help);
    }
    private W.UIElement BindingRow(string title,string hint,ShortcutBinding binding,Func<ShortcutBinding,AppSettings> update)=>Row(title,hint,Button(binding.DisplayText+"  ✎",()=>Record(title,binding,update)));
    private void Record(string title,ShortcutBinding original,Func<ShortcutBinding,AppSettings> update)
    {
        recording(true);
        try
        {
            var dialog=new W.Window {Owner=this,Title=title,Width=470,Height=270,ResizeMode=W.ResizeMode.NoResize,WindowStartupLocation=W.WindowStartupLocation.CenterOwner,Background=Brush("Root"),Foreground=Brush("Text"),FontFamily=FontFamily,ShowInTaskbar=false};
            var panel=new C.StackPanel {Margin=new W.Thickness(25)};panel.Children.Add(Text("Press your new shortcut",19));var keys=Text(original.DisplayText,18);keys.Margin=new W.Thickness(0,18,0,12);panel.Children.Add(keys);var error=Text("Use Ctrl, Alt or Shift with a key. Esc cancels.",11,true);panel.Children.Add(error);ShortcutBinding candidate=original;
            var use=Button("Use shortcut",()=>{try{update(candidate).Validate();var conflict=checkBinding(candidate);if(conflict is not null)throw new ArgumentException(conflict);dialog.DialogResult=true;}catch(Exception ex){error.Text=ex.Message;}} ,true);use.HorizontalAlignment=W.HorizontalAlignment.Right;use.Margin=new W.Thickness(0,20,0,0);panel.Children.Add(use);dialog.Content=panel;
            dialog.PreviewKeyDown+=(_,e)=>
            {
                var key=e.Key==K.Key.System?e.SystemKey:e.Key;e.Handled=true;
                if(key is K.Key.LeftCtrl or K.Key.RightCtrl or K.Key.LeftAlt or K.Key.RightAlt or K.Key.LeftShift or K.Key.RightShift or K.Key.LWin or K.Key.RWin)return;
                var mods=ShortcutModifiers.None;if(K.Keyboard.Modifiers.HasFlag(K.ModifierKeys.Control))mods|=ShortcutModifiers.Control;if(K.Keyboard.Modifiers.HasFlag(K.ModifierKeys.Alt))mods|=ShortcutModifiers.Alt;if(K.Keyboard.Modifiers.HasFlag(K.ModifierKeys.Shift))mods|=ShortcutModifiers.Shift;if(K.Keyboard.Modifiers.HasFlag(K.ModifierKeys.Windows))mods|=ShortcutModifiers.Windows;
                var action=ShortcutRecorder.Route(K.KeyInterop.VirtualKeyFromKey(key),mods);
                if(action==RecorderKeyAction.Cancel){dialog.DialogResult=false;return;}
                if(action==RecorderKeyAction.Traverse){e.Handled=false;return;}
                if(action==RecorderKeyAction.Confirm){use.RaiseEvent(new W.RoutedEventArgs(C.Button.ClickEvent));return;}
                candidate=new(mods,K.KeyInterop.VirtualKeyFromKey(key));keys.Text=candidate.DisplayText;
                try{candidate.Validate();error.Text=checkBinding(candidate)??"Available now. Test for shortcuts inside your app.";}catch(Exception ex){error.Text=ex.Message;}
            };
            if(dialog.ShowDialog()==true)Save(update(candidate),true);
        }
        finally{try{recording(false);}catch(Exception ex){notice=ex.Message;Build();}}
    }
    private void Applications()
    {
        var add=new C.StackPanel {Orientation=C.Orientation.Horizontal};add.Children.Add(Button("+  Approve app",()=>Add(false),true));var block=Button("Block app",()=>Add(true));block.Margin=new W.Thickness(8,0,0,0);add.Children.Add(block);add.Margin=new W.Thickness(0,0,0,20);page.Children.Add(add);
        if(current.ApprovedApps.Length==0)
        {var empty=new C.StackPanel {Margin=new W.Thickness(20)};empty.Children.Add(Text("Choose where zoom works",17));var copy=Text("Approve your browser, PDF reader or another desktop app to begin. Everything else keeps its normal input.",12,true);copy.Margin=new W.Thickness(0,8,0,0);empty.Children.Add(copy);Group("Approved apps",empty);}
        else Group("Approved apps",current.ApprovedApps.Select(path=>AppRow(path,false)).ToArray());
        if(current.BlockedApps.Length>0)Group("Blocked apps",current.BlockedApps.Select(path=>AppRow(path,true)).ToArray());
        var notes=Text("Blocked apps take priority. Known game folders are excluded. Pause for browser games; visual box recognition does not identify games. Keep other visible games closed or minimized.",12,true);notes.Margin=new W.Thickness(3,0,3,10);page.Children.Add(notes);
    }
    private W.UIElement AppRow(string path,bool blocked)
    {
        var button=Button("Remove",()=>{Save(blocked?current with{BlockedApps=current.BlockedApps.Where(p=>p!=path).ToArray()}:current with{ApprovedApps=current.ApprovedApps.Where(p=>p!=path).ToArray()},true);});
        var row=Row(Path.GetFileNameWithoutExtension(path),path,button);row.SetValue(W.FrameworkElement.ToolTipProperty,path);return row;
    }
    private void Add(bool blocked)
    {
        var menu=new C.ContextMenu();var open=new C.MenuItem {Header="Choose an open app…"};var browse=new C.MenuItem {Header="Browse executable…"};menu.Items.Add(open);menu.Items.Add(browse);
        open.Click+=(_,_)=>
        {
            var apps=ProcessIdentity.OpenWindows();var picker=new W.Window {Title="Choose an app",Owner=this,Width=650,Height=420,WindowStartupLocation=W.WindowStartupLocation.CenterOwner,Background=Brush("Root"),Foreground=Brush("Text"),FontFamily=FontFamily};var box=new C.ListBox {ItemsSource=apps,Margin=new W.Thickness(16),Background=Brush("Card"),Foreground=Brush("Text")};var dock=new C.DockPanel();var choose=Button("Choose app",()=>{if(box.SelectedItem is not null)picker.DialogResult=true;},true);choose.Margin=new W.Thickness(16);C.DockPanel.SetDock(choose,C.Dock.Bottom);dock.Children.Add(choose);dock.Children.Add(box);picker.Content=dock;if(picker.ShowDialog()==true&&box.SelectedItem is OpenApp app)AddPath(app.Path,blocked);
        };
        browse.Click+=(_,_)=>{using var dialog=new System.Windows.Forms.OpenFileDialog {Filter="Windows applications (*.exe)|*.exe",CheckFileExists=true};if(dialog.ShowDialog(new NativeOwner(new W.Interop.WindowInteropHelper(this).Handle))==System.Windows.Forms.DialogResult.OK)AddPath(dialog.FileName,blocked);};
        menu.IsOpen=true;
    }
    private void AddPath(string path,bool blocked)
    {
        var canonical=ProcessIdentity.CanonicalExecutable(path);
        if(canonical is null){notice="That executable could not be read.";Build();return;}
        if(!blocked&&(AppPolicy.IsGamePath(path)||AppPolicy.IsGamePath(canonical))){notice="Apps in game folders cannot be approved.";Build();return;}
        var values=(blocked?current.BlockedApps:current.ApprovedApps).Append(canonical).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();Save(blocked?current with{BlockedApps=values}:current with{ApprovedApps=values},true);
    }
    private void RefreshStatus(){var state=getStatus();statusText.Text=state.Paused?"●  Paused":"●  "+state.Message;pause.Content=state.Paused?"Resume zoom":"Pause zoom";}
    private void OnPreference(object sender,UserPreferenceChangedEventArgs args){if(!closed)Dispatcher.BeginInvoke(()=>{if(!closed && current.Theme==ThemePreference.System)Build();});}
    private void Fit(){var hwnd=new W.Interop.WindowInteropHelper(this).Handle;if(hwnd==0)return;var screen=Screen.FromHandle(hwnd).WorkingArea;var dpi=M.VisualTreeHelper.GetDpi(this);MaxWidth=screen.Width/dpi.DpiScaleX-16;MaxHeight=screen.Height/dpi.DpiScaleY-16;MinWidth=Math.Min(790,MaxWidth);MinHeight=Math.Min(590,MaxHeight);}
    protected override void OnDpiChanged(W.DpiScale oldDpi,W.DpiScale newDpi){base.OnDpiChanged(oldDpi,newDpi);Dispatcher.BeginInvoke(Fit);}
    private void SetTitleTheme(){var hwnd=new W.Interop.WindowInteropHelper(this).Handle;if(hwnd!=0){var dark=Appearance.IsDark(current.Theme)?1:0;NativeMethods.DwmSetWindowAttributeInt(hwnd,20,ref dark,4);}}
    private sealed record NativeOwner(nint Handle):IWin32Window;

    private static W.ResourceDictionary ThemeResources(bool dark,bool highContrast)
    {
        var xml="""
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <SolidColorBrush x:Key="Root" Color="#ROOT#"/><SolidColorBrush x:Key="Sidebar" Color="#SIDE#"/><SolidColorBrush x:Key="Card" Color="#CARD#"/><SolidColorBrush x:Key="Text" Color="#TEXT#"/><SolidColorBrush x:Key="Secondary" Color="#SECOND#"/><SolidColorBrush x:Key="Line" Color="#LINE#"/><SolidColorBrush x:Key="Selected" Color="#SELECT#"/><SolidColorBrush x:Key="Hover" Color="#HOVER#"/><SolidColorBrush x:Key="Accent" Color="#0A84FF"/><SolidColorBrush x:Key="Error" Color="#E05B51"/>
          <Style x:Key="QuietButton" TargetType="Button"><Setter Property="Background" Value="{StaticResource Card}"/><Setter Property="Foreground" Value="{StaticResource Text}"/><Setter Property="BorderBrush" Value="{StaticResource Line}"/><Setter Property="BorderThickness" Value="1"/><Setter Property="Cursor" Value="Hand"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button"><Border x:Name="Surface" CornerRadius="6" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" Padding="{TemplateBinding Padding}"><ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center" RecognizesAccessKey="True"/></Border><ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Surface" Property="Opacity" Value="0.8"/></Trigger><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Surface" Property="BorderBrush" Value="{StaticResource Accent}"/></Trigger><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.45"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
          <Style x:Key="PrimaryButton" TargetType="Button" BasedOn="{StaticResource QuietButton}"><Setter Property="Background" Value="{StaticResource Accent}"/><Setter Property="Foreground" Value="White"/><Setter Property="BorderBrush" Value="{StaticResource Accent}"/></Style>
          <Style x:Key="Switch" TargetType="ToggleButton"><Setter Property="Width" Value="42"/><Setter Property="Height" Value="24"/><Setter Property="Cursor" Value="Hand"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ToggleButton"><Border x:Name="Track" Background="{StaticResource Line}" CornerRadius="12" BorderThickness="1" BorderBrush="Transparent"><Ellipse x:Name="Knob" Width="18" Height="18" Fill="White" HorizontalAlignment="Left" Margin="2"/></Border><ControlTemplate.Triggers><Trigger Property="IsChecked" Value="True"><Setter TargetName="Track" Property="Background" Value="{StaticResource Accent}"/><Setter TargetName="Knob" Property="HorizontalAlignment" Value="Right"/></Trigger><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Track" Property="BorderBrush" Value="{StaticResource Text}"/></Trigger><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
        </ResourceDictionary>
        """;
        xml=xml.Replace("#ROOT#",dark?"#171719":"#F5F5F7").Replace("#SIDE#",dark?"#222225":"#EAEAEC").Replace("#CARD#",dark?"#252528":"#FFFFFF").Replace("#TEXT#",dark?"#F5F5F7":"#202024").Replace("#SECOND#",dark?"#B0B0B8":"#6E6E76").Replace("#LINE#",dark?"#3C3C41":"#DDDEE3").Replace("#SELECT#",dark?"#3B3B42":"#D8D9E0").Replace("#HOVER#",dark?"#45454C":"#E7EBF3");
        var resources=(W.ResourceDictionary)W.Markup.XamlReader.Parse(xml);
        if(highContrast)
        {
            void Color(string key,System.Drawing.Color color)=>((M.SolidColorBrush)resources[key]).Color=M.Color.FromArgb(color.A,color.R,color.G,color.B);
            foreach(var key in new[]{"Root","Sidebar","Card"})Color(key,SystemColors.Window);
            foreach(var key in new[]{"Text","Secondary","Line","Error"})Color(key,SystemColors.WindowText);
            foreach(var key in new[]{"Selected","Hover"})Color(key,SystemColors.Control);
            Color("Accent",SystemColors.Highlight);
        }
        return resources;
    }
}
