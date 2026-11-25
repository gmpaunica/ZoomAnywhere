namespace ZoomAnywhere.Core;

public readonly record struct Eligibility(bool Allowed, string Reason);
public sealed class AppPolicy
{
    private readonly HashSet<string> approved;
    private readonly HashSet<string> blocked;

    public AppPolicy(IEnumerable<string> approved, IEnumerable<string> blocked)
    {
        this.approved = NormalizeSet(approved);
        this.blocked = NormalizeSet(blocked);
    }

    public Eligibility Evaluate(string? foreground, string? underPointer)
    {
        var front = ExecutablePath.Normalize(foreground);
        var pointer = ExecutablePath.Normalize(underPointer);
        if (front is null || pointer is null) return new(false, "App identity unavailable");
        if (!StringComparer.OrdinalIgnoreCase.Equals(front, pointer)) return new(false, "Point inside the active app");
        if (IsGamePath(front)) return new(false, "Game folders are excluded");
        if (blocked.Contains(front)) return new(false, "App is blocked");
        return approved.Contains(front) ? new(true, "Ready") : new(false, "App is not approved");
    }

    public static bool IsGamePath(string path)
    {
        var normalized = ExecutablePath.Normalize(path);
        if (normalized is null) return false;
        var segments = normalized.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < segments.Length - 1; i++)
        {
            var segment = segments[i].TrimEnd(' ', '.');
            if (segment.Equals("Epic Games", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("GOG Games", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("XboxGames", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("Riot Games", StringComparison.OrdinalIgnoreCase)) return true;
            if (segment.Equals("steamapps", StringComparison.OrdinalIgnoreCase) &&
                segments[i + 1].TrimEnd(' ', '.').Equals("common", StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static HashSet<string> NormalizeSet(IEnumerable<string> paths) =>
        paths.Select(ExecutablePath.Normalize).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
}

public static class ExecutablePath
{
    public static string? Normalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            path = path.Trim().Replace('/', '\\');
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) path = @"\\" + path[8..];
            else if (path.StartsWith(@"\\?\", StringComparison.OrdinalIgnoreCase)) path = path[4..];
            if (!Path.IsPathFullyQualified(path) || path.IndexOfAny(['*', '?', '"', '<', '>', '|']) >= 0) return null;
            var result = Path.GetFullPath(path);
            if (!Path.GetExtension(result).Equals(".exe", StringComparison.OrdinalIgnoreCase)) return null;
            if (result.IndexOf(':', 2) >= 0) return null;
            return result;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
    }
}
