using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Monitor Label Continued's tool icons (the owner's D22 play night, 2026-12-12: "There are weird bugs around holding shovels
    /// happening to us right now, and tyler froze"). Monitor Label Continued 3.2.1 (LethalCompany.Lego.MonitorLabelContinued), with its
    /// setting showIconOnTools, gives each held tool a radar icon through ToolIconSpawner.SpawnIcon(GrabbableObject), which does
    /// Object.Instantiate(iconPrefab, RoundManager.Instance.mapPropsContainer.transform). The game only finds mapPropsContainer (tag
    /// "MapPropsContainer") when a level's map objects spawn, and it is gone again in orbit, so SpawnIcon throws NullReferenceException
    /// (IL_000A) from its postfixes on SwitchToItemSlot, GrabObjectClientRpc and SetItemInElevator. Those throws break the game's own
    /// method halfway: on the host log of 2026-12-12 a player who dropped out holding a shovel was left half-dropped ("Error while handling
    /// player disconnect!"), with 11 "Unhandled RPC exception" errors after it.
    /// The fix (her rule: a guard, not a config change): a prefix on SpawnIcon looks for the container by its tag the way the game does when
    /// it is missing, and skips the icon (the tool just has no icon for now; Monitor Label Continued makes one at the next switch) when there
    /// is still none, or when its icon prefab or the item is missing. A finalizer on SpawnIcon also swallows any other error from it, so the
    /// game's own code that called it always finishes. Each player's game does its own; nothing is sent.</summary>
    internal class MlcToolIcon : ModFix
    {
        internal const string MlcGuid = "LethalCompany.Lego.MonitorLabelContinued";
        internal override string Title => "Monitor Label tool icons";
        internal override string Id => "mlctoolicon";
        internal override string ModGuid => MlcGuid;
        internal override string ModName => "Monitor Label Continued";
        internal override string Description => "Monitor Label Continued's icon for held tools (showIconOnTools) threw an error when there was no map to put it on (in orbit, or before the moon's map objects exist). The error broke the game's own item switching, grabbing, storing in the ship and dropping a leaving player's items. With this on, the icon is skipped until it can be made, and any error from it can't break the game's code. Off: as before.";
        internal override string MenuText => "Monitor Label Continued's tool icon is skipped when there's no map to put it on, and can't break item switching, grabbing or dropping."
            + (Fix.skipped + Fix.caught > 0 ? $" Skipped {Fix.skipped}, errors caught {Fix.caught} this session." : "");

        static FieldInfo prefabField;
        long skipped, caught;

        protected override void Apply(Harmony harmony)
        {
            var t = ModType("MonitorLabelsContinued.BulkImport.ToolIconSpawner");
            var spawn = AccessTools.DeclaredMethod(t, "SpawnIcon", new[] { typeof(GrabbableObject) }) ?? throw new MissingMethodException(t.FullName, "SpawnIcon(GrabbableObject)");
            prefabField = AccessTools.DeclaredField(t, "iconPrefab");   // optional: checked only if it's there
            harmony.Patch(spawn, prefix: new HarmonyMethod(typeof(MlcToolIcon), nameof(SpawnPrefix)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(MlcToolIcon), nameof(SpawnFinalizer)));
            Log.LogInfo("Patched Monitor Label Continued's ToolIconSpawner.SpawnIcon: no icon while there's no map to put it on, and its errors can't break the game's code.");
        }

        /// <summary>True (make the icon) when everything it needs is there.</summary>
        static bool SpawnPrefix(GrabbableObject grabbableObject)
        {
            try
            {
                if (Fix.Off != null) return true;
                var rm = RoundManager.Instance;
                string why = null;
                if (grabbableObject == null || grabbableObject.itemProperties == null) why = "no item";
                else if (prefabField != null && prefabField.GetValue(null) as GameObject == null) why = "its icon prefab didn't load";
                else if (rm == null) why = "no RoundManager";
                else if (rm.mapPropsContainer == null)
                {
                    rm.mapPropsContainer = GameObject.FindGameObjectWithTag("MapPropsContainer");   // as the game itself does
                    if (rm.mapPropsContainer == null) why = "no map to put it on";
                }
                if (why == null) return true;
                if (Fix.skipped++ < 5) Fix.Log.LogInfo($"Tool icon for {(grabbableObject?.itemProperties?.itemName ?? "an item")} skipped: {why}.");
                return false;
            }
            catch (Exception e) { Fix.Log.LogError($"Checking a tool icon went wrong; Monitor Label Continued's code runs as it is: {e}"); return true; }
        }

        /// <summary>Swallows any error from SpawnIcon, so the game's method that called it (through a postfix) finishes.</summary>
        static Exception SpawnFinalizer(Exception __exception)
        {
            if (__exception == null) return null;
            if (Fix.caught++ < 5) Fix.Log.LogWarning($"Monitor Label Continued's tool icon threw; caught so the game's code goes on: {__exception}");
            return null;
        }

        static MlcToolIcon Fix => (MlcToolIcon)Array.Find(All, f => f is MlcToolIcon);
    }
}
