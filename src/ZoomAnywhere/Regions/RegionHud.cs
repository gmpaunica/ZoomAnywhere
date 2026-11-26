using System.Drawing.Drawing2D;
using ZoomAnywhere.Core;
using ZoomAnywhere.UI;

namespace ZoomAnywhere.Regions;

internal sealed class RegionHud : Form
{
    private readonly Label label=new() {AutoSize=false,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
    private readonly FlowLayoutPanel buttons=new() {Dock=DockStyle.Right,AutoSize=true,WrapContents=false,Padding=new(0,4,4,4)};
    internal event Action<bool>? ModeChanged;
    internal event Action? Cleared,Cancelled;
    internal RegionHud()
    {
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;TopMost=true;
        Font=new("Segoe UI",9);Padding=new(12,0,4,0);ClientSize=new(430,38);Opacity=.98;
        foreach(var (text,action) in new (string,Action)[]{("▭  R",()=>ModeChanged?.Invoke(false)),("⌁  F",()=>ModeChanged?.Invoke(true)),("Clear",()=>Cleared?.Invoke()),("Esc",()=>Cancelled?.Invoke())})
        {var b=new Button {Text=text,AutoSize=true,FlatStyle=FlatStyle.Flat,Height=28,Margin=new(2,0,0,0),TabStop=false};b.FlatAppearance.BorderSize=0;b.Click+=(_,_)=>action();buttons.Controls.Add(b);}
        Controls.Add(label);Controls.Add(buttons);
    }
    protected override bool ShowWithoutActivation=>true;
    protected override void WndProc(ref Message m){if(m.Msg==0x21){m.Result=3;return;}base.WndProc(ref m);}
    protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
    internal void Present(string text,Point location,bool drawing,ThemePreference theme)
    {
        var dark=UI.Appearance.IsDark(theme);BackColor=dark?Color.FromArgb(38,38,41):Color.FromArgb(248,248,250);ForeColor=dark?Color.White:Color.FromArgb(40,40,44);
        label.ForeColor=ForeColor;label.Text=text;buttons.Visible=drawing;Enabled=drawing;Width=drawing?450:Math.Clamp(TextRenderer.MeasureText(text,Font).Width+30,180,550);
        var work=Screen.FromPoint(location).WorkingArea;
        Location=new(Math.Clamp(location.X,work.Left,Math.Max(work.Left,work.Right-Width)),Math.Clamp(location.Y,work.Top,Math.Max(work.Top,work.Bottom-Height)));
        var extended=Native.NativeMethods.GetWindowLongPtr(Handle,-20).ToInt64();
        Native.NativeMethods.SetWindowLongPtr(Handle,-20,(nint)(drawing?extended&~0x20L:extended|0x20L));
        using var path=new GraphicsPath();var w=ClientSize.Width;var h=ClientSize.Height;path.AddArc(0,0,16,16,180,90);path.AddArc(w-17,0,16,16,270,90);path.AddArc(w-17,h-17,16,16,0,90);path.AddArc(0,h-17,16,16,90,90);path.CloseFigure();
        var old=Region;Region=new Region(path);old?.Dispose();
        if(!Visible)Show();
    }
}
