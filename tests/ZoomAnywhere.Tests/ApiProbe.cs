using System.Reflection;

namespace ZoomAnywhere.Tests;

internal static class ApiProbe
{
    internal static void Write(string path)
    {
        var types=new[] {typeof(Vortice.Direct3D11.D3D11),typeof(Vortice.Direct3D11.ID3D11Device),typeof(Vortice.Direct3D11.ID3D11DeviceContext),typeof(Vortice.Direct2D1.D2D1),typeof(Vortice.Direct2D1.ID2D1DeviceContext),typeof(Vortice.DirectComposition.DComp),typeof(Vortice.DirectComposition.IDCompositionDevice),typeof(Vortice.DXGI.IDXGIFactory2),typeof(Vortice.Direct2D1.BitmapProperties1),typeof(Vortice.Direct2D1.LayerParameters1)};
        var lines=new List<string>();
        foreach(var type in types)
        {
            lines.Add(type.FullName!);
            lines.AddRange(type.GetConstructors().Select(x=>x.ToString()!));
            lines.AddRange(type.GetMethods().Where(x=>x.DeclaringType==type && (x.Name.Contains("Create") || x.Name.Contains("DrawBitmap") || x.Name is "Map" or "CopyResource" or "Clear" or "PushLayer" or "SetRoot")).Select(x=>x.ToString()!));
        }
        var sdk=typeof(Windows.Graphics.Capture.GraphicsCaptureItem).Assembly;
        foreach(var type in sdk.GetTypes().Where(t=>t.FullName!.Contains("GraphicsCaptureItemInterop")))
        { lines.Add(type.FullName!); lines.AddRange(type.GetMethods().Select(m=>m.ToString()!)); }
        File.WriteAllLines(path,lines);
    }
}
