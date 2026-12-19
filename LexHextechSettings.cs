using STS2RitsuLib;
using STS2RitsuLib.Data;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils.Persistence;

namespace LexNinjaHextech;

public sealed class LexHextechConfig
{
    public bool DisableEasterEggContent { get; set; }
}

internal static class LexHextechSettings
{
    private const string DataKey = "settings";
    private const string ToggleKey = "LEX_NINJA_HEXTECH_DISABLE_EASTER_EGG";

    internal static ModSettingsValueBinding<LexHextechConfig, bool> EasterEggToggle { get; } = new(
        LexHextechMod.Id, DataKey, SaveScope.Global,
        config => config.DisableEasterEggContent,
        (config, value) => config.DisableEasterEggContent = value);

    internal static bool DisableEasterEggContent => EasterEggToggle.Read();

    internal static void Initialize()
    {
        ModDataStore.For(LexHextechMod.Id).Register<LexHextechConfig>(
            DataKey, "settings.json", SaveScope.Global, () => new LexHextechConfig());

        RitsuLibFramework.RegisterModSettings(LexHextechMod.Id, page => page
            .WithTitle(Text("LEX_NINJA_HEXTECH_PAGE.title", "LexNinja Hextech"))
            .WithVisibleOnHostSurfaces(ModSettingsHostSurface.MainMenu)
            .AddSection("gameplay", section => section
                .WithTitle(Text("LEX_NINJA_HEXTECH_SECTION.title", "Gameplay"))
                .AddToggle("disableEasterEggContent", Text(ToggleKey + ".title", "Disable Easter-Egg Content"),
                    EasterEggToggle, Text(ToggleKey + ".description",
                        "Hide Pea Shooter and Endless Pea Form from rune offers and the Hextech pool settings."))));
    }

    private static ModSettingsText Text(string key, string fallback) =>
        ModSettingsText.LocString("settings_ui", key, fallback);
}
