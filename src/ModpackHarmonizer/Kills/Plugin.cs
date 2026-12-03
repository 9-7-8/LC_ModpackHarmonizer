using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.Kills
{
    internal class Runner : MonoBehaviour { }

    /// <summary>The kill enemies part (was Kill Enemies Harmonizer 0.1.0): makes mods that change what happens when an enemy dies
    /// work together. It has no rules, items or rewards of its own, and does nothing without those mods: with none of them
    /// installed it doesn't patch anything or add any settings. ModpackHarmonizer.HarmonizerPlugin starts it.</summary>
    internal static class Plugin
    {
        /// <summary>Guid is the start of this part's Harmony names; the mod's own plugin ID is HarmonizerPlugin.Guid.</summary>
        public const string Guid = HarmonizerPlugin.Guid + ".kills", Name = HarmonizerPlugin.Name + ": kill enemies", Version = HarmonizerPlugin.Version;
        internal const string Title = "Kill enemies", OldGuid = "nine78.killenemiesharmonizer", OldName = "Kill Enemies Harmonizer";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/Kills");
        /// <summary>Finds supported and unsupported mods' patches that use game code that's gone (logged to this part's log).</summary>
        internal static readonly PatchHealth Health = new PatchHealth(Log);
        static GameObject runnerObject;

        /// <summary>A settings section of this part.</summary>
        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static void Start(ConfigFile config)
        {
            if (!Roster.Load()) return;
            var plan = Plan.Make();
            if (plan.Nothing)
            {
                // no settings, no patches, no messages: as if it wasn't installed
                Log.LogInfo(plan.Installed.Count == 0 ? "None of the mods it supports are installed, so it does nothing."
                    : $"Installed: {string.Join(", ", plan.Installed)}. They don't need anything from it, so it does nothing.");
                return;
            }
            Plan.Current = plan;
            Settings.Bind(config, plan);
            LethalConfigSupport.TryRegister(config, null, Log, Settings.LiveKeys);
            Safety.Setup(new Harmony(Guid), plan);
            runnerObject = new GameObject("ModpackHarmonizer.Kills.Runner") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(runnerObject);
            runnerObject.AddComponent<Runner>().StartCoroutine(Support.ShowMessages());
            Log.LogInfo($"{Name} {Version} loaded. Installed: {string.Join(", ", plan.Installed)}. Working: {string.Join("; ", plan.Describe())}");
        }

        /// <summary>This part only: stops its messages and says why it's off. Part.Unpatch takes its patches out.</summary>
        internal static void TurnOff(string why)
        {
            Safety.Off = why;
            if (runnerObject != null) Object.Destroy(runnerObject);
            runnerObject = null;
        }
    }
}
