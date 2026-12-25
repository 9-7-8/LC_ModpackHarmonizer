using System;
using HarmonyLib;
using Unity.Netcode;

namespace ModpackHarmonizer.Saving
{
    /// <summary>Adds the patches. If one can't be added, this part is off and no other mod is changed.</summary>
    internal static class Safety
    {
        internal static string Off;
        /// <summary>How many times a save hook was skipped because the game was quitting (shown in the menu).</summary>
        internal static int Skipped;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                // TypeFinder, not AccessTools.Method("Type:Method"): the string form lists every type of every mod (0.1.62)
                var manager = TypeFinder.Find("ReservedItemSlotCore.SessionManager");
                var hook = (manager != null ? AccessTools.Method(manager, "OnSaveGameValues") : null)
                    ?? throw new MissingMethodException("ReservedItemSlotCore.SessionManager.OnSaveGameValues (a ReservedItemSlotCore version this part doesn't know)");
                harmony.Patch(hook, prefix: new HarmonyMethod(typeof(Safety), nameof(SkipWhenQuitting)));
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The saving part couldn't be set up, so it's off. ReservedItemSlotCore works as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). ReservedItemSlotCore works as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        /// <summary>ReservedItemSlotCore's GameNetworkManager.SaveGameValues postfix reads NetworkManager.Singleton.IsHost. While the
        /// game quits, that's already gone: skip the hook then (its own check would have saved nothing a guest or a closed lobby needs).</summary>
        static bool SkipWhenQuitting()
        {
            if (NetworkManager.Singleton != null) return true;
            Skipped++;
            Plugin.Log.LogInfo("ReservedItemSlotCore's save hook skipped: the game is quitting and its network manager is already gone.");
            return false;
        }
    }
}
