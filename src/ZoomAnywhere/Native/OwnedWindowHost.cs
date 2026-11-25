namespace ZoomAnywhere.Native;

internal sealed class OwnedWindowHost : IDisposable
{
    private readonly Thread thread;
    private readonly ManualResetEventSlim ready=new();
    private Exception? failure;
    internal nint Handle {get;private set;}
    internal OwnedWindowHost(Func<Form> create)
    {
        thread=new(()=>
        {
            try
            {
                using var form=create();form.Show();Handle=form.Handle;
                NativeMethods.SetWindowPos(Handle,-1,0,0,0,0,0x53);ready.Set();Application.Run(form);
            }
            catch(Exception ex){failure=ex;ready.Set();}
        }){IsBackground=true,Name="ZoomAnywhere owned fixture"};thread.SetApartmentState(ApartmentState.STA);thread.Start();
        if(!ready.Wait(5000))throw new TimeoutException("Owned fixture did not start.");
        if(failure is not null)throw new InvalidOperationException("Owned fixture failed.",failure);
    }
    public void Dispose(){if(Handle!=0)NativeMethods.PostMessage(Handle,0x10,0,0);thread.Join(3000);ready.Dispose();}
}
