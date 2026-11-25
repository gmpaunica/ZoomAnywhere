using ZoomAnywhere.Native;

namespace ZoomAnywhere.Tests;

internal static class MonitorTests
{
    internal static IEnumerable<(string,Action)> All => new (string,Action)[]
    {
        ("competing magnifier remains blocked until the first scan completes", () =>
        {
            using var release=new ManualResetEventSlim();
            using var monitor=new TargetMonitor(new(),() => { release.Wait(2000); return false; });
            try { Check.True(monitor.OtherMagnifierRunning); }
            finally { release.Set(); }
        })
    };
}
