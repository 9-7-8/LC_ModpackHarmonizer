using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.MoonPage
{
    /// <summary>The moon page part (added 2026-12-04 night, queue item 5p; her words: "Keep them, but use our modpack harmonizer to add a
    /// single line to the top of the moon page explaining them"): Brutal Company Minus prints its weather multipliers next to each moon on
    /// the terminal's moons page, as "(x1.20, x0.90)", with only "Format: (xScrapValue, xScrapAmount)" to explain them. This puts one plain
    /// line at the top of the page instead. Only when Brutal Company Minus is installed and its "Enable terminal text?" is on.
    /// ModpackHarmonizer.HarmonizerPlugin starts it after Brutal Company Minus has loaded.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".moonpage", Name = HarmonizerPlugin.Name + ": Moon page", Version = HarmonizerPlugin.Version;
        internal const string Title = "Moon page";
        internal const string BrutalGuid = "Drinkable.BrutalCompanyMinus";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/MoonPage");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static bool Brutal => Chainloader.PluginInfos.ContainsKey(BrutalGuid);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "Brutal Company Minus: on the terminal's moons page, one line at the top says what its numbers next to each moon mean (\"(x1.20, x0.90)\": today's weather there makes scrap worth 1.2 times as much, and 0.9 times as many pieces). It replaces Brutal Company Minus' own short \"Format: (xScrapValue, xScrapAmount)\" line. Only when its \"Enable terminal text?\" is on. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Brutal) { Safety.Off = "Brutal Company Minus isn't installed, so there's nothing to do."; Log.LogInfo($"{Name}: Brutal Company Minus isn't installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so the moons page shows Brutal Company Minus' numbers as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
