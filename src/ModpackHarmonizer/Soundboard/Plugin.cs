using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace ModpackHarmonizer.Soundboard
{
    /// <summary>The MemeSoundboard part (added 2026-12-04; was our MemeSoundboard v81 Patch 81.0.0, which it replaces): gives
    /// MemeSoundboard 1.1.2's shop item the terminal info page it registered empty, so mods that read every info page when the
    /// terminal starts (DawnLib) no longer throw. It does nothing without MemeSoundboard. ModpackHarmonizer.HarmonizerPlugin
    /// starts it after MemeSoundboard has loaded (soft dependency), long before any terminal exists.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".memesoundboard", Name = HarmonizerPlugin.Name + ": MemeSoundboard", Version = HarmonizerPlugin.Version;
        internal const string Title = "MemeSoundboard";
        internal const string OldGuid = "nine78.memesoundboard_v81_patch", OldName = "MemeSoundboard v81 Patch";
        internal const string MemeSoundboardGuid = "florianbutz.memesoundboard";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/MemeSoundboard");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static bool MemeSoundboard => Chainloader.PluginInfos.ContainsKey(MemeSoundboardGuid);

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "MemeSoundboard: give the soundboard its terminal info page (\"info soundboard\"). MemeSoundboard 1.1.2 registers it empty, which made DawnLib throw a NullReferenceException when the terminal starts. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!MemeSoundboard) { Safety.Off = "MemeSoundboard isn't installed, so there's nothing to do."; Log.LogInfo($"{Name}: MemeSoundboard isn't installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so MemeSoundboard works as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Fill();
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static ConfigEntry<bool> Enabled;

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
