using ZoomAnywhere.Core;

namespace ZoomAnywhere.Tests;

internal static class PolicyTests
{
    private const string Browser = @"C:\Apps\Browser\browser.exe";
    internal static IEnumerable<(string, Action)> All => new (string, Action)[]
    {
        ("empty approval list disables zoom", () => Check.False(new AppPolicy([], []).Evaluate(Browser, Browser).Allowed)),
        ("approval is case insensitive full path", () => Check.True(new AppPolicy([Browser], []).Evaluate(Browser.ToUpperInvariant(), Browser).Allowed)),
        ("same executable name elsewhere is not approved", () => Check.False(new AppPolicy([Browser], []).Evaluate(@"D:\Other\browser.exe", @"D:\Other\browser.exe").Allowed)),
        ("explicit block overrides approval", () => Check.False(new AppPolicy([Browser], [Browser]).Evaluate(Browser, Browser).Allowed)),
        ("foreground and pointer must both match", () => Check.False(new AppPolicy([Browser], []).Evaluate(Browser, @"C:\Apps\Other.exe").Allowed)),
        ("unknown process fails closed", () => Check.False(new AppPolicy([Browser], []).Evaluate(Browser, null).Allowed)),
        ("relative path fails closed", () => Check.False(new AppPolicy(["browser.exe"], []).Evaluate("browser.exe", "browser.exe").Allowed)),
        ("dot segments normalize before matching", () => Check.True(new AppPolicy([Browser], []).Evaluate(@"C:\Apps\Browser\..\Browser\browser.exe", Browser).Allowed)),
        ("steam game path cannot be approved", () => Check.False(new AppPolicy([@"D:\Steam\steamapps\common\Game\game.exe"], []).Evaluate(@"D:\Steam\steamapps\common\Game\game.exe", @"D:\Steam\steamapps\common\Game\game.exe").Allowed)),
        ("Epic game root is blocked", () => Check.True(AppPolicy.IsGamePath(@"C:\Program Files\Epic Games\Fortnite\game.exe"))),
        ("Xbox game root is blocked", () => Check.True(AppPolicy.IsGamePath(@"D:\XboxGames\Game\Content\game.exe"))),
        ("Riot game root is blocked", () => Check.True(AppPolicy.IsGamePath(@"C:\Riot Games\VALORANT\game.exe"))),
        ("GOG game root is blocked", () => Check.True(AppPolicy.IsGamePath(@"D:\GOG Games\Game\game.exe"))),
        ("game path detection uses whole segments", () => Check.False(AppPolicy.IsGamePath(@"C:\Apps\NotEpic Games\viewer.exe"))),
        ("steam root requires consecutive segments", () => Check.False(AppPolicy.IsGamePath(@"C:\steamapps\Tools\common\viewer.exe"))),
        ("non-executable paths cannot be approved", () => Check.False(new AppPolicy([@"C:\Docs\test.pdf"], []).Evaluate(@"C:\Docs\test.pdf", @"C:\Docs\test.pdf").Allowed))
    };
}
