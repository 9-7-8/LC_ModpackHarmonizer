using System;
using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.Soundboard
{
    /// <summary>The fix (from our MemeSoundboard v81 Patch). MemeSoundboard 1.1.2 registers its shop item with LethalLib together
    /// with a new, empty TerminalNode as the item's info page (no name, displayText null). LethalLib only makes a default page
    /// when it gets no node at all, so "info soundboard" has no text, and code that reads every info page as the terminal starts
    /// (DawnLib's TerminalCommandRegistration.AssignTerminalPriorites, on Terminal.Start) throws a NullReferenceException. This
    /// fills in that same node once, right after MemeSoundboard has registered it. Nothing in the game is patched. Their types
    /// are found by name (MemeSoundboard.MemeSoundboardBase.soundboardItemPrefab, LethalLib.Modules.Items.shopItems).</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static string Done;

        /// <summary>The info page, written like the game's own (plain text, ends with a blank line).</summary>
        internal const string InfoText =
            "A handheld soundboard loaded with meme sounds: Vine Boom, Metal Pipe, Yippee and more. "
            + "Everyone nearby hears it.\n\n"
            + "While holding it, press R for the next sound and Q for the previous one; the selected sound shows on its screen. "
            + "Use it to play the sound.\n\n";

        internal static void Fill()
        {
            try
            {
                var prefab = AccessTools.Field(AccessTools.TypeByName("MemeSoundboard.MemeSoundboardBase"), "soundboardItemPrefab")?.GetValue(null) as GameObject;
                if (prefab == null) { Nothing("MemeSoundboard didn't finish loading (it has no soundboard item), so there's no info page to fix. See its own errors."); return; }
                if (!(AccessTools.Field(AccessTools.TypeByName("LethalLib.Modules.Items"), "shopItems")?.GetValue(null) is IEnumerable shopItems)) { Nothing("LethalLib's shop list wasn't found, so there's no info page to fix."); return; }
                foreach (var shopItem in shopItems)
                {
                    var item = Traverse.Create(shopItem).Field("item").GetValue() as Item;
                    if (item == null || item.spawnPrefab != prefab) continue;
                    var node = Traverse.Create(shopItem).Field("itemInfo").GetValue() as TerminalNode;
                    if (node == null) { Nothing("MemeSoundboard registered no info page of its own; LethalLib adds its default one. Nothing to fix."); return; }
                    if (!string.IsNullOrEmpty(node.displayText)) { Nothing("MemeSoundboard's info page already has text. Nothing to fix."); return; }
                    string itemName = string.IsNullOrEmpty(item.itemName) ? "Soundboard" : item.itemName;
                    node.name = itemName.Replace(" ", "-") + "InfoNode";   // LethalLib's naming for the info pages it makes
                    node.displayText = InfoText;
                    node.clearPreviousText = true;
                    node.maxCharactersToType = 25;
                    Done = $"The {itemName} has its terminal info page (MemeSoundboard registered it empty).";
                    Plugin.Log.LogInfo($"Gave the {itemName} its terminal info page (MemeSoundboard registered it empty).");
                    return;
                }
                Nothing("MemeSoundboard's soundboard isn't in LethalLib's shop list, so there's no info page to fix.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The MemeSoundboard part couldn't be set up, so it's off. MemeSoundboard works as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). MemeSoundboard works as before.";
            }
        }

        static void Nothing(string why) { Off = why; Plugin.Log.LogWarning(why); }
    }
}
