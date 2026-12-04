using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.Tokucade
{
    /// <summary>The fix. A prefix on GrabbableObject.SetScrapValue (where the game looks for the item's scan node; it runs on the host
    /// and every guest, for new scrap and for scrap loaded from a save) gives a spawned Tokucade item that has none a "ScanNode" child,
    /// copied from a sibling Tokucade item's scan node (layer, collider, ranges, line of sight), with the item's own name as header,
    /// "Value: " as subtext and scrap type (2), as the game's own scrap has. The game's SetScrapValue then fills in the value as usual.
    /// Which items are Tokucade's comes from LethalLevelLoader's PatchedContent.ExtendedItems (mod name "tokucade_scrap"), found by
    /// name, on the first SetScrapValue after the content is loaded. Prefabs are not changed; only spawned items get the node.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static string Done;

        static HashSet<Item> missing;
        static ScanNodeProperties template;
        static int given;
        static bool toldNone;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var target = AccessTools.Method(typeof(GrabbableObject), nameof(GrabbableObject.SetScrapValue), new[] { typeof(int) })
                    ?? throw new MissingMethodException("GrabbableObject.SetScrapValue(int)");
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(Safety), nameof(Prefix)));
                Plugin.Log.LogInfo("Patched GrabbableObject.SetScrapValue: Tokucade items with no scan node get one.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The Tokucade Scrap part couldn't be set up, so it's off. Tokucade Scrap works as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). Tokucade Scrap works as before.";
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static void Prefix(GrabbableObject __instance)
        {
            try
            {
                var item = __instance.itemProperties;
                if (item == null) return;
                if (missing == null && !Find()) return;
                if (!missing.Contains(item) || __instance.GetComponentInChildren<ScanNodeProperties>() != null) return;
                Give(__instance.gameObject, item);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Giving a Tokucade item its scan node went wrong, so this part is off now: {e}");
                Off = "It's OFF, because it went wrong (see the log). Tokucade Scrap works as before.";
                missing = new HashSet<Item>();
            }
        }

        /// <summary>Tokucade's items with no scan node, and a scan node of theirs to copy. False while LethalLevelLoader hasn't loaded them yet.</summary>
        static bool Find()
        {
            var extended = AccessTools.Property(AccessTools.TypeByName("LethalLevelLoader.PatchedContent"), "ExtendedItems")?.GetValue(null) as IEnumerable;
            if (extended == null) throw new MissingMemberException("LethalLevelLoader.PatchedContent.ExtendedItems");
            var found = new HashSet<Item>();
            var names = new List<string>();
            var seen = new HashSet<string>();
            bool any = false;
            foreach (var content in extended)
            {
                var t = Traverse.Create(content);
                // the ExtendedMod asset is named tokucade_scrap; its ModName may be spelled differently ("Tokucade Scrap"), so either counts
                var mod = t.Property("ExtendedMod").GetValue() as UnityEngine.Object;
                seen.Add((mod != null ? mod.name : "?") + "/" + (t.Property("ModName").GetValue() as string));
                if (!IsTokucade(t.Property("ModName").GetValue() as string) && !IsTokucade(mod != null ? mod.name : null)) continue;
                any = true;
                if (!(t.Property("Item").GetValue() is Item item) || item.spawnPrefab == null) continue;
                var node = item.spawnPrefab.GetComponentInChildren<ScanNodeProperties>(true);
                if (node == null) { found.Add(item); names.Add(item.itemName); }
                else if (template == null && node.GetComponent<Collider>() != null) template = node;
            }
            if (!any)
            {
                // not loaded yet (LethalLevelLoader loads bundles in the background): look again next time
                if (!toldNone) { toldNone = true; Plugin.Log.LogInfo($"No Tokucade items in LethalLevelLoader's list yet ({seen.Count} items there, from: {string.Join(", ", seen)}); looking again at the next scrap."); }
                return false;
            }
            missing = found;
            if (found.Count == 0) { Done = "Every Tokucade item has its scan node. Nothing to fix."; Plugin.Log.LogInfo(Done); }
            else if (template == null) { Off = "No Tokucade item has a scan node to copy, so nothing was changed."; Plugin.Log.LogWarning(Off); missing = new HashSet<Item>(); }
            else { Done = $"These Tokucade items have no scan node, so they get one when they spawn: {string.Join(", ", names)}."; Plugin.Log.LogInfo(Done); }
            return true;
        }

        static bool IsTokucade(string name) =>
            name != null && string.Equals(name.Replace(" ", "").Replace("_", "").Replace("-", ""), Plugin.ModName.Replace("_", ""), StringComparison.OrdinalIgnoreCase);

        static void Give(GameObject go, Item item)
        {
            var node = new GameObject("ScanNode");
            node.layer = template.gameObject.layer;
            node.transform.SetParent(go.transform, false);
            var from = template.GetComponent<Collider>();
            if (from is BoxCollider box) { var c = node.AddComponent<BoxCollider>(); c.size = box.size; c.center = box.center; c.isTrigger = box.isTrigger; }
            else if (from is SphereCollider sphere) { var c = node.AddComponent<SphereCollider>(); c.radius = sphere.radius; c.center = sphere.center; c.isTrigger = sphere.isTrigger; }
            else { var c = node.AddComponent<BoxCollider>(); c.isTrigger = true; }
            var scan = node.AddComponent<ScanNodeProperties>();
            scan.maxRange = template.maxRange;
            scan.minRange = template.minRange;
            scan.requiresLineOfSight = template.requiresLineOfSight;
            scan.creatureScanID = -1;
            scan.nodeType = 2;
            scan.headerText = item.itemName;
            scan.subText = "Value: ";
            if (given++ == 0) Plugin.Log.LogInfo($"Gave {go.name} a scan node (Tokucade Scrap shipped it without one).");
        }
    }
}
