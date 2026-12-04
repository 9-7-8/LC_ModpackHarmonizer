using BepInEx.Configuration;

namespace ModpackHarmonizer.Startup
{
    /// <summary>This part's setting (its section of nine78.modpackharmonizer.cfg). The preloader reads the same line from the file
    /// before any mod loads (ModpackHarmonizer.Preloader.StartupFix: Section and Key), so keep the names in step.</summary>
    internal static class Settings
    {
        internal static ConfigEntry<bool> Enabled;

        internal static void Bind(ConfigFile c)
        {
            Enabled = c.Bind(Plugin.Section("General"), "Enabled", true,
                "FastStartup: count its splash-skip Duration from when the game has finished loading (its first scene), not from when the game started. Without this, in a big modpack FastStartup gives up at once (\"Failed to remove splash screen: 15 seconds has passed since startup!\") and the splash screens aren't skipped. FastStartup's own settings aren't changed. Works from the next game start.");
        }
    }
}
