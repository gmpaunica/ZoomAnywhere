namespace ZoomAnywhere.Core;

public sealed class ShapeWheelLease
{
    public bool Owned {get;private set;}
    public void Accept()=>Owned=true;
    public void Release()=>Owned=false;
    public bool Consume(bool chordHeld,bool sameApprovedContext)
    {if(!chordHeld || !sameApprovedContext)Release();return Owned;}
}
