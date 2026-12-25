using System;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.Suits
{
    /// <summary>Keeps our own errors from stopping a lobby: they're logged, never hidden. If the patches can't be added, this
    /// part is off and no other mod is changed. More Suits' patch is a nested class in its own DLL, so it's found by name.</summary>
    internal static class Safety
    {
        internal static string Off;

        internal static void Setup(Harmony harmony)
        {
            string doing = "";
            try
            {
                doing = "finding More Suits' StartOfRound.Start patch";
                // TypeFinder, not AccessTools.Method("Type:Method"): the string form lists every type of every mod (0.1.62)
                var patchClass = TypeFinder.Find("MoreSuits.MoreSuitsMod+StartOfRoundPatch");
                var moreSuits = (patchClass != null ? AccessTools.Method(patchClass, "StartPatch") : null)
                    ?? throw new MissingMethodException("MoreSuits.MoreSuitsMod+StartOfRoundPatch.StartPatch (a More Suits version this part doesn't know)");
                doing = "patching it";
                harmony.Patch(moreSuits, prefix: new HarmonyMethod(typeof(Ids), nameof(Ids.BeforeMoreSuits)), postfix: new HarmonyMethod(typeof(Ids), nameof(Ids.AfterMoreSuits)));
                doing = "patching the game";
                harmony.Patch(AccessTools.Method(typeof(GameNetcodeStuff.PlayerControllerB), "ConnectClientToPlayerObject"), postfix: new HarmonyMethod(typeof(Net), nameof(Net.Connected)));
                harmony.Patch(AccessTools.Method(typeof(MenuManager), "Start"), postfix: new HarmonyMethod(typeof(Packs), nameof(Packs.ScanOnce)));
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Something went wrong while {doing}, so the suits part is off. More Suits works as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). More Suits works as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        internal static void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Plugin.Log.LogError($"{what} went wrong: {e}"); }
        }
    }
}
