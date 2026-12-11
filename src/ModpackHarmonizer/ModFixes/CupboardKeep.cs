using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>SelfSortingStorage 1.5.3 (Zigzag), the Smart Cupboard. Queue 5ez, PRIORITY ONE (her words, 2026-12-06: "we may need to
    /// create a mod harmonizer patch to fix SSS and make it support keep scrap ... That will be priority one, if so"). Test 2026-12-11
    /// (friends-pack/test-logs/2026-12-11-5ez-wipe): on a team wipe, scrap on the ship floor was kept by KeepScrap and ShipInventory kept
    /// its items, but the Smart Cupboard forgot its stored scrap (1 -> 0) while the scrap object itself was still in the ship.
    /// Code read (decompiled 1.5.3): RoundManagerPatch.EndOfRoundCupboardEffects, its postfix on RoundManager.DespawnPropsAtEndOfRound,
    /// drops every stored scrap entry when everyone died (and every entry when despawnAllItems, the firing), whatever another mod kept;
    /// StartOfRoundPatch.ResetSmartCupboard (postfix on StartOfRound.ResetShip, the firing) clears the whole cupboard. Both skip only
    /// with its own "Prevent memory reset on death" setting.
    /// The fix: both methods are replaced (Harmony prefix returning false) by one rule: a stored entry whose item is on display in the
    /// cupboard stays exactly when that item is still there after the game and the other mods have despawned what they despawn. So the
    /// cupboard follows the team wipe and firing choice (KeepScrap and the others keep all, half or none; KeepFurniture keeps gear when
    /// fired). Entries with no item on display keep the mod's own rule. What stays is marked "kept through the round", as the mod does.</summary>
    internal class CupboardKeep : ModFix
    {
        internal override string Title => "Smart Cupboard keeps what's kept";
        internal override string Id => "cupboardkeep";
        internal override string ModGuid => SssGuid;
        internal const string SssGuid = "zigzag.SelfSortingStorage";
        internal override string ModName => "SelfSortingStorage";
        internal override string Description => "SelfSortingStorage's Smart Cupboard forgot every stored scrap item when the whole crew died, and everything when the crew was fired, even when another mod (KeepScrap and the others, or KeepFurniture when fired) kept that scrap or gear. With this on, the cupboard keeps exactly the stored items that were kept, and forgets the ones that were lost.";
        internal override string MenuText => "SelfSortingStorage: on a team wipe or when fired, the Smart Cupboard keeps the stored items your team wipe and firing choice keep, and forgets the ones that are lost."
            + (Fix.kept + Fix.dropped > 0 ? $" This session: {Fix.kept} kept, {Fix.dropped} forgotten." : "");

        static CupboardKeep Fix => (CupboardKeep)Array.Find(All, f => f is CupboardKeep);
        int kept, dropped;

        static Type cupT;
        static FieldInfo memInstance, itemList, size, placed;

        protected override void Apply(Harmony harmony)
        {
            var round = ModType("SelfSortingStorage.Utils.RoundManagerPatch");
            var start = ModType("SelfSortingStorage.Utils.StartOfRoundPatch");
            var mem = ModType("SelfSortingStorage.Cupboard.SmartMemory");
            cupT = ModType("SelfSortingStorage.Cupboard.SmartCupboard");
            memInstance = AccessTools.Field(mem, "Instance") ?? throw new MissingFieldException(mem.FullName, "Instance");
            itemList = AccessTools.Field(mem, "ItemList") ?? throw new MissingFieldException(mem.FullName, "ItemList");
            size = AccessTools.Field(mem, "Size") ?? throw new MissingFieldException(mem.FullName, "Size");
            placed = AccessTools.Field(cupT, "placedItems") ?? throw new MissingFieldException(cupT.FullName, "placedItems");
            var data = ModType("SelfSortingStorage.Cupboard.SmartMemory+Data");
            foreach (var f in new[] { "Id", "States", "Quantity" }) if (AccessTools.Field(data, f) == null) throw new MissingFieldException(data.FullName, f);
            var endOfRound = Method(round, "EndOfRoundCupboardEffects", new[] { typeof(bool) });
            var reset = Method(start, "ResetSmartCupboard", Type.EmptyTypes);
            harmony.Patch(endOfRound, prefix: new HarmonyMethod(typeof(CupboardKeep), nameof(EndOfRound)));
            harmony.Patch(reset, prefix: new HarmonyMethod(typeof(CupboardKeep), nameof(Reset)));
            Log.LogInfo("Patched SelfSortingStorage's RoundManagerPatch.EndOfRoundCupboardEffects and StartOfRoundPatch.ResetSmartCupboard: the Smart Cupboard keeps the stored items that are kept.");
        }

        static bool IsServer => RoundManager.Instance != null && RoundManager.Instance.IsServer && StartOfRound.Instance != null;

        /// <summary>Replaces EndOfRoundCupboardEffects(despawnAllItems).</summary>
        static bool EndOfRound(bool despawnAllItems)
        {
            try { Sort(despawnAllItems ? Rule.AllGoUnlessKept : Rule.ScrapGoesIfLost); }
            catch (Exception e) { Fix.Log.LogError($"Smart Cupboard at the end of the round: {e}"); return true; }   // the mod's own code then
            return false;
        }

        /// <summary>Replaces ResetSmartCupboard (the firing). The mod clears the whole cupboard; here only what wasn't kept.</summary>
        static bool Reset()
        {
            try { Sort(Rule.AllGoUnlessKept); }
            catch (Exception e) { Fix.Log.LogError($"Smart Cupboard when fired: {e}"); return true; }
            return false;
        }

        enum Rule { ScrapGoesIfLost, AllGoUnlessKept }

        static void Sort(Rule rule)
        {
            if (!IsServer) return;
            var mem = memInstance.GetValue(null);
            if (mem == null || (int)size.GetValue(mem) == 0) return;
            var cup = UnityEngine.Object.FindObjectOfType(cupT);
            if (cup == null) return;
            var shown = (IDictionary<int, GrabbableObject>)placed.GetValue(cup);
            bool wiped = StartOfRound.Instance.allPlayersDead;
            int slot = 0, keptNow = 0, droppedNow = 0;
            foreach (IList row in (IEnumerable)itemList.GetValue(mem))
            {
                foreach (var d in row)
                {
                    var t = d.GetType();
                    if ((string)t.GetField("Id").GetValue(d) != "INVALID")
                    {
                        bool onShow = shown.TryGetValue(slot, out var item);
                        bool there = onShow && item != null && item.NetworkObject != null && item.NetworkObject.IsSpawned;
                        bool goes = onShow
                            ? !there                                                  // follow what the game and the other mods did to it
                            : rule == Rule.AllGoUnlessKept;                           // nothing on display: the mod's own rule (no scrap there)
                        if (onShow && rule == Rule.ScrapGoesIfLost && !wiped) goes = false;   // a normal round end: the mod keeps everything
                        if (goes)
                        {
                            t.GetField("Id").SetValue(d, "INVALID");
                            size.SetValue(mem, (int)size.GetValue(mem) - 1);
                            shown.Remove(slot);
                            droppedNow++;
                        }
                        else
                        {
                            var states = (List<bool>)t.GetField("States").GetValue(d);
                            states.Clear();
                            states.AddRange(Enumerable.Repeat(true, (int)t.GetField("Quantity").GetValue(d)));
                            if (wiped || rule == Rule.AllGoUnlessKept) keptNow++;
                        }
                    }
                    slot++;
                }
            }
            if (wiped || rule == Rule.AllGoUnlessKept)
            {
                Fix.kept += keptNow; Fix.dropped += droppedNow;
                Fix.Log.LogInfo($"Smart Cupboard ({(rule == Rule.AllGoUnlessKept ? "fired" : "team wipe")}): kept {keptNow} stored item(s), forgot {droppedNow} that were lost.");
            }
        }
    }
}
