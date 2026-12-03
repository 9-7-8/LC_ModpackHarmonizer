using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;

namespace ModpackHarmonizer
{
    /// <summary>Finds other mods' patches that use game code that's gone, without running them (see MissingCode). When a patch
    /// like that runs, it stops the code it's on: if that's the code that ends a round or a kill, it never finishes.
    /// ConfigurableWipe 0.1.0 did this in a game test on 2026-11-30. It only checks the patch's own code, not the methods it
    /// calls. Each part has its own, which logs to that part's log and remembers its own results.</summary>
    internal class PatchHealth
    {
        readonly ManualLogSource log;
        readonly Dictionary<MethodInfo, string> results = new Dictionary<MethodInfo, string>();

        internal PatchHealth(ManualLogSource log) => this.log = log;

        /// <summary>What's missing, or null if nothing was found. Each patch is only checked once.</summary>
        internal string Missing(MethodInfo patch)
        {
            if (patch?.DeclaringType == null) return null;
            if (results.TryGetValue(patch, out string result)) return result;
            string name = $"{patch.DeclaringType.FullName}.{patch.Name}";
            try
            {
                string dll = patch.DeclaringType.Assembly.Location;
                if (string.IsNullOrEmpty(dll)) log.LogInfo($"{name} couldn't be checked, because its mod wasn't loaded from a file");
                else result = MissingCode.In(dll, patch.MetadataToken, typeof(StartOfRound).Assembly);
                if (result != null) log.LogWarning($"{name} uses game code that's gone: {result}");
            }
            catch (Exception e)
            {
                // that doesn't mean anything is missing, so don't treat it as broken
                log.LogInfo($"{name} couldn't be checked: {e.GetType().Name}: {e.Message}");
            }
            return results[patch] = result;
        }
    }
}
