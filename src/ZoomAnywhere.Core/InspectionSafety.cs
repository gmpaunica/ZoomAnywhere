using ZoomAnywhere.Core.Regions;

namespace ZoomAnywhere.Core;

public static class InspectionSafety
{
    public static bool Allows(RegionShape shape,PixelRect crop,PixelRect client,bool preview,Func<RegionShape,bool> permitted)
    {
        if(!permitted(shape))return false;
        if(preview)return true;
        // Include the linear sampler's neighboring texels. Conservative for concave shapes.
        var footprint=new PixelRect(crop.X-1,crop.Y-1,crop.Width+2,crop.Height+2).Intersection(client);
        return footprint.Width>=1 && footprint.Height>=1 && permitted(RegionShape.Rectangle(footprint));
    }
    public static bool CaptureExpired(bool hasFrame,TimeSpan elapsed)=>!hasFrame && elapsed.TotalMilliseconds>1800;
    public static bool FrameMatches(PixelRect bounds,int contentWidth,int contentHeight,int textureWidth,int textureHeight)=>Math.Abs(contentWidth-bounds.Width)<=2 && Math.Abs(contentHeight-bounds.Height)<=2 && Math.Abs(textureWidth-bounds.Width)<=2 && Math.Abs(textureHeight-bounds.Height)<=2;
}

public enum RecorderKeyAction {Record,Traverse,Confirm,Cancel}
public static class ShortcutRecorder
{
    public static RecorderKeyAction Route(int key,ShortcutModifiers modifiers)
    {
        if(key==27)return RecorderKeyAction.Cancel;
        if(key==9 && (modifiers==ShortcutModifiers.None || modifiers==ShortcutModifiers.Shift))return RecorderKeyAction.Traverse;
        if((key==13 || key==32) && modifiers==ShortcutModifiers.None)return RecorderKeyAction.Confirm;
        return RecorderKeyAction.Record;
    }
}

public static class SettingsUpgrade
{
    public static bool RefreshStartup(AppSettings settings,string? registered,string expected,Func<Action> rollback,Action<bool> startup)
    {
        if(!settings.StartAtLogin || string.Equals(registered,expected,StringComparison.OrdinalIgnoreCase))return false;
        Save(settings,_=>{},rollback,startup);return true;
    }
    public static void Save(AppSettings settings,Action<AppSettings> persist,Func<Action> startupRollback,Action<bool> startup)
    {
        settings.Validate();var rollback=settings.StartAtLogin?startupRollback():null;
        try {if(settings.StartAtLogin)startup(true);persist(settings);}
        catch(Exception original)
        {
            if(rollback is not null)
                try{rollback();}catch(Exception failure){throw new AggregateException("Upgrade could not be saved or fully rolled back. Restart ZoomAnywhere.",original,failure);}
            throw;
        }
    }
}
