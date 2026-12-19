using System;
using System.Reflection;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Hosting a second lobby without restarting the game (2026-12-18, live play: errors on both rehosts, every time). Two
    /// mods keep a static Instance from the first lobby; Unity destroys that object when the lobby closes, but the C# reference stays,
    /// and their null checks compare the reference only (the IL is get_Instance + brtrue, not Unity's == null), so they use the
    /// destroyed object. Each part below clears such a destroyed Instance just before the mod's own code checks it, so the mod makes
    /// a new one as on a fresh start. A live Instance (the same lobby) is never touched.</summary>
    internal static class StaleInstance
    {
        /// <summary>The static Instance property's getter and setter, or an exception naming what's missing.</summary>
        internal static (MethodInfo get, MethodInfo set) Of(Type t)
        {
            var p = AccessTools.DeclaredProperty(t, "Instance") ?? throw new MissingMemberException(t.FullName, "Instance");
            var get = p.GetGetMethod(true); var set = p.GetSetMethod(true);
            if (get == null || set == null || !get.IsStatic) throw new MissingMemberException(t.FullName, "static Instance { get; set; }");
            return (get, set);
        }

        /// <summary>True if it cleared a destroyed Instance.</summary>
        internal static bool Clear(MethodInfo get, MethodInfo set)
        {
            var o = get.Invoke(null, null) as UnityEngine.Object;
            if ((object)o == null || o != null) return false;   // none, or still alive (Unity's own check)
            set.Invoke(null, new object[] { null });
            return true;
        }
    }

    /// <summary>Lethal Hands 23.0.2: LethalHandsNetworker.OnNetworkSpawn, on the host, despawns the old Instance with
    /// Instance?.gameObject...Despawn(true). In a second lobby the old one is destroyed, so .gameObject throws a
    /// NullReferenceException before Instance = this: the new networker is never used, and punches' sounds and item drops (its RPCs)
    /// go to the destroyed one. The fix: a prefix clears a destroyed Instance first.</summary>
    internal class HandsRehost : ModFix
    {
        internal override string Title => "Lethal Hands after rehosting";
        internal override string Id => "handsrehost";
        internal override string ModGuid => "SlapitNow.LethalHands";
        internal override string ModName => "Lethal Hands";
        internal override string Description => "Lethal Hands 23.0.2 keeps its network helper from the last lobby: hosting again without restarting the game, it throws an error as it starts and keeps using the destroyed helper, so punching's sounds and item drops break. With this on, the destroyed helper is forgotten first, so the new one is used. Off: as before.";
        internal override string MenuText => "Hosting again without restarting the game, Lethal Hands uses its new network helper (punch sounds and item drops work)."
            + (Fix.cleared > 0 ? $" Cleared the old helper {Fix.cleared} times this session." : "");

        long cleared;
        static MethodInfo get, set;

        protected override void Apply(Harmony harmony)
        {
            var t = ModType("LethalHands.LethalHandsNetworker");
            (get, set) = StaleInstance.Of(t);
            harmony.Patch(Method(t, "OnNetworkSpawn", Type.EmptyTypes), prefix: new HarmonyMethod(typeof(HandsRehost), nameof(Prefix)));
            Log.LogInfo("Patched Lethal Hands' LethalHandsNetworker.OnNetworkSpawn: a helper destroyed with the last lobby is forgotten first.");
        }

        static void Prefix()
        {
            try { if (Fix.Off == null && StaleInstance.Clear(get, set)) { Fix.cleared++; Fix.Log.LogInfo("Lethal Hands' network helper from the last lobby was destroyed; forgot it, so the new one is used."); } }
            catch (Exception e) { Fix.Log.LogError($"Checking Lethal Hands' old network helper went wrong; its code runs as before: {e}"); }
        }

        static HandsRehost Fix => (HandsRehost)Array.Find(All, f => f is HandsRehost);
    }

    /// <summary>SnowyLib 1.30.0: NightVision.Init (from its PlayerControllerB.ConnectClientToPlayerObject postfix) makes the night-vision
    /// object only when Instance is null, by reference. Its Awake parents it to the local player's camera, so the DontDestroyOnLoad
    /// after it does nothing (not a root object) and it is destroyed with the lobby. In a second lobby, Init skips making a new one
    /// and throws a NullReferenceException at .gameObject (NightVision.cs:21); night vision then has no lights. The fix: a prefix
    /// clears a destroyed Instance first.</summary>
    internal class NightVisionRehost : ModFix
    {
        internal override string Title => "SnowyLib night vision after rehosting";
        internal override string Id => "nightvisionrehost";
        internal override string ModGuid => "Snowlance.SnowyLib";
        internal override string ModName => "SnowyLib";
        internal override string Description => "SnowyLib 1.30.0's night vision is destroyed when a lobby closes but remembered: hosting or joining again without restarting the game, it throws an error and night vision has no lights. With this on, the destroyed one is forgotten first, so SnowyLib makes a new one. Off: as before.";
        internal override string MenuText => "Hosting or joining again without restarting the game, SnowyLib's night vision is made again and works."
            + (Fix.cleared > 0 ? $" Cleared the old one {Fix.cleared} times this session." : "");

        long cleared;
        static MethodInfo get, set;

        protected override void Apply(Harmony harmony)
        {
            var t = ModType("SnowyLib.NightVision");
            (get, set) = StaleInstance.Of(t);
            harmony.Patch(Method(t, "Init", Type.EmptyTypes), prefix: new HarmonyMethod(typeof(NightVisionRehost), nameof(Prefix)));
            Log.LogInfo("Patched SnowyLib's NightVision.Init: night vision destroyed with the last lobby is forgotten first.");
        }

        static void Prefix()
        {
            try { if (Fix.Off == null && StaleInstance.Clear(get, set)) { Fix.cleared++; Fix.Log.LogInfo("SnowyLib's night vision from the last lobby was destroyed; forgot it, so a new one is made."); } }
            catch (Exception e) { Fix.Log.LogError($"Checking SnowyLib's old night vision went wrong; its code runs as before: {e}"); }
        }

        static NightVisionRehost Fix => (NightVisionRehost)Array.Find(All, f => f is NightVisionRehost);
    }
}
