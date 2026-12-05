using System;
using System.Reflection;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Brutal Company Minus 0.13.22 (DrinkableWater, maintained): DDay.DestroyInstance despawns the Warzone event's DDay object
    /// inside a try/catch that logs "Failed to destroy network objects." on any failure. It's called at every ship leave
    /// (Warzone.OnShipLeave runs for every event, picked or not, from EventManager.ExecuteOnShipLeave) and from its own
    /// StartOfRound.EndGameServerRpc prefix, so when no Warzone happened this round DDay.instance is null and the error is logged
    /// (twice per landing in the friends pack, where No Unfair Traps keeps Warzone out of the pick; queue 5l). It can also be a
    /// DDay that was already despawned, or a client (only the server may despawn).
    /// The fix: a prefix that does what DestroyInstance does when there's nothing to despawn here (Warzone.Active = false) and skips
    /// the despawn; when a spawned DDay exists and this is the server, the original runs as before.</summary>
    internal class BrutalWarzone : ModFix
    {
        internal override string Title => "Brutal Company Minus";
        internal override string Id => "bcmwarzone";
        internal override string ModGuid => "Drinkable.BrutalCompanyMinus";
        internal override string ModName => "Brutal Company Minus";
        internal override string Description => "Brutal Company Minus (DrinkableWater): at every take-off it tries to remove its Warzone event's object even when there was no Warzone, and logs \"Failed to destroy network objects.\" each time. With this on, it only removes the object when there is one to remove; Warzone itself works as before.";
        internal override string MenuText => "Brutal Company Minus: no \"Failed to destroy network objects\" error at take-off when there was no Warzone.";

        static FieldInfo instance, active;

        protected override void Apply(Harmony harmony)
        {
            var dday = ModType("BrutalCompanyMinus.Minus.MonoBehaviours.DDay");
            var warzone = ModType("BrutalCompanyMinus.Minus.Events.Warzone");
            instance = AccessTools.Field(dday, "instance") ?? throw new MissingFieldException(dday.FullName, "instance");
            active = AccessTools.Field(warzone, "Active") ?? throw new MissingFieldException(warzone.FullName, "Active");
            harmony.Patch(Method(dday, "DestroyInstance"), prefix: new HarmonyMethod(typeof(BrutalWarzone), nameof(Prefix)));
            Log.LogInfo("Patched Brutal Company Minus' DDay.DestroyInstance: it only despawns a spawned Warzone object, on the server.");
        }

        static BrutalWarzone Fix => (BrutalWarzone)Array.Find(All, f => f is BrutalWarzone);

        /// <summary>True (run the original) only when there's a spawned DDay and we're the server.</summary>
        internal static bool CanDespawn(Component dday, bool isServer) =>
            dday != null && isServer && dday.GetComponent<NetworkObject>() is NetworkObject no && no != null && no.IsSpawned;

        static bool Prefix()
        {
            try
            {
                var dday = instance.GetValue(null) as Component;
                var nm = NetworkManager.Singleton;
                if (CanDespawn(dday, nm != null && nm.IsServer)) return true;
                active.SetValue(null, false);   // what DestroyInstance does first; nothing to despawn here
                if (dday != null) Fix.Log.LogInfo("Brutal Company Minus: its Warzone object isn't spawned on this side, so it isn't despawned again");
                return false;
            }
            catch (Exception e) { HarmonizerPlugin.Log.LogError($"Brutal Company Minus' Warzone clean-up check went wrong; it runs as before: {e}"); return true; }
        }
    }
}
