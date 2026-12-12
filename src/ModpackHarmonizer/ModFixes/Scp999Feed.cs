using System;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>SCP-999's feeding prompt with items DawnLib doesn't know (found 2026-12-12, queue "Bugs to find": 3,046
    /// NullReferenceException in SCP999AI.SetFeedTrigger in one play night).
    /// SCP-999 2.4.0 (ProjectSCP) runs SetFeedTrigger in every Update, on every player's game, for every SCP-999 on the map. When the
    /// local player holds an item it asks DawnLib for the item's info (<c>ItemExtensions.GetDawnInfo(item)</c>) and reads its tags,
    /// without checking for null. DawnLib only gives info to the Item assets it registered when the game started (every item in
    /// StartOfRound.allItemsList with a spawn prefab). An Item made at run time has none: its DawnInfo is a non-serialized injected field,
    /// so <c>Object.Instantiate(item)</c> and <c>ScriptableObject.CreateInstance&lt;Item&gt;()</c> leave it null. The pack has many such
    /// items: Extermination Crew's monster bodies (one Item copy per kind of body), Cosmetics As Scrap, Company R&amp;D's weapons and tools.
    /// So while anyone holds one of them and an SCP-999 is spawned, that player's game throws every frame.
    /// The fix: a prefix on SetFeedTrigger. When the held item has no DawnLib info, the feed prompt is turned off (such an item can't be
    /// one of SCP-999's candies, which are named by DawnLib key or tag) and the original is skipped. Every other case runs SCP-999's own
    /// code. Each player's game does its own; nothing is sent.</summary>
    internal class Scp999Feed : ModFix
    {
        internal override string Title => "SCP-999: items DawnLib doesn't know";
        internal override string Id => "scp999feed";
        internal override string ModGuid => "ProjectSCP.SCP999";
        internal override string ModName => "SCP-999";
        internal override string Description => "SCP-999 (ProjectSCP) checks every moment whether the item in your hands is candy it can eat, by asking DawnLib about it. Items made while the game runs (Extermination Crew's monster bodies, Cosmetics As Scrap, Company R&D's weapons and tools...) are unknown to DawnLib, so while you hold one near a spawned SCP-999, your game throws an error every frame. With this on, such an item simply isn't candy (it can't be: SCP-999's candy list uses DawnLib's names). Off: as before.";
        internal override string MenuText => "SCP-999 no longer throws an error every frame while you hold an item DawnLib doesn't know (monster bodies, cosmetics as scrap, Company R&D gear): that item just isn't candy."
            + (used > 0 ? $" Used {used} time(s) this session." : "");

        static FieldInfo feedTrigger;
        static Func<Item, object> dawnInfo;
        static long used;
        static string seen;

        protected override void Apply(Harmony harmony)
        {
            var type = ModType("SCP999.SCP999AI");
            var set = Method(type, "SetFeedTrigger", Type.EmptyTypes);
            feedTrigger = AccessTools.DeclaredField(type, "feedTrigger") ?? throw new MissingFieldException(type.FullName, "feedTrigger");
            if (feedTrigger.FieldType != typeof(InteractTrigger)) throw new MissingFieldException(type.FullName, "InteractTrigger feedTrigger");
            var ext = ModType("Dawn.ItemExtensions");
            var get = Method(ext, "GetDawnInfo", new[] { typeof(Item) });
            if (get.ReturnType.IsValueType) throw new MissingMethodException(ext.FullName, "GetDawnInfo returning a class");
            dawnInfo = (Func<Item, object>)Delegate.CreateDelegate(typeof(Func<Item, object>), get);
            harmony.Patch(set, prefix: new HarmonyMethod(typeof(Scp999Feed), nameof(Prefix)) { priority = Priority.First });
            Log.LogInfo("Patched SCP999AI.SetFeedTrigger: an item DawnLib doesn't know isn't candy (no error every frame).");
        }

        static bool Prefix(object __instance)
        {
            try
            {
                var held = StartOfRound.Instance?.localPlayerController?.currentlyHeldObjectServer;
                if (held == null) return true;   // SCP-999's own code: nothing held, no prompt
                var item = held.itemProperties;
                if (item != null && dawnInfo(item) != null) return true;
                if (feedTrigger.GetValue(__instance) is InteractTrigger t && t != null) t.interactable = false;
                used++;
                var name = item != null ? item.itemName : held.name;
                if (seen == null || !seen.Contains("|" + name + "|"))
                {
                    seen = (seen ?? "|") + name + "|";
                    HarmonizerPlugin.Log.LogInfo($"SCP-999: \"{name}\" isn't known to DawnLib, so it isn't candy (SCP-999 would have thrown an error every frame).");
                }
                return false;
            }
            catch (Exception e)
            {
                HarmonizerPlugin.Log.LogWarning($"SCP-999: items DawnLib doesn't know: check failed, SCP-999's own code runs: {e.Message}");
                return true;
            }
        }
    }
}
