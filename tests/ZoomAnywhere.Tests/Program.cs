namespace ZoomAnywhere.Tests;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if(args is ["--api",var path]) { ApiProbe.Write(path); return 0; }
        var tests = PolicyTests.All.Concat(ZoomTests.All).Concat(InputTests.All).Concat(SettingsTests.All).Concat(RecoveryTests.All).Concat(MonitorTests.All).Concat(RegionGeometryTests.All).Concat(RegionSessionTests.All).Concat(V2SettingsTests.All).ToArray();
        tests=tests.Concat(ShapeDetectionTests.All).Concat(ShapeGestureTests.All).ToArray();
        var failed = 0;
        foreach (var (name, test) in tests)
        {
            try { test(); Console.WriteLine($"PASS {name}"); }
            catch (Exception ex) { failed++; Console.WriteLine($"FAIL {name}: {ex.Message}"); }
        }
        Console.WriteLine($"{tests.Length - failed}/{tests.Length} passed");
        return failed == 0 ? 0 : 1;
    }
}

internal static class Check
{
    internal static void True(bool actual) { if (!actual) throw new Exception("Expected true."); }
    internal static void False(bool actual) => True(!actual);
    internal static void Equal<T>(T expected, T actual)
    { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected {expected}, got {actual}."); }
    internal static void Near(double expected, double actual, double tolerance = 0.001)
    { if (Math.Abs(expected - actual) > tolerance) throw new Exception($"Expected approximately {expected}, got {actual}."); }
    internal static void Throws<T>(Action action) where T : Exception
    { try { action(); } catch (T) { return; } throw new Exception($"Expected {typeof(T).Name}."); }
}
