using Microsoft.Win32;
using ZoomAnywhere.Core;

namespace ZoomAnywhere.UI;

internal static class Appearance
{
    internal static bool IsDark(ThemePreference theme)
    {
        if(SystemInformation.HighContrast)return false;
        if(theme!=ThemePreference.System)return theme==ThemePreference.Dark;
        try{using var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");return key?.GetValue("AppsUseLightTheme") is int value && value==0;}
        catch{return false;}
    }
}
