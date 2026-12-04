using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ModpackHarmonizer.Mirror
{
    /// <summary>The MirrorDecor part (added 2026-12-04; was our MirrorDecor v81 Patch 81.0.0, which it replaces): stops MirrorDecor
    /// 1.3.3 from logging "Releasing render texture that is set as Camera.targetTexture!" (when its settings slider is built, and
    /// after going back to the menu with MoreCompany cosmetics). It does nothing without MirrorDecor. ModpackHarmonizer.HarmonizerPlugin
    /// starts it after MirrorDecor has loaded its asset bundle (soft dependency), before any mirror exists.</summary>
    internal static class Plugin
    {
        public const string Guid = HarmonizerPlugin.Guid + ".mirrordecor", Name = HarmonizerPlugin.Name + ": MirrorDecor", Version = HarmonizerPlugin.Version;
        internal const string Title = "MirrorDecor";
        internal const string OldGuid = "nine78.mirrordecor_v81_patch", OldName = "MirrorDecor v81 Patch";
        internal const string MirrorDecorGuid = "quackandcheese.mirrordecor";
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource(HarmonizerPlugin.Name + "/MirrorDecor");

        internal static string Section(string section) => Part.SectionName(Title, section);

        internal static bool MirrorDecor => Chainloader.PluginInfos.ContainsKey(MirrorDecorGuid);

        internal static ConfigEntry<bool> Enabled;

        internal static void Start(ConfigFile config)
        {
            Enabled = config.Bind(Section("General"), "Enabled", true,
                "MirrorDecor: only a mirror in the ship draws into the mirror's picture, and resizing it (its resolution setting) takes it off the camera first. Without this, MirrorDecor 1.3.3 logs \"Releasing render texture that is set as Camera.targetTexture!\". Works from the next game start.");
            LethalConfigSupport.TryRegister(config, null, Log);
            if (!MirrorDecor) { Safety.Off = "MirrorDecor isn't installed, so there's nothing to do."; Log.LogInfo($"{Name}: MirrorDecor isn't installed, nothing to do"); return; }
            if (!Enabled.Value) { Safety.Off = "It's OFF in the settings, so MirrorDecor works as before (from the next game start)."; Log.LogInfo($"{Name}: off in the settings"); return; }
            Safety.Setup(new Harmony(Guid));
            Log.LogInfo($"{Name} {Version} loaded");
        }

        internal static void TurnOff(string why) => Safety.Off = why;
    }
}
