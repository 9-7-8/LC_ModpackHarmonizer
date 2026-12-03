using System;
using System.Collections.Generic;
using System.Reflection;

namespace ModpackHarmonizer.Firing
{
    /// <summary>Finds patches that use game code that's gone, without running them (see MissingCode). When a patch like that runs,
    /// it stops the code it's on. If that's the code that ends a round, the round never finishes. ConfigurableWipe 0.1.0 did
    /// this in a game test on 2026-11-30. It only checks the patch's own code, not the methods it calls.</summary>
    internal static class Health
    {
        static readonly Dictionary<MethodInfo, string> results = new Dictionary<MethodInfo, string>();

        /// <summary>What's missing, or null if nothing was found. Each patch is only checked once.</summary>
        internal static string Missing(MethodInfo patch)
        {
            if (patch?.DeclaringType == null) return null;
            if (results.TryGetValue(patch, out string result)) return result;
            string name = $"{patch.DeclaringType.FullName}.{patch.Name}";
            try
            {
                string dll = patch.DeclaringType.Assembly.Location;
                if (string.IsNullOrEmpty(dll)) Plugin.Log.LogInfo($"{name} couldn't be checked, because its mod wasn't loaded from a file");
                else result = MissingCode.In(dll, patch.MetadataToken, typeof(StartOfRound).Assembly);
                if (result != null) Plugin.Log.LogWarning($"{name} uses game code that's gone: {result}");
            }
            catch (Exception e)
            {
                // that doesn't mean anything is missing, so don't treat it as broken
                Plugin.Log.LogInfo($"{name} couldn't be checked: {e.GetType().Name}: {e.Message}");
            }
            return results[patch] = result;
        }
    }
}
