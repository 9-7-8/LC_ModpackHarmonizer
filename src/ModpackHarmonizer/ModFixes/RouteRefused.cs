using System;
using System.Collections;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Refused routes say why (the owner, as host, on deadline day, 2026-12-12: "It won't let me route to gordion", "or any other
    /// moon"). The terminal itself only refuses a route while the ship is landed or already flying (Terminal.LoadNewNodeIfAffordable: not
    /// inShipPhase, or travellingToNewLevel). The host's StartOfRound.ChangeLevelServerRpc also refuses when a landing has begun
    /// (beganLoadingNewLevel), the moon is still being made (RoundManager.dungeonIsGenerating), the credits aren't there or it's a challenge
    /// file, and then only sends CancelChangeLevelClientRpc, which gives the credits back with no word. Between the lever (or
    /// AutoFlyToCompany, which lands the ship by itself on the deadline day) and the doors opening, inShipPhase is still true, so the
    /// terminal shows "Routing autopilot to ..." and nothing happens: the host log has "Changing level server rpc 13" and no "Changing level".
    /// The fix (a guard): a postfix on Terminal.LoadNewNodeIfAffordable notes a route this player's terminal asked for (it set
    /// useCreditsCooldown for a buyRerouteToMoon node); a postfix on CancelChangeLevelClientRpc then shows that player, on the terminal a
    /// frame later (after the game's own "Routing autopilot" page) or as a tip if they have left it, that the route was refused and why, as
    /// far as their own game can tell. ChangeLevelClientRpc (the route went through) clears the note. Each player's game does its own;
    /// nothing is sent.</summary>
    internal class RouteRefused : ModFix
    {
        internal const string AutoFlyGuid = "Blink.AutoFlyToCompany";
        internal override string Title => "Refused routes say why";
        internal override string Id => "routerefused";
        internal override string ModGuid => null;
        internal override string ModName => "other mods";
        internal override string Description => "When the host's game refused a route (the ship had already begun landing, the moon was still being made, or the credits had gone), the terminal still said \"Routing autopilot\" and nothing happened: the credits came back silently. AutoFlyToCompany makes this common on the deadline day, because it starts the landing at the Company by itself. With this on, the player who asked sees on the terminal that the route was refused, and why. Routes that go through are not changed.";
        internal override string MenuText => "A route the host refuses says so on the terminal of the player who asked, with the reason."
            + (Fix.told > 0 ? $" Told {Fix.told} time(s) this session." : "");

        long told;
        static int pendingLevel = -1;
        static float pendingAt;
        static Terminal pendingTerminal;
        static TerminalNode page;

        protected override void Apply(Harmony harmony)
        {
            var afford = AccessTools.DeclaredMethod(typeof(Terminal), "LoadNewNodeIfAffordable", new[] { typeof(TerminalNode) }) ?? throw new MissingMethodException("Terminal", "LoadNewNodeIfAffordable(TerminalNode)");
            var cancel = AccessTools.DeclaredMethod(typeof(StartOfRound), "CancelChangeLevelClientRpc", new[] { typeof(int) }) ?? throw new MissingMethodException("StartOfRound", "CancelChangeLevelClientRpc(int)");
            var change = AccessTools.DeclaredMethod(typeof(StartOfRound), "ChangeLevelClientRpc", new[] { typeof(int), typeof(int) }) ?? throw new MissingMethodException("StartOfRound", "ChangeLevelClientRpc(int, int)");
            harmony.Patch(afford, prefix: new HarmonyMethod(typeof(RouteRefused), nameof(AffordPrefix)), postfix: new HarmonyMethod(typeof(RouteRefused), nameof(AffordPostfix)));
            harmony.Patch(cancel, postfix: new HarmonyMethod(typeof(RouteRefused), nameof(CancelPostfix)));
            harmony.Patch(change, postfix: new HarmonyMethod(typeof(RouteRefused), nameof(ChangePostfix)));
            Log.LogInfo("Patched Terminal.LoadNewNodeIfAffordable, StartOfRound.CancelChangeLevelClientRpc and ChangeLevelClientRpc: a refused route says why.");
        }

        static void AffordPrefix(Terminal __instance, out bool __state) => __state = __instance != null && __instance.useCreditsCooldown;

        /// <summary>Notes the route this player's terminal just asked the host for.</summary>
        static void AffordPostfix(Terminal __instance, TerminalNode node, bool __state)
        {
            try
            {
                if (Fix.Off != null || __instance == null || node == null || __state || !__instance.useCreditsCooldown || node.buyRerouteToMoon < 0) return;
                pendingLevel = node.buyRerouteToMoon;
                pendingAt = Time.realtimeSinceStartup;
                pendingTerminal = __instance;
            }
            catch (Exception e) { Fix.Log.LogError($"Noting a route went wrong: {e}"); }
        }

        static void ChangePostfix() => pendingLevel = -1;

        /// <summary>The host refused a route: tells the player who asked for it (on their game only).</summary>
        static void CancelPostfix()
        {
            try
            {
                if (Fix.Off != null || pendingLevel < 0) return;
                int level = pendingLevel;
                var terminal = pendingTerminal;
                bool fresh = Time.realtimeSinceStartup - pendingAt < 30f;
                pendingLevel = -1;
                pendingTerminal = null;
                if (!fresh || terminal == null) return;
                var sor = StartOfRound.Instance;
                string moon = sor != null && sor.levels != null && level < sor.levels.Length && sor.levels[level] != null ? sor.levels[level].PlanetName : "that moon";
                string why = Reason(sor);
                Fix.told++;
                Fix.Log.LogInfo($"The host refused the route to {moon}: {why}.");
                terminal.StartCoroutine(Tell(terminal, moon, why));
            }
            catch (Exception e) { Fix.Log.LogError($"Telling the player a route was refused went wrong: {e}"); }
        }

        /// <summary>Why the host's ChangeLevelServerRpc said no, as far as this game can see (its checks, in its order).</summary>
        static string Reason(StartOfRound sor)
        {
            if (sor == null) return "the host's game refused it";
            string here = sor.currentLevel != null ? sor.currentLevel.PlanetName : "a moon";
            if (sor.isChallengeFile) return "this is a challenge moon";
            if (sor.travellingToNewLevel) return $"the ship is already flying to {here}";
            if (!sor.inShipPhase) return $"the ship has landed on {here}";
            if (sor.beganLoadingNewLevel || SceneManager.sceneCount > 1)
            {
                string why = $"the ship is already landing on {here}";
                var t = TimeOfDay.Instance;
                if (sor.currentLevel != null && sor.currentLevel.levelID == 3 && t != null && t.daysUntilDeadline <= 0 && Chainloader.PluginInfos.ContainsKey(AutoFlyGuid))
                    why += " (AutoFlyToCompany lands the ship at the Company by itself on the deadline day)";
                return why;
            }
            if (RoundManager.Instance != null && RoundManager.Instance.dungeonIsGenerating) return $"{here} is still being made";
            return "the host's game refused it (another purchase may have used the credits first)";
        }

        static IEnumerator Tell(Terminal terminal, string moon, string why)
        {
            yield return null;   // after the game's own "Routing autopilot" page
            yield return null;
            try
            {
                var text = $"The route to {moon} was refused: {why}.\nNo credits were spent. You have ${terminal.groupCredits}.\n\n";
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (terminal.terminalInUse && me != null && me.inTerminalMenu)
                {
                    if (page == null)
                    {
                        page = ScriptableObject.CreateInstance<TerminalNode>();
                        page.name = "ModpackHarmonizerRouteRefused";
                        page.clearPreviousText = true;
                        page.maxCharactersToType = 25;
                    }
                    page.displayText = text;
                    terminal.LoadNewNode(page);
                }
                else HUDManager.Instance?.DisplayTip("Route refused", $"{moon}: {why}.", isWarning: true);
            }
            catch (Exception e) { Fix.Log.LogError($"Showing a refused route went wrong: {e}"); }
        }

        static RouteRefused Fix => (RouteRefused)Array.Find(All, f => f is RouteRefused);
    }
}
