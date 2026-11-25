namespace ZoomAnywhere.Core;

public enum ZoomModifier { Control, ControlAlt }
public readonly record struct InputDecision(bool Consume,bool Reset);
public sealed class InputGate
{
    private readonly HashSet<int> consumedButtons = [];
    private readonly HashSet<int> consumedKeys = [];

    public static bool Matches(ZoomModifier modifier,bool control,bool alt,bool shift,bool windows) =>
        control && !shift && !windows && alt == (modifier == ZoomModifier.ControlAlt);

    public InputDecision Button(int button,bool down,bool zoomed)
    {
        if (consumedButtons.Contains(button))
        {
            if (!down) consumedButtons.Remove(button);
            return new(true, false);
        }
        if (down && zoomed) { consumedButtons.Add(button); return new(true, true); }
        return default;
    }

    public InputDecision Key(int key,bool down,bool zoomed)
    {
        if (consumedKeys.Contains(key))
        {
            if (!down) consumedKeys.Remove(key);
            return new(true, false);
        }
        if (!down || !zoomed || IsModifier(key)) return default;
        if (key == 27) { consumedKeys.Add(key); return new(true, true); }
        return new(false, true);
    }

    public InputDecision Wheel(bool chord,bool eligible,bool horizontal,bool zoomed)
    {
        if (chord && eligible && !horizontal) return new(true, false);
        return zoomed ? new(true, true) : default;
    }

    private static bool IsModifier(int key) => key is 16 or 17 or 18 or 91 or 92 or >= 160 and <= 165;
}
