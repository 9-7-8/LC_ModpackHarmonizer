using System;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Lethal Radiation 1.2.2 (gamehog44, unmaintained since 2024-02): its postfix on EntranceTeleport.Update
    /// (EntranceTeleportPatch.UpdatePatch) writes the entrance's hover tip on every frame: "[Radiation detected!]" once the apparatus is out,
    /// otherwise "Enter: [LMB]". The game sets "[Near activity detected!]" only when an enemy comes within 7.7 m of the inside of the door
    /// (checked once a second), so the postfix wipes that warning out on the next frame, with or without the apparatus pulled; and after
    /// the apparatus is out, its own on/off flag makes the tip flip between the radiation text and "Enter: [LMB]" every frame. This replaces
    /// that postfix with what it means to do: while the apparatus is out and no enemy is near, the tip says "[Radiation detected!]";
    /// otherwise the game's own tip stands (the enemy warning, or "Enter: [LMB]"). Its damage, blur and the rest are unchanged.
    /// Found while adding Facility Meltdown and Lethal Radiation together (queue 5bm, 2026-12-05); it happens with Lethal Radiation alone.</summary>
    internal class Radiation : ModFix
    {
        internal override string Title => "Lethal Radiation";
        internal override string Id => "lethalradiation";
        internal override string ModGuid => "LethalRadiation";
        internal override string ModName => "Lethal Radiation";
        internal override string Description => "Lethal Radiation (gamehog44): its entrance text replaced the game's \"[Near activity detected!]\" warning on every frame, so that warning never showed, and after the apparatus was pulled its \"[Radiation detected!]\" text flickered. With this on, the radiation text shows while the apparatus is out and no enemy is near the door, and the game's enemy warning shows again. Its damage and blur are unchanged.";
        internal override string MenuText => "Lethal Radiation: the entrance shows the game's \"[Near activity detected!]\" warning again, and \"[Radiation detected!]\" (without flicker) while the apparatus is out.";

        const string RadiationTip = "[Radiation detected!]", EnterTip = "Enter: [LMB]", NearTip = "[Near activity detected!]";
        static FieldInfo docked;
        static bool failed;

        protected override void Apply(Harmony harmony)
        {
            docked = AccessTools.Field(ModType("LethalRadiation.Plugin"), "IsLungDocked") ?? throw new MissingFieldException("LethalRadiation.Plugin", "IsLungDocked");
            harmony.Patch(Method(ModType("LethalRadiation.Patches.EntranceTeleportPatch"), "UpdatePatch"), prefix: new HarmonyMethod(typeof(Radiation), nameof(Prefix)));
            Log.LogInfo("Patched Lethal Radiation's EntranceTeleport.Update postfix: the game's enemy warning stays, the radiation text no longer flickers.");
        }

        /// <summary>Runs instead of Lethal Radiation's postfix. Its arguments, in order: ref bool ___enemyNearLastCheck,
        /// ref bool ___isEntranceToBuilding, ref InteractTrigger ___triggerScript (taken through __args: Harmony would read the
        /// "___" names as fields of an instance this static method doesn't have).</summary>
        static bool Prefix(object[] __args)
        {
            try
            {
                if (!(__args[2] is InteractTrigger trigger) || trigger == null || !(__args[1] is bool entrance) || !entrance) return false;
                bool enemyNear = __args[0] is bool b && b;
                bool pulled = docked.GetValue(null) is bool d && !d;
                if (pulled && !enemyNear) trigger.hoverTip = RadiationTip;
                else if (trigger.hoverTip == RadiationTip) trigger.hoverTip = enemyNear ? NearTip : EnterTip;
                return false;
            }
            catch (Exception e) { if (!failed) { failed = true; HarmonizerPlugin.Log.LogError($"Lethal Radiation's entrance text fix went wrong; its own code runs: {e}"); } return true; }
        }
    }
}
