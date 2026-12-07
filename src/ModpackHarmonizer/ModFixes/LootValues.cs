using System;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>GetLootForKills 1.2.5 (TheFluff; plugin GoldenKitten.GetLootForKills). Queue 5er, the user's words (2026-12-06): "[my friend] is seeing
    /// 0 value for scrap when she drops it in the ship, I'm seeing the correct value". Code read: KillPatch.DropItemHost (on the host)
    /// spawns the loot item, sets its value, then calls KillPatch.SyncScrapValuesClientRpc. That method (and DropItemServerRpc) is a
    /// static method that only carries the [ClientRpc] attribute: the DLL was never run through Netcode's patcher (no __rpc_handler,
    /// no __beginSendClientRpc), so the call is an ordinary local call on the host and guests never get the value. On a guest's game the
    /// item's scrapValue stays 0: its scan node, the "collected" box when it's put in the ship and the round's total all show $0.
    /// Evidence: the host log of 2026-12-06 has 127 "clientRPC scrap values length" lines (urchins, manticoils, baboon hawks...), every
    /// log of the guest has none.
    /// The fix: a postfix on SyncScrapValuesClientRpc on the host sends each item's network id and value to the guests (one Harmonizer
    /// message), and each guest's game sets them the way that method would have (SetScrapValue, isScrap, the level's total). An item
    /// that hasn't arrived on the guest's game yet gets its value when it starts (GrabbableObject.Start postfix). Nothing changes on
    /// the host. The mesh/material variant GetLootForKills picks at random is not sent (looks only).</summary>
    internal class LootValues : ModFix
    {
        internal override string Title => "GetLootForKills values for guests";
        internal override string Id => "lootvalues";
        internal override string ModGuid => "GoldenKitten.GetLootForKills";
        internal override string ModName => "GetLootForKills";
        internal override string Description => "GetLootForKills sets the value of the loot a killed enemy drops only on the host's game (its \"send to everyone\" call is never sent), so guests see that loot as $0 when they scan it or put it in the ship. With this on, the host sends each loot item's value to every guest. Every player needs it on (the host sends, guests receive). Off: guests see $0 for that loot, as before.";
        internal override string MenuText => "GetLootForKills: guests see the real value of the loot killed enemies drop, not $0 (the host sends it)."
            + (Fix.sent > 0 ? $" Sent {Fix.sent} value(s) this session." : "") + (Fix.got > 0 ? $" Got {Fix.got} value(s) from the host this session." : "");

        const string Message = HarmonizerPlugin.NetPrefix + "LootValues";
        int sent, got;
        static readonly Dictionary<ulong, int> waiting = new Dictionary<ulong, int>();

        class Value { public ulong Id; public int Scrap; }

        protected override void Apply(Harmony harmony)
        {
            var patch = ModType("GetLootForKills.Patches.KillPatch");
            var sync = AccessTools.DeclaredMethod(patch, "SyncScrapValuesClientRpc", new[] { typeof(PlayerControllerB), typeof(NetworkObjectReference[]), typeof(int[]) })
                ?? throw new MissingMethodException(patch.FullName, "SyncScrapValuesClientRpc(PlayerControllerB, NetworkObjectReference[], int[])");
            if (!sync.IsStatic) throw new MissingMethodException(patch.FullName, "a static SyncScrapValuesClientRpc (another version: maybe a real RPC now)");
            harmony.Patch(sync, postfix: new HarmonyMethod(typeof(LootValues), nameof(SyncPostfix)));
            var connect = AccessTools.DeclaredMethod(typeof(PlayerControllerB), "ConnectClientToPlayerObject") ?? throw new MissingMethodException("PlayerControllerB", "ConnectClientToPlayerObject");
            harmony.Patch(connect, postfix: new HarmonyMethod(typeof(LootValues), nameof(Listen)));
            var start = AccessTools.DeclaredMethod(typeof(GrabbableObject), nameof(GrabbableObject.Start)) ?? throw new MissingMethodException("GrabbableObject", "Start");
            harmony.Patch(start, postfix: new HarmonyMethod(typeof(LootValues), nameof(StartPostfix)));
            Log.LogInfo("Patched GetLootForKills' KillPatch.SyncScrapValuesClientRpc: the host sends loot values to guests.");
        }

        /// <summary>Host: after GetLootForKills set the values on its own game, send them to the guests.</summary>
        static void SyncPostfix(NetworkObjectReference[] spawnedScrap, int[] allScrapValue)
        {
            try
            {
                if (Fix.Off != null || !Session.IsHost || spawnedScrap == null || allScrapValue == null) return;
                var list = new List<Value>();
                for (int i = 0; i < spawnedScrap.Length && i < allScrapValue.Length; i++)
                    list.Add(new Value { Id = spawnedScrap[i].NetworkObjectId, Scrap = allScrapValue[i] });
                if (list.Count == 0) return;
                foreach (var guest in Session.Guests) JsonMessages.Send(Message, list, guest, NetworkDelivery.ReliableSequenced, -1);
                Fix.sent += list.Count;
            }
            catch (Exception e) { Fix.Log.LogError($"Sending GetLootForKills' loot values went wrong (guests may see $0, as without this part): {e}"); }
        }

        static void Listen()
        {
            try
            {
                var m = JsonMessages.Manager;
                if (Fix.Off != null || m == null) return;
                waiting.Clear();
                m.RegisterNamedMessageHandler(Message, (sender, reader) =>
                {
                    try
                    {
                        if (Session.IsHost || sender != NetworkManager.ServerClientId) return;
                        foreach (var v in JsonMessages.Read<List<Value>>(reader)) Set(v.Id, v.Scrap);
                    }
                    catch (Exception e) { Fix.Log.LogError($"Reading loot values from the host went wrong: {e}"); }
                });
            }
            catch (Exception e) { Fix.Log.LogError($"Listening for loot values went wrong (this game may see $0 loot, as without this part): {e}"); }
        }

        static void Set(ulong id, int value)
        {
            var spawned = NetworkManager.Singleton?.SpawnManager?.SpawnedObjects;
            if (spawned != null && spawned.TryGetValue(id, out var obj) && obj != null && obj.TryGetComponent<GrabbableObject>(out var item)) { Apply(item, value); return; }
            if (waiting.Count < 500) waiting[id] = value;   // not here yet: set when it starts
        }

        static void StartPostfix(GrabbableObject __instance)
        {
            try
            {
                if (waiting.Count == 0 || __instance == null || __instance.NetworkObject == null) return;
                if (waiting.TryGetValue(__instance.NetworkObjectId, out var value)) { waiting.Remove(__instance.NetworkObjectId); Apply(__instance, value); }
            }
            catch (Exception e) { Fix.Log.LogError($"Setting a loot value went wrong: {e}"); }
        }

        /// <summary>What GetLootForKills' SyncScrapValuesClientRpc and DropItemHost do on the host, minus the random look.</summary>
        static void Apply(GrabbableObject item, int value)
        {
            if (item.itemProperties != null) item.itemProperties.isScrap = true;
            item.SetScrapValue(value);
            if (RoundManager.Instance != null) RoundManager.Instance.totalScrapValueInLevel += value;
            if (Fix.got++ < 10) Fix.Log.LogInfo($"{item.itemProperties?.itemName} (GetLootForKills loot) is worth ${value}, as on the host's game.");
        }

        static LootValues Fix => (LootValues)Array.Find(All, f => f is LootValues);
    }
}
