using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using Mono.Cecil;

namespace ModpackHarmonizer.Preloader
{
    /// <summary>Modpack Harmonizer's preloader (BepInEx/patchers). BepInEx needs TargetDLLs and Patch on a patcher; this one
    /// changes no game file (TargetDLLs is empty). It only sets up <see cref="StartupFix"/> and <see cref="CallFixer"/> before any mod loads.</summary>
    public static class Patcher
    {
        public static IEnumerable<string> TargetDLLs { get; } = new string[0];

        public static void Patch(AssemblyDefinition assembly) { }

        public static void Initialize()
        {
            try { CallFixer.Prepare(); }
            catch (Exception e) { CallFixer.Log.LogError("The v81 call fixer couldn't be set up, so it's off. The mods it fixes load as they are: " + e); CallFixer.Off = "OFF: it couldn't be set up (see the log)."; }
        }

        public static void Finish()
        {
            try { CallFixer.Finish(); } catch (Exception e) { CallFixer.Log.LogError("The v81 call fixer couldn't update FixPluginTypesSerialization's list: " + e); }
            try { StartupFix.Prepare(); }
            catch (Exception e) { StartupFix.Log.LogError("The startup part couldn't be set up, so it's off. FastStartup works as before: " + e); StartupFix.Result = "OFF: it couldn't be set up (see the log)."; }
        }
    }

    /// <summary>Its log lines can be lost when FastStartup's DLL is loaded early (between the preloader and BepInEx's log files
    /// starting: in both test packs the line was missing though the patch was in place; the cause wasn't found), so the plugin's startup part logs <see cref="Result"/> again.
    /// The startup part's fix for FastStartup 1.1.2 (dev.flero.lethal.FastStartup). FastStartup keeps stopping the splash
    /// screen until the game reaches its launch screen, and gives up after its Splashes/Duration setting ("Duration in seconds of
    /// how long the loop runs for before cancelling", 15 by default). But it measures that against Time.realtimeSinceStartup:
    /// seconds since the game started, not since the loop started. The loop starts in FastStartup's own Awake, while BepInEx is
    /// still loading mods. In a big pack, more than 15 seconds have passed by then, so the loop gives up on its first turn and logs
    /// "Failed to remove splash screen: 15 seconds has passed since startup!", and the splash screens aren't skipped.
    /// Counting from when mods have loaded isn't enough either: in the same pack the game then loads for another ~15 to 40 seconds
    /// (LethalLevelLoader's moon bundles, then the first scene) before the launch screen, and the loop gave up again.
    /// The fix: in that one loop, the clock it reads starts when the game's first scene has loaded (Modpack Harmonizer's startup
    /// part says when; it reads 0 before), so the loop keeps going while the game is genuinely still loading, and gives up
    /// Duration seconds after that if the launch screen still hasn't come (what the timeout is for). Its
    /// setting, its config file and the rest of FastStartup are not changed. FastStartup's DLL loads just before its Awake runs,
    /// so the loop is patched the moment the DLL loads; Modpack Harmonizer itself loads much later.</summary>
    public static class StartupFix
    {
        public const string FastStartupAssembly = "FastStartup";
        /// <summary>The harmonizer's settings file and the setting that turns this on or off (the plugin binds it: Startup - General / Enabled).</summary>
        public const string ConfigFileName = "nine78.modpackharmonizer.cfg", Section = "Startup - General", Key = "Enabled";
        internal static readonly ManualLogSource Log = Logger.CreateLogSource("Modpack Harmonizer/Startup");

        /// <summary>What happened, for the terminal menu and the log (read by Modpack Harmonizer's startup part). Null until FastStartup loads.</summary>
        public static string Result;
        /// <summary>True once FastStartup's splash loop has been patched.</summary>
        public static bool Patched;
        /// <summary>True once the loop asked for the time while mods were still loading (so the old clock would have counted that time).</summary>
        public static bool WaitedForMods;
        /// <summary>Seconds from the preloader to the end of mod loading, as the loop first saw it (-1 if unknown).</summary>
        public static float ModLoadingSeconds = -1f;
        /// <summary>Seconds from the preloader to the game's first scene (-1 until then).</summary>
        public static float FirstSceneSeconds = -1f;

        static readonly FieldInfo chainloaderDone = AccessTools.Field(typeof(Chainloader), "_loaded");
        static readonly Stopwatch sinceModsLoaded = new Stopwatch(), sinceFirstScene = new Stopwatch();
        const double NoSceneAfter = 120;
        static readonly Stopwatch sinceStart = Stopwatch.StartNew();

        /// <summary>0.1.42: the part is retired. Its loop kept FastStartup's background thread calling SplashScreen.Stop() all
        /// through the first scene's loading, and two of the 2026-12-18 starts stopped for good in exactly that window (the
        /// loop's give-up line came about 135 s after mod loading, with no first scene). FastStartup now runs unchanged: its loop
        /// gives up on its first turn in a big pack, as before 0.1.2, and the splash screens show for a few seconds. The old
        /// Startup - General / Enabled line in existing settings files is ignored.</summary>
        /// <summary>0.1.46: FastStartup's splash skip is blocked. Its SplashSaver.Start starts a background task that calls
        /// SplashScreen.Stop() in a tight loop (up to its Splashes/Duration, 15 s) while Unity is still drawing the splash and
        /// preloading the first scene. Dumps of frozen starts (2026-12-19, the laptop) all show the main thread stuck in
        /// PerformDrawSplashscreenLoop > PreloadManager::WaitForAllAsyncOperationsToComplete while that thread spins: 9 of 40
        /// froze with the pre-0.1.42 loop fix, and still 1 of 40 with FastStartup alone. Unity's API isn't safe to call from
        /// another thread. So SplashSaver.Start is skipped: the splash screens show for their few seconds and nothing races
        /// the loading. The rest of FastStartup is unchanged. Setting Startup - General / BlockSplashSkip (on by default, read
        /// straight from the file); FastStartup's own Splashes setting doesn't matter either way.</summary>
        internal static void Prepare()
        {
            if (!BlockOn()) { Result = "OFF in the settings (Startup - General / BlockSplashSkip): FastStartup's splash skip runs as it is."; Log.LogInfo("Startup part: splash-skip block off in the settings"); return; }
            Result = "Waiting for FastStartup to load (it isn't installed, or hasn't loaded yet).";
            AppDomain.CurrentDomain.AssemblyLoad += OnLoadBlock;
            foreach (var loaded in AppDomain.CurrentDomain.GetAssemblies())
                if (loaded.GetName().Name == FastStartupAssembly) { OnLoadBlock(null, new AssemblyLoadEventArgs(loaded)); break; }
        }

        public const string BlockKey = "BlockSplashSkip";

        static bool BlockOn()
        {
            try
            {
                var path = Path.Combine(Paths.ConfigPath, ConfigFileName);
                if (!File.Exists(path)) return true;
                bool inSection = false;
                foreach (var raw in File.ReadAllLines(path))
                {
                    var line = raw.Trim();
                    if (line.StartsWith("[")) { inSection = line == "[" + Section + "]"; continue; }
                    if (!inSection || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq > 0 && line.Substring(0, eq).Trim() == BlockKey) return !string.Equals(line.Substring(eq + 1).Trim(), "false", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { }
            return true;
        }

        static void OnLoadBlock(object sender, AssemblyLoadEventArgs args)
        {
            try
            {
                if (args.LoadedAssembly.GetName().Name != FastStartupAssembly) return;
                AppDomain.CurrentDomain.AssemblyLoad -= OnLoadBlock;
                var saver = args.LoadedAssembly.GetType("FastStartup.TimeSavers.SplashSaver");
                var start = saver != null ? AccessTools.Method(saver, "Start") : null;
                if (start == null)
                {
                    Result = "Nothing to do: this FastStartup version has no SplashSaver.Start (FastStartup 1.1.2 has), so it isn't changed.";
                    Log.LogWarning("FastStartup's SplashSaver.Start wasn't found, so its splash skip isn't blocked");
                    return;
                }
                new Harmony("nine78.modpackharmonizer.startup").Patch(start, prefix: new HarmonyMethod(typeof(StartupFix), nameof(SkipSplashSaver)));
                Patched = true;
                Result = "FastStartup's splash skip is blocked: the splash screens show for a few seconds, and nothing calls Unity's splash code from another thread while the game loads (that froze starts).";
                Log.LogInfo(Result);
            }
            catch (Exception e)
            {
                Result = "OFF: FastStartup's splash skip couldn't be blocked (see the log).";
                Log.LogError("FastStartup's splash skip couldn't be blocked: " + e);
            }
        }

        static bool SkipSplashSaver()
        {
            Log.LogInfo("Blocked FastStartup's splash skip (SplashSaver.Start): no background SplashScreen.Stop() calls");
            return false;
        }

        /// <summary>The pre-0.1.42 setup, kept for reference only (nothing calls it).</summary>
        static void PrepareOld()
        {
            if (!SettingOn()) { Result = "OFF in the settings (Startup - General / Enabled), so FastStartup works as before."; Log.LogInfo("Startup part: off in the settings"); return; }
            if (chainloaderDone == null) Log.LogWarning("This BepInEx version doesn't say when mods have finished loading, so FastStartup's loop will count from when it starts instead.");
            AppDomain.CurrentDomain.AssemblyLoad += OnLoad;
            // another preloader may have loaded it already (it's then still before FastStartup's Awake)
            foreach (var loaded in AppDomain.CurrentDomain.GetAssemblies())
                if (loaded.GetName().Name == FastStartupAssembly) { OnLoad(null, new AssemblyLoadEventArgs(loaded)); break; }
        }

        /// <summary>Reads the harmonizer's own setting straight from its file (the plugin that binds it hasn't loaded yet). On by default.</summary>
        static bool SettingOn()
        {
            var path = Path.Combine(Paths.ConfigPath, ConfigFileName);
            if (!File.Exists(path)) return true;
            bool inSection = false;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.StartsWith("[")) { inSection = line == "[" + Section + "]"; continue; }
                if (!inSection || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq > 0 && line.Substring(0, eq).Trim() == Key) return !string.Equals(line.Substring(eq + 1).Trim(), "false", StringComparison.OrdinalIgnoreCase);
            }
            return true;
        }

        static void OnLoad(object sender, AssemblyLoadEventArgs args)
        {
            try
            {
                if (args.LoadedAssembly.GetName().Name != FastStartupAssembly) return;
                AppDomain.CurrentDomain.AssemblyLoad -= OnLoad;
                if (Patched) return;
                PatchLoop(args.LoadedAssembly);
            }
            catch (Exception e)
            {
                Result = "OFF: FastStartup's splash loop couldn't be patched (see the log), so it works as before.";
                Log.LogError("FastStartup's splash loop couldn't be patched, so it works as before: " + e);
            }
        }

        static void PatchLoop(Assembly fastStartup)
        {
            var saver = fastStartup.GetType("FastStartup.TimeSavers.SplashSaver");
            // the loop is a lambda inside SplashSaver.Start: the one method there that both stops the splash screen and reads the clock
            var loops = (saver == null ? new Type[0] : saver.GetNestedTypes(AccessTools.all))
                .SelectMany(t => t.GetMethods(AccessTools.allDeclared))
                .Where(m => Calls(m, "UnityEngine.Rendering.SplashScreen", "Stop") == 1 && Calls(m, "UnityEngine.Time", "get_realtimeSinceStartup") == 1)
                .ToList();
            if (loops.Count != 1)
            {
                Result = "Nothing to do: this FastStartup version's splash loop isn't the one it knows (FastStartup 1.1.2), so it isn't changed.";
                Log.LogWarning("FastStartup's splash loop wasn't found as expected (FastStartup 1.1.2), so it isn't changed.");
                return;
            }
            new Harmony("nine78.modpackharmonizer.startup").Patch(loops[0], transpiler: new HarmonyMethod(typeof(StartupFix), nameof(UseModsLoadedClock)));
            Patched = true;
            Result = "FastStartup: its splash loop counts its Duration from when the game has finished loading (its first scene), not from when the game started.";
            Log.LogInfo(Result);
        }

        static int Calls(MethodInfo m, string type, string name)
        {
            try { return PatchProcessor.ReadMethodBody(m).Count(i => i.Value is MethodInfo c && c.Name == name && c.DeclaringType?.FullName == type); }
            catch { return 0; }
        }

        static IEnumerable<CodeInstruction> UseModsLoadedClock(IEnumerable<CodeInstruction> code)
        {
            var clock = AccessTools.Method(typeof(StartupFix), nameof(SecondsSinceGameLoaded));
            foreach (var i in code)
            {
                if ((i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt) && i.operand is MethodInfo c && c.Name == "get_realtimeSinceStartup" && c.DeclaringType?.FullName == "UnityEngine.Time")
                {
                    i.opcode = OpCodes.Call;
                    i.operand = clock;
                }
                yield return i;
            }
        }

        /// <summary>Called by Modpack Harmonizer's startup part when the game's first scene has loaded (its launch screen's scene).</summary>
        public static void FirstSceneLoaded()
        {
            if (sinceFirstScene.IsRunning) return;
            FirstSceneSeconds = (float)sinceStart.Elapsed.TotalSeconds;
            sinceFirstScene.Start();
        }

        /// <summary>What FastStartup's loop reads instead of Time.realtimeSinceStartup: 0 while the game is still loading (BepInEx
        /// loading mods, then the game loading its first scene), then the seconds since. If the startup part never says the first
        /// scene has loaded (it's missing or broken), the clock starts <see cref="NoSceneAfter"/> seconds after the mods have loaded,
        /// so the loop still ends. Called from FastStartup's own background thread.</summary>
        public static float SecondsSinceGameLoaded()
        {
            if (chainloaderDone != null && !(bool)chainloaderDone.GetValue(null)) { WaitedForMods = true; return 0f; }
            if (!sinceModsLoaded.IsRunning)
            {
                sinceModsLoaded.Start();
                if (chainloaderDone != null) ModLoadingSeconds = (float)sinceStart.Elapsed.TotalSeconds;
            }
            if (sinceFirstScene.IsRunning) return (float)sinceFirstScene.Elapsed.TotalSeconds;
            return (float)Math.Max(0.0, sinceModsLoaded.Elapsed.TotalSeconds - NoSceneAfter);
        }
    }
}
