using System.Drawing.Drawing2D;
using ZoomAnywhere.Native;

namespace ZoomAnywhere.UI;

internal static class AppArtwork
{
    internal static Icon CreateIcon()
    {
        using var bitmap=new Bitmap(64,64);
        using var g=Graphics.FromImage(bitmap);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        using var background=new SolidBrush(Color.FromArgb(20,91,99));
        g.FillEllipse(background,2,2,60,60);
        using var pen=new Pen(Color.White,5) { StartCap=LineCap.Round,EndCap=LineCap.Round };
        g.DrawEllipse(pen,17,14,25,25);
        g.DrawLine(pen,39,37,49,48);
        using var plus=new Pen(Color.White,3) { StartCap=LineCap.Round,EndCap=LineCap.Round };
        g.DrawLine(plus,29,21,29,32); g.DrawLine(plus,24,26,34,26);
        var handle=bitmap.GetHicon();
        try { return (Icon)Icon.FromHandle(handle).Clone(); }
        finally { NativeMethods.DestroyIcon(handle); }
    }
}
