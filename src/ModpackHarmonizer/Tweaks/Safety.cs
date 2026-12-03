using System;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;

namespace ModpackHarmonizer.Tweaks
{
    /// <summary>Keeps our own errors from stopping a round or a lobby. They're always logged, never hidden. If our patches
    /// can't all be added, none are used, and no other mod is changed.</summary>
    internal static class Safety
    {
        /// <summary>Why this mod is off, or null.</summary>
        internal static string Off;

        const BindingFlags Ours = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;

        internal static void Setup(Harmony harmony, ConfigFile config)
        {
            var guards = new Harmony(Plugin.Guid + ".guard");
            string doing = "";
            try
            {
                doing = "reading its list of shared tweaks";
                Lines.Load(config);
                doing = "finding its patches";
                var classes = AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly)
                    // only this part's: the other parts are in the same DLL, and patch on their own
                    .Where(t => t.Namespace == typeof(Plugin).Namespace && t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0).ToList();
                foreach (var t in classes)
                    foreach (var m in t.GetMethods(Ours).Where(m => m.Name == "Prefix" || m.Name == "Postfix" || m.Name == "Finalizer"))
                    {
                        doing = $"guarding {t.FullName}.{m.Name}";
                        if (m.ReturnType != typeof(void)) throw new NotSupportedException("only void patches are guarded");
                        guards.Patch(m, finalizer: new HarmonyMethod(typeof(Safety), nameof(Caught)));
                    }
                foreach (var t in classes) { doing = "adding " + t.FullName; harmony.CreateClassProcessor(t).Patch(); }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Something went wrong while {doing}, so {Plugin.Name} is off: {e}");
                Off = "It's OFF, because it couldn't be set up. Your other mods haven't been changed.";
                try { harmony.UnpatchSelf(); }
                catch (Exception e2) { Plugin.Log.LogError($"Some of its patches couldn't be taken out again: {e2}"); }
            }
        }

        static Exception Caught(Exception __exception, MethodBase __originalMethod)
        {
            if (__exception != null) Plugin.Log.LogError($"{__originalMethod.DeclaringType?.Name}.{__originalMethod.Name} went wrong: {__exception}");
            return null;
        }

        internal static void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Plugin.Log.LogError($"{what} went wrong: {e}"); }
        }

        internal static bool Check(string what, Func<bool> test)
        {
            try { return test(); }
            catch (Exception e) { Plugin.Log.LogError($"{what} went wrong: {e}"); return false; }
        }
    }
}
