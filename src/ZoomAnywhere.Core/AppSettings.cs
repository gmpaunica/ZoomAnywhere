using System.Text.Json.Serialization;

namespace ZoomAnywhere.Core;

public sealed record AppSettings
{
    [JsonRequired] public int Version { get; init; } = 2;
    [JsonRequired] public string[] ApprovedApps { get; init; } = [];
    [JsonRequired] public string[] BlockedApps { get; init; } = [];
    [JsonRequired] public ZoomModifier Modifier { get; init; } = ZoomModifier.Control;
    [JsonRequired] public double MaximumZoom { get; init; } = 8;
    [JsonRequired] public bool StartAtLogin { get; init; }
    [JsonRequired] public ThemePreference Theme {get;init;}=ThemePreference.System;
    [JsonRequired] public ZoomMode Mode {get;init;}=ZoomMode.AutoRegion;
    [JsonRequired] public ShortcutBinding Activation {get;init;}=ShortcutBinding.DefaultActivation;
    [JsonRequired] public ShortcutBinding Draw {get;init;}=ShortcutBinding.DefaultDraw;
    [JsonRequired] public ShortcutBinding Pause {get;init;}=ShortcutBinding.DefaultPause;

    public void Validate()
    {
        if (Version != 2) throw new ArgumentException("This settings version is not supported.");
        if (!Enum.IsDefined(Modifier) || !double.IsFinite(MaximumZoom) || MaximumZoom < 2 || MaximumZoom > 8)
            throw new ArgumentException("Zoom controls in settings are invalid.");
        if (ApprovedApps is null || BlockedApps is null || ApprovedApps.Length > 256 || BlockedApps.Length > 256 ||
            ApprovedApps.Concat(BlockedApps).Any(p => ExecutablePath.Normalize(p) is null))
            throw new ArgumentException("Settings contain an invalid executable path.");
        if (ApprovedApps.Any(AppPolicy.IsGamePath)) throw new ArgumentException("Game folders cannot be approved.");
        if(!Enum.IsDefined(Theme)||!Enum.IsDefined(Mode)||Activation is null||Draw is null||Pause is null)throw new ArgumentException("Appearance or shortcuts are invalid.");
        Activation.Validate();Draw.Validate();Pause.Validate();
        if(Activation==Draw || Activation==Pause || Draw==Pause)throw new ArgumentException("Each action needs a different shortcut.");
    }
}
