using BepInEx.Configuration;

namespace ModpackHarmonizer.Tweaks
{
    internal enum Access { Off, HostOnly }

    /// <summary>This part's own setting (in its sections of nine78.modpackharmonizer.cfg). The lines' settings are bound by Lines.</summary>
    internal static class Settings
    {
        internal static ConfigEntry<Access> Terminal;

        internal static void Bind(ConfigFile c)
        {
            Terminal = c.Bind(Plugin.Section("General"), "TerminalAccess", Access.HostOnly, "Who can change the lobby-wide lines (the dropship limit, picking up items before the game starts, the terminal scan) at the terminal: Off or HostOnly. Each player's own lines (keys, inventory, HUD) can always be changed by that player.");
        }
    }
}
