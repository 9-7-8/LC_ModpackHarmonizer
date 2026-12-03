using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;

namespace ModpackHarmonizer.Tweaks
{
    /// <summary>Keeps our own errors from stopping a round or a lobby. They're always logged, never hidden. If our patches
    /// can't all be added, none are used, and no other mod is changed.</summary>
    internal static class Safety
    {
        /// <summary>Why this mod is off, or null.</summary>
        internal static string Off;

        internal static void Setup(Harmony harmony, ConfigFile config)
        {
            var guards = new Harmony(Plugin.Guid + ".guard");
            string doing = "";
            try
            {
                doing = "reading its list of shared tweaks";
                Lines.Load(config);
                doing = "finding its patches";
                var classes = PartPatches.Of(typeof(Plugin));
                PartPatches.Guard(guards, classes, typeof(Safety), nameof(Caught), ref doing);
                foreach (var t in classes) { doing = "adding " + t.FullName; harmony.CreateClassProcessor(t).Patch(); }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Something went wrong while {doing}, so {Plugin.Name} is off: {e}");
                Off = "It's OFF, because it couldn't be set up. Your other mods haven't been changed.";
                try { harmony.UnpatchSelf(); }
                catch (Exception e2) { Plugin.Log.LogError($"Some of its patches couldn't be taken out again: {e2}"); }
            }
        }

        static Exception Caught(Exception __exception, MethodBase __originalMethod)
        {
            if (__exception != null) Plugin.Log.LogError($"{__originalMethod.DeclaringType?.Name}.{__originalMethod.Name} went wrong: {__exception}");
            return null;
        }

        internal static void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Plugin.Log.LogError($"{what} went wrong: {e}"); }
        }

        internal static bool Check(string what, Func<bool> test)
        {
            try { return test(); }
            catch (Exception e) { Plugin.Log.LogError($"{what} went wrong: {e}"); return false; }
        }
    }
}
