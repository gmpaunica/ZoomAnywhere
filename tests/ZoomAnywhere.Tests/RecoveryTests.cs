using ZoomAnywhere.Core;

namespace ZoomAnywhere.Tests;

internal static class RecoveryTests
{
    private static readonly ZoomTransform Owned=new(2,100,200);
    internal static IEnumerable<(string,Action)> All => new (string,Action)[]
    {
        ("watchdog retries a transient initialization failure", () => { var m=new FakeMagnifier { Value=Owned }; var attempts=0; Check.True(RecoveryRunner.Recover(() => ++attempts==1?throw new InvalidOperationException():m,Owned,ZoomTransform.Identity,_=>{})); Check.Equal(ZoomTransform.Identity,m.Value); }),
        ("watchdog retries a transient reset failure", () => { var m=new RecoveringMagnifier(); Check.True(RecoveryRunner.Recover(() => m,Owned,ZoomTransform.Identity,_=>{})); Check.Equal(ZoomTransform.Identity,m.Value); }),
        ("watchdog verifies native reset actually happened", () => { var m=new RecoveringMagnifier {IgnoreWrites=true}; Check.False(RecoveryRunner.Recover(() => m,Owned,ZoomTransform.Identity,_=>{})); Check.Equal(Owned,m.Value); }),
        ("watchdog rechecks ownership before retrying", () => { var m=new RecoveringMagnifier {TakeOverOnFailure=true}; Check.True(RecoveryRunner.Recover(() => m,Owned,ZoomTransform.Identity,_=>{})); Check.Equal(new ZoomTransform(3,50,70),m.Value); }),
        ("watchdog stops after bounded initialization failures", () => { var attempts=0; Check.False(RecoveryRunner.Recover(() => { attempts++; throw new InvalidOperationException(); },Owned,ZoomTransform.Identity,_=>{})); Check.Equal(5,attempts); })
    };
    private sealed class RecoveringMagnifier : IMagnifier
    {
        internal ZoomTransform Value=Owned;
        internal bool IgnoreWrites,TakeOverOnFailure;
        private bool first=true;
        public ZoomTransform Read()=>Value;
        public void Apply(ZoomTransform value)
        {
            if(first) { first=false; if(TakeOverOnFailure) Value=new(3,50,70); throw new InvalidOperationException("transient"); }
            if(!IgnoreWrites) Value=value;
        }
        public void Dispose() { }
    }
}
