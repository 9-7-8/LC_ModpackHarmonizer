using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Unity.Netcode;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>Shared by the quit fixes: when the game is closed, Netcode's NetworkManager is already gone while other mods'
    /// clean-up still reads NetworkManager.Singleton.IsHost / IsServer. These helpers are those two reads with the null check the
    /// mods left out (no network: not the host, not the server), and a transpiler step that swaps them in.</summary>
    internal static class NoNetwork
    {
        internal static bool IsHost() { var nm = NetworkManager.Singleton; return nm != null && nm.IsHost; }
        internal static bool IsServer() { var nm = NetworkManager.Singleton; return nm != null && nm.IsServer; }

        static readonly MethodInfo singleton = AccessTools.PropertyGetter(typeof(NetworkManager), nameof(NetworkManager.Singleton));
        static readonly MethodInfo isHost = AccessTools.PropertyGetter(typeof(NetworkManager), nameof(NetworkManager.IsHost));
        static readonly MethodInfo isServer = AccessTools.PropertyGetter(typeof(NetworkManager), nameof(NetworkManager.IsServer));

        /// <summary>Each "NetworkManager.Singleton.IsHost" / ".IsServer" pair becomes one call to the helper above; counts them.</summary>
        internal static IEnumerable<CodeInstruction> Swap(IEnumerable<CodeInstruction> code, Action<int> count)
        {
            var list = new List<CodeInstruction>(code);
            int n = 0;
            for (int i = 0; i < list.Count - 1; i++)
            {
                if (!(list[i].opcode == OpCodes.Call && list[i].operand is MethodInfo a && a == singleton)) continue;
                var next = list[i + 1];
                if (!((next.opcode == OpCodes.Callvirt || next.opcode == OpCodes.Call) && next.operand is MethodInfo b)) continue;
                string helper = b == isHost ? nameof(IsHost) : b == isServer ? nameof(IsServer) : null;
                if (helper == null) continue;
                var call = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(NoNetwork), helper)).MoveLabelsFrom(list[i]).MoveBlocksFrom(list[i]);
                list[i] = call;
                list.RemoveAt(i + 1);
                n++;
            }
            count(n);
            return list;
        }
    }

    /// <summary>Rats 1.4.2 (Snowlance): its GrabbableObject.OnDestroy postfix asks Plugin.IsServerOrHost, which reads
    /// NetworkManager.Singleton.IsServer with no null check. Items destroyed while the game closes (after the network is gone) throw a
    /// NullReferenceException each (friends pack 2026-12-05: 2 while quitting). The fix: that getter gets the missing null check (no
    /// network: not the server or host), so those items are just skipped; with a network it answers as before.</summary>
    internal class RatsQuit : ModFix
    {
        internal override string Title => "Rats";
        internal override string Id => "ratsquit";
        internal override string ModGuid => "Snowlance.Rats";
        internal override string ModName => "Rats";
        internal override string Description => "Rats (Snowlance): closing the game logged an error for each item removed after the network was already gone (it asked whether you're the host without checking there's still a game). With this on, that check answers \"no\" when there's no game left; nothing else changes.";
        internal override string MenuText => "Rats: no errors when the game is closed.";

        static int changed;

        protected override void Apply(Harmony harmony)
        {
            var getter = AccessTools.PropertyGetter(ModType("Rats.Plugin"), "IsServerOrHost") ?? throw new MissingMethodException("Rats.Plugin", "get_IsServerOrHost");
            changed = 0;
            harmony.Patch(getter, transpiler: new HarmonyMethod(typeof(RatsQuit), nameof(Transpiler)));
            if (changed != 2) throw new InvalidOperationException($"expected NetworkManager.Singleton.IsServer and .IsHost in Rats' Plugin.IsServerOrHost, changed {changed} (another Rats version?)");
            Log.LogInfo("Patched Rats' Plugin.IsServerOrHost: no network (game closing) = not the host.");
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code) => NoNetwork.Swap(code, n => changed += n);
    }

    /// <summary>Rolling Giant 2.6.3 (SoftDiamond): its GameNetworkManager.StartDisconnect postfix (NetworkPatches.PlayerLeave) reverts
    /// the synced settings and calls CustomConfig.SetCurrentAi, which, after setting the AI settings, reads
    /// NetworkManager.Singleton.IsHost / IsServer with no null check before resetting live giants. When the game is closed the network
    /// is already gone: a NullReferenceException ("Error while disconnecting", friends pack 2026-12-05). The fix: those two reads get
    /// the missing null check (no network: not the host, so there are no giants to reset); the settings part runs as before.</summary>
    internal class RollingGiantQuit : ModFix
    {
        internal override string Title => "Rolling Giant";
        internal override string Id => "rollinggiantquit";
        internal override string ModGuid => "nomnomab.rollinggiant";
        internal override string ModName => "Rolling Giant";
        internal override string Description => "Rolling Giant (SoftDiamond): closing the game logged \"Error while disconnecting\" (after restoring its settings it asked whether you're the host without checking there's still a game). With this on, that check answers \"no\" when there's no game left; its settings are restored as before.";
        internal override string MenuText => "Rolling Giant: no error when the game is closed.";

        static int changed;

        protected override void Apply(Harmony harmony)
        {
            var set = Method(ModType("RollingGiant.Settings.CustomConfig"), "SetCurrentAi");
            changed = 0;
            harmony.Patch(set, transpiler: new HarmonyMethod(typeof(RollingGiantQuit), nameof(Transpiler)));
            if (changed != 2) throw new InvalidOperationException($"expected NetworkManager.Singleton.IsHost and .IsServer in Rolling Giant's CustomConfig.SetCurrentAi, changed {changed} (another Rolling Giant version?)");
            Log.LogInfo("Patched Rolling Giant's CustomConfig.SetCurrentAi: no network (game closing) = not the host, so no giants to reset.");
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code) => NoNetwork.Swap(code, n => changed += n);
    }

    /// <summary>Emergency Dice Updated 1.14.2 (slayer6409): Networker.OnNetworkDespawn first sets Networker.Instance = null and then calls
    /// StartOfRoundPatch.ResetSettingsShared, which uses Networker.Instance part-way through (resetAudioPlaces, MimicTrackers). So it
    /// throws a NullReferenceException there (friends pack 2026-12-05, while leaving), and the resets after that line never run: flying,
    /// meteors, the ship-lever shake, the select menu, neck effects and the networker's coroutines can carry into the next lobby.
    /// The fix: a prefix that does the same two steps in the order the mod needs (reset while the networker is still there, then clear
    /// Instance) and skips the original. NetworkBehaviour.OnNetworkDespawn, which the original calls last, is empty in Netcode.</summary>
    internal class DiceQuit : ModFix
    {
        internal override string Title => "Emergency Dice";
        internal override string Id => "dicequit";
        internal override string ModGuid => "Theronguard.EmergencyDice";
        internal override string ModName => "Emergency Dice Updated";
        internal override string Description => "Emergency Dice Updated (slayer6409): when leaving a game, its reset of dice effects failed half-way with an error (it cleared its network helper before using it), so some effects (flying, meteors, lever shake and more) could carry into the next lobby. With this on, the reset runs fully, in the right order.";
        internal override string MenuText => "Emergency Dice: dice effects reset fully when you leave a game, with no error.";

        static FieldInfo instance;
        static MethodInfo reset;

        protected override void Apply(Harmony harmony)
        {
            var networker = ModType("MysteryDice.Networker");
            instance = AccessTools.Field(networker, "Instance") ?? throw new MissingFieldException(networker.FullName, "Instance");
            reset = Method(ModType("MysteryDice.Patches.StartOfRoundPatch"), "ResetSettingsShared");
            if (reset.GetParameters().Length != 0) throw new MissingMethodException("StartOfRoundPatch", "ResetSettingsShared()");
            harmony.Patch(Method(networker, "OnNetworkDespawn"), prefix: new HarmonyMethod(typeof(DiceQuit), nameof(Prefix)));
            Log.LogInfo("Patched Emergency Dice's Networker.OnNetworkDespawn: settings reset before its Instance is cleared.");
        }

        static bool Prefix(object __instance)
        {
            bool mine;
            try { mine = ReferenceEquals(instance.GetValue(null), __instance); }
            catch (Exception e) { HarmonizerPlugin.Log.LogError($"Emergency Dice's despawn check went wrong; it runs as before: {e}"); return true; }
            try { reset.Invoke(null, null); }
            catch (TargetInvocationException e) { UnityEngine.Debug.LogException(e.InnerException ?? e); }   // the mod's own error, shown as it would be
            finally { if (mine) instance.SetValue(null, null); }
            return false;
        }
    }
}
