using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Tweaks
{
    /// <summary>The tweaks part (was Tweaks Harmonizer 0.1.0): makes small tweak mods work together. For each thing two or more of
    /// them can do, one setting, written to every mod that has it, and one mod doing it, so it never happens twice. It has no
    /// tweaks of its own and does nothing alone. ModpackHarmonizer.HarmonizerPlugin starts it.</summary>
    internal static class Plugin
    {
        /// <summary>Guid is the start of this part's Harmony names; the mod's own plugin ID is HarmonizerPlugin.Guid.</summary>
        public const string Guid = HarmonizerPlugin.Guid + ".tweaks", Name = HarmonizerPlugin.Name + ": tweaks", Version = HarmonizerPlugin.Version;
        internal const string Title = "Tweaks", OldGuid = "nine78.tweaksharmonizer", OldName = "Tweaks Harmonizer";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Tweaks");
        /// <summary>The mod's settings file. This part's settings are in its own sections.</summary>
        internal static ConfigFile Config;

        /// <summary>A settings section of this part.</summary>
        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static void Start(ConfigFile config)
        {
            Config = config;
            Settings.Bind(config);
            Safety.Setup(new Harmony(Guid), config);
            Safety.Try("reading the mod picks", () => Picks.Bind(config, Roster.Current));
            Menu.Register();
            LethalConfigSupport.TryRegister(config, null, Log, Section("General") + "/TerminalAccess");
            Log.LogInfo($"{Name} {Version} loaded");
        }

        /// <summary>This part only: says why it's off. Part.Unpatch takes its patches out.</summary>
        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
