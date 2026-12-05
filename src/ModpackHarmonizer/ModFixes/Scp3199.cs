using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>SCP-3199 1.0.3 (ProjectSCP): SCP3199AI.Start sets gameObject.tag = "treat", a tag the game doesn't define, so Unity
    /// throws ("Tag: treat is not defined") before base.Start() and the monster's AI never starts. The next line,
    /// FindGameObjectsWithTag("treat"), throws the same way and its result isn't used. A transpiler takes out both: the tag
    /// setter becomes two pops, the search becomes a pop and a null. Nothing else in Start changes; SCP-682 still finds SCP-3199
    /// through the mod's own static list (SCP682Objects), which Start fills before these lines.</summary>
    internal class Scp3199 : ModFix
    {
        internal override string Title => "SCP-3199";
        internal override string Id => "scp3199";
        internal override string ModGuid => "ProjectSCP.SCP3199";
        internal override string ModName => "SCP-3199";
        internal override string Description => "SCP-3199 (ProjectSCP): its monster's start-up sets a tag (\"treat\") the game doesn't have, which throws an error before its AI starts, so it never moves. This skips that tag (nothing uses it).";
        internal override string MenuText => "SCP-3199: its monster's start-up no longer stops at the undefined \"treat\" tag, so its AI starts.";

        static int changed;

        protected override void Apply(Harmony harmony)
        {
            var start = Method(ModType("SCP3199.SCP3199.SCP3199AI"), "Start");
            changed = 0;
            harmony.Patch(start, transpiler: new HarmonyMethod(typeof(Scp3199), nameof(Transpiler)));
            if (changed != 2) throw new System.InvalidOperationException($"expected the tag lines in SCP3199AI.Start, changed {changed} (another SCP-3199 version?)");
            Log.LogInfo("Patched SCP3199AI.Start: no undefined \"treat\" tag.");
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            var setTag = AccessTools.PropertySetter(typeof(GameObject), nameof(GameObject.tag));
            var find = AccessTools.Method(typeof(GameObject), nameof(GameObject.FindGameObjectsWithTag), new[] { typeof(string) });
            foreach (var i in code)
            {
                if ((i.opcode == OpCodes.Callvirt || i.opcode == OpCodes.Call) && i.operand is MethodInfo m)
                {
                    if (m == setTag) { changed++; yield return new CodeInstruction(OpCodes.Pop).MoveLabelsFrom(i); yield return new CodeInstruction(OpCodes.Pop); continue; }
                    if (m == find) { changed++; yield return new CodeInstruction(OpCodes.Pop).MoveLabelsFrom(i); yield return new CodeInstruction(OpCodes.Ldnull); continue; }
                }
                yield return i;
            }
        }
    }
}
