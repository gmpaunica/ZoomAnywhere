using System.Text;
using ZoomAnywhere.Core;

namespace ZoomAnywhere.Native;

public static class ProcessIdentity
{
    public static string? CanonicalExecutable(string path)
    {
        try
        {
            var normalized = ExecutablePath.Normalize(path);
            if (normalized is null) return null;
            using var handle = File.OpenHandle(normalized, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new StringBuilder(32768);
            var size = NativeMethods.GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, 0);
            return size > 0 && size < buffer.Capacity ? ExecutablePath.Normalize(buffer.ToString()) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return null; }
    }

    internal static string? FromProcess(uint id)
    {
        using var handle = NativeMethods.OpenProcess(0x1000, false, id);
        if (handle.IsInvalid) return null;
        var buffer = new StringBuilder(32768);
        var size = (uint)buffer.Capacity;
        return NativeMethods.QueryFullProcessImageName(handle,0,buffer,ref size) ? CanonicalExecutable(buffer.ToString()) : null;
    }

    internal static nint Root(nint hwnd) => hwnd == 0 ? 0 : NativeMethods.GetAncestor(hwnd, 2);
    internal static uint ProcessId(nint hwnd) { NativeMethods.GetWindowThreadProcessId(hwnd,out var id); return id; }
    internal static nint PointerWindow(NativeMethods.Point? point=null)
    {
        if(point is { } supplied) return NativeMethods.WindowFromPoint(supplied);
        return NativeMethods.GetPhysicalCursorPos(out var p) ? NativeMethods.WindowFromPoint(p) : 0;
    }

    public static IReadOnlyList<OpenApp> OpenWindows()
    {
        var result = new List<OpenApp>();
        NativeMethods.EnumWindowProc callback = (hwnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hwnd)) return true;
            var id = ProcessId(hwnd);
            if (id == Environment.ProcessId) return true;
            var title = new StringBuilder(512);
            if (NativeMethods.GetWindowText(hwnd,title,title.Capacity) == 0) return true;
            var path = FromProcess(id);
            if (path is not null && !result.Any(r => r.Path.Equals(path,StringComparison.OrdinalIgnoreCase))) result.Add(new(path,title.ToString()));
            return true;
        };
        NativeMethods.EnumWindows(callback,0);
        return result.OrderBy(r => r.Name).ToArray();
    }
}

public sealed record OpenApp(string Path,string Title)
{
    public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
    public override string ToString() => $"{Name} — {Title}";
}
