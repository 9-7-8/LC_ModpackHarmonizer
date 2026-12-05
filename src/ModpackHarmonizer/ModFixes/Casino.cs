using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Lethal Casino 1.1.3 (mrgrm7, unmaintained) on v81. Her words (2026-12-04 night): "write our own harmonizer patch directly
    /// for lethal casino (but it should play nice with the lethal casino v81 patch, that patch just shouldn't be required)". Scanning its
    /// DLL against v81 finds two references the game no longer has (every other call and Harmony target resolves):
    /// 1. MenuManagerPatch.CheckModConflicts calls MenuManager.DisplayMenuNotification(string, string); v81's has a third parameter
    ///    (setSelected = true). Its caller, the MenuManager.Start postfix StartPatch, then throws MissingMethodException at the main menu.
    ///    A prefix on StartPatch does what CheckModConflicts does (warn if LC_API is installed) with v81's call, and skips the original.
    ///    lethal_coder's Casino v81 Patch (com.jori.lethalcasinov81patch) only skips StartPatch; if it's installed, its skip and ours
    ///    together still do this once (ours runs; theirs only stops the original).
    /// 2. Roulette.UpdateLocalPlayerBetHUD sets HUDManager.loadingDarkenScreen.enabled = false; v81 removed that field, so placing a bet
    ///    at the roulette throws MissingFieldException in PlaceBetClientRpc (the Casino v81 Patch doesn't fix this). Harmony can't patch
    ///    UpdateLocalPlayerBetHUD itself (it would have to copy the missing field), so a transpiler on its only caller, PlaceBetClientRpc,
    ///    calls our copy instead: the same bet list on the loading text, without the darkening line (the screen it hid is gone).</summary>
    internal class CasinoRoulette : ModFix
    {
        internal override string Title => "Lethal Casino";
        internal override string Id => "casino";
        internal override string ModGuid => "mrgrm7.LethalCasino";
        internal override string ModName => "Lethal Casino";
        internal const string OtherPatchGuid = "com.jori.lethalcasinov81patch";
        internal override string Description => "Lethal Casino 1.1.3 on v81: its main-menu check calls a menu method v81 changed (an error at the main menu), and placing a bet at the roulette uses a HUD screen v81 removed (an error, and the bet list doesn't show). This makes both work. You don't need lethal_coder's Casino v81 Patch with it; if you have it, both work together.";
        internal override string MenuText => "Lethal Casino: its main-menu check and the roulette's bet list work on v81 (no Casino v81 Patch needed; it's fine to have it too).";

        static FieldInfo bets;
        static MethodInfo notify, ours;
        static int changed;

        protected override void Apply(Harmony harmony)
        {
            var menuPatch = ModType("LethalCasino.Patches.MenuManagerPatch");
            var roulette = ModType("LethalCasino.Custom.Roulette");
            notify = AccessTools.Method(typeof(MenuManager), nameof(MenuManager.DisplayMenuNotification)) ?? throw new MissingMethodException("MenuManager", "DisplayMenuNotification");
            bets = AccessTools.Field(roulette, "localPlayerBetStrategies") ?? throw new MissingFieldException(roulette.FullName, "localPlayerBetStrategies");
            ours = AccessTools.Method(typeof(CasinoRoulette), nameof(UpdateLocalPlayerBetHUD));
            harmony.Patch(Method(menuPatch, "StartPatch"), prefix: new HarmonyMethod(typeof(CasinoRoulette), nameof(StartPatchPrefix)));
            changed = 0;
            harmony.Patch(Method(roulette, "PlaceBetClientRpc"), transpiler: new HarmonyMethod(typeof(CasinoRoulette), nameof(BetTranspiler)));
            if (changed != 1) throw new InvalidOperationException($"expected one call to UpdateLocalPlayerBetHUD in Roulette.PlaceBetClientRpc, changed {changed} (another Lethal Casino version?)");
            bool other = Chainloader.PluginInfos.ContainsKey(OtherPatchGuid);
            Log.LogInfo("Patched Lethal Casino's main-menu check and roulette bet list for v81" + (other ? " (Casino v81 Patch is installed too: fine, it only skips the same main-menu check)." : "."));
        }

        /// <summary>CheckModConflicts, with v81's DisplayMenuNotification. Skips Lethal Casino's StartPatch.</summary>
        static bool StartPatchPrefix(MenuManager __0)
        {
            try
            {
                if (__0 != null && Chainloader.PluginInfos.ContainsKey("LC_API"))
                {
                    var args = new object[notify.GetParameters().Length];
                    args[0] = "LC_API IS BROKEN. UNINSTALL IT."; args[1] = "Ignore";
                    for (int i = 2; i < args.Length; i++) args[i] = notify.GetParameters()[i].DefaultValue;
                    notify.Invoke(__0, args);
                }
            }
            catch (Exception e) { HarmonizerPlugin.Log.LogError($"Lethal Casino's main-menu check went wrong: {e}"); }
            return false;
        }

        static IEnumerable<CodeInstruction> BetTranspiler(IEnumerable<CodeInstruction> code)
        {
            foreach (var i in code)
            {
                if ((i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt) && i.operand is MethodInfo m && m.Name == "UpdateLocalPlayerBetHUD" && m.DeclaringType?.FullName == "LethalCasino.Custom.Roulette")
                {
                    changed++;
                    yield return new CodeInstruction(OpCodes.Call, ours).MoveLabelsFrom(i).MoveBlocksFrom(i);
                    continue;
                }
                yield return i;
            }
        }

        /// <summary>Roulette.UpdateLocalPlayerBetHUD without the loadingDarkenScreen line: the local player's bets, totalled per strategy,
        /// on the HUD's loading text (Roulette itself hides that text again when the round ends or bets are cleared).</summary>
        static void UpdateLocalPlayerBetHUD(object roulette)
        {
            var hud = HUDManager.Instance;
            if (hud == null || hud.loadingText == null) return;
            hud.loadingText.enabled = true;
            hud.loadingText.text = "";
            var totals = new Dictionary<string, int>();
            var order = new List<string>();
            if (bets.GetValue(roulette) is Dictionary<GrabbableObject, string> mine)
                foreach (var kv in mine)
                {
                    if (kv.Key == null) continue;
                    if (totals.ContainsKey(kv.Value)) totals[kv.Value] += kv.Key.scrapValue;
                    else { totals.Add(kv.Value, kv.Key.scrapValue); order.Add(kv.Value); }
                }
            foreach (var s in order) hud.loadingText.text += "Bet ■" + totals[s] + " on " + s + "\n";
        }
    }
}
