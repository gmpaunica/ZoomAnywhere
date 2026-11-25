namespace ZoomAnywhere;

internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex mutex;
    internal EventWaitHandle ShowSignal { get; }
    internal bool IsPrimary { get; }
    internal SingleInstance(string name=@"Local\ZoomAnywhere")
    {
        mutex=new Mutex(true,name+".Main",out var created);
        IsPrimary=created;
        ShowSignal=new EventWaitHandle(false,EventResetMode.AutoReset,name+".Show");
    }
    internal void Signal() => ShowSignal.Set();
    public void Dispose()
    { ShowSignal.Dispose(); if(IsPrimary) mutex.ReleaseMutex(); mutex.Dispose(); }
}
