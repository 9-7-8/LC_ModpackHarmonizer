using System;
using System.Collections;
using System.IO;
using System.Linq;
using HarmonyLib;
using Object = UnityEngine.Object;

namespace ModpackHarmonizer.Firing
{
    // Part of the game test (Debug builds only). A mod we do not know, an error in our own code, and our own startup failing.
    internal static partial class SelfTest
    {
        // ---------------- when things go wrong ----------------

        const string BadMod = "ftwp.test.badmod";

        static int BadModCalls => (int)Get(TypeIn(BadMod, "BadMod"), "Calls");

        static bool BadModIsOn => Deciders.PatchesOn(Deciders.EndOfRound).Any(p => p.patch.owner == BadMod);

        static void Throw() => throw new InvalidOperationException("the self-test caused this error on purpose");

        static IEnumerator ErrorsRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            const string Unknown = "Not supported: Pretend Bad Mod.";
            Check("a mod we don't know: the host is warned about it by name", () => Support.Warnings.Any(w => w.StartsWith(Unknown)) ? null : string.Join("; ", Support.Warnings) + " (none)");
            Check("a mod we don't know: it's the only warning", () => Support.Warnings.Count() == 1 ? null : string.Join("; ", Support.Warnings));
            Check("a mod we don't know: the menu says results might be wrong", () => Line("line|wipe.scrap").Note.Contains("Not supported, so this might not be right: Pretend Bad Mod.") ? null : Line("line|wipe.scrap").Note);
            Check("a mod we don't know: its patch is left alone, and the supported mods are still switched", () =>
                !BadModIsOn ? "its patch is off" : Deciders.On(When.EveryoneDied).Count == 1 ? null : $"{Deciders.On(When.EveryoneDied).Count} are on");
            Choose("wipe.scrap", "none");
            int calls = BadModCalls;
            yield return Stock(5);
            yield return EveryoneDies("with a mod we don't know");
            Left("with a mod we don't know", 0, 10);
            Check("a mod we don't know: its own patch still ran, and is still on", () => BadModCalls > calls && BadModIsOn ? null : $"{BadModCalls - calls} times, on: {BadModIsOn}");

            // an error in our own code, for every item, while the ship is being reset
            Choose("fired.gear", "lost", "KeepFurniture (PixL)");
            var faults = new Harmony(Plugin.Guid + ".selftest.fault");
            var keeps = AccessTools.Method(typeof(Splitting), "Keeps", new[] { typeof(GrabbableObject) });
            faults.Patch(keeps, prefix: new HarmonyMethod(typeof(SelfTest), nameof(Throw)));
            yield return Stock();
            yield return GetFired("with an error in our own code");
            faults.Unpatch(keeps, AccessTools.Method(typeof(SelfTest), nameof(Throw)));
            Check("an error in our own code: no items are lost, even ones that should have been", () => Counts() == "10 scrap, 10 gear" ? null : Counts());
            Check("an error in our own code: the host is warned", () => Support.Warnings.Any(w => w.StartsWith("Something went wrong in this mod")) ? null : string.Join("; ", Support.Warnings));
            yield return Stock();
            yield return GetFired("after the error is gone");
            Left("after the error is gone, the choices work again", 10, 0);
            Check("nothing failed to switch", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
        }

        static IEnumerator BrokenRun()
        {
            Check("broken: none of our patches are left", () =>
            {
                var left = Harmony.GetAllPatchedMethods().Where(m => Harmony.GetPatchInfo(m) is Patches i && i.Prefixes.Concat(i.Postfixes).Concat(i.Transpilers).Concat(i.Finalizers)
                    .Any(p => p.owner == Plugin.Guid)).Select(m => m.DeclaringType?.Name + "." + m.Name).ToList();
                return left.Count == 0 ? null : string.Join(", ", left);
            });
            Check("broken: no other mod is switched off", () => Deciders.SwitchedOff.Any() ? "some are" : Deciders.All.Where(Deciders.Installed).FirstOrDefault(d => !PatchesOn(d))?.Name);
            Check("broken: no settings were changed", () => Directory.Exists(BackupsFolder) ? "there's a backup folder" : null);
            Check("broken: the host is told that it's off", () => Support.Warnings.SequenceEqual(new[] { Safety.Off }) ? null : string.Join("; ", Support.Warnings));
            Check("broken: the menu says it's off, and has nothing to pick", () =>
            {
                var menu = new Menu();
                menu.Initialization();
                return menu.Text.Contains("It's OFF") && menu.Names.SequenceEqual(new[] { "Leave" }) ? null : menu.Text;
            });
            Check("broken: nothing can be changed", () => Ask("line|wipe.scrap", "none") == Safety.Off ? null : Ask("line|wipe.scrap", "none"));
            yield return Stock(5);
            yield return EveryoneDies("broken, everyone dies");
            Left("broken: the same as the mods without our patches (run 31)", 10, 10);
            yield return Stock();
            yield return GetFired("broken, fired");
            Left("broken, fired: the same as the mods without our patches (run 31)", 10, 10);
        }
    }
}
