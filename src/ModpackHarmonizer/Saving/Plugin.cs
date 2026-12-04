using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Saving
{
    /// <summary>The saving part (added 2026-12-04, no older mod): keeps other mods' save hooks from failing when the game saves
    /// while it quits. Quitting the game from a lobby saves after the game's NetworkManager is already gone; ReservedItemSlotCore
    /// reads NetworkManager.Singleton in its save hook and logged a NullReferenceException ("Error while disconnecting"). There is
    /// nothing to save for a lobby being torn down at that point (the game saved already), so the hook is skipped only then.
    /// It adds nothing of its own and does nothing without the mods it covers. ModpackHarmonizer.HarmonizerPlugin starts it.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".saving", Name = HarmonizerPlugin.Name + ": saving", Version = HarmonizerPlugin.Version;
        internal const string Title = "Saving";
        internal const string ReservedSlotsGuid = "FlipMods.ReservedItemSlotCore";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Saving");

        internal static bool ReservedSlots => Chainloader.PluginInfos.ContainsKey(ReservedSlotsGuid);

        internal static void Start(ConfigFile config)
        {
            if (!ReservedSlots) { Safety.Off = "None of the mods it covers is installed, so there's nothing to do."; Log.LogInfo($"{Name}: nothing to do"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
