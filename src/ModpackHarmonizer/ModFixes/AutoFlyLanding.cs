using System;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>AutoFlyToCompany during a landing (the owner, as host, on deadline day, 2026-12-12: LethalLevelLoader's "Critical Failure!
    /// Scene 'Outpost31_scene' has no selection entry for ExtendedLevel Gordion!", then Buttery Fixes' "Landed on unknown moon" and our
    /// older-moons dropship stand-in "on 71 Gordion"). AutoFlyToCompany 1.0.1 (Blink.AutoFlyToCompany) has a prefix on
    /// StartMatchLever.Update: on every player's game, every frame, when daysUntilDeadline is 0, the level isn't 3 (Gordion) and
    /// StartOfRound.CanChangeLevels() (not travellingToNewLevel, and inShipPhase), it calls StartOfRound.ChangeLevel(3) on that game alone
    /// (no RPC) and then StartMatchLever.StartGame(). inShipPhase stays true from the lever until the ship's doors open, so
    /// CanChangeLevels() is true for the whole landing: the moon's scene loads, and the dungeon is made, with the game already saying the
    /// level is Gordion. The scene that finishes loading is then the other moon's (Outpost 31's, whose dropship has no ropes), on a level
    /// that says Gordion: no sell desk, LethalLevelLoader's fatal, other mods' moon checks wrong. Its StartGame() does nothing there (the game
    /// refuses to start a landing while a moon scene is loaded or loading).
    /// The fix (a guard): a prefix (first) on AutoFlyToCompany's own patch method skips it while a landing is under way on this game: the
    /// host has begun one (beganLoadingNewLevel), a moon scene is loaded or loading (more than one scene, the game's own test in
    /// StartMatchLever.StartGame), or the moon is being made. It runs as before the moment the landing is over or in orbit, so on the deadline
    /// day it still sends the ship to the Company whenever the game could start a landing there. Each player's game does its own; nothing
    /// is sent.</summary>
    internal class AutoFlyLanding : ModFix
    {
        internal override string Title => "AutoFlyToCompany during a landing";
        internal override string Id => "autoflylanding";
        internal override string ModGuid => RouteRefused.AutoFlyGuid;
        internal override string ModName => "AutoFlyToCompany";
        internal override string Description => "AutoFlyToCompany switches the ship to the Company on the deadline day on each player's game, without telling the others. It also did that while a landing on another moon was already loading, so the crew landed on that moon while the game believed it was the Company: no sell desk, and other mods confused (LethalLevelLoader's \"Critical Failure! Scene ... has no selection entry for ExtendedLevel Gordion\"). With this on, it waits until no landing is under way; in orbit it works as before. Off: as before.";
        internal override string MenuText => "AutoFlyToCompany doesn't switch the moon while a landing is already loading; in orbit it sends the ship to the Company as before."
            + (Fix.held > 0 ? $" Held back for {Fix.held} frames this session." : "");

        long held;

        protected override void Apply(Harmony harmony)
        {
            var t = ModType("AutoFlyToCompany.StartMatchLeverPatch");
            var auto = AccessTools.DeclaredMethod(t, "autoFlyToCompany") ?? throw new MissingMethodException(t.FullName, "autoFlyToCompany");
            harmony.Patch(auto, prefix: new HarmonyMethod(typeof(AutoFlyLanding), nameof(AutoPrefix)) { priority = Priority.First });
            Log.LogInfo("Patched AutoFlyToCompany's StartMatchLeverPatch.autoFlyToCompany: it waits while a landing is under way.");
        }

        /// <summary>True (let AutoFlyToCompany look) unless it would switch the level under a landing that has begun.</summary>
        static bool AutoPrefix()
        {
            try
            {
                if (Fix.Off != null) return true;
                var sor = StartOfRound.Instance;
                var t = TimeOfDay.Instance;
                if (sor == null || t == null || sor.currentLevel == null) return true;
                if (t.daysUntilDeadline != 0 || sor.currentLevel.levelID == 3 || !sor.CanChangeLevels()) return true;   // it does nothing then
                string why = null;
                if (sor.IsServer && sor.beganLoadingNewLevel) why = "the host has begun the landing";
                else if (SceneManager.sceneCount > 1) why = "a moon's scene is loaded or loading";
                else if (RoundManager.Instance != null && RoundManager.Instance.dungeonIsGenerating) why = "the moon is being made";
                if (why == null) return true;
                if (Fix.held++ == 0 || Fix.held % 600 == 0)
                    Fix.Log.LogInfo($"AutoFlyToCompany held back from switching {sor.currentLevel.PlanetName} to the Company: {why} (held {Fix.held} frames).");
                return false;
            }
            catch (Exception e) { Fix.Log.LogError($"Checking AutoFlyToCompany went wrong; it runs as before: {e}"); return true; }
        }

        static AutoFlyLanding Fix => (AutoFlyLanding)Array.Find(All, f => f is AutoFlyLanding);
    }
}
