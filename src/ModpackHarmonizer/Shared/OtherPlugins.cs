using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;

namespace ModpackHarmonizer
{
    /// <summary>Which installed plugin other mods' code belongs to.</summary>
    internal static class OtherPlugins
    {
        /// <summary>The plugin a patch method comes from, or null. Harmony names can't be used for this: they often don't match
        /// plugin IDs, and some are random.</summary>
        internal static PluginInfo Of(MethodInfo patch)
        {
            var assembly = patch?.DeclaringType?.Assembly;
            // Never "== null" on a plugin. The game destroys the object they're on (unless BepInEx hides it), so Unity says they're all null. They still work
            return assembly == null ? null : Chainloader.PluginInfos.Values.FirstOrDefault(i => !(i.Instance is null) && i.Instance.GetType().Assembly == assembly);
        }
    }
}
