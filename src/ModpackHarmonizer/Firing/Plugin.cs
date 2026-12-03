using System;
using System.Collections;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.Firing
{
    internal enum Access { Off, HostOnly, Everyone }
    internal enum When { EveryoneDied, Fired }

    internal class Runner : MonoBehaviour { }

    /// <summary>The firing and team wipes part (was Firing &amp; Team Wipe Patcher 0.1.2): makes other mods that change what's lost
    /// when everyone dies, or when the crew is fired, work together. It has no rules of its own, and does nothing without those
    /// mods. ModpackHarmonizer.HarmonizerPlugin starts it.</summary>
    internal static class Plugin
    {
        /// <summary>Guid is the start of this part's Harmony names; the mod's own plugin ID is HarmonizerPlugin.Guid.</summary>
        public const string Guid = HarmonizerPlugin.Guid + ".firing", Name = HarmonizerPlugin.Name + ": firing and team wipes", Version = HarmonizerPlugin.Version;
        internal const string Title = "Firing and team wipes", OldGuid = "nine78.firingteamwipepatcher", OldName = "Firing & Team Wipe Patcher";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Firing");
        /// <summary>Finds supported and unsupported mods' patches that use game code that's gone (logged to this part's log).</summary>
        internal static readonly PatchHealth Health = new PatchHealth(Log);
        static GameObject runnerObject;

        /// <summary>A settings section of this part.</summary>
        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static void Start(ConfigFile config)
        {
            Settings.Bind(config);
            LethalConfigSupport.TryRegister(config, null, Log,
                Section("General") + "/Enabled", Section("Terminal") + "/Access", Section("Terminal") + "/RequirePin", Section("Terminal") + "/Pin", Section("Terminal") + "/OnlyAtStartOfRun");
#if DEBUG
            // the game test's control run: without our patches, nothing else is changed
            if (!SelfTest.Control)
#endif
            Safety.Setup(new Harmony(Guid));
            Menu.Register(); // even if it's off, because the menu says why
            // the game destroys the object the plugin is on, so this needs its own
            runnerObject = new GameObject("ModpackHarmonizer.Firing.Runner") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(runnerObject);
            var runner = runnerObject.AddComponent<Runner>();
            runner.StartCoroutine(Support.ShowWarnings());
            runner.StartCoroutine(Splitting.Watch());
            runner.StartCoroutine(GuestSettings.Watch());
#if DEBUG
            if (SelfTest.Wanted) SelfTest.Start(runner); // the game test is only in Debug builds
#endif
            Log.LogInfo($"{Name} {Version} loaded");
        }

        /// <summary>This part only: stops its coroutines and says why it's off. Part.Unpatch takes its patches out.</summary>
        internal static void TurnOff(string why)
        {
            Safety.Off = why;
            if (runnerObject != null) UnityEngine.Object.Destroy(runnerObject);
            runnerObject = null;
        }
    }

    internal static class Settings
    {
        internal static ConfigEntry<string> Died, Fired, Separately, Pin;
        internal static ConfigEntry<bool> RequirePin, OnlyAtStartOfRun, Enabled;
        internal static ConfigEntry<Access> Terminal;

        internal static void Bind(ConfigFile c)
        {
            const string InCharge = "The terminal sets this when you choose what happens. It's the Harmony name of the mod that decides, or \"normal game\". If it's empty, or that mod can't be used, it's the supported mod meant to keep the most.";
            Enabled = c.Bind(Plugin.Section("General"), "Enabled", true, "Switch off conflicting patches while the game is running. Turning this off puts them back.");
            Died = c.Bind(Plugin.Section("In charge"), "WhenEveryoneDies", "", InCharge);
            Fired = c.Bind(Plugin.Section("In charge"), "WhenFired", "", InCharge);
            Separately = c.Bind(Plugin.Section("In charge"), "WhenFiredSeparately", "", "The terminal sets this too. It's whether scrap and gear are kept or lost when you're fired, if that's chosen separately (it needs KeepFurniture by PixL). Example: fired.scrap=kept,fired.gear=lost");
            Terminal = c.Bind(Plugin.Section("Terminal"), "Access", Access.HostOnly, "Who can change things at the ship's terminal: Off, HostOnly or Everyone.");
            RequirePin = c.Bind(Plugin.Section("Terminal"), "RequirePin", false, "Ask for the PIN before anything can be changed at the terminal.");
            Pin = c.Bind(Plugin.Section("Terminal"), "Pin", "0000", "The PIN, if RequirePin is on. Digits only. Everyone knows the default, so change it.");
            OnlyAtStartOfRun = c.Bind(Plugin.Section("Terminal"), "OnlyAtStartOfRun", false, "Only let the terminal change things at the start of a run: in orbit, before the first day has passed.");
            foreach (ConfigEntryBase e in new ConfigEntryBase[] { Enabled, Died, Fired, Separately }) OnChange(e);
        }

        static void OnChange(ConfigEntryBase e) => e.ConfigFile.SettingChanged += (_, change) =>
        {
            if (change.ChangedSetting == e) Safety.Try("changing " + e.Definition.Key, () => { Deciders.Apply(); Net.SendChoices(); });
        };

        internal static ConfigEntry<string> InCharge(When when) => when == When.Fired ? Fired : Died;

        internal static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
        internal static bool InLobby => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        /// <summary>An event may be happening, so nothing can change now.</summary>
        internal static bool Busy => StartOfRound.Instance != null && (StartOfRound.Instance.firingPlayersCutsceneRunning || StartOfRound.Instance.shipIsLeaving);

        internal static bool StartOfRun => StartOfRound.Instance != null && StartOfRound.Instance.inShipPhase
            && StartOfRound.Instance.gameStats.daysSpent == 0 && TimeOfDay.Instance != null && TimeOfDay.Instance.timesFulfilledQuota == 0;
    }

    // Every mod has loaded by the time the main menu opens
    [HarmonyPatch(typeof(MenuManager), "Start")]
    internal static class MenuPatch { static void Postfix() { if (!Settings.InLobby) { GuestSettings.PutAllBack(); Deciders.Apply(); } } }

    [HarmonyPatch(typeof(StartOfRound), "Awake")]
    internal static class NewLobbyPatch
    {
        static void Postfix(StartOfRound __instance)
        {
            OtherMods.GamesPlanet = __instance.defaultPlanet;
            Options.NewLobby();
            Support.NewLobby();
        }
    }

    // some mods add patches as a lobby starts, so look again
    [HarmonyPatch(typeof(StartOfRound), "Start")]
    internal static class LobbyPatch
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix() { if (Settings.IsHost) { Deciders.Apply(); Support.CheckMods(); OtherMods.LookAgain(); GuestSettings.WatchChanges(); } }
    }
}
