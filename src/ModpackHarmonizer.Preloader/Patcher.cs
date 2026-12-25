using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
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
        /// <summary>BepInEx asks every patcher which game DLLs it changes: none.</summary>
        public static IEnumerable<string> TargetDLLs { get; } = new string[0];

        /// <summary>BepInEx requires the method; with no target DLLs it is never given anything to change.</summary>
        public static void Patch(AssemblyDefinition assembly) { }

        /// <summary>Called by BepInEx before any patcher runs: the v81 call fixer has to be ready before the first mod DLL loads.</summary>
        public static void Initialize()
        {
            try { CallFixer.Prepare(); }
            catch (Exception e) { CallFixer.Log.LogError("The v81 call fixer couldn't be set up, so it's off. The mods it fixes load as they are: " + e); CallFixer.Off = "OFF: it couldn't be set up (see the log)."; }
        }

        /// <summary>Called by BepInEx after every patcher ran, still before any plugin loads.</summary>
        public static void Finish()
        {
            try { CallFixer.Finish(); } catch (Exception e) { CallFixer.Log.LogError("The v81 call fixer couldn't update FixPluginTypesSerialization's list: " + e); }
            try { StartupFix.Prepare(); }
            catch (Exception e) { StartupFix.Log.LogError("The startup part couldn't be set up, so it's off. FastStartup works as before: " + e); StartupFix.Result = "OFF: it couldn't be set up (see the log)."; }
        }
    }

    /// <summary>The startup part's fix for FastStartup 1.1.2 (dev.flero.lethal.FastStartup): its splash skip is blocked (see
    /// <see cref="Prepare"/>). It has to be done from a preloader: FastStartup starts the skip in its own Awake, long before
    /// Modpack Harmonizer's plugin loads, so the patch goes on the moment FastStartup's DLL loads. Log lines written here can
    /// be lost when that DLL is loaded early (between the preloader and BepInEx's log files starting; the cause wasn't found),
    /// so the plugin's startup part logs <see cref="Result"/> again.</summary>
    public static class StartupFix
    {
        /// <summary>The name of FastStartup's DLL, as the game loads it.</summary>
        public const string FastStartupAssembly = "FastStartup";
        /// <summary>The harmonizer's settings file and this part's section in it. <see cref="Key"/> is the part's first on/off setting,
        /// which nothing reads any more (the setting is <see cref="BlockKey"/>); it stays because it is public.</summary>
        public const string ConfigFileName = "nine78.modpackharmonizer.cfg", Section = "Startup - General", Key = "Enabled";
        internal static readonly ManualLogSource Log = Logger.CreateLogSource("Modpack Harmonizer/Startup");

        /// <summary>What happened, for the terminal menu and the log (read by Modpack Harmonizer's startup part). Null until FastStartup loads.</summary>
        public static string Result;
        /// <summary>True once FastStartup's splash skip has been blocked.</summary>
        public static bool Patched;
        /// <summary>Left from the splash-loop fix this part once had: nothing sets it now. It stays because the plugin's startup part reads it by name.</summary>
        public static bool WaitedForMods;
        /// <summary>Left from the splash-loop fix this part once had: nothing sets it now (always -1). It stays because the plugin's startup part reads it by name.</summary>
        public static float ModLoadingSeconds = -1f;
        /// <summary>Seconds from the preloader to the game's first scene (-1 until <see cref="FirstSceneLoaded"/> is called; nothing calls it now).</summary>
        public static float FirstSceneSeconds = -1f;

        static readonly FieldInfo chainloaderDone = AccessTools.Field(typeof(Chainloader), "_loaded");
        static readonly Stopwatch sinceModsLoaded = new Stopwatch(), sinceFirstScene = new Stopwatch();
        const double NoSceneAfter = 120;
        static readonly Stopwatch sinceStart = Stopwatch.StartNew();

        /// <summary>Blocks FastStartup's splash skip. Its SplashSaver.Start starts a background task that calls
        /// SplashScreen.Stop() in a tight loop (up to its Splashes/Duration, 15 s) while Unity is still drawing the splash and
        /// preloading the first scene. Dumps of frozen starts (2026-12-19, the laptop) all show the main thread stuck in
        /// PerformDrawSplashscreenLoop > PreloadManager::WaitForAllAsyncOperationsToComplete while that thread spins: 1 of 40
        /// starts froze with FastStartup alone (9 of 40 with a fix that kept its loop running longer). Unity's API isn't safe to
        /// call from another thread. So SplashSaver.Start is skipped: the splash screens show for their few seconds and nothing
        /// races the loading. The rest of FastStartup is unchanged. Setting Startup - General / BlockSplashSkip (on by default,
        /// read straight from the file); FastStartup's own Splashes setting doesn't matter either way.</summary>
        internal static void Prepare()
        {
            if (!BlockOn()) { Result = "OFF in the settings (Startup - General / BlockSplashSkip): FastStartup's splash skip runs as it is."; Log.LogInfo("Startup part: splash-skip block off in the settings"); return; }
            Result = "Waiting for FastStartup to load (it isn't installed, or hasn't loaded yet).";
            AppDomain.CurrentDomain.AssemblyLoad += OnLoadBlock;
            foreach (var loaded in AppDomain.CurrentDomain.GetAssemblies())
                if (loaded.GetName().Name == FastStartupAssembly) { OnLoadBlock(null, new AssemblyLoadEventArgs(loaded)); break; }
        }

        /// <summary>The setting (in <see cref="Section"/>) that turns the block on or off; the plugin's startup part binds it.</summary>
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
            catch { /* a settings file that can't be read: the default (on) applies */ }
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

        /// <summary>Left from the splash-loop fix this part once had: nothing calls it now. It stays because it is public (an older plugin copy looks it up by name).</summary>
        public static void FirstSceneLoaded()
        {
            if (sinceFirstScene.IsRunning) return;
            FirstSceneSeconds = (float)sinceStart.Elapsed.TotalSeconds;
            sinceFirstScene.Start();
        }

        /// <summary>Left from the splash-loop fix this part once had: nothing calls it now; it stays because it is public. A clock that reads 0 while
        /// the game is still loading (BepInEx loading mods, then the first scene), then the seconds since; without a first scene it
        /// starts <see cref="NoSceneAfter"/> seconds after the mods have loaded.</summary>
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
