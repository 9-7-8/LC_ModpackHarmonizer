using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer
{
    /// <summary>How the Firing and Tweaks parts find and guard their own [HarmonyPatch] classes. Each part's Safety still
    /// decides what to do when this throws, and has its own guard (finalizer) and its own Off.</summary>
    internal static class PartPatches
    {
        const BindingFlags Ours = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;

        /// <summary>The [HarmonyPatch] classes in the namespace of <paramref name="plugin"/> only: the other parts are in the
        /// same DLL, and patch on their own.</summary>
        internal static List<Type> Of(Type plugin) => AccessTools.GetTypesFromAssembly(plugin.Assembly)
            .Where(t => t.Namespace == plugin.Namespace && t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0).ToList();

        /// <summary>Puts the guard (a static method of <paramref name="guardType"/>) as a finalizer on every Prefix, Postfix and Finalizer of those classes, before
        /// they're added: once a small method has been built into another one, it may be too late. <paramref name="doing"/>
        /// says which one, if it throws.</summary>
        internal static void Guard(Harmony guards, List<Type> classes, Type guardType, string guardName, ref string doing)
        {
            foreach (var t in classes)
                foreach (var m in t.GetMethods(Ours).Where(m => m.Name == "Prefix" || m.Name == "Postfix" || m.Name == "Finalizer"))
                {
                    doing = $"guarding {t.FullName}.{m.Name}";
                    // ignoring an error here would leave the answer as false, which skips the game's own code
                    if (m.ReturnType != typeof(void)) throw new NotSupportedException("only void patches are guarded");
                    guards.Patch(m, finalizer: new HarmonyMethod(guardType, guardName));
                }
        }
    }
}
