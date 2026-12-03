using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ModpackHarmonizer.Suits
{
    /// <summary>The suit IDs More Suits hands out: the stretch of StartOfRound.unlockablesList it appends (its suits, then copies
    /// of the plain suit up to its Max Suits). Each time the ship loads, the stretch is put back the way More Suits made it, the
    /// host's chosen order is applied to the free suits in it, and a guest then rearranges it to match the host's names. The
    /// game's own unlockables before it, and other mods' after it (Suit Tailor's), never move, and the stretch keeps its length,
    /// so no other ID changes.</summary>
    internal static class Ids
    {
        const int Padding = 753;   // More Suits' unlockableType for its filler copies

        /// <summary>The stretch: [Start, End). -1 until More Suits has added its suits.</summary>
        internal static int Start = -1, End = -1;
        /// <summary>The stretch as More Suits made it.</summary>
        static List<UnlockableItem> original;
        static int countBefore;

        /// <summary>What the last match with the host's IDs did, for the terminal menu (null if none happened).</summary>
        internal static string LastMatch;
        internal static readonly List<string> Missing = new List<string>(), Extra = new List<string>();

        static List<UnlockableItem> List => StartOfRound.Instance?.unlockablesList?.unlockables;

        internal static void BeforeMoreSuits()
        {
            Packs.ScanOnce();
            if (original == null && List != null) countBefore = List.Count;
        }

        internal static void AfterMoreSuits() => Safety.Try("ordering the suits", () =>
        {
            var list = List;
            if (list == null) return;
            if (original == null)
            {
                if (list.Count <= countBefore) { Plugin.Log.LogWarning("More Suits added no suits."); return; }
                Start = countBefore; End = list.Count;
                original = list.GetRange(Start, End - Start);
                Plugin.Log.LogInfo($"More Suits' suits have IDs {Start} to {End - 1} ({original.Count(Real)} suits, {original.Count(i => !Real(i))} spare)");
            }
            if (list.Count < End) { Plugin.Log.LogWarning("The unlockables list is shorter than when More Suits added its suits; leaving it alone."); return; }
            // back to how More Suits made it (a guest's earlier match with another host is undone), then the chosen order
            for (int i = 0; i < original.Count; i++) list[Start + i] = original[i];
            LastMatch = null; Missing.Clear(); Extra.Clear();
            ApplyOrder(list);
            FixShopIds(list);
        });

        static bool Real(UnlockableItem u) => u != null && u.unlockableType != Padding;
        static bool Free(UnlockableItem u) => Real(u) && u.alreadyUnlocked && u.shopSelectionNode == null;

        /// <summary>The free suits swap places among the free suits' own IDs; shop suits and spares stay where they are.</summary>
        static void ApplyOrder(List<UnlockableItem> list)
        {
            var slots = Enumerable.Range(Start, End - Start).Where(i => Free(list[i])).ToList();
            var chosen = Packs.Chosen;
            int Rank(UnlockableItem u) { int r = chosen.FindIndex(p => string.Equals(p, Packs.Of(u.unlockableName), StringComparison.OrdinalIgnoreCase)); return r < 0 ? chosen.Count : r; }
            var items = slots.Select(i => list[i]).ToList();
            var sorted = items.Select((u, n) => (u, n))
                .OrderBy(x => Rank(x.u))
                .ThenBy(x => Settings.Order.Value == RackOrder.Name ? x.u.unlockableName : "", StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.n)
                .Select(x => x.u).ToList();
            for (int k = 0; k < slots.Count; k++) list[slots[k]] = sorted[k];
            if (chosen.Count > 0 || Settings.Order.Value != RackOrder.LoadOrder)
                Plugin.Log.LogInfo($"Rack order: {Settings.Order.Value}" + (chosen.Count > 0 ? $", packs first: {string.Join(", ", chosen)}" : "") + $" ({slots.Count} free suits)");
        }

        /// <summary>More Suits writes a shop suit's ID into its terminal buy and confirm pages; keep them pointing at where it is now.</summary>
        static void FixShopIds(List<UnlockableItem> list)
        {
            for (int i = Start; i < End; i++)
            {
                var node = list[i]?.shopSelectionNode;
                if (node == null) continue;
                node.shipUnlockableID = i;
                if (node.terminalOptions != null)
                    foreach (var o in node.terminalOptions)
                        if (o?.result != null && o.result.buyUnlockable) o.result.shipUnlockableID = i;
            }
        }

        /// <summary>The host's names for the stretch (null for spares), sent to guests.</summary>
        internal static List<string> HostNames()
        {
            var list = List;
            if (list == null || Start < 0) return null;
            return Enumerable.Range(Start, End - Start).Select(i => Real(list[i]) ? list[i].unlockableName : null).ToList();
        }

        /// <summary>Guest: puts each suit at the ID the host has it at. A suit the host has and this player doesn't becomes a copy
        /// of the plain suit with the host's name; suits only this player has are left off, since the host never hangs them.</summary>
        internal static void MatchHost(int hostStart, List<string> host)
        {
            var list = List;
            if (list == null || Start < 0 || host == null) return;
            if (hostStart != Start || host.Count != End - Start)
            {
                LastMatch = $"Not matched: the host's More Suits IDs start at {hostStart} and number {host.Count}; here they start at {Start} and number {End - Start}. Different game content or More Suits' Max Suits differs. Everyone should have the same mods and More Suits settings.";
                Plugin.Log.LogWarning(LastMatch);
                return;
            }
            var mine = Enumerable.Range(Start, End - Start).Select(i => list[i]).ToList();
            var spare = mine.FirstOrDefault(u => !Real(u)) ?? original.FirstOrDefault(u => !Real(u));
            var unused = mine.Where(Real).ToList();
            var result = new UnlockableItem[host.Count];
            Missing.Clear(); Extra.Clear();
            int moved = 0;
            for (int k = 0; k < host.Count; k++)
            {
                if (host[k] == null) continue;
                var match = unused.FirstOrDefault(u => string.Equals(u.unlockableName, host[k], StringComparison.OrdinalIgnoreCase));
                if (match != null) { unused.Remove(match); result[k] = match; if (!ReferenceEquals(match, mine[k])) moved++; }
                else
                {
                    Missing.Add(host[k]);
                    var stand = JsonUtility.FromJson<UnlockableItem>(JsonUtility.ToJson(spare ?? mine[k]));
                    stand.unlockableName = host[k];
                    stand.unlockableType = 0;
                    stand.shopSelectionNode = null;
                    result[k] = stand;
                }
            }
            Extra.AddRange(unused.Select(u => u.unlockableName));
            for (int k = 0; k < host.Count; k++) if (result[k] == null) result[k] = spare ?? mine[k];
            for (int k = 0; k < host.Count; k++) list[Start + k] = result[k];
            FixShopIds(list);
            LastMatch = $"Matched the host's suit IDs: {host.Count(h => h != null) - Missing.Count} suits, {moved} of them moved."
                + (Missing.Count > 0 ? $" {Missing.Count} the host has and you don't (shown as the plain suit): {string.Join(", ", Missing.Take(8))}{(Missing.Count > 8 ? "..." : "")}." : "")
                + (Extra.Count > 0 ? $" {Extra.Count} only you have, not on the host's rack: {string.Join(", ", Extra.Take(8))}{(Extra.Count > 8 ? "..." : "")}." : "");
            Plugin.Log.LogInfo(LastMatch);
            RefreshWearers();
        }

        /// <summary>Players already wearing a suit are redrawn with the suit now at their ID.</summary>
        static void RefreshWearers()
        {
            var sor = StartOfRound.Instance;
            if (sor?.allPlayerScripts == null) return;
            foreach (var p in sor.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled) continue;
                int id = p.currentSuitID;
                if (id < Start || id >= End) continue;
                Safety.Try("redrawing a player's suit", () => UnlockableSuit.SwitchSuitForPlayer(p, id, false));
            }
        }
    }
}
