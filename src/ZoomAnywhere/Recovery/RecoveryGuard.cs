using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Reflection;
using ZoomAnywhere.Core;
using ZoomAnywhere.Native;

namespace ZoomAnywhere.Recovery;

internal sealed class RecoveryGuard : IDisposable
{
    private readonly MemoryMappedFile mapping;
    private readonly MemoryMappedViewAccessor view;
    private readonly Process helper;
    private ZoomTransform previous = ZoomTransform.Identity;
    private bool owned;
    internal bool IsAlive => !helper.HasExited;

    internal RecoveryGuard()
    {
        var name = @"Local\ZoomAnywhere.Recovery." + Environment.ProcessId + "." + Guid.NewGuid().ToString("N");
        mapping = MemoryMappedFile.CreateNew(name,160);
        view = mapping.CreateViewAccessor();
        view.Write(0,0x5A414E59);
        var start = ChildStart("--watchdog",Environment.ProcessId.ToString(),Process.GetCurrentProcess().StartTime.ToUniversalTime().Ticks.ToString(),name);
        try
        {
            helper = Process.Start(start) ?? throw new InvalidOperationException("Recovery helper did not start.");
            var watch = Stopwatch.StartNew();
            while (view.ReadInt32(8) != 1 && watch.ElapsedMilliseconds < 5000 && !helper.HasExited) Thread.Sleep(20);
            if (view.ReadInt32(8) != 1) throw new InvalidOperationException("Recovery helper is unavailable. Zoom stays disabled.");
        }
        catch { view.Dispose(); mapping.Dispose(); throw; }
    }

    internal void Publish(ZoomTransform? transform)
    {
        var generation = view.ReadInt32(4);
        var next = unchecked(generation + 1);
        var bank = 16 + (next & 1) * 64;
        owned = transform is not null;
        view.Write(bank,owned ? 1 : 0);
        WriteTransform(view,bank+8,transform ?? ZoomTransform.Identity);
        WriteTransform(view,bank+32,previous);
        Thread.MemoryBarrier();
        view.Write(4,next); // Commit a complete bank atomically; an interrupted write leaves the previous bank intact.
        previous = transform ?? ZoomTransform.Identity;
    }

    internal static int Watch(int parentId,long parentStarted,string name)
    {
        try
        {
            using var mapped = MemoryMappedFile.OpenExisting(name);
            using var record = mapped.CreateViewAccessor();
            if (record.ReadInt32(0) != 0x5A414E59) return 1;
            record.Write(8,1);
            Process? parent = null;
            try { parent = Process.GetProcessById(parentId); }
            catch (ArgumentException) { }
            using (parent)
            {
                if (parent is not null && parent.StartTime.ToUniversalTime().Ticks == parentStarted)
                {
                    while (!parent.WaitForExit(200)) if (record.ReadInt32(12) == 1) return 0;
                }
            }
            for (var attempt=0;attempt<5;attempt++)
            {
                var generation = record.ReadInt32(4);
                var bank = 16+(generation&1)*64;
                var isOwned = record.ReadInt32(bank) == 1;
                var current = ReadTransform(record,bank+8);
                var prior = ReadTransform(record,bank+32);
                Thread.MemoryBarrier();
                if (record.ReadInt32(4) != generation) continue;
                if (!isOwned) return 0;
                using var magnifier = new NativeMagnifier();
                var actual = magnifier.Read();
                if (RecoveryPolicy.ShouldReset(true,current,actual) || RecoveryPolicy.ShouldReset(true,prior,actual))
                    magnifier.Apply(ZoomTransform.Identity);
                return 0;
            }
            return 1;
        }
        catch { return 1; }
    }

    internal static ProcessStartInfo ChildStart(params string[] arguments)
    {
        var path = Environment.ProcessPath ?? throw new InvalidOperationException("Application path is unavailable.");
        var start = new ProcessStartInfo(path) { UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden };
        if (Path.GetFileNameWithoutExtension(path).Equals("dotnet",StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        return start;
    }

    private static void WriteTransform(MemoryMappedViewAccessor record,int offset,ZoomTransform value)
    { record.Write(offset,value.Scale); record.Write(offset+8,value.X); record.Write(offset+12,value.Y); }
    private static ZoomTransform ReadTransform(MemoryMappedViewAccessor record,int offset) =>
        new(record.ReadDouble(offset),record.ReadInt32(offset+8),record.ReadInt32(offset+12));

    public void Dispose()
    {
        if (!owned) { view.Write(12,1); helper.WaitForExit(1500); }
        helper.Dispose(); view.Dispose(); mapping.Dispose();
    }
}
