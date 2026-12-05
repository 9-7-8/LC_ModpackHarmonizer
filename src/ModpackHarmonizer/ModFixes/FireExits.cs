using System;
using System.Reflection;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Fairer Fire Exits 2.0.2 (MikuOreo, plugin OreoM.FairerFireExits): its GameNetworkManager.Disconnect prefix calls
    /// FFENetworkManager.DespawnNetworkHandler, which reads NetworkManager.Singleton.IsServer. When the game is closed while hosting,
    /// Disconnect runs from GameNetworkManager.OnApplicationQuit after Netcode's NetworkManager is already gone, so that is a
    /// NullReferenceException ("Error while disconnecting", friends pack test 2026-12-05, queue 5cd; her answer: "Harmonizer patch").
    /// The game catches it, so it's only an error in the log. The fix: a prefix on DespawnNetworkHandler that skips it when there's
    /// no NetworkManager or no handler to despawn (nothing is spawned then); otherwise it runs as before.</summary>
    internal class FireExits : ModFix
    {
        internal override string Title => "Fairer Fire Exits";
        internal override string Id => "fairerfireexits";
        internal override string ModGuid => "OreoM.FairerFireExits";
        internal override string ModName => "Fairer Fire Exits";
        internal override string Description => "Fairer Fire Exits (MikuOreo): closing the game while hosting logged an error (\"Error while disconnecting\": it looked for the network after it was gone). With this on, it skips that step when there's no network left; nothing else changes.";
        internal override string MenuText => "Fairer Fire Exits: no error when the game is closed while hosting.";

        static PropertyInfo instance;

        protected override void Apply(Harmony harmony)
        {
            var type = ModType("FairerFireExits.Networking.FFENetworkManager");
            instance = AccessTools.Property(type, "Instance") ?? throw new MissingMemberException(type.FullName, "Instance");
            harmony.Patch(Method(type, "DespawnNetworkHandler"), prefix: new HarmonyMethod(typeof(FireExits), nameof(Prefix)));
            Log.LogInfo("Patched Fairer Fire Exits' FFENetworkManager.DespawnNetworkHandler: skipped when the network is already gone.");
        }

        static FireExits Fix => (FireExits)Array.Find(All, f => f is FireExits);

        static bool Prefix()
        {
            try
            {
                if (NetworkManager.Singleton == null) { Fix.Log.LogInfo("Fairer Fire Exits: the network is already gone (game closing), so its handler isn't despawned again"); return false; }
                var handler = instance.GetValue(null) as Component;
                return handler != null && handler.GetComponent<NetworkObject>() != null;
            }
            catch (Exception e) { HarmonizerPlugin.Log.LogError($"Fairer Fire Exits' disconnect check went wrong; it runs as before: {e}"); return true; }
        }
    }
}
