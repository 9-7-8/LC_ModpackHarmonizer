using System;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Tokucade
{
    /// <summary>The Tokucade Scrap part (added 2026-12-04, 0.1.3): Tokucade Scrap 1.7.0 (Caigan, a LethalLevelLoader bundle, no DLL of
    /// its own) ships its Golden Cheese without a scan node, so the game logs "Scan node is missing for item!: goldencheese(Clone)"
    /// when it spawns, and it can't be scanned. This gives each Tokucade item that has no scan node one like its siblings'. It does
    /// nothing without Tokucade Scrap. ModpackHarmonizer.HarmonizerPlugin starts it.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".tokucade", Name = HarmonizerPlugin.Name + ": Tokucade Scrap", Version = HarmonizerPlugin.Version;
        internal const string Title = "Tokucade Scrap";
        internal const string LethalLevelLoaderGuid = "imabatby.lethallevelloader";
        /// <summary>The bundle file the mod installs, and the mod name LethalLevelLoader gives its content.</summary>
        internal const string BundleFile = "tokucade_scrap.lethalbundle", ModName = "tokucade_scrap";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Tokucade");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static ConfigEntry<bool> Enabled;

        /// <summary>Tokucade Scrap has no plugin ID (it's only a bundle LethalLevelLoader loads), so look for its bundle file.</summary>
        static bool Installed()
        {
            if (!Chainloader.PluginInfos.ContainsKey(LethalLevelLoaderGuid)) return false;
            try { return Directory.EnumerateFiles(Paths.PluginPath, BundleFile, SearchOption.AllDirectories).Any(); }
            catch (Exception e) { Log.LogWarning($"Couldn't look for {BundleFile}: {e.Message}"); return false; }
        }

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "Tokucade Scrap: give its items that have no scan node (Golden Cheese in 1.7.0) one like the other Tokucade items have: their name, their value, scrap type. Without this, the game logs \"Scan node is missing for item!\" when one spawns, and it can't be scanned. Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!Installed()) { Safety.Off = "Tokucade Scrap isn't installed, so there's nothing to do."; Log.LogInfo($"{Name}: Tokucade Scrap isn't installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so Tokucade Scrap works as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
