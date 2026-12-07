using System;
using System.Linq;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>LethalLevelLoader 1.7.13 (IAmBatby; its newest release on 2026-12-06) with interiors or moons whose bundles carry their own
    /// copies of the game's traps. Queue 5ft (Friends Pack update D12, 2026-12-06): with Tomb, LiminalPools, Liminal House and the FNAF
    /// moon added, the host loaded into fog and HUD with no ship ("soumdmanager: True; False" every frame), every time.
    /// Code read and checked in game (local probe, D12 runs 5 to 8): an interior's IndoorMapHazards can point at its own copies of
    /// Landmine, SpikeRoofTrapHazard and TurretContainer (Tomb has all three). LethalLevelLoader registers them as network prefabs
    /// (AssetBundleLoader.NetworkRegisterDungeonContent, then LethalLevelLoaderNetworkManager.RegisterPrefabs at GameNetworkManager.Start;
    /// "duplicate GlobalObjectIdHash 0" warnings), and later its ContentRestorer swaps them for the game's own traps and destroys the copies
    /// (ContentRestorer.DestroyRestoredAssets, DestroyImmediate, from its StartOfRound.Awake prefix). The registrations stay, now pointing at
    /// destroyed objects. Any mod that walks the network prefab list then throws: Mirage's StartOfRound.Awake hook
    /// (Mirage.Hook.Config.syncConfig) calls GetComponent on each and gets a NullReferenceException, which ends StartOfRound.Awake for
    /// the hooks around it, so the local player is never set up.
    /// The fix: right after ContentRestorer.DestroyRestoredAssets (a postfix), every entry of NetworkManager.NetworkConfig.Prefabs whose
    /// prefab is gone is removed (NetworkPrefabs.Remove; it takes the entry off its lists, then throws reading the gone prefab's hash for
    /// its override maps, which is caught: the copies were registered with hash 0, so no real prefab's override is touched). Those copies are never spawned (the game's own traps are used instead), so nothing
    /// that worked is lost. Each player's game does its own; nothing is sent.</summary>
    internal class DeadNetworkPrefabs : ModFix
    {
        internal override string Title => "LethalLevelLoader restored traps";
        internal override string Id => "deadnetworkprefabs";
        internal override string ModGuid => "imabatby.lethallevelloader";
        internal override string ModName => "LethalLevelLoader";
        internal override string Description => "Some interiors and moons (Tomb, LiminalPools, Liminal House, the FNAF moon...) bring their own copies of the game's landmine, turret and spike trap. LethalLevelLoader registers those copies for multiplayer, then swaps them for the game's own traps and deletes the copies, but leaves them registered. Mods that read that list (Mirage) then fail when a save loads, and you load into fog with no ship. With this on, the deleted copies are taken off the list right after LethalLevelLoader deletes them. Off: as before (no ship with those mods).";
        internal override string MenuText => "LethalLevelLoader: trap copies it deletes are also taken off the network prefab list, so loading a save doesn't fail (no ship)." + (removed > 0 ? $" Took off {removed} this session." : "");

        static int removed;

        protected override void Apply(Harmony harmony)
        {
            var restorer = ModType("LethalLevelLoader.Tools.ContentRestorer");
            var destroy = AccessTools.DeclaredMethod(restorer, "DestroyRestoredAssets") ?? throw new MissingMethodException(restorer.FullName, "DestroyRestoredAssets");
            harmony.Patch(destroy, postfix: new HarmonyMethod(typeof(DeadNetworkPrefabs), nameof(AfterDestroy)));
            Log.LogInfo("Patched LethalLevelLoader's ContentRestorer.DestroyRestoredAssets: deleted copies leave the network prefab list.");
        }

        static void AfterDestroy()
        {
            try
            {
                if (Fix.Off != null) return;
                var prefabs = NetworkManager.Singleton?.NetworkConfig?.Prefabs;
                if (prefabs == null) return;
                foreach (var entry in prefabs.Prefabs.ToList())
                {
                    if (entry == null || entry.Override != NetworkPrefabOverride.None) continue;
                    GameObject go;
                    try { go = entry.Prefab; } catch { continue; }
                    if ((object)go == null || go) continue;   // only entries whose prefab was there and is now destroyed
                    // NetworkPrefabs.Remove takes the entry off its lists first, then reads its hash for the override maps, which throws
                    // for a destroyed prefab (InvalidOperationException "Prefab field is not set"); by then the entry is already off the list.
                    try { prefabs.Remove(entry); } catch (InvalidOperationException) { }
                    if (prefabs.Prefabs.Contains(entry)) { Fix.Log.LogWarning("A deleted prefab couldn't be taken off the network prefab list."); continue; }
                    removed++;
                    if (removed <= 10) Fix.Log.LogInfo("Took a deleted prefab off the network prefab list (a trap copy LethalLevelLoader swapped for the game's own).");
                }
            }
            catch (Exception e) { Fix.Log.LogError($"Taking deleted prefabs off the network prefab list went wrong (loading a save may fail, as without this part): {e}"); }
        }

        static DeadNetworkPrefabs Fix => All.OfType<DeadNetworkPrefabs>().First();
    }
}
