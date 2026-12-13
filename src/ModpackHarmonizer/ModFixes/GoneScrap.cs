using System;
using System.Collections.Generic;
using HarmonyLib;
using Unity.Netcode;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Scrap already gone when its value is sent (queue 30, 2026-12-13). Mods that spawn scrap send its value to every
    /// game with the game's RoundManager.SyncScrapValuesClientRpc(references, values); when one of those items is despawned before
    /// that runs (three SCP-323 copies from Heavy Item SCPs, ids 430-432), the game logs "Failed to get networkobject reference
    /// for scrap" for each, on the host and on every guest. Harmless, but red errors in every log.
    /// The fix: a prefix on that method takes out the items that aren't spawned any more (no NetworkObject, or one that isn't
    /// spawned) along with their values, before the host sends and before each game sets them; the rest goes through unchanged.
    /// Each skipped item is logged once, at debug level. Nothing else is sent or changed.</summary>
    internal class GoneScrap : ModFix
    {
        internal override string Title => "Scrap gone before its value is sent";
        internal override string Id => "gonescrap";
        internal override string ModGuid => null;
        internal override string ModName => "the game's scrap value sync";
        internal override string Description => "When a mod spawns scrap that is removed again before its value reaches everyone (Heavy Item SCPs' SCP-323 copies), the game logs \"Failed to get networkobject reference for scrap\" for each. With this on, items that are already gone are left out of that value sync, and nothing is logged as an error. Off: as before.";
        internal override string MenuText => "Scrap that is gone before its value is sent is left out of the game's value sync (no \"Failed to get networkobject reference\" errors)."
            + (Fix.skipped > 0 ? $" Left out {Fix.skipped} this session." : "");

        long skipped;
        static readonly HashSet<ulong> told = new HashSet<ulong>();

        protected override void Apply(Harmony harmony)
        {
            var sync = AccessTools.DeclaredMethod(typeof(RoundManager), "SyncScrapValuesClientRpc", new[] { typeof(NetworkObjectReference[]), typeof(int[]) })
                ?? throw new MissingMethodException("RoundManager", "SyncScrapValuesClientRpc(NetworkObjectReference[], int[])");
            harmony.Patch(sync, prefix: new HarmonyMethod(typeof(GoneScrap), nameof(SyncPrefix)));
            Log.LogInfo("Patched RoundManager.SyncScrapValuesClientRpc: scrap that is already gone is left out of the value sync.");
        }

        static void SyncPrefix(ref NetworkObjectReference[] spawnedScrap, ref int[] allScrapValue)
        {
            try
            {
                if (Fix.Off != null || spawnedScrap == null || allScrapValue == null || spawnedScrap.Length == 0) return;
                List<NetworkObjectReference> refs = null; List<int> values = null;
                for (int i = 0; i < spawnedScrap.Length; i++)
                {
                    bool here = spawnedScrap[i].TryGet(out var no) && no != null && no.IsSpawned;
                    if (!here && refs == null)
                    {
                        refs = new List<NetworkObjectReference>(); values = new List<int>();
                        for (int k = 0; k < i; k++) { refs.Add(spawnedScrap[k]); values.Add(k < allScrapValue.Length ? allScrapValue[k] : 0); }
                    }
                    if (!here)
                    {
                        Fix.skipped++;
                        if (told.Add(spawnedScrap[i].NetworkObjectId) && told.Count < 500)
                            Fix.Log.LogDebug($"Scrap value sync: item {spawnedScrap[i].NetworkObjectId} is already gone; left out");
                        continue;
                    }
                    if (refs != null) { refs.Add(spawnedScrap[i]); values.Add(i < allScrapValue.Length ? allScrapValue[i] : 0); }
                }
                if (refs == null) return;
                spawnedScrap = refs.ToArray(); allScrapValue = values.ToArray();
            }
            catch (Exception e) { Fix.Log.LogError($"Checking the scrap value sync went wrong; the game's code runs as before: {e}"); }
        }

        static GoneScrap Fix => (GoneScrap)Array.Find(All, f => f is GoneScrap);
    }
}
