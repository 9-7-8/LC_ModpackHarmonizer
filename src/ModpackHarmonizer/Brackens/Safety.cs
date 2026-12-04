using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace ModpackHarmonizer.Brackens
{
    /// <summary>The fix. CreepyBrackens.Patches.BrackenUpdatePatch.UpdatePatch (its prefix on FlowermanAI.Update; an async method, so the
    /// code is in its state machine's MoveNext) builds the sound's address as "file://" + Paths.PluginPath + the constant
    /// "\ColtG5-CreepyBrackens\creepy-bracken-sound.mp3". A transpiler on that MoveNext passes the finished address through
    /// <see cref="RealAddress"/>, right after it's built: if the old folder exists, nothing changes; otherwise it becomes the
    /// creepy-bracken-sound.mp3 next to CreepyBrackens.dll. Nothing else in the mod is changed.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal static string Done;

        const string PatchType = "CreepyBrackens.Patches.BrackenUpdatePatch", PatchMethod = "UpdatePatch";
        const string OldFolder = "ColtG5-CreepyBrackens", SoundFile = "creepy-bracken-sound.mp3";

        static string sound;
        static bool told;

        internal static void Setup(Harmony harmony)
        {
            try
            {
                string dll = Chainloader.PluginInfos[Plugin.CreepyBrackensGuid].Location;
                sound = Path.Combine(Path.GetDirectoryName(dll) ?? "", SoundFile);
                if (!File.Exists(sound)) { Off = $"{SoundFile} isn't next to CreepyBrackens.dll, so there's no sound to point it at. CreepyBrackens works as before."; Plugin.Log.LogWarning(Off); return; }
                var update = AccessTools.Method(PatchType + ":" + PatchMethod)
                    ?? throw new MissingMethodException(PatchType + "." + PatchMethod + " (a CreepyBrackens version this part doesn't know)");
                var machine = update.GetCustomAttribute<System.Runtime.CompilerServices.AsyncStateMachineAttribute>()?.StateMachineType;
                var moveNext = (machine == null ? null : AccessTools.Method(machine, "MoveNext"))
                    ?? throw new MissingMethodException(PatchType + "." + PatchMethod + " isn't an async method any more (a CreepyBrackens version this part doesn't know)");
                harmony.Patch(moveNext, transpiler: new HarmonyMethod(typeof(Safety), nameof(Transpiler)));
                if (!found) throw new MissingMemberException($"The \"{OldFolder}\" address wasn't found in {PatchType}.{PatchMethod} (a CreepyBrackens version this part doesn't know)");
                Done = $"CreepyBrackens loads its sound from {Path.GetFileName(Path.GetDirectoryName(dll))}, the folder it's installed in.";
                Plugin.Log.LogInfo($"Patched {PatchType}.{PatchMethod}: its sound now comes from the folder CreepyBrackens is installed in.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"The CreepyBrackens part couldn't be set up, so it's off. CreepyBrackens works as before: {e}");
                Off = "It's OFF, because it couldn't be set up (see the log). CreepyBrackens works as before.";
                Done = null;
                try { harmony.UnpatchSelf(); } catch (Exception e2) { Plugin.Log.LogError($"Its patches couldn't be taken out again: {e2}"); }
            }
        }

        static bool found;

        /// <summary>After the "...\ColtG5-CreepyBrackens\creepy-bracken-sound.mp3" constant, at the next string.Concat (the finished
        /// address), call <see cref="RealAddress"/> on it. If either isn't there, nothing is changed and the part turns itself off.</summary>
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            int at = code.FindIndex(c => c.opcode == OpCodes.Ldstr && c.operand is string s && s.Contains(OldFolder) && s.EndsWith(SoundFile));
            int concat = at < 0 ? -1 : code.FindIndex(at, c => (c.opcode == OpCodes.Call || c.opcode == OpCodes.Callvirt) && c.operand is MethodInfo m && m.DeclaringType == typeof(string) && m.Name == nameof(string.Concat));
            if (concat < 0) return code;
            code.Insert(concat + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Safety), nameof(RealAddress))));
            found = true;
            return code;
        }

        /// <summary>The address CreepyBrackens built if its file is there; otherwise the sound next to CreepyBrackens.dll, as a file:// URI.</summary>
        static string RealAddress(string built)
        {
            try
            {
                string path = built != null && built.StartsWith("file://") ? built.Substring("file://".Length) : built;
                if (path != null && File.Exists(path)) return built;
                if (!told) { told = true; Plugin.Log.LogInfo($"CreepyBrackens asked for {path}, which isn't there; it gets {sound} instead."); }
                return new Uri(sound).AbsoluteUri;
            }
            catch (Exception e)
            {
                if (!told) { told = true; Plugin.Log.LogError($"Pointing CreepyBrackens at its sound went wrong; it gets the address it asked for: {e}"); }
                return built;
            }
        }
    }
}
