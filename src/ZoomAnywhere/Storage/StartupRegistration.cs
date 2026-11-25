using Microsoft.Win32;
using System.Reflection;

namespace ZoomAnywhere.Storage;

internal static class StartupRegistration
{
    private const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run";
    internal static void Set(bool enabled)
    {
        using var key=Registry.CurrentUser.CreateSubKey(Key) ?? throw new InvalidOperationException("Could not open startup settings.");
        if(!enabled) { key.DeleteValue("ZoomAnywhere",false); return; }
        var process=Environment.ProcessPath ?? throw new InvalidOperationException("Application location is unavailable.");
        var command=Quote(process);
        if(Path.GetFileNameWithoutExtension(process).Equals("dotnet",StringComparison.OrdinalIgnoreCase))
            command+=" "+Quote(Assembly.GetExecutingAssembly().Location);
        key.SetValue("ZoomAnywhere",command+" --background",RegistryValueKind.String);
    }
    private static string Quote(string value) => "\""+value+"\"";
}
