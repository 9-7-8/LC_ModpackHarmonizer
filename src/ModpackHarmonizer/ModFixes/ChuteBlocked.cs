using System;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>ShipInventoryUpdated 2.0.10 (LethalCompanyModding; 2.0.10 is still its newest release on 2026-12-06). Queue 5fc, the user's words
    /// (2026-12-06): "there should be an error info where the prompt would be saying the chute is blocked. The behavior we were seeing is
    /// 'look at chute, no prompt at all'", then "Something was blocking it, but it wasn't intersecting at all. So the MPH fix is the way to
    /// go." Code read (its source, Scripts/ChuteRetrieve.cs): FixedUpdate looks for anything on the Props layer in a box at the chute's
    /// tray (Physics.OverlapBoxNonAlloc into its one-slot _buffer) and, while there is something, moves the store trigger to the "Ignore
    /// Raycast" layer, so the player's look ray passes through it (the item in the tray can be grabbed) and the chute shows nothing at
    /// all. The box is bigger than the tray looks, so the blocker can be an item that doesn't seem to touch the chute.
    /// The fix changes nothing in the chute: it remembers which chute is blocked and by what (a postfix on ChuteRetrieve.FixedUpdate,
    /// reading _buffer), and when the local player looks at a blocked chute's trigger and the game found nothing else to show (a postfix
    /// on PlayerControllerB.SetHoverTipAndCurrentInteractTrigger: no trigger, empty tip), it shows the game's own crosshair tip
    /// "[Chute blocked: take out the Soccer ball]" (the stylebook's state form). Looking at the blocking item still shows "Grab : [E]".
    /// Each player's game does its own; nothing is sent.</summary>
    internal class ChuteBlocked : ModFix
    {
        internal override string Title => "ShipInventory chute blocked tip";
        internal override string Id => "chuteblocked";
        internal override string ModGuid => ChuteSlot.ShipInventoryGuid;
        internal override string ModName => "ShipInventoryUpdated";
        internal override string Description => "ShipInventoryUpdated's chute stops taking items while anything sits in its tray (an area bigger than the tray looks), and then shows no prompt at all, so it looks broken. With this on, looking at a blocked chute shows \"[Chute blocked: take out the ...]\" with the name of what's in the way. The chute itself works as before. Off: no prompt, as before.";
        internal override string MenuText => "ShipInventoryUpdated: a blocked chute shows \"[Chute blocked: take out the ...]\" naming what's in its tray, instead of no prompt at all.";

        static FieldInfo triggerField, bufferField;
        static int ignoreLayer = -1;
        /// <summary>Blocked chutes' store triggers, with the name of what blocks each.</summary>
        static readonly Dictionary<InteractTrigger, string> blocked = new Dictionary<InteractTrigger, string>();
        static int told;

        protected override void Apply(Harmony harmony)
        {
            var retrieve = ModType("ShipInventoryUpdated.Scripts.ChuteRetrieve");
            triggerField = AccessTools.DeclaredField(retrieve, "trigger") ?? throw new MissingFieldException(retrieve.FullName, "trigger");
            bufferField = AccessTools.DeclaredField(retrieve, "_buffer") ?? throw new MissingFieldException(retrieve.FullName, "_buffer");
            if (!typeof(InteractTrigger).IsAssignableFrom(triggerField.FieldType)) throw new MissingFieldException(retrieve.FullName, "InteractTrigger trigger");
            if (bufferField.FieldType != typeof(Collider[])) throw new MissingFieldException(retrieve.FullName, "Collider[] _buffer");
            var fixedUpdate = AccessTools.DeclaredMethod(retrieve, "FixedUpdate", Type.EmptyTypes) ?? throw new MissingMethodException(retrieve.FullName, "FixedUpdate");
            var hover = AccessTools.DeclaredMethod(typeof(PlayerControllerB), "SetHoverTipAndCurrentInteractTrigger", Type.EmptyTypes) ?? throw new MissingMethodException("PlayerControllerB", "SetHoverTipAndCurrentInteractTrigger");
            ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
            harmony.Patch(fixedUpdate, postfix: new HarmonyMethod(typeof(ChuteBlocked), nameof(FixedUpdatePostfix)));
            harmony.Patch(hover, postfix: new HarmonyMethod(typeof(ChuteBlocked), nameof(HoverPostfix)) { priority = Priority.Last });
            Log.LogInfo("Patched ShipInventoryUpdated's ChuteRetrieve.FixedUpdate and the crosshair tip: a blocked chute says what blocks it.");
        }

        static void FixedUpdatePostfix(object __instance)
        {
            try
            {
                if (Fix.Off != null || __instance == null) return;
                if (!(triggerField.GetValue(__instance) is InteractTrigger trigger) || trigger == null) return;
                if (trigger.gameObject.layer != ignoreLayer) { if (blocked.Count > 0) blocked.Remove(trigger); return; }
                var buffer = bufferField.GetValue(__instance) as Collider[];
                var c = buffer != null && buffer.Length > 0 ? buffer[0] : null;
                string name = NameOf(c);
                if (!blocked.TryGetValue(trigger, out var was) || was != name)
                {
                    blocked[trigger] = name;
                    if (told++ < 20) Fix.Log.LogInfo($"The chute's tray is blocked by {name}: the chute takes nothing until it's taken out.");
                }
            }
            catch (Exception e)
            {
                Fix.Log.LogError($"Checking the chute's tray went wrong, so the part is off (the chute works as before): {e}");
                Fix.Off = "It's OFF, because something went wrong (see the log). The chute works as before.";
                blocked.Clear();
            }
        }

        /// <summary>The blocker's name as players know it: the item's name, else its object's name without "(Clone)".</summary>
        static string NameOf(Collider c)
        {
            if (c == null) return "item";
            var item = c.GetComponentInParent<GrabbableObject>();
            var n = item != null ? item.itemProperties?.itemName : null;
            if (string.IsNullOrEmpty(n)) n = c.gameObject.name.Replace("(Clone)", "").Trim();
            return string.IsNullOrEmpty(n) ? "item" : n;
        }

        static void HoverPostfix(PlayerControllerB __instance)
        {
            try
            {
                if (blocked.Count == 0 || Fix.Off != null || __instance == null) return;
                if (__instance != GameNetworkManager.Instance?.localPlayerController || __instance.hoveringOverTrigger != null || __instance.cursorTip == null) return;
                if (!string.IsNullOrEmpty(__instance.cursorTip.text) || __instance.isGrabbingObjectAnimation || __instance.inSpecialMenu) return;
                var ray = __instance.interactRay;
                foreach (var pair in blocked)
                {
                    var trigger = pair.Key;
                    if (trigger == null || !trigger.isActiveAndEnabled || trigger.gameObject.layer != ignoreLayer) continue;
                    var col = trigger.GetComponent<Collider>();
                    if (col == null || !col.Raycast(ray, out var onChute, __instance.grabDistance)) continue;
                    // not through a wall: the first thing the game's own look ray meets must not be nearer than the chute
                    if (Physics.Raycast(ray, out var first, __instance.grabDistance, __instance.interactableObjectsMask) && first.distance < onChute.distance - 0.05f) continue;
                    __instance.cursorIcon.enabled = false;
                    __instance.cursorTip.text = $"[Chute blocked: take out the {pair.Value}]";
                    return;
                }
            }
            catch (Exception e) { Fix.Log.LogError($"Showing the blocked-chute tip went wrong (nothing else changes): {e}"); }
        }

        static ChuteBlocked Fix => (ChuteBlocked)Array.Find(All, f => f is ChuteBlocked);
    }
}
