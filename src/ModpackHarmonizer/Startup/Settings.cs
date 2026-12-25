using BepInEx.Configuration;

namespace ModpackHarmonizer.Startup
{
    /// <summary>This part's setting (its section of nine78.modpackharmonizer.cfg). The preloader reads the same line from the file
    /// before any mod loads (ModpackHarmonizer.Preloader.StartupFix: Section and Key), so keep the names in step.</summary>
    internal static class Settings
    {
        /// <summary>The part's one setting. An older "Startup - General / Enabled" line may still be in existing files (BepInEx keeps
        /// lines it doesn't know); neither this plugin nor the preloader reads it.</summary>
        internal static ConfigEntry<bool> BlockSplashSkip;

        /// <summary>The preloader reads the setting straight from the file (StartupFix.BlockKey): it runs before this binds it.</summary>
        internal static void Bind(ConfigFile c)
        {
            BlockSplashSkip = c.Bind(Plugin.Section("General"), "BlockSplashSkip", true,
                "Stops FastStartup's splash skip from running. It calls Unity's splash code from a background thread while the game is still loading, and that froze game starts (stuck before the menu, no CPU or disk). With this on the splash screens show for a few seconds. Works from the next game start.");
        }
    }
}
