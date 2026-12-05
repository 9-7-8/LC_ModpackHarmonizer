using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Huntdown 1.6.5 (doggosuki): a hunt's reward is picked at random from the mission's reward pool, and each pool entry
    /// finds its game item once, at StartOfRound.Start, by the item asset's exact name ("Shovel (Item)"). An entry whose item isn't found
    /// that way keeps no item: Emergency Dice Updated 1.14.2's Sacrificer, Rusty and Surfaced dice are named "SacrificerItem", "RustyItem"
    /// and "surfaceddieitem" (Huntdown looks for "Sacrificer", "Rusty", "SurfacedDieItem"), and another mod may rename or replace an item; and when it's picked
    /// RoundManagerPatch.SpawnMissionReward throws a NullReferenceException before anything spawns. The mission isn't ended, so it tries
    /// again on the next frame with a new random pick: the reward is late, and if every entry of that pool is missing there is never
    /// a reward and the error repeats every frame (5d kill test, friends-pack/group-logs/5d-run4.log; queue 5l).
    /// The fix: a prefix on SpawnMissionReward that first looks each missing entry up again in the item list as it is now (the same name
    /// ignoring case, spaces, "(Clone)" and a trailing "Item"), and leaves out of the pool any that still aren't there (one warning naming them), so the
    /// pick is always a real item. If none of the pool is left, the reward is skipped with a warning (the mission still ends) instead
    /// of an error every frame.</summary>
    internal class HuntdownRewards : ModFix
    {
        internal override string Title => "Huntdown";
        internal override string Id => "huntdownrewards";
        internal override string ModGuid => "doggosuki.Huntdown";
        internal override string ModName => "Huntdown";
        internal override string Description => "Huntdown (doggosuki): a finished hunt's reward could be an item this game doesn't have (another mod renamed or replaced it), which threw an error instead of spawning it, so the reward came late or not at all. With this on, the reward is always picked from items that exist.";
        internal override string MenuText => "Huntdown: hunt rewards are always items this game has, so they always appear.";

        static FieldInfo currentMission;
        static PropertyInfo rewardPool, rewards, gameItem, id, name;
        static readonly HashSet<string> warned = new HashSet<string>();

        protected override void Apply(Harmony harmony)
        {
            var main = ModType("Huntdown.Huntdown");
            var mission = ModType("Huntdown.Mission");
            var pool = ModType("Huntdown.RewardPool");
            var stored = ModType("Huntdown.StoredItem");
            currentMission = AccessTools.Field(main, "_currentMission") ?? throw new MissingFieldException(main.FullName, "_currentMission");
            rewardPool = AccessTools.Property(mission, "RewardPool") ?? throw new MissingMemberException(mission.FullName, "RewardPool");
            rewards = AccessTools.Property(pool, "Rewards") ?? throw new MissingMemberException(pool.FullName, "Rewards");
            gameItem = AccessTools.Property(stored, "GameItem") ?? throw new MissingMemberException(stored.FullName, "GameItem");
            id = AccessTools.Property(stored, "ID") ?? throw new MissingMemberException(stored.FullName, "ID");
            name = AccessTools.Property(stored, "Name") ?? throw new MissingMemberException(stored.FullName, "Name");
            harmony.Patch(Method(ModType("Huntdown.Patches.RoundManagerPatch"), "SpawnMissionReward"), prefix: new HarmonyMethod(typeof(HuntdownRewards), nameof(Prefix)));
            Log.LogInfo("Patched Huntdown's RoundManagerPatch.SpawnMissionReward: rewards are picked only from items this game has.");
        }

        static HuntdownRewards Fix => (HuntdownRewards)Array.Find(All, f => f is HuntdownRewards);

        /// <summary>A name with case, spaces, "(Clone)" and a trailing "Item" left out: "SacrificerItem" and "Sacrificer" match,
        /// "surfaceddieitem" and "SurfacedDieItem" match.</summary>
        internal static string Key(string s)
        {
            s = (s ?? "").Replace("(Clone)", "").Replace(" ", "").ToLowerInvariant();
            return s.EndsWith("item") && s.Length > 4 ? s.Substring(0, s.Length - 4) : s;
        }

        /// <summary>The item list entry Huntdown means by this ID ("Shovel (Item)"): the exact name first (what Huntdown does), then
        /// the same name written differently by the item's mod: Emergency Dice Updated 1.14.2 names its assets "SacrificerItem",
        /// "RustyItem", "surfaceddieitem" where Huntdown 1.6.5 looks for "Sacrificer", "Rusty", "SurfacedDieItem".</summary>
        internal static Item Find(IList<Item> items, string itemId)
        {
            if (items == null || string.IsNullOrEmpty(itemId)) return null;
            foreach (var it in items) if (it != null && it.ToString() == itemId) return it;
            const string suffix = " (Item)";
            string want = Key(itemId.EndsWith(suffix) ? itemId.Substring(0, itemId.Length - suffix.Length) : itemId);
            if (want.Length == 0) return null;
            foreach (var it in items) if (it != null && Key(it.name) == want) return it;
            return null;
        }

        static bool Prefix()
        {
            try
            {
                var mission = currentMission.GetValue(null);
                if (mission == null) return true;
                var pool = rewardPool.GetValue(mission);
                if (pool == null || !(rewards.GetValue(pool) is IList list)) return true;
                var items = StartOfRound.Instance?.allItemsList?.itemsList;
                var missing = new List<string>();
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var entry = list[i];
                    if (entry == null) { list.RemoveAt(i); continue; }
                    if (gameItem.GetValue(entry) is Item have && have != null) continue;
                    var itemId = id.GetValue(entry) as string;
                    var found = Find(items, itemId);
                    if (found != null) { gameItem.SetValue(entry, found); name.SetValue(entry, found.itemName); if (warned.Add("found " + itemId)) Fix.Log.LogInfo($"Huntdown: reward \"{itemId}\" is this game's \"{found.name}\" ({found.itemName})"); continue; }
                    list.RemoveAt(i);
                    missing.Add(itemId);
                }
                var fresh = missing.Where(m => warned.Add(m)).ToList();
                if (fresh.Count > 0) Fix.Log.LogWarning($"Huntdown: {fresh.Count} reward item(s) aren't in this game's item list, so they're left out of the reward pool: {string.Join(", ", fresh)}");
                if (list.Count > 0) return true;
                Fix.Log.LogWarning("Huntdown: none of this mission's reward items are in this game, so there's no reward this time (the mission still ends)");
                return false;
            }
            catch (Exception e) { HarmonizerPlugin.Log.LogError($"Huntdown's reward check went wrong; it runs as before: {e}"); return true; }
        }
    }
}
