namespace ZoomAnywhere.Core;

public sealed class HoldState
{
    public bool Active {get;private set;}
    public bool Blocked {get;private set;}
    public bool Press(bool eligible){if(Active||Blocked)return false;Blocked=!eligible;Active=eligible;return Active;}
    public void Cancel(){Blocked|=Active;Active=false;}
    public void Release(){Active=false;Blocked=false;}
    public void ObserveSession(long expectedRequest,long observedRequest,bool active)
    {if(Active && expectedRequest!=0 && observedRequest==expectedRequest && !active)Cancel();}
}
