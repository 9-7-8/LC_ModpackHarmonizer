using System;
using HarmonyLib;

namespace ModpackHarmonizer.Kills
{
    /// <summary>Keeps our own errors from stopping a round. They're always logged, never hidden. If our patches can't all be added,
    /// none are used, and every other mod works as if this one wasn't installed. Every patch method catches its own errors; the
    /// ones that can skip another mod's code answer "run it" on an error.</summary>
    internal static class Safety
    {
        internal static string Off;

        internal static void Setup(Harmony harmony, Plan plan)
        {
            string doing = "";
            try
            {
                doing = "watching kills"; Patches.Patch(harmony, plan);
                doing = "the hiding-place fix"; VoidFix.Patch(harmony, plan);
                doing = "keeping dead enemies"; Holds.Patch(harmony, plan);
                doing = "the kill menu"; Rewards.Patch(harmony, plan);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Something went wrong while setting up {doing}, so {Plugin.Name} is off: {e}");
                Off = "It's OFF, because it couldn't be set up. Your other mods haven't been changed, so they might conflict. See the log.";
                try { harmony.UnpatchSelf(); }
                catch (Exception e2) { Plugin.Log.LogError($"Some of its patches couldn't be taken out again: {e2}"); }
                Support.Warn(Off);
            }
        }

        internal static void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Failed(what, e); }
        }

        internal static void Failed(string where, Exception error)
        {
            Plugin.Log.LogError($"{where} went wrong: {error}");
            Support.Warn("Something went wrong in this mod, so your kill mods might not work together. The game and your other mods are still running. See the log.");
        }
    }
}
