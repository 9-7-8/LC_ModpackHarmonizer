using System;
using System.Reflection;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.ModFixes
{
    /// <summary>SCP-4666 1.2.0 (ProjectSCP) with SnowyLib 1.28.0: ChildSackBehavior.OnPlayerDeath calls SnowyLib's
    /// NetworkHandler.ChangePlayerSizeRpc(ulong, float), which SnowyLib changed to (ulong, float, bool hideScavengerHelmet = false). The
    /// old call no longer exists, so the game can't compile OnPlayerDeath: every death throws MissingMethodException from SCP-4666's
    /// PlayerControllerB.KillPlayer postfix (ChildSackPatches.KillPlayerPostfix, its only caller), outside OnPlayerDeath's own try/catch.
    /// Harmony can't patch OnPlayerDeath itself (it would have to copy the broken call), so this patches its caller: a prefix on
    /// KillPlayerPostfix does what OnPlayerDeath does, with the 3-argument call (false = SnowyLib's own default), and skips the original.</summary>
    internal class Scp4666 : ModFix
    {
        internal override string Title => "SCP-4666";
        internal override string Id => "scp4666";
        internal override string ModGuid => "ProjectSCP.SCP4666";
        internal override string ModName => "SCP-4666";
        internal override string Description => "SCP-4666 (ProjectSCP) with SnowyLib 1.28.0: on every player death it calls a SnowyLib method that SnowyLib has since changed, so every death throws an error. This makes that call the new way (it puts a player shrunk by the sack back to normal size when they die).";
        internal override string MenuText => "SCP-4666: player deaths no longer throw an error (its \"back to normal size\" call is made the way the current SnowyLib wants).";

        static FieldInfo shrunk;
        static PropertyInfo instance;
        static MethodInfo resize;

        protected override void Apply(Harmony harmony)
        {
            var sack = ModType("SCP4666.Items.ChildSackBehavior");
            var patches = ModType("SCP4666.Items.ChildSackPatches");
            var handler = ModType("SnowyLib.NetworkHandler");
            shrunk = AccessTools.Field(sack, "localPlayerSizeChangedFromSack") ?? throw new MissingFieldException(sack.FullName, "localPlayerSizeChangedFromSack");
            instance = AccessTools.Property(handler, "Instance") ?? throw new MissingMemberException(handler.FullName, "Instance");
            resize = AccessTools.Method(handler, "ChangePlayerSizeRpc", new[] { typeof(ulong), typeof(float), typeof(bool) });
            if (resize == null)
            {
                if (AccessTools.Method(handler, "ChangePlayerSizeRpc", new[] { typeof(ulong), typeof(float) }) != null)
                {   // an older SnowyLib that still has the call SCP-4666 makes: nothing to fix
                    Off = "Nothing to do: this SnowyLib still has the call SCP-4666 makes.";
                    Log.LogInfo(Off);
                    return;
                }
                throw new MissingMethodException(handler.FullName, "ChangePlayerSizeRpc(ulong, float, bool)");
            }
            harmony.Patch(Method(patches, "KillPlayerPostfix"), prefix: new HarmonyMethod(typeof(Scp4666), nameof(Prefix)));
            Log.LogInfo("Patched SCP-4666's KillPlayer postfix: it calls SnowyLib's ChangePlayerSizeRpc the 1.28.0 way.");
        }

        /// <summary>OnPlayerDeath, with the 3-argument call. Its own try/catch and log line are kept.</summary>
        static bool Prefix(PlayerControllerB __0)
        {
            try
            {
                if ((bool)shrunk.GetValue(null))
                {
                    shrunk.SetValue(null, false);
                    resize.Invoke(instance.GetValue(null), new object[] { __0.actualClientId, 1f, false });
                }
            }
            catch (Exception e) { HarmonizerPlugin.Log.LogError($"SCP-4666: putting the player back to normal size went wrong: {e}"); }
            return false;
        }
    }
}
