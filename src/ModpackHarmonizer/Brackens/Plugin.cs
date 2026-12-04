using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Brackens
{
    /// <summary>The CreepyBrackens part (added 2026-12-04, 0.1.3): CreepyBrackens 1.0.0 (J_Mods; plugin ColtG5.CreepyBrackens) loads its
    /// sound from a hard-coded folder, plugins\ColtG5-CreepyBrackens, but the mod now installs as J_Mods-CreepyBrackens, so the sound
    /// never plays and it logs "HTTP/1.1 404 Not Found" when a Bracken comes near. This points it at the sound next to its own DLL.
    /// It does nothing without CreepyBrackens. ModpackHarmonizer.HarmonizerPlugin starts it after CreepyBrackens has loaded.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".creepybrackens", Name = HarmonizerPlugin.Name + ": CreepyBrackens", Version = HarmonizerPlugin.Version;
        internal const string Title = "CreepyBrackens";
        internal const string CreepyBrackensGuid = "ColtG5.CreepyBrackens";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/CreepyBrackens");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static bool CreepyBrackens => Chainloader.PluginInfos.ContainsKey(CreepyBrackensGuid);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "CreepyBrackens: load its creepy sound from the folder it's installed in. CreepyBrackens 1.0.0 looks in a folder called ColtG5-CreepyBrackens, which mod managers no longer make, so its sound never played and it logged \"HTTP/1.1 404 Not Found\". Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!CreepyBrackens) { Safety.Off = "CreepyBrackens isn't installed, so there's nothing to do."; Log.LogInfo($"{Name}: CreepyBrackens isn't installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so CreepyBrackens works as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
