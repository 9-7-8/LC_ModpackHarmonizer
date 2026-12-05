using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Brutal Company Minus 0.13.22 (DrinkableWater, maintained) with Emergency Dice Updated and Moonswept (queue 5ag, 2026-12-05):
    /// some of its events find other mods' items and enemies by their asset names (Assets.GetItem / Assets.GetEnemy, looked up in its
    /// Assets.ItemList / EnemyList, which hold every loaded Item and EnemyType by name), and those mods have since renamed them. In the
    /// friends pack's log: "GetItem(MysteryDiceItem) failed", Sacrificer, Rusty (Emergency Dice Updated 1.14.2: its LoadAsset names are
    /// "Emergency Dice Script", "SacrificerItem", "RustyItem"), "GetEnemy(Cleaner) failed", WalkerTurret (Moonswept 1.4.0 / TestAccountCore:
    /// "EnemyCleaningDrone", "EnemyMovingTurret"). A failed lookup returns a blank Item or EnemyType with no prefab, so the Bad Dice event
    /// turns scrap into blank items and the Cleaners / Moving Turrets events have a blank enemy. Its "No turrets" event also calls
    /// Manager.RemoveSpawn("WalkerTurret"), which matches no enemy, so the moving turrets stay.
    /// The fix: prefixes on Assets.GetItem(string), Assets.GetEnemy(string) and Manager.RemoveSpawn(string) that swap an old name for the
    /// current one, only when the old name isn't in Brutal Company Minus' list and the current one is. Anything else runs as before.</summary>
    internal class BrutalNames : ModFix
    {
        internal override string Title => "Brutal Company Minus names";
        internal override string Id => "bcmnames";
        internal override string ModGuid => "Drinkable.BrutalCompanyMinus";
        internal override string ModName => "Brutal Company Minus";
        internal override string Description => "Brutal Company Minus (DrinkableWater): a few of its events look for Emergency Dice Updated's dice and Moonswept's Cleaning Drone and Moving Turret by old names, don't find them, and log \"GetItem(...) failed\" / \"GetEnemy(...) failed\". Then its Bad Dice event makes blank scrap, its Cleaners and Moving Turrets events have no monster, and its No turrets event leaves the moving turrets in. With this on, those names point to the mods' current ones.";
        internal override string MenuText => "Brutal Company Minus: its events find Emergency Dice Updated's dice and Moonswept's Cleaning Drone and Moving Turret under their current names.";

        /// <summary>Old name (what Brutal Company Minus asks for) to the current asset name.</summary>
        internal static readonly Dictionary<string, string> Items = new Dictionary<string, string>
        {
            { "MysteryDiceItem", "Emergency Dice Script" }, { "Sacrificer", "SacrificerItem" }, { "Rusty", "RustyItem" },
        };
        internal static readonly Dictionary<string, string> Enemies = new Dictionary<string, string>
        {
            { "Cleaner", "EnemyCleaningDrone" }, { "WalkerTurret", "EnemyMovingTurret" },
        };

        static FieldInfo itemList, enemyList;
        static readonly HashSet<string> told = new HashSet<string>();

        protected override void Apply(Harmony harmony)
        {
            var assets = ModType("BrutalCompanyMinus.Assets");
            var manager = ModType("BrutalCompanyMinus.Minus.Manager");
            itemList = AccessTools.Field(assets, "ItemList") ?? throw new MissingFieldException(assets.FullName, "ItemList");
            enemyList = AccessTools.Field(assets, "EnemyList") ?? throw new MissingFieldException(assets.FullName, "EnemyList");
            var s = new[] { typeof(string) };
            harmony.Patch(Method(assets, "GetItem", s), prefix: new HarmonyMethod(typeof(BrutalNames), nameof(ItemPrefix)));
            harmony.Patch(Method(assets, "GetEnemy", s), prefix: new HarmonyMethod(typeof(BrutalNames), nameof(EnemyPrefix)));
            harmony.Patch(Method(manager, "RemoveSpawn", s), prefix: new HarmonyMethod(typeof(BrutalNames), nameof(EnemyPrefix)));
            Log.LogInfo("Patched Brutal Company Minus' Assets.GetItem, Assets.GetEnemy and Manager.RemoveSpawn: old item and enemy names point to the current ones.");
        }

        static BrutalNames Fix => (BrutalNames)Array.Find(All, f => f is BrutalNames);

        /// <summary>The name to use: the current one when the old one isn't in the list and the current one is; else the name as given.</summary>
        internal static string Resolve(string name, IDictionary list, Dictionary<string, string> map)
        {
            if (name == null || list == null || list.Contains(name) || !map.TryGetValue(name, out var now) || !list.Contains(now)) return name;
            return now;
        }

        static void Swap(ref string name, FieldInfo field, Dictionary<string, string> map)
        {
            try
            {
                string now = Resolve(name, field.GetValue(null) as IDictionary, map);
                if (now == name) return;
                if (told.Add(name)) Fix.Log.LogInfo($"Brutal Company Minus asked for \"{name}\"; using \"{now}\", its current name.");
                name = now;
            }
            catch (Exception e) { HarmonizerPlugin.Log.LogError($"Brutal Company Minus' name lookup check went wrong; it runs as before: {e}"); }
        }

        static void ItemPrefix(ref string name) => Swap(ref name, itemList, Items);
        static void EnemyPrefix(ref string name) => Swap(ref name, enemyList, Enemies);
    }
}
