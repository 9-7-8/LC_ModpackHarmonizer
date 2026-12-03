using System;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Suits
{
    /// <summary>The suits part (added 2026-12-03, no older mod): makes suit packs loaded by More Suits work together and with
    /// everyone in the lobby. More Suits gives each suit the next free ID in the order it finds the pictures, so two players
    /// whose packs or load order differ see different suits under the same ID. This part makes every guest's suit IDs match the
    /// host's (by suit name), keeps shop suits buyable after that, reports suit packs that clash (the same suit name twice, the
    /// Max Suits limit), and lets the host choose the order of the free modded suits on the rack: as loaded, or by name, with
    /// chosen packs first. It does nothing without More Suits. ModpackHarmonizer.HarmonizerPlugin starts it.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".suits", Name = HarmonizerPlugin.Name + ": suits", Version = HarmonizerPlugin.Version;
        internal const string Title = "Suits";
        internal const string MoreSuitsGuid = "x753.More_Suits";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Suits");
        internal static ConfigFile Config;

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static bool MoreSuits => Chainloader.PluginInfos.ContainsKey(MoreSuitsGuid);

        internal static void Start(ConfigFile config)
        {
            Config = config;
            Settings.Bind(config);
            Menu.Register();
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!MoreSuits) { Safety.Off = "More Suits isn't installed, so there's nothing to do."; Log.LogInfo($"{Name}: More Suits isn't installed, nothing to do"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
