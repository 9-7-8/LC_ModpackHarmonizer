using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Lethal Radiation 1.2.2 (gamehog44, unmaintained since 2024-02): its postfix on EntranceTeleport.Update
    /// (EntranceTeleportPatch.UpdatePatch) writes every outside entrance's hover tip on every frame: "[Radiation detected!]" once the
    /// apparatus is out, otherwise "Enter: [LMB]". The game sets "[Near activity detected!]" when an enemy is within 7.7 m of the inside
    /// of the door (checked once a second), so the postfix wipes that warning out on the next frame, with or without the apparatus pulled
    /// (seen in the 2026-12-05 game run: an enemy at the door, the tip stayed "Enter: [LMB]"). And its on/off flag is one static shared by
    /// all outside entrances, so once the apparatus is out the entrances take turns: with one main entrance and one fire exit, one
    /// always says radiation and the other "Enter: [LMB]"; with an odd number, each flips every frame.
    /// This takes that postfix out of EntranceTeleport.Update and adds one that does what it means to: while the apparatus is out and no
    /// enemy is near, every outside entrance says "[Radiation detected!]"; otherwise the game's own tip stands (the enemy warning, or
    /// "Enter: [LMB]"). Its damage, blur and the rest are unchanged.
    /// (A prefix on Lethal Radiation's postfix itself was tried first: Harmony couldn't compile the patched copy, 2026-12-05.)
    /// Found while adding Facility Meltdown and Lethal Radiation together (queue 5bm, 2026-12-05); it happens with Lethal Radiation alone.</summary>
    internal class Radiation : ModFix
    {
        internal override string Title => "Lethal Radiation";
        internal override string Id => "lethalradiation";
        internal override string ModGuid => "LethalRadiation";
        internal override string ModName => "Lethal Radiation";
        internal override string Description => "Lethal Radiation (gamehog44): its entrance text replaced the game's \"[Near activity detected!]\" warning on every frame, so that warning never showed, and after the apparatus was pulled only some entrances said \"[Radiation detected!]\" (or it flickered). With this on, every entrance shows the radiation text while the apparatus is out and no enemy is near the door, and the game's enemy warning shows again. Its damage and blur are unchanged.";
        internal override string MenuText => "Lethal Radiation: the entrances show the game's \"[Near activity detected!]\" warning again, and \"[Radiation detected!]\" (steady, at every entrance) while the apparatus is out.";

        const string RadiationTip = "[Radiation detected!]", EnterTip = "Enter: [LMB]", NearTip = "[Near activity detected!]";
        static FieldInfo docked;
        static bool failed;

        protected override void Apply(Harmony harmony)
        {
            docked = AccessTools.Field(ModType("LethalRadiation.Plugin"), "IsLungDocked") ?? throw new MissingFieldException("LethalRadiation.Plugin", "IsLungDocked");
            var theirs = Method(ModType("LethalRadiation.Patches.EntranceTeleportPatch"), "UpdatePatch");
            var update = Method(typeof(EntranceTeleport), "Update");
            var info = Harmony.GetPatchInfo(update);
            if (info == null || !info.Postfixes.Any(p => p.PatchMethod == theirs)) throw new InvalidOperationException("Lethal Radiation's EntranceTeleport.Update postfix wasn't found");
            harmony.Patch(update, postfix: new HarmonyMethod(typeof(Radiation), nameof(Postfix)));
            harmony.Unpatch(update, theirs);
            Log.LogInfo("Replaced Lethal Radiation's EntranceTeleport.Update postfix: the game's enemy warning stays, the radiation text is steady at every entrance.");
        }

        /// <summary>Runs instead of Lethal Radiation's postfix.</summary>
        static void Postfix(bool ___enemyNearLastCheck, bool ___isEntranceToBuilding, InteractTrigger ___triggerScript)
        {
            try
            {
                if (___triggerScript == null || !___isEntranceToBuilding) return;
                bool pulled = docked.GetValue(null) is bool d && !d;
                if (pulled && !___enemyNearLastCheck) ___triggerScript.hoverTip = RadiationTip;
                else if (___triggerScript.hoverTip == RadiationTip) ___triggerScript.hoverTip = ___enemyNearLastCheck ? NearTip : EnterTip;
            }
            catch (Exception e) { if (!failed) { failed = true; HarmonizerPlugin.Log.LogError($"Lethal Radiation's entrance text fix went wrong: {e}"); } }
        }
    }
}
