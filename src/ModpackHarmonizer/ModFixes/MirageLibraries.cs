using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Mirage's helper libraries (D36 test, 2026-12-24: "Mirage LoadFrom FSharp.Core.dll at main menu (file exists)").
    /// Mirage 1.29 loads six DLLs from Mirage.Core's folder (System.Threading.Channels, FSharp.Core, Collections.Pooled, IcedTasks,
    /// SileroVAD, FSharpPlus) with Assembly.LoadFrom on a worker thread, one after another, and only then starts its startup coroutine.
    /// If any one LoadFrom throws, the rest aren't loaded and the startup never runs: Mirage does nothing that session and guests are
    /// told it's missing. It throws when that DLL was already loaded another way before Mirage got to it: FixPluginTypesSerialization
    /// (pulled in by bbepis-BepInExPack, which a cosmetics mod listed) hands Unity every .NET DLL under BepInEx/plugins, and Unity
    /// loads them itself at startup; a mod that reads Mirage's types early makes BepInEx's resolver load FSharp.Core from the same file.
    /// Only Mirage.Core ships FSharp.Core in this pack (all its zips checked), so there is one copy, loaded early.
    /// The fix: a prefix on InitializeMirage.LoadDependencies does the same loads, in the same order, from the same folder, but skips a
    /// library that is already loaded, and a failed load is logged (with the reason) and the next one is still tried, so Mirage's
    /// startup always runs. When nothing was loaded early, it does exactly what Mirage does.</summary>
    internal class MirageLibraries : ModFix
    {
        internal override string Title => "Mirage libraries";
        internal override string Id => "miragelibraries";
        internal override string ModGuid => "qwbarch.Mirage";
        internal override string ModName => "Mirage";
        internal override string Description => "Mirage 1.29 loads its six helper DLLs (FSharp.Core and others) on startup and gives up on its whole startup if one of them was already loaded another way (another mod, or FixPluginTypesSerialization loading every plugin DLL early): then Mirage does nothing that session and guests are told it's missing. With this on, a library that's already loaded is used as it is, a failed one is logged and the rest still load, and Mirage's startup runs. Off: as before.";
        internal override string MenuText => "Mirage's helper libraries (FSharp.Core and others) load even when one was already loaded early, so Mirage's startup always runs. "
            + (ran ? $"This session: {loaded} loaded, {already} already loaded" + (failed > 0 ? $", {failed} failed (see the log)." : ".") : "This session Mirage hasn't loaded them yet.");

        static readonly string[] Libraries = { "System.Threading.Channels.dll", "FSharp.Core.dll", "Collections.Pooled.dll", "IcedTasks.dll", "SileroVAD.dll", "FSharpPlus.dll" };
        static readonly object gate = new object();
        static bool ran;
        static int loaded, already, failed;
        static Func<string> coreDirectory;

        protected override void Apply(Harmony harmony)
        {
            var type = ModType("Mirage.Plugin.InitializeMirage");
            var method = AccessTools.DeclaredMethod(type, "LoadDependencies") ?? throw new MissingMethodException(type.FullName, "LoadDependencies");
            var core = ModType("Mirage.Core.Plugin.Plugin");
            var getter = AccessTools.PropertyGetter(core, "Directory") ?? throw new MissingMethodException(core.FullName, "Directory");
            coreDirectory = () => (string)getter.Invoke(null, null);
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(MirageLibraries), nameof(Prefix)));
            Log.LogInfo("Patched Mirage's InitializeMirage.LoadDependencies: a helper library that's already loaded is used as it is, and one failed load doesn't stop Mirage's startup.");
        }

        /// <summary>In place of Mirage's LoadDependencies (on Mirage's worker thread).</summary>
        static bool Prefix()
        {
            try
            {
                string dir = coreDirectory();
                lock (gate)
                {
                    ran = true;
                    foreach (var file in Libraries)
                    {
                        string name = Path.GetFileNameWithoutExtension(file), path = dir + "/" + file;   // the path Mirage uses
                        var have = Loaded(name);
                        if (have != null) { already++; Fix.Log.LogInfo($"Mirage library {file}: already loaded ({Where(have)}), used as it is."); continue; }
                        try { Assembly.LoadFrom(path); loaded++; }
                        catch (Exception e)
                        {
                            have = Loaded(name);   // loaded meanwhile from the same file (another thread): that's fine
                            if (have != null) { already++; Fix.Log.LogInfo($"Mirage library {file}: loaded meanwhile ({Where(have)}), used as it is."); continue; }
                            failed++;
                            Fix.Log.LogError($"Mirage library {file} couldn't be loaded from {path} (file there: {File.Exists(path)}); Mirage's startup still runs: {e.GetType().Name}: {e.Message}");
                        }
                    }
                    Fix.Log.LogInfo($"Mirage's libraries: {loaded} loaded, {already} already loaded, {failed} failed.");
                }
                return false;
            }
            catch (Exception e)
            {
                Fix.Log.LogError($"Mirage libraries check went wrong; Mirage loads them itself as before: {e}");
                return true;
            }
        }

        static Assembly Loaded(string name) => AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
        {
            try { return string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase); } catch { return false; }
        });

        static string Where(Assembly a)
        {
            try { var v = a.GetName().Version; string loc = a.Location; return $"{v}, " + (string.IsNullOrEmpty(loc) ? "no file" : Path.GetFileName(Path.GetDirectoryName(loc)) + "/" + Path.GetFileName(loc)); }
            catch { return "unknown"; }
        }

        static MirageLibraries Fix => (MirageLibraries)Array.Find(All, f => f is MirageLibraries);
    }
}
