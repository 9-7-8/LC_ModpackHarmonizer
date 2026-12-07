using System;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>LethalPosters 1.2.3 (femboytv; plugin LethalPosters) with CustomPosters 4.0.4 (seechela; plugin CustomPosters). Queue 5cv, the
    /// user's words (2026-12-05): "eventually through mod harmonizer we should make sure it and customposters play nice".
    /// Both read the same poster packs (a "LethalPosters" folder with posters/ and tips/; CustomPosters also takes any child folder that
    /// has them). CustomPosters builds its own posters in the ship and then DESTROYS the game's poster board (HangarShip/Plane.001,
    /// PosterManager.FinalizeRender). LethalPosters only paints that board: its postfixes on StartOfRound.Start and
    /// RoundManager.GenerateNewLevelClientRpc call Patches.UpdateMaterials, which does GameObject.Find("HangarShip/Plane.001")
    /// .GetComponent&lt;MeshRenderer&gt;() with no null check, so once the board is gone it throws a NullReferenceException on every
    /// landing, on every player's game, and the GenerateNewLevelClientRpc postfixes after it (other mods') don't run.
    /// The fix: a prefix on LethalPosters' UpdateMaterials that skips it while the board isn't there. CustomPosters' posters show
    /// (what a player who installed it expects); when CustomPosters has nothing to show it puts the board back and LethalPosters
    /// paints it as before.</summary>
    internal class Posters : ModFix
    {
        internal const string LethalPostersGuid = "LethalPosters", CustomPostersGuid = "CustomPosters";
        internal override string Title => "LethalPosters with CustomPosters";
        internal override string Id => "posters";
        internal override string ModGuid => LethalPostersGuid;
        internal override string ModName => "LethalPosters";
        internal override string Description => "CustomPosters replaces the ship's poster board with its own posters and removes the game's board; LethalPosters then threw an error on every landing trying to paint the board that's gone. With this on, LethalPosters leaves it alone while CustomPosters' posters are up (no errors); if CustomPosters shows nothing, LethalPosters paints the board as before.";
        internal override string MenuText => "LethalPosters with CustomPosters: CustomPosters' posters show, and LethalPosters no longer throws an error on every landing."
            + (Fix.skipped > 0 ? $" Skipped LethalPosters {Fix.skipped} time(s) this session." : "");

        protected override string NothingToDo() => Chainloader.PluginInfos.ContainsKey(CustomPostersGuid) ? null
            : "CustomPosters isn't installed, so LethalPosters has the poster board to itself: nothing to do.";

        int skipped;

        protected override void Apply(Harmony harmony)
        {
            var patches = ModType("LethalPosters.Patches");
            var update = AccessTools.DeclaredMethod(patches, "UpdateMaterials", new[] { typeof(int) }) ?? throw new MissingMethodException(patches.FullName, "UpdateMaterials(int)");
            harmony.Patch(update, prefix: new HarmonyMethod(typeof(Posters), nameof(Prefix)));
            Log.LogInfo("Patched LethalPosters' Patches.UpdateMaterials: it skips painting while CustomPosters has removed the poster board.");
        }

        static bool Prefix()
        {
            try
            {
                if (Fix == null || Fix.Off != null) return true;
                var board = GameObject.Find("HangarShip/Plane.001");
                if (board != null && board.GetComponent<MeshRenderer>() != null) return true;
                if (Fix.skipped++ == 0) Fix.Log.LogInfo("CustomPosters has replaced the ship's poster board, so LethalPosters has nothing to paint: skipped (CustomPosters' posters show).");
                return false;
            }
            catch (Exception e) { Fix?.Log.LogError($"Checking the poster board went wrong; LethalPosters runs as before: {e}"); return true; }
        }

        static Posters Fix => (Posters)Array.Find(All, f => f is Posters);
    }
}
