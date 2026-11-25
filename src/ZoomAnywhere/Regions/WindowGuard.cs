using System.Diagnostics;
using System.Runtime.InteropServices;
using ZoomAnywhere.Core;
using ZoomAnywhere.Core.Regions;
using ZoomAnywhere.Native;

namespace ZoomAnywhere.Regions;

internal sealed class WindowGuard
{
    private readonly AppPolicy policy;
    private readonly uint process;
    private readonly Func<nint> foreground;
    private PixelRect[] blocked=[];
    internal WindowGeometry Geometry {get;private set;}
    internal WindowToken Token {get;}
    internal bool ChildCoverageChanged {get;private set;}
    internal string? LastDenial {get;private set;}
    internal double LogicalWidth=>Geometry.Client.Width/(Geometry.Dpi/96d);
    internal double LogicalHeight=>Geometry.Client.Height/(Geometry.Dpi/96d);

    internal WindowGuard(nint hwnd,AppSettings settings,Func<nint>? foreground=null)
    {
        policy=new(settings.ApprovedApps,settings.BlockedApps);process=ProcessIdentity.ProcessId(hwnd);this.foreground=foreground??NativeMethods.GetForegroundWindow;
        var path=ProcessIdentity.FromProcess(process);
        if(!policy.Evaluate(path,path).Allowed)throw new InvalidOperationException("This application is not approved.");
        using var owner=Process.GetProcessById((int)process);
        Token=new(hwnd,process,owner.StartTime.ToUniversalTime().Ticks);Geometry=WindowGeometry.Read(hwnd);Refresh();
    }

    internal bool Refresh()
    {
        if(ProcessIdentity.ProcessId(Token.Handle)!=process || ProcessIdentity.Root(foreground())!=Token.Handle)return false;
        Geometry=WindowGeometry.Read(Token.Handle);
        var forbidden=new List<PixelRect>();var paths=new Dictionary<uint,string?>();
        NativeMethods.EnumWindowProc callback=(child,_)=>
        {
            if(!NativeMethods.IsWindowVisible(child))return true;
            var pid=ProcessIdentity.ProcessId(child);if(pid==process)return true;
            if(!paths.TryGetValue(pid,out var path)){path=ProcessIdentity.FromProcess(pid);paths[pid]=path;}
            if(!policy.Evaluate(path,path).Allowed && NativeMethods.GetWindowRect(child,out var rect))
                forbidden.Add(new(rect.Left-Geometry.Frame.X,rect.Top-Geometry.Frame.Y,rect.Right-rect.Left,rect.Bottom-rect.Top));
            return true;
        };
        NativeMethods.EnumChildWindows(Token.Handle,callback,0);var current=forbidden.ToArray();ChildCoverageChanged=!blocked.SequenceEqual(current);blocked=current;return true;
    }

    internal bool Allows(RegionShape shape)
    {
        LastDenial=null;
        var client=Geometry.ClientInFrame;
        var bounds=shape.Bounds;
        if(bounds.Intersection(client) is var clipped && clipped.Width*clipped.Height<bounds.Width*bounds.Height*.999){LastDenial="Outside client "+client;return false;}
        if(blocked.Any(shape.Intersects)){LastDenial="Blocked child "+string.Join("; ",blocked);return false;}
        var other=NativeMethods.GetTopWindow(0);var count=0;
        while(other!=0 && other!=Token.Handle && count++<512)
        {
            if(NativeMethods.IsWindowVisible(other) && ProcessIdentity.ProcessId(other)!=Environment.ProcessId &&
                NativeMethods.DwmGetWindowAttributeInt(other,14,out var cloaked,4)>=0 && cloaked==0 && NativeMethods.GetWindowRect(other,out var r))
            {
                var rect=new PixelRect(r.Left-Geometry.Frame.X,r.Top-Geometry.Frame.Y,r.Right-r.Left,r.Bottom-r.Top);
                if(rect.Width>1 && rect.Height>1 && shape.Intersects(rect)){LastDenial=$"Occluded by {other}, pid {ProcessIdentity.ProcessId(other)}";return false;}
            }
            other=NativeMethods.GetWindow(other,2);
        }
        return other==Token.Handle;
    }
}

