using System;
using System.Linq;
using System.Reflection;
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
    ///
    /// 0.1.35 (the owner's D23 play night, 2026-12-12: one guest kept getting "error while joining", host log "[Netcode] NetworkConfig
    /// mismatch"): the copies must not change the list Netcode compares when a player joins. Netcode 1.12's NetworkConfig.GetConfig hashes
    /// the keys of NetworkPrefabs.NetworkPrefabOverrideLinks (the GlobalObjectIdHash of every registered prefab), and NetworkPrefabs.Initialize
    /// rebuilds those keys from the registered prefabs at every StartHost and StartClient, dropping any whose prefab is gone. The first copy
    /// (the Landmine, hash 0; the other two are refused as duplicates of 0) is there at a game's first start, so key 0 is in the hash; once
    /// that game has loaded a lobby once (StartOfRound.Awake, where the copy is destroyed), every later start leaves key 0 out. So a host and
    /// a guest matched only if both had, or both hadn't, been in a lobby since launching the game: a guest who restarted after a crash could
    /// not join a host that had hosted before in the same game, and the other way round. Before 0.1.35 this part took the entry off the list
    /// (NetworkPrefabs.Remove); the game alone drops it too at the next start, so either way the key went.
    /// The fix now: right after ContentRestorer.DestroyRestoredAssets (a postfix), every entry of NetworkManager.NetworkConfig.Prefabs whose
    /// prefab is gone gets a stand-in instead: an inactive, hidden GameObject kept for the whole game, with only a NetworkObject carrying the
    /// same GlobalObjectIdHash as the key it was registered under. The entry stays where it was, so the key stays in every later start, and
    /// every game hashes the same list whether or not it has been in a lobby before. Mods that walk the list (Mirage) find a live object.
    /// The copies are never spawned (the game's own traps are used instead), so nothing that worked is lost. Each player's game does its own;
    /// nothing is sent.</summary>
    internal class DeadNetworkPrefabs : ModFix
    {
        internal override string Title => "LethalLevelLoader restored traps";
        internal override string Id => "deadnetworkprefabs";
        internal override string ModGuid => "imabatby.lethallevelloader";
        internal override string ModName => "LethalLevelLoader";
        internal override string Description => "Some interiors and moons (Tomb, LiminalPools, Liminal House, the FNAF moon...) bring their own copies of the game's landmine, turret and spike trap. LethalLevelLoader registers those copies for multiplayer, then swaps them for the game's own traps and deletes the copies, but leaves them registered. Mods that read that list (Mirage) then fail when a save loads, and you load into fog with no ship; and a player who restarted their game could get \"error while joining\" with a host who hadn't (or the other way round). With this on, each deleted copy is replaced on the list by an empty stand-in, so the list stays the same for everyone. Off: as before (no ship with those mods, and those joining errors).";
        internal override string MenuText => "LethalLevelLoader: trap copies it deletes get an empty stand-in on the network prefab list, so loading a save doesn't fail (no ship) and players who restarted their game can still join."
            + (replaced > 0 ? $" Replaced {replaced} this session." : "");

        static int replaced;
        static FieldInfo hashField;

        protected override void Apply(Harmony harmony)
        {
            hashField = AccessTools.Field(typeof(NetworkObject), "GlobalObjectIdHash") ?? throw new MissingFieldException("NetworkObject", "GlobalObjectIdHash");
            var restorer = ModType("LethalLevelLoader.Tools.ContentRestorer");
            var destroy = AccessTools.DeclaredMethod(restorer, "DestroyRestoredAssets") ?? throw new MissingMethodException(restorer.FullName, "DestroyRestoredAssets");
            harmony.Patch(destroy, postfix: new HarmonyMethod(typeof(DeadNetworkPrefabs), nameof(AfterDestroy)));
            Log.LogInfo("Patched LethalLevelLoader's ContentRestorer.DestroyRestoredAssets: deleted copies get a stand-in on the network prefab list.");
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
                    // the key it was registered under (its prefab's hash, which can't be read from the destroyed prefab any more)
                    var link = prefabs.NetworkPrefabOverrideLinks.FirstOrDefault(l => ReferenceEquals(l.Value, entry));
                    if (link.Value == null) { Fix.Log.LogWarning("A deleted prefab on the network prefab list isn't in its hash table; left as it is."); continue; }
                    entry.Prefab = StandIn(link.Key);
                    replaced++;
                    if (replaced <= 10) Fix.Log.LogInfo($"A deleted prefab on the network prefab list (a trap copy LethalLevelLoader swapped for the game's own) now has an empty stand-in, hash {link.Key}.");
                }
            }
            catch (Exception e) { Fix.Log.LogError($"Giving deleted prefabs a stand-in on the network prefab list went wrong (loading a save may fail, as without this part): {e}"); }
        }

        /// <summary>An inactive, hidden object that lives for the whole game, with a NetworkObject of the given hash and nothing else.</summary>
        static GameObject StandIn(uint hash)
        {
            var go = new GameObject("Modpack Harmonizer stand-in for a deleted trap copy");
            go.SetActive(false);
            go.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(go);
            var no = go.AddComponent<NetworkObject>();
            hashField.SetValue(no, hash);
            return go;
        }

        static DeadNetworkPrefabs Fix => All.OfType<DeadNetworkPrefabs>().First();
    }
}
