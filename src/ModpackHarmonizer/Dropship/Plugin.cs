using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Dropship
{
    /// <summary>The FasterItemDropship part (added 2026-12-04, 0.1.3): FasterItemDropship 1.3.1 (FlipMods, last updated 2024-08-25) keeps
    /// its own copy of the ship's terminal, set only in a prefix on Terminal.Start. When that copy is missing, its prefix on
    /// ItemDropship.Update throws a NullReferenceException every frame on a moon, and the faster dropship doesn't work. This gives it
    /// the terminal the dropship itself uses. It does nothing without FasterItemDropship. ModpackHarmonizer.HarmonizerPlugin starts it
    /// after FasterItemDropship has loaded.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".fasteritemdropship", Name = HarmonizerPlugin.Name + ": FasterItemDropship", Version = HarmonizerPlugin.Version;
        internal const string Title = "FasterItemDropship";
        internal const string FasterItemDropshipGuid = "FlipMods.FasterItemDropship";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/FasterItemDropship");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static bool FasterItemDropship => Chainloader.PluginInfos.ContainsKey(FasterItemDropshipGuid);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "FasterItemDropship: give it the ship's terminal when it has none. Without this, FasterItemDropship 1.3.1 can throw a NullReferenceException every frame on a moon (in its ItemDropship.Update prefix), and the dropship isn't faster. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!FasterItemDropship) { Safety.Off = "FasterItemDropship isn't installed, so there's nothing to do."; Log.LogInfo($"{Name}: FasterItemDropship isn't installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so FasterItemDropship works as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
