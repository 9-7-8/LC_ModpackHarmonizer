using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.RouteRandom
{
    /// <summary>The RouteRandomRedexed part (added 2026-12-04, 0.1.3): RouteRandomRedexed 1.7.0 (Index154, maintained) makes the terminal
    /// pages for "route random" and "route randomfilterweather" without any text (displayText null). Players never see those pages
    /// (its own ParsePlayerSentence postfix always swaps them for the moon it picks), but mods that read every page's text when the
    /// terminal starts can throw on them, as DawnLib did on MemeSoundboard's empty page. This gives the two pages an empty text ("").
    /// It turns itself off when the pages already have text (a newer RouteRandomRedexed). It does nothing without RouteRandomRedexed.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".routerandom", Name = HarmonizerPlugin.Name + ": RouteRandomRedexed", Version = HarmonizerPlugin.Version;
        internal const string Title = "RouteRandomRedexed";
        internal const string RouteRandomGuid = "Index154.RouteRandomRedexed";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/RouteRandom");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static bool RouteRandom => Chainloader.PluginInfos.ContainsKey(RouteRandomGuid);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "RouteRandomRedexed: give its \"route random\" and \"route randomfilterweather\" terminal pages an empty text instead of none (null), so mods that read every terminal page can't throw on them. Players never see those pages. Does nothing once RouteRandomRedexed gives them text itself. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!RouteRandom) { Safety.Off = "RouteRandomRedexed isn't installed, so there's nothing to do."; Log.LogInfo($"{Name}: RouteRandomRedexed isn't installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so RouteRandomRedexed works as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
