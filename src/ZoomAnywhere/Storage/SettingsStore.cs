using ZoomAnywhere.Core;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZoomAnywhere.Storage;

public sealed record SettingsLoadResult(AppSettings Settings,string? Error,bool FirstRun);
public sealed class SettingsStore(string path)
{
    public SettingsLoadResult Load()
    {
        if (!File.Exists(path)) return new(new(),null,true);
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path),new JsonSerializerOptions {UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow}) ?? throw new ArgumentException("Settings are empty.");
            settings.Validate();
            return new(settings,null,false);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or IOException or UnauthorizedAccessException)
        { return new(new(),"Settings could not be loaded; app approvals are disabled. " + ex.Message,false); }
    }

    public void Save(AppSettings settings)
    {
        settings.Validate();
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var temporary = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary,JsonSerializer.Serialize(settings,new JsonSerializerOptions { WriteIndented=true }));
            File.Move(temporary,fullPath,true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
