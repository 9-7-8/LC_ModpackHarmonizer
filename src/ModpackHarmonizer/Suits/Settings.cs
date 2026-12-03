using BepInEx.Configuration;

namespace ModpackHarmonizer.Suits
{
    internal enum RackOrder { LoadOrder, Name }

    /// <summary>This part's settings (its sections of nine78.modpackharmonizer.cfg). The order settings are the host's: guests
    /// follow the host's suit IDs whatever theirs say.</summary>
    internal static class Settings
    {
        internal static ConfigEntry<bool> MatchHost;
        internal static ConfigEntry<RackOrder> Order;
        internal static ConfigEntry<string> PackOrder;

        internal static void Bind(ConfigFile c)
        {
            MatchHost = c.Bind(Plugin.Section("IDs"), "MatchHostSuitIds", true,
                "As a guest: rearrange your More Suits suits so each one has the same ID as on the host (matched by name). Without it, a guest whose suit packs or load order differ from the host's sees, and wears, the wrong suits. Suits the host has and you don't show as the plain suit, named after the host's suit. Works from the next lobby you join.");
            Order = c.Bind(Plugin.Section("Rack"), "Order", RackOrder.LoadOrder,
                "As host: the order of the free suits More Suits adds, on the rack (More Suits and TooManySuits hang suits in ID order). LoadOrder = as More Suits loads them (pack folders, then file names, A to Z). Name = by suit name. The game's own suits and shop suits never move. Works the next time you host.");
            PackOrder = c.Bind(Plugin.Section("Rack"), "PackOrder", "",
                "As host: suit packs to hang first, in this order, before the rest (comma-separated plugin folder names, as in BepInEx/plugins, for example \"Author-PackName\"). The terminal's \"harmonize\" menu lists them, under Suits. Works the next time you host.");
        }
    }
}
