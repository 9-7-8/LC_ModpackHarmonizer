using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Every weapon fits the weapon slot (queue item, the owner's words 2026-12-23: "not all the weapons we have in the game are
    /// going into the weapon slot, such as scrap weapons (ancient sword) or the researched ones (arc rifle). That should be a mod
    /// harmonizer patch").
    /// ReservedWeaponSlot 1.1.5 (FlipMods) decides what is a weapon by a fixed list of item names, made in its Awake: Shovel, Stop sign,
    /// Yield sign, Kitchen knife, Toy Hammer, Australium Shovel (melee), Shotgun, Zap gun, Rocket Launcher, Flaregun, Revolver (ranged),
    /// plus the names in its AdditionalMeleeWeaponsInSlot / AdditionalRangedWeaponsInSlot settings (empty in the pack). Anything else, such
    /// as UsualScrap's Antique Sword or Company R&amp;D's Arc Rifle and Breaching Hammer, goes into the normal slots.
    /// ReservedItemSlotCore 2.0.55 matches items by name only (<c>ReservedItemSlotData.reservedItemData</c>, keyed by the item's original
    /// itemName). The host copies every slot's names from <c>ReservedItemSlotData.allReservedItemSlotData</c> in its postfix on
    /// <c>PlayerControllerB.ConnectClientToPlayerObject</c> and sends them to every guest, who uses the host's list.
    /// The fix: a prefix on <c>ConnectClientToPlayerObject</c> (so before that copy) finds every weapon among the game's items and adds its
    /// name to ReservedWeaponSlot's own slot data through ReservedItemSlotCore's API (<c>AddItemToReservedItemSlot</c>), exactly as
    /// ReservedWeaponSlot adds the names from its settings. Nothing in either mod's checks is changed.
    /// What is a weapon, by what the item does: its script is the game's Shovel, ShotgunItem, KnifeItem or PatcherTool or a subclass (this
    /// takes in Company R&amp;D's Breaching Hammer, a shovel copy), or the item says it is one (<c>isDefensiveWeapon</c>), or a mod's item
    /// script hits things itself (its code, coroutines and lambdas included, calls <c>IHittable.Hit</c> or <c>EnemyAI.HitEnemy*</c>: the
    /// Antique Sword and other scrap weapons), or it is one of Company R&amp;D's battery guns (Arc Rifle, Turret SMG, Shrink Ray, Freeze
    /// Ray: its GearItem's gear has a Battery share, which only those guns have).
    /// Left out: two-handed items (ReservedItemSlotCore lets the grabbing player put them in a normal slot but the other games' copy of the
    /// grab does not check, so the slots would differ between games), grenades and other throwables (StunGrenadeItem and anything whose
    /// script is named like a throwable or grenade: one-use, and they would push the player's melee weapon out of the slot), items already
    /// in another reserved slot (flashlight, walkie, ammo), and any name in the Leave out setting.
    /// The belt slot (50) and the selected-slot cases are the same as for the shovel already in the list: ReservedItemSlotCore's own
    /// FirstEmptyItemSlot postfix puts the item in the weapon slot, else the game's choice stands. Pegasus saddlebags and
    /// ShipInventoryUpdated's chute take a held item through DiscardHeldObject / the chute fix's real slot, so they work as with a shovel.</summary>
    internal class WeaponSlotAll : ModFix
    {
        internal const string WeaponSlotGuid = "FlipMods.ReservedWeaponSlot";
        const string LeaveOutKey = "Leave out";
        internal override string Title => "Every weapon fits the weapon slot";
        internal override string Id => "weaponslotall";
        internal override string ModGuid => WeaponSlotGuid;
        internal override string ModName => "ReservedWeaponSlot";
        internal override string Description => "ReservedWeaponSlot only puts the weapons on its own list of names into the weapon slot (the shovel, signs, kitchen knife, shotgun, zap gun and a few more), so scrap weapons such as UsualScrap's Antique Sword and Company R&D's Arc Rifle, Turret SMG or Breaching Hammer went into the normal slots. With this on, the host finds every weapon in the game (items that hit or shoot) and adds it to the weapon slot when a game starts; guests get the host's list. Two-handed items, grenades and items already in another reserved slot are left out. Off: only ReservedWeaponSlot's own list.";
        internal override string MenuText => "Every weapon in the game (items that hit or shoot) goes into ReservedWeaponSlot's weapon slot, not only its own list."
            + (added.Count > 0 ? " Added: " + string.Join(", ", added) + "." : " The list is made when a game starts (by the host).");

        static readonly List<string> added = new List<string>();
        static ConfigEntry<string> leaveOut;
        static Type slotDataType, itemDataType;
        static FieldInfo meleeField, rangedField, allSlotsField;
        static MethodInfo addItem, containsItem;
        static ConstructorInfo newItemData;
        static readonly Dictionary<Type, bool> hits = new Dictionary<Type, bool>();
        static readonly HashSet<MethodBase> hitMethods = new HashSet<MethodBase>();
        static bool warned;

        protected override string[] BindMore(ConfigFile config, string section)
        {
            leaveOut = config.Bind(section, LeaveOutKey, "", "Item names (as the game shows them, comma-separated) that this part should never add to the weapon slot. Works from the next game start (hosting or rejoining).");
            return new[] { section + "/" + LeaveOutKey };
        }

        protected override void Apply(Harmony harmony)
        {
            var asm = Chainloader.PluginInfos[WeaponSlotGuid].Instance?.GetType().Assembly ?? throw new TypeLoadException("ReservedWeaponSlot's plugin isn't loaded");
            var plugin = asm.GetType("ReservedWeaponSlot.Plugin") ?? throw new TypeLoadException("ReservedWeaponSlot.Plugin wasn't found");
            meleeField = AccessTools.Field(plugin, "weaponSlotData") ?? throw new MissingFieldException("ReservedWeaponSlot.Plugin", "weaponSlotData");
            rangedField = AccessTools.Field(plugin, "rangedWeaponSlotData") ?? throw new MissingFieldException("ReservedWeaponSlot.Plugin", "rangedWeaponSlotData");
            slotDataType = ModType("ReservedItemSlotCore.Data.ReservedItemSlotData");
            itemDataType = ModType("ReservedItemSlotCore.Data.ReservedItemData");
            addItem = Method(slotDataType, "AddItemToReservedItemSlot", new[] { itemDataType });
            containsItem = Method(slotDataType, "ContainsItem", new[] { typeof(string) });
            allSlotsField = AccessTools.Field(slotDataType, "allReservedItemSlotData") ?? throw new MissingFieldException(slotDataType.FullName, "allReservedItemSlotData");
            newItemData = itemDataType.GetConstructors().FirstOrDefault(c => c.GetParameters().Length >= 1 && c.GetParameters()[0].ParameterType == typeof(string))
                ?? throw new MissingMethodException(itemDataType.FullName, ".ctor(string, ...)");
            foreach (var name in new[] { "HitEnemy", "HitEnemyOnLocalClient", "HitEnemyServerRpc", "HitEnemyClientRpc" })
                foreach (var m in typeof(EnemyAI).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Where(m => m.Name == name)) hitMethods.Add(m);
            var hit = typeof(IHittable).GetMethod(nameof(IHittable.Hit)) ?? throw new MissingMethodException("IHittable", "Hit");
            hitMethods.Add(hit);
            var connect = Method(typeof(PlayerControllerB), nameof(PlayerControllerB.ConnectClientToPlayerObject));
            harmony.Patch(connect, prefix: new HarmonyMethod(typeof(WeaponSlotAll), nameof(ConnectPrefix)) { priority = Priority.First });
            Log.LogInfo("Patched PlayerControllerB.ConnectClientToPlayerObject: the weapon slot gets every weapon when a game starts.");
        }

        static void ConnectPrefix(PlayerControllerB __instance)
        {
            try
            {
                if (Fix.Off != null) return;
                // the host's list is the one used (guests get it from the host); a guest's own copy changes nothing, but is harmless
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                AddWeapons();
            }
            catch (Exception e) { Fix.Log.LogError($"Couldn't add the weapons to the weapon slot (ReservedWeaponSlot's own list is used): {e}"); }
        }

        static void AddWeapons()
        {
            var melee = meleeField.GetValue(null);
            var ranged = rangedField.GetValue(null) ?? melee;
            if (melee == null) { if (!warned) { warned = true; Fix.Log.LogWarning("ReservedWeaponSlot made no weapon slot: nothing to add to."); } return; }
            var skip = new HashSet<string>((leaveOut?.Value ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0), StringComparer.OrdinalIgnoreCase);
            var slots = (allSlotsField.GetValue(null) as IDictionary)?.Values.Cast<object>().ToList() ?? new List<object>();
            var now = new List<string>();
            foreach (var item in AllItems())
            {
                var name = item.itemName;
                if (string.IsNullOrEmpty(name) || skip.Contains(name)) continue;
                if (slots.Any(s => (bool)containsItem.Invoke(s, new object[] { name }))) continue;   // the shovel, a flashlight, ammo...
                var g = item.spawnPrefab != null ? item.spawnPrefab.GetComponent<GrabbableObject>() : null;
                if (g == null) continue;
                var kind = Kind(item, g);
                if (kind == null) continue;
                if (item.twoHanded) { Remember(name, $"{name} is a weapon but two-handed: left in the normal slots (ReservedItemSlotCore would put it in different slots on different games)."); continue; }
                var slot = kind == "ranged" ? ranged : melee;
                var args = newItemData.GetParameters().Select((p, i) => i == 0 ? name : (p.HasDefaultValue && p.DefaultValue != null ? p.DefaultValue : (p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null))).ToArray();
                var data = newItemData.Invoke(args);
                if (addItem.Invoke(slot, new[] { data }) == null) continue;
                now.Add(name);
                if (!added.Contains(name)) added.Add(name);
            }
            if (now.Count > 0) Fix.Log.LogInfo($"Added {now.Count} weapon(s) to ReservedWeaponSlot's weapon slot: {string.Join(", ", now)}.");
        }

        static readonly HashSet<string> told = new HashSet<string>();
        static void Remember(string name, string line) { if (told.Add(name)) Fix.Log.LogInfo(line); }

        /// <summary>Every item the game knows: its items list, and the items of every network prefab (an item only a monster drops).</summary>
        static IEnumerable<Item> AllItems()
        {
            var seen = new HashSet<Item>();
            var list = StartOfRound.Instance?.allItemsList?.itemsList;
            if (list != null) foreach (var i in list) if (i != null && seen.Add(i)) yield return i;
            var prefabs = NetworkManager.Singleton?.NetworkConfig?.Prefabs?.Prefabs;
            if (prefabs == null) yield break;
            foreach (var p in prefabs.ToList())
            {
                var g = p?.Prefab != null ? p.Prefab.GetComponent<GrabbableObject>() : null;
                var i = g != null ? g.itemProperties : null;
                if (i != null && i.spawnPrefab == p.Prefab && seen.Add(i)) yield return i;
            }
        }

        /// <summary>"melee", "ranged", or null when it isn't a weapon (or is one that stays out).</summary>
        static string Kind(Item item, GrabbableObject g)
        {
            var t = g.GetType();
            if (g is StunGrenadeItem || Hierarchy(t).Any(x => x.Name.IndexOf("Throwable", StringComparison.OrdinalIgnoreCase) >= 0 || x.Name.IndexOf("Grenade", StringComparison.OrdinalIgnoreCase) >= 0)) return null;
            if (g is ShotgunItem || g is PatcherTool) return "ranged";
            if (g is Shovel || g is KnifeItem) return "melee";
            if (CrdGun(g)) return "ranged";
            if (item.isDefensiveWeapon) return "melee";
            if (Hits(t)) return Hierarchy(t).Any(x => x.Name.IndexOf("Gun", StringComparison.Ordinal) >= 0 || x.Name.IndexOf("Rifle", StringComparison.OrdinalIgnoreCase) >= 0 || x.Name.IndexOf("Launcher", StringComparison.OrdinalIgnoreCase) >= 0) ? "ranged" : "melee";
            return null;
        }

        static IEnumerable<Type> Hierarchy(Type t)
        {
            for (; t != null && t != typeof(GrabbableObject); t = t.BaseType) yield return t;
        }

        /// <summary>Company R&amp;D's battery guns: a CompanyRnD.GearItem whose gear (Catalog.Get(GearId)) has a Battery share.</summary>
        static bool CrdGun(GrabbableObject g)
        {
            var t = g.GetType();
            if (t.FullName != "CompanyRnD.GearItem") return false;
            try
            {
                var id = AccessTools.Field(t, "GearId")?.GetValue(g) as string;
                var get = AccessTools.Method(t.Assembly.GetType("CompanyRnD.Catalog"), "Get", new[] { typeof(string) });
                var def = id != null && get != null ? get.Invoke(null, new object[] { id }) : null;
                var battery = def != null ? AccessTools.Field(def.GetType(), "Battery")?.GetValue(def) : null;
                return battery is float b && b > 0f;
            }
            catch (Exception e) { Fix.Log.LogWarning($"Couldn't tell whether a Company R&D gear item is a gun: {e.Message}"); return false; }
        }

        /// <summary>Whether a mod's item script hits things itself: any method of it (or of its mod's base classes, coroutines and lambdas)
        /// calls IHittable.Hit or EnemyAI.HitEnemy*. The game's own classes are left to the rules above.</summary>
        static bool Hits(Type t)
        {
            if (hits.TryGetValue(t, out var known)) return known;
            bool found = false;
            var game = typeof(GrabbableObject).Assembly;
            foreach (var x in Hierarchy(t))
            {
                if (x.Assembly == game) break;
                if (Scan(x, 0)) { found = true; break; }
            }
            return hits[t] = found;
        }

        static bool Scan(Type t, int depth)
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (var m in t.GetMethods(all).Cast<MethodBase>().Concat(t.GetConstructors(all)))
            {
                try
                {
                    if (m.GetMethodBody() == null) continue;
                    foreach (var op in PatchProcessor.ReadMethodBody(m))
                        if ((op.Key == OpCodes.Call || op.Key == OpCodes.Callvirt) && op.Value is MethodInfo called && IsHit(called)) return true;
                }
                catch { /* a method that can't be read (a missing dependency): not counted */ }
            }
            if (depth < 2)
                foreach (var n in t.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                    if (Scan(n, depth + 1)) return true;
            return false;
        }

        static bool IsHit(MethodInfo m)
        {
            if (hitMethods.Contains(m)) return true;
            // a monster's own override, or a mod's own hittable (IHittable.Hit on a class)
            if (m.Name.StartsWith("HitEnemy", StringComparison.Ordinal) && typeof(EnemyAI).IsAssignableFrom(m.DeclaringType)) return true;
            return m.Name == nameof(IHittable.Hit) && m.DeclaringType != null && typeof(IHittable).IsAssignableFrom(m.DeclaringType);
        }

        static WeaponSlotAll Fix => (WeaponSlotAll)Array.Find(All, f => f is WeaponSlotAll);
    }
}
