namespace ZoomAnywhere.Core;

public static class RecoveryRunner
{
    public static bool Recover(Func<IMagnifier> factory,ZoomTransform current,ZoomTransform previous,Action<int> delay)
    {
        for(var attempt=0;attempt<5;attempt++)
        {
            try
            {
                using var magnifier=factory();
                var actual=magnifier.Read();
                if(!RecoveryPolicy.ShouldReset(true,current,actual) && !RecoveryPolicy.ShouldReset(true,previous,actual)) return true;
                magnifier.Apply(ZoomTransform.Identity);
                if(magnifier.Read().IsIdentity) return true;
            }
            catch(Exception) { /* Transient native failures are retried with a fresh adapter. */ }
            if(attempt<4) delay((attempt+1)*100);
        }
        return false;
    }
}
