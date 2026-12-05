using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Clownfish
{
    /// <summary>The Surfaced clownfish part (added 2026-12-04 night, queue item 5ad): Surfaced 1.7.1's clownfish (Nemo) gives players
    /// buffs and debuffs (faster, higher jumps, longer reach, can't look or move, and "The Final Doot" when it dies) by changing the
    /// player's own numbers, and takes them back in a coroutine that runs on the fish. When the fish goes away first, the change can stay
    /// for the rest of the game: its OnDisable clean-up stops with an exception after the first effect (it removes from a list while
    /// going through it), skips the other players, and never knew about the death boost. This keeps a list of what each clownfish effect
    /// changed and takes back whatever is still there when the fish goes away, and at the end of the round. It adds no effect of its own
    /// and does nothing without Surfaced. ModpackHarmonizer.HarmonizerPlugin starts it after Surfaced has loaded.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".clownfish", Name = HarmonizerPlugin.Name + ": Surfaced clownfish", Version = HarmonizerPlugin.Version;
        internal const string Title = "Surfaced clownfish";
        internal const string SurfacedGuid = "Surfaced";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Clownfish");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static bool Surfaced => Chainloader.PluginInfos.ContainsKey(SurfacedGuid);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "Surfaced: take back clownfish buffs and debuffs that would otherwise stay for good (faster, higher jumps, longer reach, frozen look or movement, the death boost) when the fish goes away before they end, and at the end of the round. Its effects themselves are unchanged. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Surfaced) { Safety.Off = "Surfaced isn't installed, so there's nothing to do."; Log.LogInfo($"{Name}: Surfaced isn't installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so Surfaced works as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
