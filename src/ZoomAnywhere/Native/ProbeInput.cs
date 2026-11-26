using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ZoomAnywhere.Native;

// Only invoked by the opt-in native diagnostic, never by normal zoom operation.
internal static class ProbeInput
{
    private static nint target;
    private static uint targetPid;
    private static readonly HashSet<int> keys=[];
    [StructLayout(LayoutKind.Sequential)]private struct Mouse {public int X,Y;public uint Data,Flags,Time;public nuint Extra;}
    [StructLayout(LayoutKind.Sequential)]private struct Keyboard {public ushort Key,Scan;public uint Flags,Time;public nuint Extra;}
    [StructLayout(LayoutKind.Explicit,Size=40)]private struct Input
    {[FieldOffset(0)]public uint Type;[FieldOffset(8)]public Mouse Mouse;[FieldOffset(8)]public Keyboard Keyboard;}
    [DllImport("user32.dll",SetLastError=true)]private static extern uint SendInput(uint count,Input[] inputs,int size);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)]internal static extern bool SetCursorPos(int x,int y);
    internal static void Key(int key,bool down)
    {
        if(!down && !keys.Contains(key))return;
        Send(new(){Type=1,Keyboard=new(){Key=(ushort)key,Flags=down?0u:2u}});
        if(down)keys.Add(key);else keys.Remove(key);
    }
    internal static void Wheel(int delta)=>Send(new(){Mouse=new(){Data=unchecked((uint)delta),Flags=0x800}});
    internal static void Click(nint expectedWindow)
    {
        if(!NativeMethods.GetPhysicalCursorPos(out var p) || ProcessIdentity.Root(NativeMethods.WindowFromPoint(p))!=expectedWindow)throw new InvalidOperationException("Diagnostic focus target moved or was covered.");
        // Focus is the only operation before a target scope; the pointer is checked immediately above.
        RawSend(new(){Mouse=new(){Flags=2}});RawSend(new(){Mouse=new(){Flags=4}});
    }
    private static void Send(Input input)
    {
        var keyUp=input.Type==1 && (input.Keyboard.Flags&2)!=0;
        if(!keyUp)
        {
            if(target==0 || ProcessIdentity.Root(NativeMethods.GetForegroundWindow())!=target || ProcessIdentity.ProcessId(target)!=targetPid)
                throw new InvalidOperationException("Focus left the controlled fixture; diagnostic input stopped.");
            if(input.Type==0 && (!NativeMethods.GetPhysicalCursorPos(out var p) || ProcessIdentity.Root(NativeMethods.WindowFromPoint(p))!=target))
                throw new InvalidOperationException("Pointer left the controlled fixture; diagnostic input stopped.");
        }
        RawSend(input);
    }
    private static void RawSend(Input input){if(SendInput(1,[input],40)!=1)throw new Win32Exception(Marshal.GetLastWin32Error(),"Diagnostic input could not be delivered.");}
    internal static IDisposable RestrictTo(nint hwnd)
    {if(target!=0)throw new InvalidOperationException("A diagnostic target is already active.");target=hwnd;targetPid=ProcessIdentity.ProcessId(hwnd);return new TargetScope();}
    private sealed class TargetScope : IDisposable
    {
        public void Dispose(){foreach(var key in keys.ToArray())Key(key,false);target=0;targetPid=0;}
    }
    internal static void Chord(bool down)
    {
        foreach(var key in down?new[]{162,164,32}:new[]{32,164,162})Key(key,down);
    }
}
