using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Mirage missing for a player whose game loads slowly (2026-12-18, live play: LobbyCompatibility refused a join, "required
    /// mod Mirage is missing", with the same mods as the host). Mirage 1.29.x starts from a postfix on PreInitSceneScript.Start (the
    /// launch-options screen): it loads its helper DLLs on a worker thread, then runs its startup coroutine (Main.main: its asset bundle,
    /// then LobbyCompatibility registration, settings, hooks) with StartCoroutine ON that PreInitSceneScript. FastStartup skips the launch
    /// options at once and loads InitScene; when that scene change comes before the coroutine is done (here LethalLevelLoader was still
    /// loading bundles, so Mirage's own bundle load was slow too), the PreInitSceneScript is destroyed and Unity stops its coroutines
    /// without a word: Mirage never registers, never loads its settings ("Loaded settings" never in the log) and never installs its hooks.
    /// The same happens without FastStartup if Online or LAN is clicked quickly.
    /// The fix: a transpiler on Mirage's async OnPreInitScene swaps its one StartCoroutine call for one that runs the same coroutine on
    /// a host object kept across scene changes (DontDestroyOnLoad), so the scene change can't stop it. Mirage's own code, arguments and
    /// order are unchanged, and it still starts once (from the one PreInitSceneScript.Start). When the startup finishes first anyway,
    /// nothing is different. The main menu logs whether Mirage finished starting before it opened.</summary>
    internal class MirageStartup : ModFix
    {
        internal override string Title => "Mirage startup";
        internal override string Id => "miragestartup";
        internal override string ModGuid => "qwbarch.Mirage";
        internal override string ModName => "Mirage";
        internal override string Description => "Mirage 1.29 runs its startup on the launch-options screen; when the game moves on to the next scene before that's done (FastStartup skipping the launch options while a slow game is still loading, or clicking Online quickly), Mirage never finishes starting: it isn't registered with LobbyCompatibility (joining says Mirage is missing), and its settings and voice mimicking don't load. With this on, its startup runs on an object kept across scenes, so a scene change can't stop it. Off: as before.";
        internal override string MenuText => "Mirage's startup can't be stopped by the game moving on from the launch-options screen. "
            + (done ? "This session it finished" + (lateFinish ? " after the main menu opened." : ".") : started ? "This session it is still running." : "This session it hasn't started yet.");

        static bool started, done, lateFinish, menuSeen;
        static GameObject host;

        protected override void Apply(Harmony harmony)
        {
            var type = ModType("Mirage.Plugin.InitializeMirage");
            var method = AccessTools.DeclaredMethod(type, "OnPreInitScene") ?? throw new MissingMethodException(type.FullName, "OnPreInitScene");
            var machine = method.GetCustomAttribute<System.Runtime.CompilerServices.AsyncStateMachineAttribute>()?.StateMachineType;
            var moveNext = machine != null ? AccessTools.Method(machine, "MoveNext") : null;
            if (moveNext == null) throw new MissingMethodException(type.FullName, "OnPreInitScene's async body (MoveNext)");
            harmony.Patch(moveNext, transpiler: new HarmonyMethod(typeof(MirageStartup), nameof(Transpiler)));
            if (swapped != 1) throw new InvalidOperationException($"expected one StartCoroutine call in Mirage's OnPreInitScene, found {swapped}");
            harmony.Patch(Method(typeof(MenuManager), "Start"), postfix: new HarmonyMethod(typeof(MirageStartup), nameof(MenuStarted)));
            Log.LogInfo("Patched Mirage's InitializeMirage.OnPreInitScene and MenuManager.Start: Mirage's startup runs on an object kept across scenes.");
        }

        static int swapped;
        static readonly MethodInfo startCoroutine = AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.StartCoroutine), new[] { typeof(IEnumerator) });

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            swapped = 0;
            foreach (var ins in code)
            {
                if ((ins.opcode == OpCodes.Call || ins.opcode == OpCodes.Callvirt) && ins.operand is MethodInfo m && m == startCoroutine)
                {
                    ins.opcode = OpCodes.Call;   // same stack (the script, the coroutine) and result; labels stay on the instruction
                    ins.operand = AccessTools.Method(typeof(MirageStartup), nameof(Run));
                    swapped++;
                }
                yield return ins;
            }
        }

        /// <summary>In place of script.StartCoroutine(routine) in Mirage's startup.</summary>
        static Coroutine Run(MonoBehaviour script, IEnumerator routine)
        {
            try
            {
                if (host == null)
                {
                    host = new GameObject("Modpack Harmonizer: Mirage startup");
                    UnityEngine.Object.DontDestroyOnLoad(host);
                    host.AddComponent<Host>();
                }
                started = true;
                var c = host.GetComponent<Host>().StartCoroutine(Watch(routine));
                Fix.Log.LogInfo("Mirage's startup runs on an object kept across scenes" + (script == null ? " (the launch-options screen was already gone)" : ""));
                return c;
            }
            catch (Exception e)
            {
                Fix.Log.LogError($"Couldn't run Mirage's startup on the kept object; it runs on the launch-options screen as before: {e}");
                return script.StartCoroutine(routine);
            }
        }

        static IEnumerator Watch(IEnumerator routine)
        {
            yield return routine;   // Unity runs it as a nested coroutine, as it would have on the launch-options screen
            done = true;
            lateFinish = menuSeen;
            if (menuSeen) Fix.Log.LogWarning("Mirage finished starting after the main menu opened (a slow load); a lobby hosted or joined before this may have said Mirage is missing.");
            else Fix.Log.LogInfo("Mirage finished starting before the main menu.");
        }

        static void MenuStarted()
        {
            try
            {
                if (menuSeen) return;
                menuSeen = true;
                if (!started) Fix.Log.LogWarning("The main menu opened and Mirage's startup hasn't begun yet.");
                else if (!done) Fix.Log.LogInfo("The main menu opened while Mirage is still starting; it carries on.");
            }
            catch (Exception e) { Fix.Log.LogError($"Mirage startup check at the main menu went wrong: {e}"); }
        }

        sealed class Host : MonoBehaviour { }

        static MirageStartup Fix => (MirageStartup)Array.Find(All, f => f is MirageStartup);
    }
}
