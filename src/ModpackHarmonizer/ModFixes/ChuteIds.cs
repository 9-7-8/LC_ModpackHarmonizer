using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using Unity.Collections;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>ShipInventoryUpdated 2.0.10. Queue "D35 night findings" (2026-12-23 play night, at the Company): "Tried to spawn '...',
    /// but no item could have been found for it": an item taken out of the ship inventory was lost.
    /// Code read (its source, Helpers.API/ItemIdentifier.cs): each stored entry keeps only an id, the SHA-256 of "modName/itemName" for an
    /// item LethalLib knows (its own list of LethalLib items, made once, the first time it is asked) or of the plain itemName for any other
    /// item, cut to 29 bytes. Taking an entry out looks the id up again in that LethalLib list and in StartOfRound.allItemsList. So an
    /// entry is lost whenever the item's id isn't the same when it comes out as when it went in: an item LethalLib's list didn't have yet
    /// when it went in (stored under its plain name, looked for under "modName/itemName"), or the other way round, or an item that isn't in
    /// allItemsList at all. ShipInventoryUpdated then logs the error and drops the entry (it is already off the list); the rest still come out.
    /// The lost id of that night is the hash of the plain name "Body": Crew Expendable's bodies (a LethalLib item named "Body") and
    /// players' own bodies have that name.
    /// The fix: a postfix on ItemIdentifier.GetItem. Only when ShipInventoryUpdated found nothing, it works the id out the same way for
    /// every item the game has loaded (allItemsList and every other Item, each under its plain name and, for LethalLib's items, under
    /// "modName/itemName") and gives back the one that matches, preferring an item that can be spawned and isn't a player's body. Each id
    /// is looked for once. Nothing changes for an entry ShipInventoryUpdated finds itself.</summary>
    internal class ChuteIds : ModFix
    {
        internal override string Title => "ShipInventory lost items";
        internal override string Id => "chuteids";
        internal override string ModGuid => ChuteSlot.ShipInventoryGuid;
        internal override string ModName => "ShipInventoryUpdated";
        internal override string Description => "ShipInventoryUpdated keeps each stored item as a code worked out from its name (and its mod, for LethalLib items). When the code worked out when the item came out wasn't the same as when it went in (a mod's item registered late, or an item that isn't in the game's item list), the item was lost: \"Tried to spawn ..., but no item could have been found for it\". With this on, such an item is found by working the code out every way ShipInventoryUpdated could have, so it comes out of the chute.";
        internal override string MenuText => "ShipInventoryUpdated: an item whose stored code no longer matches (a late-registered mod item, a body) is found by every way its code could have been made, instead of being lost."
            + (found > 0 ? $" Found {found} item(s) this session." : "") + (lost > 0 ? $" Still not found: {lost}." : "");

        static int found, lost;
        static readonly Dictionary<string, Item> known = new Dictionary<string, Item>();
        static readonly HashSet<string> tried = new HashSet<string>();
        static ManualLog log;

        protected override void Apply(Harmony harmony)
        {
            var ids = ModType("ShipInventoryUpdated.Helpers.API.ItemIdentifier");
            var get = AccessTools.DeclaredMethod(ids, "GetItem", new[] { typeof(string) }) ?? throw new MissingMethodException(ids.FullName, "GetItem(string)");
            if (get.ReturnType != typeof(Item)) throw new MissingMethodException(ids.FullName, "Item GetItem(string)");
            log = new ManualLog(Log);
            harmony.Patch(get, postfix: new HarmonyMethod(typeof(ChuteIds), nameof(GetItemPostfix)) { priority = Priority.Last });
            Log.LogInfo("Patched ShipInventoryUpdated's ItemIdentifier.GetItem: a stored item whose code no longer matches is found by its name.");
        }

        static void GetItemPostfix(string id, ref Item __result)
        {
            if (__result != null || string.IsNullOrEmpty(id) || Fix.Off != null) return;
            try
            {
                if (known.TryGetValue(id, out var k) && k != null) { __result = k; return; }
                if (tried.Contains(id)) return;
                tried.Add(id);
                var best = Search(id, out string how);
                if (best != null)
                {
                    known[id] = best;
                    __result = best;
                    found++;
                    log.Info($"A stored item ShipInventoryUpdated couldn't find is {best.itemName} (its code is the one for {how}): it comes out instead of being lost.");
                }
                else
                {
                    lost++;
                    log.Warn("A stored item matches no item in this game under any name (its mod may not be installed): ShipInventoryUpdated drops it, as before.");
                }
            }
            catch (Exception e)
            {
                Fix.Log.LogError($"Looking for a stored item went wrong, so the part is off (ShipInventoryUpdated works as before): {e}");
                Fix.Off = "It's OFF, because something went wrong (see the log). ShipInventoryUpdated works as before.";
            }
        }

        /// <summary>Every item the game has loaded whose id (plain name, or LethalLib's "modName/itemName") is this one; the best of them.</summary>
        static Item Search(string id, out string how)
        {
            how = null;
            var listed = StartOfRound.Instance?.allItemsList?.itemsList ?? new List<Item>();
            var all = new List<Item>(listed.Where(i => i != null));
            foreach (var i in Resources.FindObjectsOfTypeAll<Item>()) if (i != null && !all.Contains(i)) all.Add(i);
            var mods = LethalLibNames();
            var hits = new List<(Item item, string how)>();
            foreach (var i in all)
            {
                if (string.IsNullOrEmpty(i.itemName)) continue;
                if (Hash(i.itemName) == id) hits.Add((i, $"the name \"{i.itemName}\""));
                if (mods.TryGetValue(i, out var names))
                    foreach (var n in names) if (Hash(n) == id) hits.Add((i, $"\"{n}\""));
            }
            if (hits.Count == 0) return null;
            var pick = hits.OrderByDescending(h => Score(h.item, listed)).First();
            how = pick.how;
            return pick.item;
        }

        /// <summary>Can be spawned (a prefab, not a player's own body), then in the game's item list.</summary>
        static int Score(Item i, List<Item> listed)
        {
            int s = 0;
            if (i.spawnPrefab != null && i.spawnPrefab.GetComponent<RagdollGrabbableObject>() == null) s += 4;
            if (listed.Contains(i)) s += 2;
            return s;
        }

        /// <summary>LethalLib's "modName/itemName" for each of its items (scrap, shop and plain), found by name.</summary>
        static Dictionary<Item, List<string>> LethalLibNames()
        {
            var map = new Dictionary<Item, List<string>>();
            var items = TypeFinder.Find("LethalLib.Modules.Items");
            if (items == null) return map;
            foreach (var listName in new[] { "scrapItems", "shopItems", "plainItems" })
            {
                if (!(AccessTools.Field(items, listName)?.GetValue(null) is IEnumerable list)) continue;
                foreach (var entry in list)
                {
                    if (entry == null) continue;
                    var t = entry.GetType();
                    var item = AccessTools.Field(t, "item")?.GetValue(entry) as Item;
                    var mod = AccessTools.Field(t, "modName")?.GetValue(entry) as string;
                    if (item == null || item.itemName == null) continue;
                    if (!map.TryGetValue(item, out var names)) map[item] = names = new List<string>();
                    names.Add(mod + "/" + item.itemName);
                }
            }
            return map;
        }

        /// <summary>ShipInventoryUpdated's id for a name: SHA-256 of its bytes, read back as text, in a 32-byte fixed string.</summary>
        static string Hash(string name)
        {
            using var sha = SHA256.Create();
            string text = Encoding.Default.GetString(sha.ComputeHash(Encoding.Default.GetBytes(name)));
            return new FixedString32Bytes(text).ToString();
        }

        /// <summary>At most 20 lines of each kind a session.</summary>
        class ManualLog
        {
            readonly BepInEx.Logging.ManualLogSource src; int n;
            internal ManualLog(BepInEx.Logging.ManualLogSource src) { this.src = src; }
            internal void Info(string s) { if (n++ < 20) src.LogInfo(s); }
            internal void Warn(string s) { if (n++ < 20) src.LogWarning(s); }
        }

        static ChuteIds Fix => (ChuteIds)Array.Find(All, f => f is ChuteIds);
    }
}
