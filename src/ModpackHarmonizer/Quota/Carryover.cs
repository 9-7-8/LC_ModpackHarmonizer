using System;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;

namespace ModpackHarmonizer.Quota
{
    /// <summary>Added 0.1.20 (queue 5em, untested by her say; MoneyForKills support is deprecated). MoneyForKills 1.4.4 carries a met
    /// quota's surplus into the next one: its prefix LC_MoneyForKills.Patches.MoneyPatch.ResetQuota saves quotaFulfilled - profitQuota
    /// at the deadline, and its postfix SetQuotaFulfilledHost writes it back into quotaFulfilled after TimeOfDay.SetNewProfitQuota.
    /// That method only runs on the host, and the game's SyncNewProfitQuotaClientRpc sets every guest's quotaFulfilled to 0, so from
    /// the second quota on the host's "quota so far" is higher than every guest's by the last surplus (selling adds the same on both,
    /// so the gap stays). The fix: a postfix of ours on SetNewProfitQuota, after MoneyForKills' postfix, sends the host's number to
    /// every guest when a new quota really started (timesFulfilledQuota went up). A guest sets it once its own game has started that
    /// quota (SyncNewProfitQuotaClientRpc), whichever of the two arrives first. A player who joins later gets the host's number from
    /// the game itself (OnPlayerConnectedClientRpc). Any error of ours leaves the numbers as MoneyForKills left them.</summary>
    internal static class Carryover
    {
        const string Message = HarmonizerPlugin.NetPrefix + "QuotaCarryover";
        internal static string Off;
        internal static int Sent, Got;

        class Numbers { public int Quotas; public int Fulfilled; }

        static int quotasBefore = -1;
        static Numbers waiting;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                var newQuota = AccessTools.DeclaredMethod(typeof(TimeOfDay), nameof(TimeOfDay.SetNewProfitQuota)) ?? throw new MissingMethodException("TimeOfDay", "SetNewProfitQuota");
                var sync = AccessTools.DeclaredMethod(typeof(TimeOfDay), nameof(TimeOfDay.SyncNewProfitQuotaClientRpc)) ?? throw new MissingMethodException("TimeOfDay", "SyncNewProfitQuotaClientRpc");
                var connect = AccessTools.DeclaredMethod(typeof(PlayerControllerB), "ConnectClientToPlayerObject") ?? throw new MissingMethodException("PlayerControllerB", "ConnectClientToPlayerObject");
                harmony.Patch(newQuota,
                    prefix: new HarmonyMethod(typeof(Carryover), nameof(NoteQuotas)) { priority = Priority.First },
                    postfix: new HarmonyMethod(typeof(Carryover), nameof(SendCarryover)) { priority = Priority.Last, after = new[] { Plugin.MoneyForKillsGuid } });
                harmony.Patch(sync, postfix: new HarmonyMethod(typeof(Carryover), nameof(AfterNewQuota)) { priority = Priority.Last });
                harmony.Patch(connect, postfix: new HarmonyMethod(typeof(Carryover), nameof(Listen)));
                Plugin.Log.LogInfo("Patched TimeOfDay.SetNewProfitQuota and SyncNewProfitQuotaClientRpc: guests get MoneyForKills' carried-over quota from the host.");
            }
            catch (Exception e)
            {
                Off = "Guests' quota sync is OFF, because it couldn't be set up (see the log).";
                Plugin.Log.LogError($"Sending the carried-over quota to guests couldn't be set up, so it's off (guests may see a lower \"quota so far\", as before): {e}");
            }
        }

        static void NoteQuotas(TimeOfDay __instance)
        {
            try { quotasBefore = Off == null && __instance != null && __instance.IsServer ? __instance.timesFulfilledQuota : -1; }
            catch (Exception e) { quotasBefore = -1; Plugin.Log.LogError($"Noting the quota count went wrong; guests aren't sent the quota this time: {e}"); }
        }

        /// <summary>Host, after MoneyForKills' postfix: if a new quota started, send every guest what MoneyForKills carried over.</summary>
        static void SendCarryover(TimeOfDay __instance)
        {
            try
            {
                if (Off != null || quotasBefore < 0 || __instance == null || !Session.IsHost) return;
                if (__instance.timesFulfilledQuota == quotasBefore) return;   // no new quota started: MoneyForKills kept the old one
                var numbers = new Numbers { Quotas = __instance.timesFulfilledQuota, Fulfilled = __instance.quotaFulfilled };
                var guests = Session.Guests;
                foreach (var guest in guests) JsonMessages.Send(Message, numbers, guest, NetworkDelivery.ReliableSequenced, -1);
                Sent++;
                Plugin.Log.LogInfo($"New quota: sent the carried-over quota so far (${numbers.Fulfilled}) to {guests.Count} guest(s).");
            }
            catch (Exception e) { Plugin.Log.LogError($"Sending the carried-over quota went wrong (guests may see a lower \"quota so far\", as before): {e}"); }
            finally { quotasBefore = -1; }
        }

        static void Listen()
        {
            try
            {
                var m = JsonMessages.Manager;
                if (Off != null || m == null) return;
                waiting = null;
                m.RegisterNamedMessageHandler(Message, (sender, reader) =>
                {
                    try
                    {
                        if (Session.IsHost || sender != NetworkManager.ServerClientId) return;
                        waiting = JsonMessages.Read<Numbers>(reader);
                        TryApply();
                    }
                    catch (Exception e) { Plugin.Log.LogError($"Reading the carried-over quota from the host went wrong: {e}"); }
                });
            }
            catch (Exception e) { Plugin.Log.LogError($"Listening for the carried-over quota went wrong (this game may see a lower \"quota so far\", as before): {e}"); }
        }

        /// <summary>Guest: the game has just started the new quota here (and set quotaFulfilled to 0). Apply the host's number if it came first.</summary>
        static void AfterNewQuota()
        {
            try { if (waiting != null && !Session.IsHost) TryApply(); }
            catch (Exception e) { Plugin.Log.LogError($"Setting the carried-over quota went wrong: {e}"); }
        }

        static void TryApply()
        {
            var tod = TimeOfDay.Instance;
            if (waiting == null || tod == null) return;
            if (tod.timesFulfilledQuota < waiting.Quotas) return;   // this game hasn't started that quota yet: wait for it
            if (tod.timesFulfilledQuota == waiting.Quotas)
            {
                tod.quotaFulfilled = waiting.Fulfilled;
                tod.UpdateProfitQuotaCurrentTime();
                Got++;
                Plugin.Log.LogInfo($"New quota: the quota so far is ${waiting.Fulfilled}, as on the host's game (MoneyForKills' carry-over).");
            }
            waiting = null;   // applied, or a later quota already started (the number would be stale)
        }
    }
}
