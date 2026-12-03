using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;

namespace ModpackHarmonizer.Suits
{
    /// <summary>Debug builds only (the csproj removes Suits/SelfTest in Release). With --mh-suits-test, once this player is in a
    /// lobby: waits for the rack and (as a guest) the host's IDs, then writes BepInEx/ModpackHarmonizer-suits.txt: a result line,
    /// checks, and every rack suit as "id=name" as this player sees it. Comparing the host's and the guest's lists shows whether
    /// they see the same suit at every ID. Started from Net.Connected.</summary>
    internal class SuitsTest : MonoBehaviour
    {
        static string Out => Path.Combine(Paths.BepInExRootPath, "ModpackHarmonizer-suits.txt");
        readonly List<string> lines = new List<string>();
        int pass, fail;

        internal static void StartIfAsked()
        {
            if (!Environment.GetCommandLineArgs().Contains("--mh-suits-test") || FindObjectOfType<SuitsTest>() != null) return;
            File.WriteAllText(Out, "RUNNING\n");
            new GameObject("ModpackHarmonizerSuitsTest").AddComponent<SuitsTest>();
        }

        void Check(string what, Func<string> problem)
        {
            string p;
            try { p = problem(); } catch (Exception e) { p = "exception: " + e.GetBaseException().Message; }
            if (p == null) { pass++; lines.Add("PASS  " + what); } else { fail++; lines.Add($"FAIL  {what}  ({p})"); }
            Plugin.Log.LogInfo("[MH-SUITS-TEST] " + lines.Last());
        }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(20f);
            var list = StartOfRound.Instance.unlockablesList.unlockables;
            bool host = Session.IsHost;
            lines.Add($"NOTE  {(host ? "host" : "guest")}; More Suits stretch {Ids.Start}..{Ids.End - 1}; order {Settings.Order.Value}; packs first: {Settings.PackOrder.Value}; packs: {string.Join(", ", Packs.All)}");
            Check("More Suits' stretch was found", () => Ids.Start > 0 && Ids.End > Ids.Start ? null : "not found");
            var rack = FindObjectsOfType<UnlockableSuit>().Where(s => s.IsSpawned).OrderBy(s => s.syncedSuitID.Value).ToList();
            Check("suits are on the rack", () => rack.Count > 0 ? null : "none");
            if (!host) Check("the host's IDs were matched", () => Ids.LastMatch != null && Ids.LastMatch.StartsWith("Matched") ? null : Ids.LastMatch ?? "no answer from the host");
            if (host)
            {
                // free More Suits suits, in ID order, follow the chosen order
                var free = Enumerable.Range(Ids.Start, Ids.End - Ids.Start).Select(i => list[i]).Where(u => u.unlockableType != 753 && u.alreadyUnlocked && u.shopSelectionNode == null).ToList();
                var chosen = Packs.Chosen;
                if (chosen.Count > 0)
                    Check("chosen packs come first", () =>
                    {
                        var ranks = free.Select(u => { int r = chosen.FindIndex(p => string.Equals(p, Packs.Of(u.unlockableName), StringComparison.OrdinalIgnoreCase)); return r < 0 ? chosen.Count : r; }).ToList();
                        for (int k = 1; k < ranks.Count; k++) if (ranks[k] < ranks[k - 1]) return $"{free[k].unlockableName} after {free[k - 1].unlockableName}";
                        return null;
                    });
                if (Settings.Order.Value == RackOrder.Name)
                    Check("within each pack group, by name", () =>
                    {
                        for (int k = 1; k < free.Count; k++)
                        {
                            bool samePlace = (chosen.FindIndex(p => p == Packs.Of(free[k].unlockableName)) < 0 ? chosen.Count : chosen.FindIndex(p => p == Packs.Of(free[k].unlockableName)))
                                          == (chosen.FindIndex(p => p == Packs.Of(free[k - 1].unlockableName)) < 0 ? chosen.Count : chosen.FindIndex(p => p == Packs.Of(free[k - 1].unlockableName)));
                            if (samePlace && string.Compare(free[k].unlockableName, free[k - 1].unlockableName, StringComparison.OrdinalIgnoreCase) < 0) return $"{free[k].unlockableName} after {free[k - 1].unlockableName}";
                        }
                        return null;
                    });
            }
            Check("shop suits' terminal pages point at their own IDs", () =>
            {
                for (int i = Ids.Start; i < Ids.End; i++)
                {
                    var n = list[i].shopSelectionNode;
                    if (n != null && n.shipUnlockableID != i) return $"{list[i].unlockableName} at {i} buys {n.shipUnlockableID}";
                }
                return null;
            });
            var head = fail == 0 ? $"ALL PASSED: {pass} passed" : $"{fail} FAILED: {pass} passed, {fail} failed";
            var rackLines = rack.Select(s => $"RACK  {s.syncedSuitID.Value}={list[s.syncedSuitID.Value].unlockableName}");
            File.WriteAllText(Out, head + $"  ({DateTime.Now:yyyy-MM-dd HH:mm:ss}, {(host ? "host" : "guest")})\n" + string.Join("\n", lines.Concat(rackLines)) + "\n"
                + (Ids.LastMatch != null ? "MATCH " + Ids.LastMatch + "\n" : ""));
        }
    }
}
