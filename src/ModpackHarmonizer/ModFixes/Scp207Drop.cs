using System;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>SCP-207 dropped before anyone drank from it (2026-12-18, live play). ItemSCPs 0.1.5's SCP207Behavior.DiscardItem runs the
    /// game's DiscardItem, then resets previousPlayerHeldBy.activatingItem and its "useTZPItem" animation; but previousPlayerHeldBy is only set
    /// in ItemActivate(buttonDown), so for a bottle nobody has started drinking it is null and DiscardItem throws a NullReferenceException
    /// (SCP207Behavior.cs:154). That ends GrabbableObject.DiscardItemOnClient before it tells the other players the bottle was dropped
    /// (on the holder, from PlayerControllerB.DiscardHeldObject), and on the host it ended StartOfRound.OnPlayerDC when a guest left holding
    /// one ("Error while handling player disconnect!": the leaver's body was never moved away and the rest of the disconnect never ran).
    /// The fix: a prefix on SCP207Behavior.DiscardItem: when previousPlayerHeldBy is null, it is set to the player dropping the bottle
    /// (playerHeldBy, still set at that point), so ItemSCPs' own reset applies to that player, as it does after a drink. Nothing else changes.</summary>
    internal class Scp207Drop : ModFix
    {
        internal override string Title => "SCP-207 dropped undrunk";
        internal override string Id => "scp207drop";
        internal override string ModGuid => "ProjectSCP.ItemSCPs";
        internal override string ModName => "ItemSCPs";
        internal override string Description => "ItemSCPs 0.1.5's SCP-207 (the cola bottle) throws an error when it is dropped before anyone drank from it: the drop isn't sent to the other players, and when a player leaves holding one the host's disconnect handling stops halfway. With this on, the bottle's drop resets the player dropping it, as it does after a drink. Off: as before.";
        internal override string MenuText => "Dropping an SCP-207 nobody drank from no longer throws an error (the drop reaches everyone, and a player leaving with one is handled fully)."
            + (Fix.filled > 0 ? $" Filled in the holder {Fix.filled} times this session." : "");

        long filled;
        static AccessTools.FieldRef<object, PlayerControllerB> previous;

        protected override void Apply(Harmony harmony)
        {
            var asm = Chainloader.PluginInfos[ModGuid].Instance?.GetType().Assembly ?? throw new TypeLoadException("ItemSCPs' plugin isn't loaded");
            var type = asm.GetType("ItemSCPs.SCP.SCP207Behavior") ?? throw new TypeLoadException("ItemSCPs.SCP.SCP207Behavior wasn't found");
            var field = AccessTools.DeclaredField(type, "previousPlayerHeldBy") ?? throw new MissingFieldException("SCP207Behavior", "previousPlayerHeldBy");
            if (field.FieldType != typeof(PlayerControllerB)) throw new MissingFieldException("SCP207Behavior.previousPlayerHeldBy isn't a PlayerControllerB");
            previous = AccessTools.FieldRefAccess<object, PlayerControllerB>(field);
            var discard = AccessTools.DeclaredMethod(type, "DiscardItem", Type.EmptyTypes) ?? throw new MissingMethodException("SCP207Behavior", "DiscardItem()");
            harmony.Patch(discard, prefix: new HarmonyMethod(typeof(Scp207Drop), nameof(Prefix)));
            Log.LogInfo("Patched ItemSCPs' SCP207Behavior.DiscardItem: a bottle dropped before a drink resets the player dropping it.");
        }

        static void Prefix(GrabbableObject __instance)
        {
            try
            {
                if (Fix.Off != null || __instance == null) return;
                if ((object)previous(__instance) != null || (object)__instance.playerHeldBy == null) return;
                previous(__instance) = __instance.playerHeldBy;
                Fix.filled++;
            }
            catch (Exception e) { Fix.Log.LogError($"Filling in SCP-207's holder went wrong; ItemSCPs' code runs as before: {e}"); }
        }

        static Scp207Drop Fix => (Scp207Drop)Array.Find(All, f => f is Scp207Drop);
    }
}
