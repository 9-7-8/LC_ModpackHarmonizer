using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>SCP-3166's lasagna (ProjectSCP.SCP3166 1.1.1; the owner's D23 play night, 2026-12-12: "the lasagne especially went to 0 and
    /// was definitely above that before"). When SCP-3166 comes out of a vent, SCP3166AI.SpawnLasagna puts lasagnas at random AI nodes
    /// through PSCPLibrary's Utils.SpawnItem, which spawns the item but never gives it a value. Those lasagnas are worth $0 all game
    /// (host log of 2026-12-12: Lasagna(668)-(672) spawned with SCP-3166 on Crystallum, all $0 when the ship left), while a lasagna the
    /// moon spawns as floor scrap has its normal value ($47 on Bozoros the same night).
    /// The fix: on the host, a second after a lasagna starts, if it is still worth $0 it gets a value the way the game values floor scrap
    /// (a random number in the lasagna's own min-max range, times the round's scrap value multiplier), and the host sends it to every guest
    /// (one Harmonizer message), so scans, the ship's total and the desk agree. A lasagna with a value is left alone.</summary>
    internal class LasagnaValue : ModFix
    {
        internal override string Title => "SCP-3166 lasagna value";
        internal override string Id => "lasagnavalue";
        internal override string ModGuid => "ProjectSCP.SCP3166";
        internal override string ModName => "SCP-3166";
        internal override string Description => "The lasagnas SCP-3166 brings with it are spawned without a value, so they're worth $0 at the Company. With this on, such a lasagna gets a value like any lasagna found on the moon, sent to every player. Every player needs it on (the host sets and sends, guests receive). Off: they stay $0, as before.";
        internal override string MenuText => "SCP-3166's own lasagnas get a value like a lasagna found on the moon, instead of $0."
            + (Fix.valued > 0 ? $" Valued {Fix.valued} this session." : "") + (Fix.got > 0 ? $" Got {Fix.got} value(s) from the host this session." : "");

        const string Message = HarmonizerPlugin.NetPrefix + "LasagnaValue";
        int valued, got;
        static readonly Dictionary<ulong, int> waiting = new Dictionary<ulong, int>();

        class Value { public ulong Id; public int Scrap; }

        protected override void Apply(Harmony harmony)
        {
            var t = ModType("SCP3166.LasagnaBehavior");
            var start = AccessTools.DeclaredMethod(t, "Start") ?? throw new MissingMethodException(t.FullName, "Start");
            harmony.Patch(start, postfix: new HarmonyMethod(typeof(LasagnaValue), nameof(StartPostfix)));
            var connect = AccessTools.DeclaredMethod(typeof(GameNetcodeStuff.PlayerControllerB), "ConnectClientToPlayerObject") ?? throw new MissingMethodException("PlayerControllerB", "ConnectClientToPlayerObject");
            harmony.Patch(connect, postfix: new HarmonyMethod(typeof(LasagnaValue), nameof(Listen)));
            Log.LogInfo("Patched SCP-3166's LasagnaBehavior.Start: a lasagna still worth $0 a second later gets a value (host), sent to guests.");
        }

        static void StartPostfix(GrabbableObject __instance)
        {
            try
            {
                if (Fix.Off != null || __instance == null) return;
                if (Session.IsHost) __instance.StartCoroutine(Later(__instance));
                else if (__instance.NetworkObject != null && waiting.TryGetValue(__instance.NetworkObjectId, out var v)) { waiting.Remove(__instance.NetworkObjectId); Set(__instance, v); }
            }
            catch (Exception e) { Fix.Log.LogError($"Checking a lasagna's value went wrong: {e}"); }
        }

        /// <summary>Host: a second later (whoever spawned it has had time to give it a value), a lasagna still at $0 gets one.</summary>
        static IEnumerator Later(GrabbableObject item)
        {
            yield return new WaitForSeconds(1f);
            try
            {
                if (item == null || item.scrapValue > 0 || item.itemProperties == null || !Session.IsHost) yield break;
                var p = item.itemProperties;
                int lo = Mathf.Max(1, p.minValue), hi = Mathf.Max(lo, p.maxValue);
                float mult = RoundManager.Instance != null && RoundManager.Instance.scrapValueMultiplier > 0f ? RoundManager.Instance.scrapValueMultiplier : 0.4f;
                int value = Mathf.Max(1, Mathf.RoundToInt(UnityEngine.Random.Range(lo, hi + 1) * mult));
                p.isScrap = true;
                item.SetScrapValue(value);
                if (Fix.valued++ < 10) Fix.Log.LogInfo($"A lasagna worth $0 (spawned by SCP-3166) is now worth ${value}.");
                var list = new List<Value> { new Value { Id = item.NetworkObjectId, Scrap = value } };
                foreach (var guest in Session.Guests) JsonMessages.Send(Message, list, guest, NetworkDelivery.ReliableSequenced, -1);
            }
            catch (Exception e) { Fix.Log.LogError($"Giving a lasagna a value went wrong (it stays $0, as without this part): {e}"); }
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
                        foreach (var v in JsonMessages.Read<List<Value>>(reader))
                        {
                            var spawned = NetworkManager.Singleton?.SpawnManager?.SpawnedObjects;
                            if (spawned != null && spawned.TryGetValue(v.Id, out var obj) && obj != null && obj.TryGetComponent<GrabbableObject>(out var item)) Set(item, v.Scrap);
                            else if (waiting.Count < 200) waiting[v.Id] = v.Scrap;
                        }
                    }
                    catch (Exception e) { Fix.Log.LogError($"Reading a lasagna value from the host went wrong: {e}"); }
                });
            }
            catch (Exception e) { Fix.Log.LogError($"Listening for lasagna values went wrong (this game may see $0 lasagnas): {e}"); }
        }

        static void Set(GrabbableObject item, int value)
        {
            if (item.itemProperties != null) item.itemProperties.isScrap = true;
            item.SetScrapValue(value);
            if (Fix.got++ < 10) Fix.Log.LogInfo($"A lasagna is worth ${value}, as on the host's game.");
        }

        static LasagnaValue Fix => (LasagnaValue)Array.Find(All, f => f is LasagnaValue);
    }
}
