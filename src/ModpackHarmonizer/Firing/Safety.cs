using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.Firing
{
    /// <summary>Keeps our own errors from stopping a round or a lobby. They're always logged, and never hidden. If our patches
    /// can't all be added, none are used, and no other mod is changed.</summary>
    internal static class Safety
    {
        /// <summary>Why this mod is off, or null if everything was set up.</summary>
        internal static string Off;

        const BindingFlags Ours = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;

        internal static void Setup(Harmony harmony)
        {
            var guards = new Harmony(Plugin.Guid + ".guard");
            string doing = "";
            try
            {
                doing = "reading its list of choices";
                OtherMods.LoadRoster();
                doing = "finding its patches";
                var classes = AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly)
                    // only this part's: the other parts are in the same DLL, and patch on their own
                    .Where(t => t.Namespace == typeof(Plugin).Namespace && t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0).ToList();
                // add the handlers first. Once a small method has been built into another one, it may be too late
                foreach (var t in classes)
                    foreach (var m in t.GetMethods(Ours).Where(m => m.Name == "Prefix" || m.Name == "Postfix" || m.Name == "Finalizer"))
                    {
                        doing = $"guarding {t.FullName}.{m.Name}";
                        // ignoring an error here would leave the answer as false, which skips the game's own code
                        if (m.ReturnType != typeof(void)) throw new NotSupportedException("only void patches are guarded");
                        guards.Patch(m, finalizer: new HarmonyMethod(typeof(Safety), nameof(Caught)));
                    }
                foreach (var t in classes)
                {
                    doing = "adding " + t.FullName;
#if DEBUG
                    if (SelfTest.Broken && t == classes[classes.Count - 1]) throw new InvalidOperationException("the self-test broke this on purpose");
#endif
                    harmony.CreateClassProcessor(t).Patch();
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Something went wrong while {doing}, so {Plugin.Name} is off: {e}");
                Off = "It's OFF, because it couldn't be set up. Your other mods haven't been changed, so they might conflict.";
                try { harmony.UnpatchSelf(); }
                catch (Exception e2) { Plugin.Log.LogError($"Some of its patches couldn't be taken out again: {e2}"); }
                Support.Warn(Off);
            }
        }

        static Exception Caught(Exception __exception, MethodBase __originalMethod)
        {
            if (__exception != null) Failed(__originalMethod.DeclaringType?.Name + "." + __originalMethod.Name, __exception);
            return null;
        }

        /// <summary>For things that aren't patches, such as messages and settings.</summary>
        internal static void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Failed(what, e); }
        }

        internal static void Failed(string where, Exception error)
        {
            Plugin.Log.LogError($"{where} went wrong: {error}");
            Support.Warn("Something went wrong in this mod, so other mods might conflict. The game and your other mods are still running. See the log.");
        }
    }
}
