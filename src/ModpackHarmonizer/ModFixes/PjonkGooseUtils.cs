using System;
using System.Linq;
using BepInEx.Bootstrap;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>PjonkGoose 2.0.1 (XuXiaolan; plugin PjonkGoose). Queue 5gf, the user's words (2026-12-06): "Yes please" (make it work
    /// on v81). Its host spawns a network helper (PjonkGooseEnemy.Plugin.UtilsPrefab, "PjonkGooseEnemyUtils", from
    /// StartOfRoundPatch.CreateNetworkManager) that it never registers as a network prefab, so a guest can't create it: "[Netcode] Failed
    /// to create object locally ... NetworkPrefab could not be found" when joining (hash 794407476, two-copy LAN run 2026-12-06), so
    /// what the goose sends through it (its scrap's scan values) never reached the guest. The fix: just before GameNetworkManager.Start (where the game and LethalLib
    /// fill the network prefab list) the helper is added to NetworkManager's prefab list, on host and guests alike, once.</summary>
    internal class PjonkGooseUtils : ModFix
    {
        internal override string Title => "PjonkGoose for guests";
        internal override string Id => "pjonkgooseutils";
        internal override string ModGuid => "PjonkGoose";
        internal override string ModName => "PjonkGoose";
        internal override string Description => "PjonkGoose's network helper is never registered, so a guest can't create it when joining (\"Failed to create object locally\") and misses what the goose sends through it. With this on, the helper is registered like any network prefab. Everyone needs the same setting.";
        internal override string MenuText => Fix.added ? "PjonkGoose's network helper registered: guests can create it when they join." : "PjonkGoose's network helper: waiting for the game to start its network.";

        bool added;

        protected override void Apply(Harmony harmony)
        {
            var start = AccessTools.Method(typeof(GameNetworkManager), "Start") ?? throw new MissingMethodException("GameNetworkManager", "Start");
            harmony.Patch(start, prefix: new HarmonyMethod(typeof(PjonkGooseUtils), nameof(Register)));
            Log.LogInfo("Patched GameNetworkManager.Start: PjonkGoose's network helper is registered as a network prefab there.");
        }

        static void Register()
        {
            try
            {
                var asm = Chainloader.PluginInfos[Fix.ModGuid].Instance?.GetType().Assembly;
                var plugin = asm?.GetType("PjonkGooseEnemy.Plugin") ?? asm?.GetTypes().FirstOrDefault(t => t.Name == "Plugin" && AccessTools.Field(t, "UtilsPrefab") != null);
                var prefab = plugin == null ? null : AccessTools.Field(plugin, "UtilsPrefab")?.GetValue(null) as GameObject;
                if (prefab == null || prefab.GetComponent<NetworkObject>() == null) { Fix.Log.LogWarning("PjonkGoose's network helper wasn't found (another version?): left as it is."); return; }
                var nm = NetworkManager.Singleton ?? UnityEngine.Object.FindObjectOfType<NetworkManager>();
                if (nm == null) { Fix.Log.LogWarning("No NetworkManager yet: PjonkGoose's network helper couldn't be registered."); return; }
                if (nm.NetworkConfig.Prefabs.Prefabs.Any(p => p.Prefab == prefab)) { Fix.added = true; Fix.Log.LogInfo("PjonkGoose's network helper is already registered (another mod did it): nothing to do."); return; }
                nm.AddNetworkPrefab(prefab);
                Fix.added = true;
                Fix.Log.LogInfo($"Registered PjonkGoose's network helper ({prefab.name}, hash {AccessTools.Field(typeof(NetworkObject), "GlobalObjectIdHash")?.GetValue(prefab.GetComponent<NetworkObject>())}) as a network prefab, so guests can create it.");
            }
            catch (Exception e) { Fix.Log.LogError($"Couldn't register PjonkGoose's network helper: {e}"); }
        }

        static PjonkGooseUtils Fix => (PjonkGooseUtils)Array.Find(All, f => f is PjonkGooseUtils);
    }
}
