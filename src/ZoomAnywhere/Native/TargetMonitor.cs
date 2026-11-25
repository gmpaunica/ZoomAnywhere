using System.Diagnostics;
using ZoomAnywhere.Core;

namespace ZoomAnywhere.Native;

internal sealed record TargetSnapshot(nint Foreground,nint Pointer,uint ForegroundPid,uint PointerPid,Eligibility Eligibility,long Sampled,AppPolicy? Policy)
{
    internal static readonly TargetSnapshot Unknown = new(0,0,0,0,new(false,"Checking the active app…"),0,null);
}

internal sealed class TargetMonitor : IDisposable
{
    private readonly CancellationTokenSource cancellation = new();
    private readonly Task worker;
    private AppPolicy policy;
    private TargetSnapshot snapshot = TargetSnapshot.Unknown;
    private int otherMagnifier;
    internal TargetSnapshot Snapshot => Volatile.Read(ref snapshot);
    internal bool OtherMagnifierRunning => Volatile.Read(ref otherMagnifier) != 0;

    internal TargetMonitor(AppSettings settings)
    {
        policy = new(settings.ApprovedApps,settings.BlockedApps);
        worker = Task.Run(Watch);
    }

    internal void Update(AppSettings settings)
    {
        Volatile.Write(ref policy,new(settings.ApprovedApps,settings.BlockedApps));
        Invalidate();
    }

    internal void Invalidate() => Volatile.Write(ref snapshot,TargetSnapshot.Unknown);

    internal Eligibility FreshEligibility()
    {
        var value = Snapshot;
        var front = ProcessIdentity.Root(NativeMethods.GetForegroundWindow());
        var pointer = ProcessIdentity.PointerWindow();
        if (!ReferenceEquals(value.Policy,Volatile.Read(ref policy)) || Stopwatch.GetElapsedTime(value.Sampled).TotalMilliseconds > 250 || front == 0 || pointer == 0 ||
            front != value.Foreground || pointer != value.Pointer ||
            ProcessIdentity.ProcessId(front) != value.ForegroundPid || ProcessIdentity.ProcessId(pointer) != value.PointerPid)
            return new(false,"Checking the active app…");
        return value.Eligibility;
    }

    private async Task Watch()
    {
        uint cachedFront = 0, cachedPointer = 0;
        string? frontPath = null, pointerPath = null;
        nint lastFront = 0, lastPointer = 0;
        var lastMagnifierCheck = Stopwatch.StartNew();
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                if (lastMagnifierCheck.ElapsedMilliseconds >= 500)
                {
                    var others=Process.GetProcessesByName("Magnify");
                    Volatile.Write(ref otherMagnifier,others.Length > 0 ? 1 : 0);
                    foreach(var other in others) other.Dispose();
                    lastMagnifierCheck.Restart();
                }
                var front = ProcessIdentity.Root(NativeMethods.GetForegroundWindow());
                var pointer = ProcessIdentity.PointerWindow();
                var frontPid = ProcessIdentity.ProcessId(front);
                var pointerPid = ProcessIdentity.ProcessId(pointer);
                if (frontPid != cachedFront || front != lastFront || frontPath is null)
                    frontPath = ProcessIdentity.FromProcess(frontPid);
                if (pointerPid == frontPid) pointerPath = frontPath;
                else if (pointerPid != cachedPointer || pointer != lastPointer || pointerPath is null)
                    pointerPath = ProcessIdentity.FromProcess(pointerPid);
                cachedFront=frontPid; cachedPointer=pointerPid; lastFront=front; lastPointer=pointer;
                var sampledPolicy = Volatile.Read(ref policy);
                var eligibility = sampledPolicy.Evaluate(frontPath,pointerPath);
                // Recheck handles after path resolution; a window switch invalidates this sample.
                if (front == ProcessIdentity.Root(NativeMethods.GetForegroundWindow()) && pointer == ProcessIdentity.PointerWindow())
                    Volatile.Write(ref snapshot,new(front,pointer,frontPid,pointerPid,eligibility,Stopwatch.GetTimestamp(),sampledPolicy));
                await Task.Delay(75,cancellation.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch { Invalidate(); } // Any monitoring failure is fail-closed.
    }

    public void Dispose()
    {
        cancellation.Cancel();
        try { worker.Wait(1000); } catch (AggregateException) { }
        cancellation.Dispose();
    }
}
