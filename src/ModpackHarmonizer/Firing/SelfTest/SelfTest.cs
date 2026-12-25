using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModpackHarmonizer.Firing
{
    /// <summary>The automated game test (--ftwp-selftest). It hosts a LAN lobby on its own save, then checks what's really left
    /// after team deaths and being fired, and quits. During a test, mods that haven't passed yet can also be put in charge.
    /// --ftwp-alone: with no other firing or team death mods, the results have to match the normal game.
    /// --ftwp-control: our patches are off, so it shows what the other mods do by themselves.
    /// Otherwise, it puts each installed mod in charge, one at a time, in one lobby.
    /// --ftwp-transpilers: the same, but only the two mods whose transpilers look for code that another mod might change.
    /// --ftwp-connect: those two with Scrap Insurance installed, before and after it's bought.
    /// --ftwp-menu-wipe and --ftwp-menu-fired: picks each choice for that event, as someone at the terminal would. These are the
    /// tests a choice has to pass to be marked as tested in the roster.
    /// --ftwp-menu-split: scrap and gear chosen separately when fired, with each mod, and the normal game, deciding the rest.
    /// --ftwp-guest: what a guest does with the host's settings, without a second player. It can't test the messages between players.
    /// --ftwp-extras: Company R&amp;D's and Lategame Upgrades' settings for being fired, changed through the menu and checked by what's left.
    /// --ftwp-terminal: types the command at the real terminal and uses the menu there. Also who can make changes, and the PIN.
    /// --ftwp-errors: a mod we don't know (tools/bad_mod), and an error in our own code while the crew is fired.
    /// --ftwp-broken: our own startup fails partway through. Everything has to work as it does without us.
    /// --ftwp-more: Lethal Company Enhancer, ConfigurableWipe and DontLoseAllScrap, each deciding after a team death, with every other mod installed.
    /// --ftwp-one: only one mod for each event. --ftwp-two: two for team deaths, as in our main example (one saves about half, and the
    /// other saves all), and one for being fired.
    /// --ftwp-owned: with KeepFurniture but not KeepUnlocks, furniture, suits and ship upgrades are lost separately. Also checks what's saved.
    /// --ftwp-strict (with any of these): only use what's marked as tested, as in normal play.
    /// This file runs the test and sets things up; each other file in this folder holds one group of tests.</summary>
    internal static partial class SelfTest
    {
        const string SaveName = "FiringTeamWipeSelfTest", ScrapName = "Metal sheet", GearName = "Shovel";

        static bool HasFlag(string flag) => Environment.GetCommandLineArgs().Contains(flag);
        internal static readonly bool Wanted = HasFlag("--ftwp-selftest");
        /// <summary>Use choices and mods that haven't been marked as tested yet.</summary>
        internal static readonly bool Untested = Wanted && !HasFlag("--ftwp-strict");
        internal static readonly bool Broken = Wanted && HasFlag("--ftwp-broken");
        internal static readonly bool Control = Wanted && HasFlag("--ftwp-control");
        static readonly bool Alone = Wanted && HasFlag("--ftwp-alone"), Connect = Wanted && HasFlag("--ftwp-connect"),
            MenuWipe = Wanted && HasFlag("--ftwp-menu-wipe"), MenuFired = Wanted && HasFlag("--ftwp-menu-fired"), MenuSplit = Wanted && HasFlag("--ftwp-menu-split"), Guest = Wanted && HasFlag("--ftwp-guest"), Extras = Wanted && HasFlag("--ftwp-extras"), AtTerminal = Wanted && HasFlag("--ftwp-terminal"), Errors = Wanted && HasFlag("--ftwp-errors"), More = Wanted && HasFlag("--ftwp-more"), One = Wanted && HasFlag("--ftwp-one"), Two = Wanted && HasFlag("--ftwp-two"), OwnedOnly = Wanted && HasFlag("--ftwp-owned"),
            Transpilers = Connect || (Wanted && HasFlag("--ftwp-transpilers"));

        static readonly List<string> results = new List<string>(), errors = new List<string>();
        static int passed, failed;
        static string ResultsFile => Path.Combine(Paths.BepInExRootPath, "FiringTeamWipe-selftest.txt");
        static string SaveFile => Path.Combine(Application.persistentDataPath, SaveName);
        static string BackupsFolder => Path.Combine(Paths.ConfigPath, "FiringTeamWipePatcher-backups");

        static StartOfRound Ship => StartOfRound.Instance;
        static List<UnlockableItem> Unlockables => Ship.unlockablesList.unlockables;

        // ---------------- running the test ----------------

        internal static void Start(MonoBehaviour runner)
        {
            // XP is in LCGeneralSaveData, which every save shares. If this can't be done, the exception stops the test from starting
            var harmony = new Harmony(Plugin.Guid + ".selftest");
            var skip = new HarmonyMethod(typeof(SelfTest), nameof(Skip)) { priority = Priority.First };
            foreach (var (type, method) in new[] { (typeof(HUDManager), "SetPlayerLevel"), (typeof(GameNetworkManager), "SaveLocalPlayerValues") })
                harmony.Patch(AccessTools.Method(type, method) ?? throw new MissingMethodException(type.Name, method), prefix: skip);
            Application.logMessageReceived += (text, stack, type) =>
            {
                if (type == LogType.Exception && (text + stack).Contains("ModpackHarmonizer.Firing")) errors.Add(text + "\n" + stack);
            };
            runner.StartCoroutine(Guard());
            runner.StartCoroutine(Watchdog());
        }

        /// <summary>Test deaths mustn't change the player's real XP.</summary>
        static bool Skip() => false;

        static IEnumerator Watchdog()
        {
            yield return new WaitForSecondsRealtime(1500f);
            Check("finished in time", () => "it took more than 25 minutes");
            Finish();
        }

        /// <summary>Runs the test, and reports an exception as a failure instead of stopping without a result.</summary>
        static IEnumerator Guard()
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(Run());
            while (stack.Count > 0)
            {
                object next;
                try
                {
                    if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                    next = stack.Peek().Current;
                }
                catch (Exception e) { Check("no exceptions in the test", () => e.ToString()); break; }
                if (next is IEnumerator inner) stack.Push(inner);
                else yield return next;
            }
            Check("no exceptions from this mod", () => errors.Count == 0 ? null : $"{errors.Count}; the first: {errors[0]}");
            Finish();
        }

        static void Check(string name, Func<string> test)
        {
            string problem;
            try { problem = test(); } catch (Exception e) { problem = e.ToString(); }
            if (problem == null) passed++; else failed++;
            results.Add(problem == null ? "pass  " + name : $"FAIL  {name}: {problem}");
            Plugin.Log.LogInfo("[SELFTEST] " + results[results.Count - 1]);
        }

        static void Note(string text) { results.Add("NOTE  " + text); Plugin.Log.LogInfo("[SELFTEST] NOTE " + text); }

        static void Finish()
        {
            string head = failed > 0 ? $"{failed} FAILED, {passed} passed" : passed == 0 ? "1 FAILED: nothing was checked" : $"ALL PASSED ({passed})";
            File.WriteAllLines(ResultsFile, new[] { head + (Control ? " [control: our patches are off]" : Alone ? " [alone]" : "") + (Untested ? "" : " [strict]") }.Concat(results));
            if (File.Exists(SaveFile)) File.Delete(SaveFile);
            Application.Quit();
        }

        static IEnumerator Until(Func<bool> ok, float seconds)
        {
            for (float end = Time.realtimeSinceStartup + seconds; !ok() && Time.realtimeSinceStartup < end;) yield return null;
        }

        static IEnumerator Run()
        {
            PreInitSceneScript pre = null;
            yield return Until(() => (pre = Object.FindObjectOfType<PreInitSceneScript>()) != null, 90f);
            if (pre == null) { Check("launch screen", () => "it never appeared"); yield break; }
            yield return new WaitForSecondsRealtime(2f);
            pre.ChooseLaunchOption(false); // LAN
            MenuManager menu = null;
            yield return Until(() => (menu = Object.FindObjectOfType<MenuManager>()) != null && !menu.isInitScene && GameNetworkManager.Instance != null, 90f);
            yield return new WaitForSecondsRealtime(3f);

            // its own save, never one of the player's
            if (File.Exists(SaveFile)) File.Delete(SaveFile);
            GameNetworkManager.Instance.currentSaveFileName = SaveName;
            GameNetworkManager.Instance.lobbyHostSettings = new HostSettings("Firing and team wipe self-test", false);
            GameNetworkManager.Instance.StartHost();
            yield return Until(() => Ship?.localPlayerController != null && Ship.inShipPhase && TimeOfDay.Instance != null, 120f);
            Check("in the ship as host, on the test save", () => Ship?.localPlayerController == null ? "not in the ship"
                : !Session.IsHost ? "not the host" : GameNetworkManager.Instance.currentSaveFileName != SaveName ? GameNetworkManager.Instance.currentSaveFileName : null);
            if (failed > 0) yield break;
            yield return new WaitForSecondsRealtime(12f);
            Check(Broken ? "this mod couldn't be set up, on purpose" : "this mod could be set up", () => !Broken ? Safety.Off : Safety.Off == null ? "it could" : null);

            if (Alone) yield return AloneRun();
            else if (Control) yield return ControlRun();
            else if (Guest) yield return GuestRun();
            else if (Extras) yield return ExtrasRun();
            else if (AtTerminal) yield return TerminalRun();
            else if (Errors) yield return ErrorsRun();
            else if (More) yield return MoreRun();
            else if (One) yield return OneRun();
            else if (Two) yield return TwoRun();
            else if (OwnedOnly) yield return OwnedRun();
            else if (Broken) yield return BrokenRun();
            else if (MenuWipe || MenuFired || MenuSplit)
            {
                Settings.Enabled.ConfigFile.SaveOnConfigSet = false; // what's picked isn't kept for the next run
                CheckLines();
                ReadMenu();
                if (MenuWipe) yield return MenuWipeRun();
                else if (MenuFired) yield return MenuFiredRun();
                else yield return MenuSplitRun();
                Check("nothing failed to switch during the test", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
            }
            else yield return EachInCharge();
        }

        // ---------------- setting things up ----------------

        static List<GrabbableObject> Aboard(string name) => Object.FindObjectsOfType<GrabbableObject>()
            .Where(g => g.IsSpawned && g.itemProperties.itemName == name && (g.isInShipRoom || g.transform.IsChildOf(Ship.elevatorTransform))).ToList();

        static string Counts() => $"{Aboard(ScrapName).Count} scrap, {Aboard(GearName).Count} gear";

        /// <summary>Clears any left over from earlier, then puts 10 of each in the ship. Each piece of scrap is worth 10. The
        /// first few pieces of scrap are old, as if they were already on the ship before this round.</summary>
        static IEnumerator Stock(int old = 0)
        {
            foreach (var item in Aboard(ScrapName).Concat(Aboard(GearName))) item.NetworkObject.Despawn();
            yield return new WaitForSecondsRealtime(1f);
            foreach (string name in new[] { ScrapName, GearName })
            {
                var item = Ship.allItemsList.itemsList.FirstOrDefault(i => i != null && i.itemName == name);
                if (item == null) { Check("find the item " + name, () => "there's no such item"); continue; }
                for (int n = 0; n < 10; n++)
                {
                    var at = Ship.elevatorTransform.position + Ship.elevatorTransform.rotation * new Vector3(-2f + n % 5 * 0.4f, 1f, -6f + n / 5 * 0.3f);
                    var g = Object.Instantiate(item.spawnPrefab, at, Quaternion.identity, Ship.elevatorTransform).GetComponent<GrabbableObject>();
                    g.fallTime = 0f;
                    g.isInShipRoom = g.isInElevator = true;
                    g.NetworkObject.Spawn();
                    if (!item.isScrap) continue;
                    g.SetScrapValue(10);
                    g.scrapPersistedThroughRounds = n < old;
                }
            }
            yield return new WaitForSecondsRealtime(3f);
            Check("set up: 10 scrap and 10 gear in the ship, of the right kinds", () => Counts() != "10 scrap, 10 gear" ? Counts()
                : !Aboard(ScrapName)[0].itemProperties.isScrap || Aboard(GearName)[0].itemProperties.isScrap ? "they're the wrong kinds"
                : Aboard(ScrapName).Count(g => g.scrapPersistedThroughRounds) != old ? $"{Aboard(ScrapName).Count(g => g.scrapPersistedThroughRounds)} pieces are old, not {old}" : null);
        }

        static void FullDeadline()
        {
            TimeOfDay.Instance.timeUntilDeadline = TimeOfDay.Instance.totalTime * TimeOfDay.Instance.quotaVariables.deadlineDaysAmount;
            TimeOfDay.Instance.UpdateProfitQuotaCurrentTime();
        }

        /// <summary>The round's seed, saved after landing.</summary>
        static int seed;

        /// <summary>Lands, then kills the only player, and lets the game do the rest.</summary>
        static IEnumerator EveryoneDies(string what)
        {
            FullDeadline(); // so the days that pass don't get the crew fired
            int moon = Array.FindIndex(Ship.levels, l => l.sceneName == "Level1Experimentation");
            if (Ship.currentLevelID != moon)
            {
                Ship.ChangeLevelServerRpc(moon, Object.FindObjectOfType<Terminal>().groupCredits);
                yield return new WaitForSecondsRealtime(12f);
            }
            Ship.currentLevel.currentWeather = LevelWeatherType.None;
            Ship.StartGameServerRpc();
            yield return Until(() => Ship.shipHasLanded, 180f);
            Check(what + ": landed", () => Ship.shipHasLanded ? null : "it didn't land");
            yield return new WaitForSecondsRealtime(4f);
            string before = Counts();
            seed = Ship.randomMapSeed;
            bool died = false;
            Ship.allowLocalPlayerDeath = true;
            Ship.localPlayerController.KillPlayer(Vector3.zero);
            yield return Until(() => died = Ship.allPlayersDead, 10f);
            Check(what + ": everyone really died", () => died ? null : "the game doesn't think so");
            yield return Until(() => Ship.inShipPhase && !Ship.localPlayerController.isPlayerDead, 180f);
            yield return new WaitForSecondsRealtime(12f);
            Check(what + ": the round finished, and the player is alive in orbit", () => Ship.inShipPhase && !Ship.localPlayerController.isPlayerDead ? null : "no");
            // nothing after this could work, and someone would be left looking at a stuck game
            if (!Ship.inShipPhase) throw new TimeoutException(what + ": the round never finished, so the test stopped here");
            Note($"{what}: {before} before, {Counts()} after. Seed {seed}{(Ship.randomMapSeed == seed ? "" : $", and then {Ship.randomMapSeed}")}");
        }

        static IEnumerator GetFired(string what)
        {
            FullDeadline();
            string before = Counts();
            Ship.ManuallyEjectPlayersServerRpc();
            yield return new WaitForSecondsRealtime(3f);
            Check(what + ": being fired has started", () => Ship.firingPlayersCutsceneRunning ? null : "it hasn't");
            if (!Control && !Alone && !Broken)
                Check(what + ": nothing can be changed now", () => Ask("line|fired.suits", "anything") == "You can't change these right now." ? null : "it can");
            yield return Until(() => !Ship.firingPlayersCutsceneRunning && Ship.inShipPhase, 120f);
            yield return new WaitForSecondsRealtime(12f);
            Check(what + ": it's over, and the quotas are reset", () => !Ship.firingPlayersCutsceneRunning && Ship.inShipPhase && TimeOfDay.Instance.timesFulfilledQuota == 0 ? null : "no");
            Note($"{what}: {before} before, {Counts()} after");
        }

        static int Find(string name) => Unlockables.FindIndex(u => u.unlockableName == name);

        static int Copies(int id) => Unlockables[id].unlockableType == 0
            ? Object.FindObjectsOfType<UnlockableSuit>().Count(s => s.syncedSuitID.Value == id)
            : Object.FindObjectsOfType<PlaceableShipObject>().Count(p => p.unlockableID == id && p.parentObject != null);

        /// <summary>Owned furniture has to be inside the ship or in storage. Existing isn't enough: PersistentPurchasesRewritten
        /// put some outside the ship, and earlier tests still counted it as kept.</summary>
        static void InPlace(string what, params int[] ids)
        {
            foreach (int id in ids.Where(i => Unlockables[i].hasBeenUnlockedByPlayer && Copies(i) > 0))
                Check($"{what}: {Unlockables[id].unlockableName} is inside the ship", () =>
                {
                    var inside = Ship.shipInnerRoomBounds.bounds;
                    inside.Expand(1f);
                    var at = Object.FindObjectsOfType<PlaceableShipObject>().Where(p => p.unlockableID == id && p.parentObject != null).Select(p => p.placeObjectCollider.transform.position).ToList();
                    return at.All(inside.Contains) ? null : $"it's at {string.Join(", ", at)}, and the ship is {inside}";
                });
        }

        static Vector3 Spot(int id) => Object.FindObjectsOfType<PlaceableShipObject>().First(p => p.unlockableID == id && p.parentObject != null).placeObjectCollider.transform.position;

        static IEnumerator Buy(int id)
        {
            if (Copies(id) == 0 && Unlockables[id].inStorage)
            {
                Ship.ReturnUnlockableFromStorageServerRpc(id);
                yield return new WaitForSecondsRealtime(4f);
            }
            if (Copies(id) == 0)
            {
                var terminal = Object.FindObjectOfType<Terminal>();
                terminal.groupCredits = Mathf.Max(terminal.groupCredits, 5000);
                Ship.BuyShipUnlockableServerRpc(id, terminal.groupCredits - 1);
                yield return new WaitForSecondsRealtime(4f);
            }
            Check($"set up: one {Unlockables[id].unlockableName}, unlocked", () => Copies(id) == 1 && Unlockables[id].hasBeenUnlockedByPlayer ? null
                : $"there are {Copies(id)}, unlocked {Unlockables[id].hasBeenUnlockedByPlayer}");
        }

        /// <summary>Uses the same code as the terminal. Returns the answer the player would see.</summary>
        static string Ask(string id, string value, List<string> agreed = null) =>
            Options.Change(NetworkManager.ServerClientId, new Ask { Id = id, Value = value, Agreed = agreed ?? new List<string>() });

        static Shown Line(string id) => Options.ForMenu().FirstOrDefault(o => o.Id == id);

        /// <summary>Owned, even if it's in storage. Stored furniture is taken out of the ship.</summary>
        static bool Kept(int id) => Unlockables[id].hasBeenUnlockedByPlayer && (Copies(id) == 1 || (Copies(id) == 0 && Unlockables[id].inStorage));

        static bool PatchesOn(Decider d) => d.Methods.All(m => Deciders.PatchesOn(m).Any(p => p.patch.owner == d.Owner));
        static bool AnyPatchOn(Decider d) => d.Methods.Any(m => Deciders.PatchesOn(m).Any(p => p.patch.owner == d.Owner));

        const string InsuranceId = "com.github.WhiteSpike.ScrapInsurance";

        static object Insurance(string method) => BepInEx.Bootstrap.Chainloader.PluginInfos[InsuranceId].Instance.GetType().Assembly
            .GetType("ScrapInsurance.Misc.ScrapInsuranceBehaviour", true).GetMethod(method).Invoke(null, null);

        static bool Insured() => (bool)Insurance("GetScrapInsuranceStatus");
    }
}

