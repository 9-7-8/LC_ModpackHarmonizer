using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.Dropship
{
    /// <summary>The fix. FasterItemDropship.Patches.FasterItemDropshipPatcher keeps two static copies: terminalScript (set in its
    /// Terminal.Start prefix) and itemsToDeliver (set in its ItemDropship.Start prefix). Its ItemDropship.Update prefix and postfix
    /// read terminalScript every frame. A prefix of ours on ItemDropship.Update, run before theirs (Priority.First), fills either copy
    /// in from the dropship itself (its own terminalScript and itemsToDeliver, which the game sets in ItemDropship.Start) when it's
    /// missing. When both are there, it does nothing.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static string Done;

        const string PatcherType = "FasterItemDropship.Patches.FasterItemDropshipPatcher";
        static FieldInfo theirTerminal, theirItems;
        static int filled;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var type = AccessTools.TypeByName(PatcherType) ?? throw new TypeLoadException(PatcherType + " (a FasterItemDropship version this part doesn't know)");
                theirTerminal = AccessTools.Field(type, "terminalScript");
                theirItems = AccessTools.Field(type, "itemsToDeliver");
                if (theirTerminal?.FieldType != typeof(Terminal) || theirItems?.FieldType != typeof(List<int>))
                    throw new MissingFieldException(PatcherType + ".terminalScript or .itemsToDeliver (a FasterItemDropship version this part doesn't know)");
                var update = AccessTools.Method(typeof(ItemDropship), "Update") ?? throw new MissingMethodException("ItemDropship.Update");
                harmony.Patch(update, prefix: new HarmonyMethod(typeof(Safety), nameof(Prefix)) { priority = Priority.First });
                Plugin.Log.LogInfo("Patched ItemDropship.Update: FasterItemDropship gets the dropship's terminal if it has none.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The FasterItemDropship part couldn't be set up, so it's off. FasterItemDropship works as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). FasterItemDropship works as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static void Prefix(ItemDropship __instance)
        {
            if (Off != null) return;
            try
            {
                // "== null" is meant here: a terminal from a scene that's gone counts as missing too
                if ((theirTerminal.GetValue(null) as Terminal) == null && __instance.terminalScript != null)
                {
                    theirTerminal.SetValue(null, __instance.terminalScript);
                    Tell("its terminal");
                }
                if (theirItems.GetValue(null) == null && __instance.itemsToDeliver != null)
                {
                    theirItems.SetValue(null, __instance.itemsToDeliver);
                    Tell("its delivery list");
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Giving FasterItemDropship the dropship's terminal went wrong, so this part is off now: {e}");
                Off = "It's OFF, because it went wrong (see the log). FasterItemDropship works as before.";
            }
        }

        static void Tell(string what)
        {
            Done = "FasterItemDropship was missing the ship's terminal; it got the dropship's.";
            if (filled++ < 5) Plugin.Log.LogInfo($"FasterItemDropship had no copy of {what}; gave it the dropship's.");
        }
    }
}
