using System;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Unity.Netcode;

namespace ModpackHarmonizer.Tweaks
{
    internal enum Access { Off, HostOnly }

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

    internal static class Settings
    {
        internal static ConfigEntry<Access> Terminal;

        internal static void Bind(ConfigFile c)
        {
            Terminal = c.Bind(Plugin.Section("General"), "TerminalAccess", Access.HostOnly, "Who can change the lobby-wide lines (the dropship limit, picking up items before the game starts, the terminal scan) at the terminal: Off or HostOnly. Each player's own lines (keys, inventory, HUD) can always be changed by that player.");
        }

        internal static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
        internal static bool InLobby => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
    }

    // every mod has loaded by the time the main menu opens
    [HarmonyPatch(typeof(MenuManager), "Start")]
    internal static class MenuPatch
    {
        static void Postfix()
        {
            Picks.ApplyOnce();
            Clashes.ReportOnce(Roster.Current);
            Lines.Find();
            Net.PutBack();
            Lines.ApplyAll(true);
            // the lines' own settings are bound only now, so show them in LethalConfig too
            LethalConfigSupport.TryRegister(Plugin.Config, null, Plugin.Log, Lines.All.SelectMany(l => new[] { Plugin.Section("Lines") + "/" + l.Spec.Id, Plugin.Section("Lines") + "/" + l.Spec.Id + " by" }).ToArray());
        }
    }

    // GeneralImprovements reads its keys as your player connects, so set them again after that
    [HarmonyPatch(typeof(GameNetcodeStuff.PlayerControllerB), "ConnectClientToPlayerObject")]
    internal static class KeysAgainPatch
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix() { foreach (var line in Lines.All.Where(l => l.Spec.Type == "key")) line.Apply(false); }
    }
}
