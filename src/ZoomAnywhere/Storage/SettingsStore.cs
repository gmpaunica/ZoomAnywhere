using ZoomAnywhere.Core;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZoomAnywhere.Storage;

public sealed record SettingsLoadResult(AppSettings Settings,string? Error,bool FirstRun,bool Migrated=false);
public sealed class SettingsStore(string path)
{
    public SettingsLoadResult Load()
    {
        if (!File.Exists(path)) return new(new(),null,true);
        try
        {
            var json=File.ReadAllText(path);
            using var document=JsonDocument.Parse(json);
            if(!document.RootElement.TryGetProperty("Version",out var version))throw new ArgumentException("Settings version is missing.");
            var options=new JsonSerializerOptions {UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
            var migrated=version.GetInt32()==1;
            AppSettings settings;
            if(migrated)
            {
                var old=JsonSerializer.Deserialize<LegacySettings>(json,options)??throw new ArgumentException("Settings are empty.");
                settings=new() {ApprovedApps=old.ApprovedApps,BlockedApps=old.BlockedApps,Modifier=old.Modifier,MaximumZoom=old.MaximumZoom,StartAtLogin=old.StartAtLogin};
            }
            else settings = JsonSerializer.Deserialize<AppSettings>(json,options) ?? throw new ArgumentException("Settings are empty.");
            settings.Validate();
            return new(settings,null,false,migrated);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or FormatException or IOException or UnauthorizedAccessException)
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
            if(File.Exists(fullPath) && !File.Exists(fullPath+".v1.bak"))
            {
                try {using var existing=JsonDocument.Parse(File.ReadAllText(fullPath));if(existing.RootElement.TryGetProperty("Version",out var oldVersion)&&oldVersion.ValueKind==JsonValueKind.Number&&oldVersion.GetInt32()==1)File.Copy(fullPath,fullPath+".v1.bak",false);}
                catch(JsonException) { /* An invalid document can be replaced by an explicitly saved valid one. */ }
            }
            File.WriteAllText(temporary,JsonSerializer.Serialize(settings,new JsonSerializerOptions { WriteIndented=true }));
            File.Move(temporary,fullPath,true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private sealed record LegacySettings
    {
        [JsonRequired]public int Version {get;init;}
        [JsonRequired]public string[] ApprovedApps {get;init;}=[];
        [JsonRequired]public string[] BlockedApps {get;init;}=[];
        [JsonRequired]public ZoomModifier Modifier {get;init;}
        [JsonRequired]public double MaximumZoom {get;init;}
        [JsonRequired]public bool StartAtLogin {get;init;}
    }
}
