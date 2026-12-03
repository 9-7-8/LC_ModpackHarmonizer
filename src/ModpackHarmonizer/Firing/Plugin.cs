using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.Firing
{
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
}
