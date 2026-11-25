namespace ZoomAnywhere.Core;

public sealed record AppSettings
{
    public int Version { get; init; } = 1;
    public string[] ApprovedApps { get; init; } = [];
    public string[] BlockedApps { get; init; } = [];
    public ZoomModifier Modifier { get; init; } = ZoomModifier.Control;
    public double MaximumZoom { get; init; } = 8;
    public bool StartAtLogin { get; init; }

    public void Validate()
    {
        if (Version != 1) throw new ArgumentException("This settings version is not supported.");
        if (!Enum.IsDefined(Modifier) || !double.IsFinite(MaximumZoom) || MaximumZoom < 2 || MaximumZoom > 8)
            throw new ArgumentException("Zoom controls in settings are invalid.");
        if (ApprovedApps is null || BlockedApps is null || ApprovedApps.Length > 256 || BlockedApps.Length > 256 ||
            ApprovedApps.Concat(BlockedApps).Any(p => ExecutablePath.Normalize(p) is null))
            throw new ArgumentException("Settings contain an invalid executable path.");
        if (ApprovedApps.Any(AppPolicy.IsGamePath)) throw new ArgumentException("Game folders cannot be approved.");
    }
}
