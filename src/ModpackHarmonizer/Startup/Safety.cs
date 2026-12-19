using System;
using System.Reflection;

namespace ModpackHarmonizer.Startup
{
    /// <summary>Reads what the preloader did. This part adds no patches of its own, so nothing here can change another mod.</summary>
    internal static class Safety
    {
        internal static string Off;
        internal const string PreloaderType = "ModpackHarmonizer.Preloader.StartupFix, ModpackHarmonizer.Preloader";

        /// <summary>What the preloader reported (null if it isn't installed).</summary>
        internal static string Result;
        internal static bool Patched, WaitedForMods;
        internal static float ModLoadingSeconds = -1f;

        internal static void Check()
        {
            if (!Settings.BlockSplashSkip.Value) { Off = "It's OFF in the settings (BlockSplashSkip), so FastStartup's splash skip runs as it is (from the next game start)."; return; }
            var fix = Type.GetType(PreloaderType, false);
            if (fix == null)
            {
                Plugin.Log.LogWarning("ModpackHarmonizer.Preloader.dll isn't in BepInEx/patchers, so FastStartup can't be fixed. Install Modpack Harmonizer from its zip again (it has a patchers folder).");
                Off = "It can't work: ModpackHarmonizer.Preloader.dll is missing from BepInEx/patchers. Install Modpack Harmonizer from its zip again.";
                return;
            }
            Result = Read<string>(fix, "Result");
            Patched = Read<bool>(fix, "Patched");
            WaitedForMods = Read<bool>(fix, "WaitedForMods");
            ModLoadingSeconds = Read<float>(fix, "ModLoadingSeconds");
            if (!Patched) Off = Result ?? "FastStartup's splash skip wasn't blocked (see the log).";
        }

        /// <summary>Tells the preloader when the game's first scene has loaded: FastStartup's loop counts its Duration from then.</summary>
        internal static void WatchFirstScene()
        {
            var fix = Type.GetType(PreloaderType, false);
            var told = fix?.GetMethod("FirstSceneLoaded", BindingFlags.Public | BindingFlags.Static);
            if (told == null) { Plugin.Log.LogWarning("The preloader is another version (no FirstSceneLoaded), so FastStartup's loop counts from 2 minutes after the mods have loaded."); return; }
            void Loaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
            {
                UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Loaded;
                try { told.Invoke(null, null); Plugin.Log.LogInfo($"The game's first scene ({scene.name}) has loaded: FastStartup's splash loop counts its Duration from now."); }
                catch (Exception e) { Plugin.Log.LogError($"Couldn't tell the preloader that the first scene has loaded (FastStartup's loop then counts from 2 minutes after the mods have loaded): {e}"); }
            }
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += Loaded;
        }

        static T Read<T>(Type t, string name)
        {
            var f = t.GetField(name, BindingFlags.Public | BindingFlags.Static);
            return f != null && f.GetValue(null) is T v ? v : default;
        }
    }
}
