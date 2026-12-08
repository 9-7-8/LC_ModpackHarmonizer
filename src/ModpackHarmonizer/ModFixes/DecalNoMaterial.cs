using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Decals with no material (found 2026-12-07 while testing the trimmed cosmetics set, queue 5gm; first blamed on a cosmetic).
    /// An HDRP decal projector whose material is empty (Liminal Pools 1.0.17 has two, named "Projector", in its pool-room tiles) still joins
    /// HDRP's DecalSystem, in a set of its own with no material. Each frame HDRP culls every set, but DecalSet.QueryCullResults skips a set
    /// without a material, so that set's result list is never made; DecalSystem.LoadCullResults then hands it to DecalSet.SetCullResult,
    /// whose Array.Copy throws ArgumentNullException ("sourceArray"). The throw stops that camera's frame part-way, and it logs about 50
    /// times a landing (no mod code in the stack, so Blame Finder can't name a mod).
    /// The fix: a prefix on DecalSet.SetCullResult: when the result list is missing, the set has nothing visible (that's what it means: no
    /// material, nothing to draw), so it's given zero results and the copy is skipped. A set with a material is untouched. On the first
    /// such frame of each landing, the empty projectors are named in the log once. Each player's game does its own; nothing is sent.</summary>
    internal class DecalNoMaterial : ModFix
    {
        internal override string Title => "Decals with no material";
        internal override string Id => "decalnomaterial";
        internal override string ModGuid => null;
        internal override string ModName => "the game's decals";
        internal override string Description => "Some interiors (Liminal Pools) bring a decal with no material. The game then throws an error (ArgumentNullException in DecalSystem) about 50 times a landing and skips part of that frame's drawing. With this on, a decal with no material simply draws nothing, as it would anyway. Off: as before.";
        internal override string MenuText => "A decal that has no material (some interiors bring one) draws nothing instead of an error that interrupts drawing."
            + (Fix.skipped > 0 ? $" Skipped {Fix.skipped} time(s) this session." : "");

        static FieldInfo numResults;
        static MethodInfo resultIndices;
        static Type projectorType;
        static PropertyInfo projectorMaterial;
        long skipped;
        string namedOn;

        protected override void Apply(Harmony harmony)
        {
            var system = ModType("UnityEngine.Rendering.HighDefinition.DecalSystem");
            var set = AccessTools.Inner(system, "DecalSet") ?? throw new TypeLoadException(system.FullName + "+DecalSet wasn't found");
            var result = AccessTools.Inner(AccessTools.Inner(system, "CullResult") ?? throw new TypeLoadException(system.FullName + "+CullResult wasn't found"), "Set")
                ?? throw new TypeLoadException(system.FullName + "+CullResult+Set wasn't found");
            numResults = AccessTools.DeclaredField(set, "m_NumResults") ?? throw new MissingFieldException(set.FullName, "m_NumResults");
            if (numResults.FieldType != typeof(int)) throw new MissingFieldException(set.FullName, "int m_NumResults");
            resultIndices = AccessTools.DeclaredPropertyGetter(result, "resultIndices") ?? throw new MissingMethodException(result.FullName, "resultIndices");
            if (resultIndices.ReturnType != typeof(int[])) throw new MissingMethodException(result.FullName, "int[] resultIndices");
            var setCull = AccessTools.DeclaredMethod(set, "SetCullResult", new[] { result }) ?? throw new MissingMethodException(set.FullName, "SetCullResult");
            projectorType = AccessTools.TypeByName("UnityEngine.Rendering.HighDefinition.DecalProjector");
            projectorMaterial = projectorType != null ? AccessTools.Property(projectorType, "material") : null;
            harmony.Patch(setCull, prefix: new HarmonyMethod(typeof(DecalNoMaterial), nameof(SetCullPrefix)));
            Log.LogInfo("Patched HDRP's DecalSet.SetCullResult: a decal with no material draws nothing instead of throwing.");
        }

        static bool SetCullPrefix(object __instance, object value)
        {
            try
            {
                if (value == null || resultIndices.Invoke(value, null) != null) return true;   // a normal set: the game's code
                numResults.SetValue(__instance, 0);
                var fix = Fix;
                fix.skipped++;
                fix.NameThemOnce();
                return false;
            }
            catch (Exception e)
            {
                Fix.Log.LogError($"Checking a decal set went wrong; the game's code runs as before: {e}");
                return true;
            }
        }

        /// <summary>Names the decal projectors with no material once per landing, so the log says whose they are.</summary>
        void NameThemOnce()
        {
            var sor = StartOfRound.Instance;
            var where = sor != null && sor.currentLevel != null ? sor.currentLevel.PlanetName : "the menu";
            var key = where + "/" + (sor != null ? sor.randomMapSeed : 0);   // once per landing (same moon, new seed = new interior)
            if (namedOn == key) return;
            namedOn = key;
            var names = new List<string>();
            if (projectorType != null && projectorMaterial != null)
                foreach (var o in UnityEngine.Object.FindObjectsOfType(projectorType))
                    if (o is Component c && c != null && projectorMaterial.GetValue(c) as Material == null) names.Add(PathOf(c.transform));
            Log.LogWarning($"Decal(s) with no material on {where}: {(names.Count > 0 ? string.Join("; ", names) : "(none found by name)")}. They draw nothing instead of an error each frame.");
        }

        static string PathOf(Transform t)
        {
            var path = t.name;
            for (var p = t.parent; p != null && path.Length < 300; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        static DecalNoMaterial Fix => (DecalNoMaterial)Array.Find(All, f => f is DecalNoMaterial);
    }
}
