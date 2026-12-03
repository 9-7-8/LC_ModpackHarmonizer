using System.Linq;
using GameNetcodeStuff;
using HarmonyLib;

namespace ModpackHarmonizer.Tweaks
{
    // This part's [HarmonyPatch] classes on the game's own methods. Safety.Setup guards and adds them.

    // every mod has loaded by the time the main menu opens
    [HarmonyPatch(typeof(MenuManager), "Start")]
    internal static class MenuPatch
    {
        static void Postfix()
        {
            Picks.ApplyOnce();
            Clashes.ReportOnce(Roster.Current);
            Lines.Find();
            Net.PutBack();
            Lines.ApplyAll(true);
            // the lines' own settings are bound only now, so show them in LethalConfig too
            LethalConfigSupport.TryRegister(Plugin.Config, null, Plugin.Log, Lines.All.SelectMany(l => new[] { Plugin.Section("Lines") + "/" + l.Spec.Id, Plugin.Section("Lines") + "/" + l.Spec.Id + " by" }).ToArray());
        }
    }

    // GeneralImprovements reads its keys as your player connects, so set them again after that
    [HarmonyPatch(typeof(PlayerControllerB), "ConnectClientToPlayerObject")]
    internal static class KeysAgainPatch
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix() { foreach (var line in Lines.All.Where(l => l.Spec.Type == "key")) line.Apply(false); }
    }

    [HarmonyPatch(typeof(PlayerControllerB), "ConnectClientToPlayerObject")]
    internal static class ConnectedPatch { static void Postfix() => Net.Init(); }
}
