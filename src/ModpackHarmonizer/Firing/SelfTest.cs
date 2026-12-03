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
    /// --ftwp-extras: Company R&D's and Lategame Upgrades' settings for being fired, changed through the menu and checked by what's left.
    /// --ftwp-terminal: types the command at the real terminal and uses the menu there. Also who can make changes, and the PIN.
    /// --ftwp-errors: a mod we don't know (tools/bad_mod), and an error in our own code while the crew is fired.
    /// --ftwp-broken: our own startup fails partway through. Everything has to work as it does without us.
    /// --ftwp-more: Lethal Company Enhancer, ConfigurableWipe and DontLoseAllScrap, each deciding after a team death, with every other mod installed.
    /// --ftwp-one: only one mod for each event. --ftwp-two: two for team deaths, as in our main example (one saves about half, and the
    /// other saves all), and one for being fired.
    /// --ftwp-owned: with KeepFurniture but not KeepUnlocks, furniture, suits and ship upgrades are lost separately. Also checks what's saved.
    /// --ftwp-strict (with any of these): only use what's marked as tested, as in normal play.</summary>
    internal static class SelfTest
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
                : !Settings.IsHost ? "not the host" : GameNetworkManager.Instance.currentSaveFileName != SaveName ? GameNetworkManager.Instance.currentSaveFileName : null);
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

        // ---------------- the tests ----------------

        /// <summary>It has to do nothing by itself.</summary>
        static IEnumerator AloneRun()
        {
            Check("alone: no mods that can be in charge, and nothing switched off", () =>
                Deciders.All.Any(Deciders.Installed) ? "found " + Deciders.All.First(Deciders.Installed).Name : Deciders.SwitchedOff.Any() ? "patches are off" : null);
            Check("alone: none of our patches are on the methods that decide what's lost", () =>
            {
                var ours = new[] { Deciders.EndOfRound, Deciders.Furniture, Deciders.ResetShip, Deciders.FiredSequence, Deciders.SavedValues, Deciders.Unlockables, Deciders.DeleteKey }
                    .Where(m => Deciders.PatchesOn(m).Any(p => p.patch.owner.StartsWith(Plugin.Guid))).Select(m => m.Name).ToList();
                return ours.Count == 0 ? null : string.Join(", ", ours);
            });
            Check("alone: no warnings, nothing in the menu, and no backup folder", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings)
                : Options.ForMenu().Count > 0 ? string.Join("; ", Options.ForMenu().Select(o => o.Section + ": " + o.Label)) : Directory.Exists(BackupsFolder) ? "there's a backup folder" : null);
            yield return Stock(5);
            yield return EveryoneDies("alone, everyone dies");
            Check("alone: a team death loses all the scrap and keeps the gear, as in the normal game", () => Counts() == "0 scrap, 10 gear" ? null : Counts());
            int tv = Find("Television"), suit = Find("Hazard suit");
            Check("find the television and the hazard suit", () => tv >= 0 && suit >= 0 ? null : $"{tv}, {suit}");
            if (tv < 0 || suit < 0) yield break;
            yield return Buy(tv);
            yield return Buy(suit);
            yield return Stock();
            yield return GetFired("alone, fired");
            Check("alone: being fired loses everything, as in the normal game", () => Counts() == "0 scrap, 0 gear" && Copies(tv) == 0 && Copies(suit) == 0 ? null
                : $"{Counts()}, {Copies(tv)} televisions, {Copies(suit)} hazard suits");
        }

        static IEnumerator ControlRun()
        {
            foreach (var d in Deciders.All.Where(Deciders.Installed)) Note($"installed: {d.Name} ({d.When}), all its patches are there: {PatchesOn(d)}");
            yield return Stock(5);
            yield return EveryoneDies("control, everyone dies");
            int tv = Find("Television"), suit = Find("Hazard suit");
            if (tv >= 0) yield return Buy(tv);
            if (suit >= 0) yield return Buy(suit);
            yield return Stock();
            yield return GetFired("control, fired");
            if (tv >= 0 && suit >= 0) Note($"control, fired: {Copies(tv)} televisions and {Copies(suit)} hazard suits left");
            Note("the normal game leaves 0 scrap and 10 gear after a team death, and nothing after being fired. Anything else is another mod's doing");
        }

        static IEnumerator EachInCharge()
        {
            foreach (var d in Deciders.All) Note($"{d.When}: {d.Name}: {(Deciders.Supported(d) ? "can be in charge" : Deciders.Installed(d) ? "installed, but can't be in charge" : "not installed")}");
            foreach (string w in Support.Warnings) Note("warning: " + w);
            Check("nothing failed to switch at the start", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
            foreach (When when in Enum.GetValues(typeof(When)))
                Check($"{when}: before anyone picks, the first mod on the list is in charge", () =>
                {
                    var mods = Deciders.For(when);
                    return mods.Count < 2 ? $"only {mods.Count} can be in charge, so this doesn't test anything" : OnlyThisIsOn(mods[0]);
                });
            Check("there's no backup folder, because no settings have changed", () => Directory.Exists(BackupsFolder) ? "there is one" : null);
            foreach (var f in OtherMods.Find()) Note($"found: {f.Mod.Metadata.Name}: {f.Entry.Definition.Key} = {f.Entry.GetSerializedValue()}");

            var died = Deciders.For(When.EveryoneDied).ToList();
            if (Transpilers)
            {
                bool insurance = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.github.WhiteSpike.ScrapInsurance");
                Check(Connect ? "Scrap Insurance is installed" : "Scrap Insurance isn't installed", () => insurance == Connect ? null : "that's wrong, so this doesn't test anything");
                died = died.Where(d => d.Owner == "LCNoPropsLost" || d.Owner == "butterystancakes.lethalcompany.safesoloscrap").ToList();
                Check("both mods are here to test", () => died.Count == 2 ? null : string.Join(", ", died.Select(d => d.Name)));
            }
            foreach (var d in died)
            {
                PutInCharge(d);
                if (d.Owner == "LethalCompany.MrHydralisk.SaveOurLoot")
                {
                    // also shows that a setting changed in the lobby is used straight away. Its rolls can't change these results
                    foreach (string each in new[] { "0", "1" })
                    {
                        SetOther("MrHydralisk.SaveOurLoot", "SaveAllChance", "0");
                        SetOther("MrHydralisk.SaveOurLoot", "SaveEachChance", each);
                        yield return Stock(5);
                        yield return EveryoneDies($"{d.Name}, SaveEachChance {each}");
                        Check($"{d.Name} in charge, with SaveEachChance changed to {each} in this lobby", () => Counts() == (each == "0" ? "0 scrap, 10 gear" : "10 scrap, 10 gear") ? null : Counts());
                    }
                    continue;
                }
                if (Connect)
                {
                    Check($"{d.Name}: its transpiler runs before Scrap Insurance's", () => Connections.RunsFirst(d.Owner, InsuranceId) ? null : "it doesn't");
                    Check($"{d.Name}: insurance isn't on", () => Insured() ? "it is" : null);
                }
                yield return Stock(5);
                yield return EveryoneDies(d.Name);
                Check($"{d.Name} in charge: its own rule decided what was left", () =>
                {
                    int scrap = Aboard(ScrapName).Count, gear = Aboard(GearName).Count;
                    switch (d.Owner)
                    {
                        case "ascendtv.lethal.ScrapLossBalancer": // 12.5% of 100 by default, taking whole items worth 10
                            return (scrap == 8 || scrap == 9) && gear == 10 ? null : Counts();
                        case "butterystancakes.lethalcompany.safesoloscrap": // keeps only the old scrap
                            return scrap == 5 && Aboard(ScrapName).All(g => g.scrapPersistedThroughRounds) && gear == 10 ? null : Counts();
                        case "PreventLoosingScrap": // loses it all by default
                        case "mom.llama.enhancer":
                            return scrap == 0 && gear == 10 ? null : Counts();
                        default:
                            return scrap == 10 && gear == 10 ? null : Counts();
                    }
                });
                Check($"{d.Name}: it was still the only one on afterwards", () => OnlyThisIsOn(d));
                if (!Connect) continue;
                // Safe Solo Scrap would only save 5, so all 10 can only be saved by the insurance
                yield return Stock(5);
                Check($"{d.Name}: insurance turns on, as if it had been bought", () => { Insurance("TurnOnScrapInsurance"); return Insured() ? null : "it didn't"; });
                yield return EveryoneDies(d.Name + ", insured");
                Check($"{d.Name} in charge, insured: all the scrap is saved", () => Counts() == "10 scrap, 10 gear" ? null : Counts());
                Check($"{d.Name}: the insurance was used up", () => Insured() ? "it's still on" : null);
            }

            int tv = Find("Television"), suit = Find("Hazard suit");
            Check("find the television and the hazard suit", () => tv >= 0 && suit >= 0 ? null : $"{tv}, {suit}");
            if (tv < 0 || suit < 0) yield break;
            foreach (var d in Transpilers ? new List<Decider>() : Deciders.For(When.Fired).ToList())
            {
                PutInCharge(d);
                yield return Buy(tv);
                yield return Buy(suit);
                yield return Stock();
                yield return GetFired(d.Name);
                yield return new WaitForSecondsRealtime(6f); // these can buy things back a few seconds later
                Note($"{d.Name}: {Copies(tv)} televisions, {Copies(suit)} hazard suits");
                Check($"{d.Name} in charge: its own rule decided what was left, with nothing doubled", () =>
                {
                    // PixL's skips the part that removes items too. KeepUnlocks only keeps suits by default
                    string items = d.Owner == "PixL.KeepFurniture" ? "10 scrap, 10 gear" : "0 scrap, 0 gear";
                    int tvs = d.Owner == "butterystancakes.lethalcompany.keepunlocks" ? 0 : 1;
                    return Counts() == items && Copies(tv) == tvs && Copies(suit) == 1 ? null
                        : $"{Counts()}, {Copies(tv)} televisions, {Copies(suit)} hazard suits; expected {items}, {tvs}, 1";
                });
                Check($"{d.Name}: it was still the only one on afterwards", () => OnlyThisIsOn(d));
            }

            // turned off and on again, in the same lobby
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false; // only for this run
            Settings.Enabled.Value = false;
            Check("turning it off puts every patch back", () => Deciders.SwitchedOff.Any() ? "some are still off"
                : Deciders.All.Where(Deciders.Supported).FirstOrDefault(d => !PatchesOn(d))?.Name);
            Check("and they're all in their original order", PatchOrder.Difference);
            if (Connect) Check("turning it off undoes both connections", () => new[] { "LCNoPropsLost", "butterystancakes.lethalcompany.safesoloscrap" }
                .FirstOrDefault(o => Connections.RunsFirst(o, InsuranceId)));
            Settings.Enabled.Value = true;
            foreach (When when in Enum.GetValues(typeof(When)))
                Check($"{when}: turning it on again leaves only the mod in charge on", () => OnlyThisIsOn(Deciders.InCharge(when)));
            Check("nothing failed to switch during the test", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
        }

        // ---------------- picking what happens ----------------

        /// <summary>Every line that should be in the menu is there, and no others.</summary>
        static void CheckLines()
        {
            foreach (var o in Options.ForMenu())
            {
                Note($"menu: {o.Section} > {(o.Parent == "" ? "" : o.Parent + " > ")}{o.Label}: {o.Value}");
                foreach (var p in o.Picks.Where(_ => o.Id.StartsWith("line|")))
                    Note($"    {(p.Now ? "(now) " : "")}{p.Text}{(p.Off == "" ? "" : $" ({p.Off})")}{(p.Changes.Count == 0 ? "" : " [also changes " + string.Join("; ", p.Changes) + "]")}");
            }
            Check("ScienceBird Tweaks finished loading, so these results include its patches", () =>
                OtherMods.Setting("ScienceBird", Moon) is Found f && OtherMods.InUse(f) ? null : "it didn't");
            Check("the menu has a line for everything an installed mod affects, and no others", () =>
            {
                var shown = Options.ForMenu().Where(o => o.Id.StartsWith("line|")).Select(o => o.Id.Substring(5)).ToList();
                var wanted = OtherMods.Roster.Lines.Where(l => l.Entries.Any(e => !e.Blocked && OtherMods.Installed(e.Mod) != null)).Select(l => l.Id).ToList();
                // if its only mods aren't deciding, there's nothing in use to show
                wanted.Remove("fired.placement");
                shown.Remove("fired.placement");
                string missing = string.Join(", ", wanted.Except(shown)), extra = string.Join(", ", shown.Except(wanted));
                return missing == "" && extra == "" ? null : $"missing: {missing}. Extra: {extra}";
            });
        }

        /// <summary>Opens every page of the real terminal menu, except ones that would change something, and checks what it says.</summary>
        static void ReadMenu()
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var copy = Options.ForMenu();
            long first = timer.ElapsedMilliseconds;
            timer.Restart();
            Options.ForMenu();
            long second = timer.ElapsedMilliseconds;
            timer.Restart();
            Support.NotSupported();
            long unsupported = timer.ElapsedMilliseconds;
            timer.Restart();
            OtherMods.LookAgain();
            OtherMods.Find();
            Note($"building the menu took {first} ms, then {second} ms, for {copy.Count} lines. Looking for unsupported mods took {unsupported} ms, and finding settings took {timer.ElapsedMilliseconds} ms");
            string before = string.Join("\n", copy.Select(o => o.Id + o.Value));
            Menu.Source = () => copy;
            Check("every page of the real menu can be opened and read", ReadPages);
            Menu.Source = Options.ForMenu;
            Check("reading the menu changed nothing", () => string.Join("\n", Options.ForMenu().Select(o => o.Id + o.Value)) == before ? null : "something changed");
        }

        static string ReadPages()
        {
            var menu = new Menu();
            menu.Initialization();
            string main = menu.Text;
            Note("page:\n" + main);
            if (!main.Contains(Options.Wiped) || !main.Contains(Options.Fired)) return "the two sections aren't on the first page";
            string[] never = { "Leave", "Change them all", "Change it again" };
            var pages = new HashSet<string> { main };
            var todo = new Queue<List<int>>();
            todo.Enqueue(new List<int>());
            while (todo.Count > 0 && pages.Count < 400)
            {
                var path = todo.Dequeue();
                menu.Initialization();
                foreach (int step in path) menu.Pick(step);
                for (int i = 0; i < menu.Names.Count; i++)
                {
                    string name = menu.Names[i];
                    // only follow lines that open another page
                    if (never.Contains(name) || name == "Back" || name == "Enter the PIN" || menu.IsChange(i)) continue;
                    menu.Pick(i);
                    if (pages.Add(menu.Text))
                    {
                        Note("page:\n" + menu.Text);
                        todo.Enqueue(path.Concat(new[] { i }).ToList());
                    }
                    menu.Initialization();
                    foreach (int step in path) menu.Pick(step);
                }
            }
            Note($"{pages.Count} pages");
            string odd = pages.FirstOrDefault(p => p.Contains("{value}") || p.Contains(": ?"));
            return odd != null ? "a page has a value missing:\n" + odd : pages.Count >= 400 ? "there are too many pages to check" : null;
        }

        /// <summary>Picks a choice, agreeing to whatever else it says will change, then checks that nothing else did.</summary>
        static void Choose(string lineId, string choiceId, string wantedMod = null) => Check($"pick {lineId} = {choiceId}", () =>
        {
            string id = "line|" + lineId;
            var lines = Options.ForMenu().Where(o => o.Id.StartsWith("line|")).ToDictionary(o => o.Id, o => o);
            if (!lines.TryGetValue(id, out var line)) return "there's no such line";
            var pick = line.Picks.FirstOrDefault(p => p.Id == choiceId);
            if (pick == null) return "there's no such choice";
            if (pick.Off != "") return "it can't be picked: " + pick.Off;
            if (pick.Changes.Count > 0)
            {
                Note($"{lineId} = {choiceId} also changes {string.Join("; ", pick.Changes)}");
                Ask(id, choiceId);
                if (Options.ForMenu().Any(o => lines.TryGetValue(o.Id, out var old) && old.Value != o.Value)) return "it changed without agreeing to the other changes";
            }
            string answer = Ask(id, choiceId, pick.Changes);
            var now = Line(id);
            if (now?.Picks.FirstOrDefault(p => p.Now)?.Id != choiceId) return $"it's \"{now?.Value}\". The answer was: {answer}";
            if (answer != $"{now.Label}: {now.Value}.") return "the answer was: " + answer;
            if (now.Value != pick.Text) return $"it said \"{pick.Text}\", but it's \"{now.Value}\"";
            var when = lineId.StartsWith("fired") ? When.Fired : When.EveryoneDied;
            var on = Deciders.On(when);
            Note($"{lineId} = {choiceId}: \"{now.Value}\", {now.Note}");
            return on.Count > 1 ? "more than one is on: " + string.Join(", ", on.Select(d => d.Name))
                : wantedMod != null && (on.FirstOrDefault() ?? Deciders.NormalGame).Name != wantedMod ? $"{on.FirstOrDefault()?.Name ?? "nothing"} is on, not {wantedMod}" : null;
        });

        /// <summary>How many of 10 pieces Save Our Loot can save, using the same random numbers as its code. Its first one is for
        /// saving everything. The dead player's body counts as scrap and can come anywhere in the list, so it can use any of the next 11.</summary>
        static List<int> Rolls(float chance)
        {
            var random = new System.Random(seed + 369);
            random.NextDouble(); // never Skip(1): LINQ can skip it without making the roll, so every later one would be wrong
            return WithBody(random, n => n >= 1f - chance);
        }

        /// <summary>The same for Lethal Company Enhancer's coin flips. It doesn't roll for saving everything first.</summary>
        static List<int> Flips() => WithBody(new System.Random(seed + 83), n => n > 0.49);

        static List<int> WithBody(System.Random random, Func<double, bool> isSaved)
        {
            var saved = new List<bool>();
            for (int i = 0; i < 11; i++) saved.Add(isSaved(random.NextDouble()));
            return saved.Select(body => saved.Count(s => s) - (body ? 1 : 0)).Distinct().ToList();
        }

        static void Left(string what, int scrap, int gear) => Check($"{what}: {scrap} scrap and {gear} gear are left", () => Counts() == $"{scrap} scrap, {gear} gear" ? null : Counts());

        static IEnumerator MenuWipeRun()
        {
            foreach (string choice in new[] { "all", "valuelosteach", "valuelost", "old", "valuesaved", "each", "none" })
            {
                Choose("wipe.scrap", choice);
                if (choice == "valuesaved") SetOther("MrHydralisk.SaveOurLoot", "SaveAllChance", "0"); // its 25% chance to save everything would hide the results
                yield return Stock(5);
                yield return EveryoneDies("scrap = " + choice);
                int scrap = choice == "all" ? 10 : choice == "old" ? 5 : choice == "none" ? 0
                    : choice == "valuesaved" ? 2 // 25%, and each piece is worth 10: it stops once less than 25 is left
                    : -1; // the rest are checked below
                if (choice == "valuelost" || choice == "valuelosteach")
                    Check($"scrap = {choice}: about 12.5% of its value is lost, and no gear", () => (Aboard(ScrapName).Count == 8 || Aboard(ScrapName).Count == 9) && Aboard(GearName).Count == 10 ? null : Counts());
                else if (choice == "each")
                    Check("scrap = each: the same number are left as its random numbers save at 50%", () =>
                        Rolls(0.5f).Contains(Aboard(ScrapName).Count) && Aboard(GearName).Count == 10 ? null : $"{Counts()}, not {string.Join(" or ", Rolls(0.5f))}");
                else Left("scrap = " + choice, scrap, 10);
                if (choice == "old") Check("scrap = old: it's the old scrap", () => Aboard(ScrapName).All(g => g.scrapPersistedThroughRounds) ? null : "some of it's new");
            }

            // when several mods can do the same thing, only the first is usually picked. Each one has to work when it's the one deciding
            foreach (var (owner, name) in new[] { ("KeepScrap", "KeepScrap (Dammsugare)"), ("LCNoPropsLost", "LCNoPropsLost") })
            {
                Settings.Died.Value = owner;
                Choose("wipe.scrap", "all", name);
                yield return Stock(5);
                yield return EveryoneDies("scrap = all, with " + name);
                Left("scrap = all, with " + name, 10, 10);
            }

            // gear and scrap together, with Save Our Loot doing both
            Choose("wipe.gear", "eachlost", "Save Our Loot");
            SetOther("MrHydralisk.SaveOurLoot", "EquipmentLossChance", "1"); // other gear, such as the clipboard, would change anything in between
            Choose("wipe.scrap", "all", "Save Our Loot");
            yield return Stock(5);
            yield return EveryoneDies("scrap = all, gear = eachlost");
            Left("scrap = all, gear = eachlost at 100%", 10, 0);
            Check("LethalWashing only protects scrap now", () => Connections.GearIsOn ? null : "it doesn't");
            // LethalWashing still has to keep scrap worth nothing. ScienceBird Tweaks would keep it too
            SetOther("ScienceBird.ScienceBirdTweaks", "Keep Worthless Scrap", "false");
            Choose("wipe.scrap", "none", "Save Our Loot");
            yield return Stock(5);
            Aboard(ScrapName)[0].SetScrapValue(0);
            yield return EveryoneDies("scrap = none, gear = eachlost, with one piece of scrap worth nothing");
            Left("only the scrap worth nothing is saved, by LethalWashing", 1, 0);
            Choose("wipe.gear", "all");
            yield return NormalGame(When.EveryoneDied);
            Check("LethalWashing is back to normal, because nothing can lose gear now", () => Connections.GearIsOn ? "it isn't" : null);
            yield return Stock(5);
            yield return EveryoneDies("the normal game");
            Left("every supported mod off", 0, 10);
        }

        static IEnumerator NormalGame(When when)
        {
            Settings.InCharge(when).Value = Deciders.NormalGame.Owner;
            Check($"{when}: every supported mod is off", () => Deciders.On(when).Count == 0 ? null : string.Join(", ", Deciders.On(when).Select(d => d.Name)));
            yield return null;
        }

        static IEnumerator MenuFiredRun()
        {
            int tv = Find("Television"), suit = Find("Hazard suit"), teleporter = Find("Teleporter");
            Check("find the television, hazard suit and teleporter", () => tv >= 0 && suit >= 0 && teleporter >= 0 ? null : $"{tv}, {suit}, {teleporter}");
            if (tv < 0 || suit < 0 || teleporter < 0) yield break;
            // each step changes one thing, then checks them all: the line, the choice, then what's left
            // tools/plan_test goes through the same choices in the same order
            var steps = new (string line, string choice, int tvs, int suits, int teleporters, int scrap, int gear)[]
            {
                (null, "what's used before anyone picks", 1, 1, 1, 10, 10),
                ("fired.scrap", "lost", 1, 1, 1, 0, 10),
                ("fired.gear", "lost", 1, 1, 1, 0, 0),
                ("fired.furniture", "lost", 0, 1, 1, 0, 0),
                ("fired.upgrades", "lost", 0, 1, 0, 0, 0),
                ("fired.suits", "lost", 0, 0, 0, 0, 0),
                ("fired.furniture", "listed", 1, 0, 0, 0, 0),
                ("fired.suits", "listed", 1, 1, 0, 0, 0),
                ("fired.furniture", "kept", 1, 0, 0, 0, 0), // KeepUnlocks, with its suits still set to be lost. The menu says so first
                ("fired.scrap", "kept", 1, 0, 0, 10, 0),
                (null, "the normal game", 0, 0, 0, 0, 0),
            };
            foreach (var (line, choice, tvs, suits, teleporters, scrap, gear) in steps)
            {
                string what = line == null ? choice : $"{line} = {choice}";
                if (line != null) Choose(line, choice);
                else if (choice == "the normal game")
                {
                    Settings.Separately.Value = ""; // otherwise, scrap and gear still use their own choices
                    yield return NormalGame(When.Fired);
                }
                foreach (int id in new[] { tv, suit, teleporter }) yield return Buy(id);
                yield return Stock();
                // PersistentPurchasesRewritten puts back furniture that has been moved. The first time, the TV hasn't been
                bool moved = line == "fired.suits" && choice == "listed";
                var spot = Vector3.zero;
                if (moved)
                {
                    var before = Spot(tv);
                    Check($"{what}: the Television hadn't been moved before", () => Unlockables[tv].placedPosition == Vector3.zero ? null : $"it had, to {Unlockables[tv].placedPosition}");
                    var placed = Object.FindObjectsOfType<PlaceableShipObject>().First(p => p.unlockableID == tv);
                    // towards the middle of the ship, so it's still inside
                    var to = before + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(Ship.shipInnerRoomBounds.bounds.center - before, Vector3.up), 1.5f);
                    ShipBuildModeManager.Instance.PlaceShipObject(to, placed.mainMesh.transform.eulerAngles, placed, false);
                    yield return new WaitForSecondsRealtime(1f);
                    spot = Spot(tv);
                    Check($"{what}: the Television has been moved, and is inside the ship", () => Vector3.Distance(before, spot) < 0.5f ? $"it only moved from {before} to {spot}"
                        : Unlockables[tv].placedPosition == Vector3.zero ? "the game didn't save that it moved" : Ship.shipInnerRoomBounds.bounds.Contains(spot) ? null : $"it's at {spot}");
                }
                yield return GetFired(what);
                yield return new WaitForSecondsRealtime(8f); // these can buy things back, then store them, a few seconds later
                Left(what, scrap, gear);
                InPlace(what, tv, teleporter);
                if (moved) Check($"{what}: the Television is back where it was moved to", () =>
                    Copies(tv) == 1 && Vector3.Distance(Spot(tv), spot) < 0.5f ? null : $"it's at {(Copies(tv) == 1 ? Spot(tv).ToString() : "nowhere")}, not {spot}");
                foreach (var (id, wanted) in new[] { (tv, tvs), (suit, suits), (teleporter, teleporters) })
                    Check($"{what}: {Unlockables[id].unlockableName} {(wanted == 1 ? "kept" : "lost")}", () => (wanted == 1 ? Kept(id) : Copies(id) == 0 && !Unlockables[id].inStorage) ? null
                        : $"there are {Copies(id)}, unlocked {Unlockables[id].hasBeenUnlockedByPlayer}, in storage {Unlockables[id].inStorage}");
                if (line == "fired.furniture" && choice == "kept")
                    Check($"{what}: the menu says it goes in storage", () => Line("line|fired.furniture").Value == "Kept, and put in storage" ? null : Line("line|fired.furniture").Value);
                if (Line("line|fired.furniture").Value == "Kept, and put in storage")
                    Check($"{what}: the Television is in storage, as the menu says", () => Unlockables[tv].inStorage && Copies(tv) == 0 ? null : "it isn't");
                if (line == null) continue;
                Check($"{what}: the menu still says the same", () => Line("line|" + line)?.Picks.FirstOrDefault(p => p.Now)?.Id == choice ? null : "it doesn't");
            }
        }

        static string Outside(IEnumerable<GrabbableObject> items)
        {
            var outside = items.Where(g => g == null || !Ship.shipInnerRoomBounds.bounds.Contains(g.transform.position)).ToList();
            return outside.Count == 0 ? null : $"{outside.Count} aren't. The first {(outside[0] == null ? "is gone" : "is at " + outside[0].transform.position)}, and the ship is {Ship.shipInnerRoomBounds.bounds}";
        }

        static IEnumerator MenuSplitRun()
        {
            int tv = Find("Television"), suit = Find("Hazard suit"), teleporter = Find("Teleporter"), table = Find("Table");
            Check("find the television, hazard suit, teleporter and table", () => new[] { tv, suit, teleporter, table }.All(i => i >= 0) ? null : $"{tv}, {suit}, {teleporter}, {table}");
            if (new[] { tv, suit, teleporter, table }.Any(i => i < 0)) yield break;
            const string KF = "KeepFurniture (PixL)", KU = "KeepUnlocks", PPR = "PersistentPurchasesRewritten";
            Check("nothing is chosen separately at first, and none of those patches are on", () => Settings.Separately.Value != "" ? Settings.Separately.Value : Splitting.IsOn ? "they're on" : null);
            // each step changes one line (plan_test checks which mods they use). The ones without a line are set directly, because the menu
            // prefers a mod that needs fewer separate lines
            var steps = new (string line, string choice, string mod, int tvs, int suits, int teleporters, int scrap, int gear)[]
            {
                ("fired.gear", "lost", KF, 1, 1, 1, 10, 0),
                ("fired.scrap", "lost", KF, 1, 1, 1, 0, 0),
                ("fired.gear", "kept", KF, 1, 1, 1, 0, 10),
                ("fired.furniture", "lost", KU, 0, 1, 1, 0, 10),
                ("fired.scrap", "kept", KF, 0, 1, 1, 10, 10), // only furniture has to be separate. With KeepUnlocks, it'd be scrap and gear
                (null, "fired.gear=kept,fired.scrap=kept", KU, 0, 1, 1, 10, 10), // so set KeepUnlocks directly
                ("fired.gear", "lost", KU, 0, 1, 1, 10, 0),
                ("fired.furniture", "listed", PPR, 1, 1, 0, 10, 0),
                ("fired.gear", "kept", PPR, 1, 1, 0, 10, 10),
                ("fired.scrap", "lost", PPR, 1, 1, 0, 0, 10),
                (null, "fired.gear=kept", null, 0, 0, 0, 0, 10),
                (null, "fired.scrap=kept", null, 0, 0, 0, 10, 0),
                (null, "fired.gear=kept,fired.scrap=kept", null, 0, 0, 0, 10, 10),
            };
            foreach (var (line, choice, mod, tvs, suits, teleporters, scrap, gear) in steps)
            {
                string what = line == null ? (mod ?? "normal game") + ", " + choice : $"{line} = {choice}, with {mod}";
                if (line != null) Choose(line, choice, mod);
                else
                {
                    Settings.Separately.Value = choice;
                    if (mod == null) yield return NormalGame(When.Fired);
                    else
                    {
                        Settings.Fired.Value = Deciders.For(When.Fired).Single(d => d.Name == mod).Owner;
                        yield return null;
                        Check($"{what}: only {mod} is on", () => Deciders.On(When.Fired).Select(d => d.Name).SequenceEqual(new[] { mod }) ? null
                            : string.Join(", ", Deciders.On(When.Fired).Select(d => d.Name)));
                    }
                    Check($"{what}: only those lines are separate", () => Settings.Separately.Value == choice ? null : Settings.Separately.Value);
                }
                Check($"{what}: the patches that choose them separately are on", () => Splitting.IsOn ? null : "they aren't");
                foreach (int id in new[] { tv, suit, teleporter, table }) yield return Buy(id);
                yield return Stock();
                // as if a player had put them there: items on furniture are its children
                var furniture = Object.FindObjectsOfType<PlaceableShipObject>().FirstOrDefault(p => p.unlockableID == table)?.parentObject;
                var onTable = Aboard(ScrapName).Take(3).Concat(Aboard(GearName).Take(3)).ToList();
                Check($"{what}: set up: 3 scrap and 3 gear on the table", () => furniture == null ? "there's no table" : onTable.Count == 6 ? null : $"only {onTable.Count}");
                InPlace(what + ", before", tv, teleporter, table);
                // items stay at targetFloorPosition, which is relative to what they're on, so set that as the game does
                if (furniture != null) foreach (var item in onTable)
                {
                    item.transform.SetParent(furniture.transform, true);
                    item.transform.position = furniture.GetComponentInChildren<PlaceableShipObject>().placeObjectCollider.bounds.center + Vector3.up * 0.5f;
                    item.startFallingPosition = item.targetFloorPosition = item.transform.localPosition;
                    item.fallTime = 1f;
                    item.hasHitGround = item.reachedFloorTarget = true;
                }
                yield return new WaitForSecondsRealtime(1f);
                Check($"{what}: the items on the table are inside the ship before being fired", () => Outside(onTable));
                yield return GetFired(what);
                yield return new WaitForSecondsRealtime(8f);
                Left(what, scrap, gear);
                InPlace(what, tv, teleporter, table);
                Check($"{what}: everything that's kept is inside the ship", () => Outside(Aboard(ScrapName).Concat(Aboard(GearName))));
                foreach (var (id, wanted) in new[] { (tv, tvs), (suit, suits), (teleporter, teleporters) })
                    Check($"{what}: {Unlockables[id].unlockableName} {(wanted == 1 ? "kept" : "lost")}", () => (wanted == 1 ? Kept(id) : Copies(id) == 0 && !Unlockables[id].inStorage) ? null
                        : $"there are {Copies(id)}, unlocked {Unlockables[id].hasBeenUnlockedByPlayer}, in storage {Unlockables[id].inStorage}");
                Check($"{what}: the menu says the same", () =>
                {
                    string now = string.Join(", ", new[] { "fired.scrap", "fired.gear" }.Select(l => Line("line|" + l)?.Picks.FirstOrDefault(p => p.Now)?.Id));
                    string wanted = $"{(scrap > 0 ? "kept" : "lost")}, {(gear > 0 ? "kept" : "lost")}";
                    return now == wanted ? null : $"it says {now}, not {wanted}";
                });
            }
            Settings.Separately.Value = "";
            Settings.Fired.Value = "";
            Check("with nothing chosen separately, none of those patches are on", () => Deciders.PatchesOn(Deciders.Furniture).Any(p => p.patch.owner.StartsWith(Plugin.Guid)) ? "some are" : null);
            Settings.Enabled.Value = false;
            Check("turned off, every mod's patches are back in their original order", PatchOrder.Difference);
            Settings.Enabled.Value = true;
        }

        // ---------------- Company R&D and Lategame Upgrades ----------------

        const string Rnd = "nine78.companyrnd", Lgu = "com.malco.lethalcompany.moreshipupgrades";

        static Type TypeIn(string guid, string name) => BepInEx.Bootstrap.Chainloader.PluginInfos[guid].Instance.GetType().Assembly.GetType(name, true);

        /// <summary>A field or property of an object, or a static one of a type. A wrong name fails the test instead of being ignored.</summary>
        static object Get(object of, string name)
        {
            var type = of as Type ?? of.GetType();
            var target = of is Type ? null : of;
            if (AccessTools.Field(type, name) is System.Reflection.FieldInfo f) return f.GetValue(target);
            if (AccessTools.Property(type, name) is System.Reflection.PropertyInfo p) return p.GetValue(target);
            throw new MissingMemberException(type.FullName, name);
        }

        static void Put(object of, string name, object value) =>
            (AccessTools.Field(of.GetType(), name) ?? throw new MissingMemberException(of.GetType().FullName, name)).SetValue(of, value);

        static object Make(string type, params (string name, object value)[] values)
        {
            object made = Activator.CreateInstance(TypeIn(Rnd, type), true);
            foreach (var (name, value) in values) Put(made, name, value);
            return made;
        }

        static object RndState => Get(TypeIn(Rnd, "CompanyRnD.Store"), "S");

        /// <summary>Research, a gear effect, a stored item and unfinished research, all from this test.</summary>
        static void FillRnd()
        {
            object s = RndState;
            string id = (string)Get(((IList)Get(TypeIn(Rnd, "CompanyRnD.Catalog"), "Gear"))[0], "Id");
            ((IDictionary)Get(s, "Gear")).Clear();
            Put(AccessTools.Method(s.GetType(), "Progress").Invoke(s, new object[] { id }), "Unlocked", true);
            ((IDictionary)Get(s, "Players")).Clear();
            ((IList)AccessTools.Method(s.GetType(), "EffectsOf").Invoke(s, new object[] { "FTWP test" })).Add(Make("CompanyRnD.ActiveEffect", ("GearId", id), ("Level", 1), ("Permanent", true)));
            var stored = (IList)Get(s, "StoredItems");
            stored.Clear();
            stored.Add(Make("CompanyRnD.StoredItem", ("Name", ScrapName), ("Value", 10)));
            Put(((IList)Get(s, "Robots"))[0], "Current", Make("CompanyRnD.Project", ("GearId", id), ("Track", "unlock"), ("FinishQuota", 50)));
        }

        /// <summary>What's left of it, such as "research, gear, stored, unfinished 50".</summary>
        static string RndLeft()
        {
            object s = RndState, current = Get(((IList)Get(s, "Robots"))[0], "Current");
            bool unlocked = ((IDictionary)Get(s, "Gear")).Values.Cast<object>().Any(g => (bool)Get(g, "Unlocked"));
            bool effect = ((IDictionary)Get(s, "Players")).Values.Cast<IList>().Any(l => l.Count > 0);
            return string.Join(", ", new[] { unlocked ? "research" : null, effect ? "gear" : null, ((IList)Get(s, "StoredItems")).Count > 0 ? "stored" : null,
                current == null ? null : "unfinished " + Get(current, "FinishQuota") }.Where(x => x != null));
        }

        static IDictionary LguActive => (IDictionary)Get(Get(TypeIn(Lgu, "MoreShipUpgrades.Managers.UpgradeBus"), "Instance"), "activeUpgrades");

        static bool HasUpgrade(string name) => LguActive.Contains(name) && (bool)LguActive[name];

        static IEnumerator ExtrasRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            Check("Company R&D and Lategame Upgrades are both in the menu, under being fired", () =>
            {
                var lines = new[] { Line("line|fired.crd"), Line("line|fired.lgu") };
                int inside = Options.ForMenu().Count(o => o.Parent == "line|fired.crd");
                return lines.Any(l => l == null || l.Section != Options.Fired) ? "one isn't" : inside == 4 ? null : $"Company R&D has {inside} settings, not 4";
            });
            object node = ((IEnumerable)Get(Get(TypeIn(Lgu, "MoreShipUpgrades.Managers.UpgradeBus"), "Instance"), "terminalNodes")).Cast<object>()
                .FirstOrDefault(n => (string)Get(n, "OriginalName") == "Bigger Lungs");
            Check("find Lategame Upgrades' Bigger Lungs", () => node == null ? "it isn't there" : HasUpgrade("Bigger Lungs") ? "it's already active" : null);
            if (failed > 0) yield break;

            // each step changes one Company R&D setting from its default, and whether Lategame Upgrades' upgrades are kept
            var steps = new (string key, string value, string usual, bool keepUpgrade, string left)[]
            {
                (null, null, null, false, "research, gear, stored, unfinished 50"),
                ("KeepUpgrades", "false", "true", true, "gear, stored, unfinished 50"),
                ("KeepGear", "false", "true", false, "research, stored, unfinished 50"),
                ("KeepScrap", "false", "true", true, "research, gear, unfinished 50"),
                ("ResearchInProgress", "Restart", "Keep", false, "research, gear, stored, unfinished 0"),
                ("ResearchInProgress", "Delete", "Keep", true, "research, gear, stored"),
            };
            foreach (var (key, value, usual, keepUpgrade, left) in steps)
            {
                string what = $"{(key == null ? "Company R&D's defaults" : $"{key} = {value}")}, upgrades {(keepUpgrade ? "kept" : "lost")}";
                if (key != null) SetOther(Rnd, key, value);
                SetOther(Lgu, "Keep upgrades after quota failure", keepUpgrade ? "true" : "false");
                FillRnd();
                Check($"{what}: set up", () => RndLeft() == "research, gear, stored, unfinished 50" ? null : RndLeft());
                if (!HasUpgrade("Bigger Lungs"))
                {
                    object store = Get(TypeIn(Lgu, "MoreShipUpgrades.Managers.LguStore"), "Instance");
                    AccessTools.Method(store.GetType(), "HandleUpgrade").Invoke(store, new[] { node, false, false });
                    yield return new WaitForSecondsRealtime(4f);
                }
                Check($"{what}: Bigger Lungs is active", () => HasUpgrade("Bigger Lungs") ? null : "it isn't");
                yield return GetFired(what);
                yield return new WaitForSecondsRealtime(6f);
                Note($"{what}: left \"{RndLeft()}\", and Bigger Lungs is {(HasUpgrade("Bigger Lungs") ? "active" : "gone")}");
                Check($"{what}: Company R&D keeps exactly this: {left}", () => RndLeft() == left ? null : RndLeft());
                Check($"{what}: Bigger Lungs is {(keepUpgrade ? "kept" : "lost")}", () => HasUpgrade("Bigger Lungs") == keepUpgrade ? null : "it isn't");
                if (key != null) SetOther(Rnd, key, usual);
            }
            Check("no warnings", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings) : null);
        }

        // ---------------- only a few mods ----------------

        static string LinesShown() => string.Join(", ", Options.ForMenu().Where(o => o.Id.StartsWith("line|")).Select(o => o.Id.Substring(5)));

        static string Offered(string line) => string.Join(", ", Line("line|" + line)?.Picks.Select(p => p.Id + (p.Off == "" ? "" : " (off)")) ?? new[] { "no line" });

        static void Is(string what, string got, string want) => Check(what, () => got == want ? null : $"\"{got}\", not \"{want}\"");

        /// <summary>One mod for each event: it doesn't change anything by itself, but its line is there, and it can be switched off.</summary>
        static IEnumerator OneRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            foreach (When when in Enum.GetValues(typeof(When)))
                Check($"{when}: one mod is on, and nothing is being switched", () => Deciders.On(when).Count == 1 && Deciders.SwitchedTo(when) == null ? null : $"{Deciders.On(when).Count} on, switched to {Deciders.SwitchedTo(when)?.Name}");
            Check("nothing is switched off, no settings have changed, and there are no warnings", () => Deciders.SwitchedOff.Any() ? "some are off" : Directory.Exists(BackupsFolder) ? "there's a backup folder"
                : Support.Warnings.Any() ? string.Join("; ", Support.Warnings) : null);
            Is("only the lines these two mods affect are shown", LinesShown(), "wipe.scrap, fired.furniture, fired.suits, fired.upgrades, fired.scrap, fired.gear");
            Is("scrap after a team death: what can be picked", Offered("wipe.scrap"), "all, none");
            Is("scrap when fired: what can be picked", Offered("fired.scrap"), "kept, lost");
            ReadMenu();

            yield return Stock(5);
            yield return EveryoneDies("before anyone picks");
            Left("before anyone picks, NoDeathDespawn saves it all", 10, 10);
            foreach (var (choice, mod, scrap) in new[] { ("none", "the normal game", 0), ("all", "NoDeathDespawn", 10) })
            {
                Choose("wipe.scrap", choice, mod);
                yield return Stock(5);
                yield return EveryoneDies("scrap = " + choice);
                Left("scrap = " + choice, scrap, 10);
            }

            int tv = Find("Television"), suit = Find("Hazard suit");
            Check("find the television and the hazard suit", () => tv >= 0 && suit >= 0 ? null : $"{tv}, {suit}");
            if (tv < 0 || suit < 0) yield break;
            foreach (var (line, choice, mod, scrap, gear, tvs) in new[]
            {
                (null, "before anyone picks", null, 10, 10, 1), ("fired.gear", "lost", "KeepFurniture (PixL)", 10, 0, 1),
                // this doesn't lose the suit too
                ("fired.furniture", "lost", "KeepFurniture (PixL)", 10, 0, 0), ("fired.gear", "kept", "KeepFurniture (PixL)", 10, 10, 0),
            })
            {
                string what = line == null ? choice : $"{line} = {choice}";
                if (line != null) Choose(line, choice, mod);
                yield return Buy(tv);
                yield return Buy(suit);
                yield return Stock();
                yield return GetFired(what);
                yield return new WaitForSecondsRealtime(8f);
                Left(what, scrap, gear);
                foreach (var (id, kept) in new[] { (tv, tvs), (suit, 1) })
                    Check($"{what}: {Unlockables[id].unlockableName} {(kept == 1 ? "kept" : "lost")}", () => (kept == 1 ? Kept(id) : Copies(id) == 0) ? null : $"there are {Copies(id)}");
            }
            Check("nothing failed to switch", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
        }

        static IEnumerator OwnedRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            const string KF = "KeepFurniture (PixL)";
            int tv = Find("Television"), suit = Find("Hazard suit"), teleporter = Find("Teleporter"), table = Find("Table"), cupboard = Find("Cupboard");
            Check("find everything it needs", () => new[] { tv, suit, teleporter, table, cupboard }.All(i => i >= 0) ? null : $"{tv}, {suit}, {teleporter}, {table}, {cupboard}");
            Check("KeepFurniture is the only mod for being fired", () => Deciders.On(When.Fired).Count == 1 && Deciders.On(When.Fired)[0].Name == KF ? null : string.Join(", ", Deciders.On(When.Fired).Select(d => d.Name)));
            if (failed > 0) yield break;
            string save = GameNetworkManager.Instance.currentSaveFileName;
            // each step changes one line, and nothing else. For the last two, the mod doesn't matter, because only the normal game is left
            foreach (var (line, choice, mod, tvs, suits, teleporters, scrap, gear) in new (string, string, string, int, int, int, int, int)[]
            {
                ("fired.furniture", "lost", KF, 0, 1, 1, 10, 10),
                ("fired.suits", "lost", KF, 0, 0, 1, 10, 10),
                ("fired.furniture", "kept", KF, 1, 0, 1, 10, 10),
                ("fired.upgrades", "lost", KF, 1, 0, 0, 10, 10),
                ("fired.suits", "kept", KF, 1, 1, 0, 10, 10),
                ("fired.gear", "lost", KF, 1, 1, 0, 10, 0),
                ("fired.furniture", "lost", KF, 0, 1, 0, 10, 0),
                ("fired.suits", "lost", null, 0, 0, 0, 10, 0),
                ("fired.scrap", "lost", null, 0, 0, 0, 0, 0),
            })
            {
                string what = $"{line} = {choice}";
                Check($"{what}: it wouldn't change anything else", () => Line("line|" + line).Picks.First(p => p.Id == choice) is Pick p && p.Off == "" && p.Changes.Count == 0 ? null
                    : "it would: " + string.Join("; ", Line("line|" + line).Picks.First(x => x.Id == choice).Changes));
                Choose(line, choice, mod);
                foreach (int id in new[] { tv, suit, teleporter, table }) yield return Buy(id);
                InPlace(what + ", before", tv, teleporter, table);
                var bought = Spot(tv);
                // it was just bought again if it was lost last time, so it mustn't be in its old spot
                if (!Unlockables[tv].hasBeenMoved) Check($"{what}: a Television that was lost and bought again isn't where it was moved to", () =>
                    movedTo == Vector3.zero || Vector3.Distance(bought, movedTo) > 0.3f ? null : $"it's at {bought}");
                yield return Stock();
                // move the TV and wear the suit, so there's more to reset
                var placed = Object.FindObjectsOfType<PlaceableShipObject>().First(p => p.unlockableID == tv);
                ShipBuildModeManager.Instance.PlaceShipObject(bought + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(Ship.shipInnerRoomBounds.bounds.center - bought, Vector3.up), 1f),
                    placed.mainMesh.transform.eulerAngles, placed, false);
                UnlockableSuit.SwitchSuitForPlayer(Ship.localPlayerController, suit, false);
                GameNetworkManager.Instance.SaveGame(); // so there are old values in the save
                yield return new WaitForSecondsRealtime(1f);
                movedTo = Spot(tv);
                var furniture = Object.FindObjectsOfType<PlaceableShipObject>().First(p => p.unlockableID == table);
                foreach (var item in Aboard(ScrapName).Take(3).Concat(Aboard(GearName).Take(3)).ToList())
                {
                    item.transform.SetParent(furniture.parentObject.transform, true);
                    item.transform.position = furniture.placeObjectCollider.bounds.center + Vector3.up * 0.5f;
                    item.startFallingPosition = item.targetFloorPosition = item.transform.localPosition;
                    item.fallTime = 1f;
                    item.hasHitGround = item.reachedFloorTarget = true;
                }
                yield return new WaitForSecondsRealtime(1f);
                yield return GetFired(what);
                yield return new WaitForSecondsRealtime(4f);
                Left(what, scrap, gear);
                Check($"{what}: everything that's kept is inside the ship", () => Outside(Aboard(ScrapName).Concat(Aboard(GearName))));
                InPlace(what, tv, teleporter, table);
                foreach (var (id, wanted) in new[] { (tv, tvs), (table, tvs), (suit, suits), (teleporter, teleporters) })
                    Check($"{what}: {Unlockables[id].unlockableName} {(wanted == 1 ? "kept" : "lost")}", () => (wanted == 1 ? Kept(id) : Copies(id) == 0 && !Unlockables[id].hasBeenUnlockedByPlayer && !Unlockables[id].inStorage) ? null
                        : $"there are {Copies(id)}, unlocked {Unlockables[id].hasBeenUnlockedByPlayer}, in storage {Unlockables[id].inStorage}");
                Check($"{what}: the Cupboard, which comes with the ship, is still there", () => Copies(cupboard) == 1 ? null : $"there are {Copies(cupboard)}");
                Check($"{what}: the player is wearing the {(suits == 1 ? "hazard" : "first")} suit", () => Ship.localPlayerController.currentSuitID == (suits == 1 ? suit : 0) ? null : $"it's suit {Ship.localPlayerController.currentSuitID}");

                // what would come back after a reload
                GameNetworkManager.Instance.SaveGame();
                yield return new WaitForSecondsRealtime(1f);
                Check($"{what}: the save has the same things", () =>
                {
                    var saved = ES3.KeyExists("UnlockedShipObjects", save) ? ES3.Load<int[]>("UnlockedShipObjects", save) : new int[0];
                    foreach (var (id, wanted) in new[] { (tv, tvs), (table, tvs), (suit, suits), (teleporter, teleporters) })
                        if (saved.Contains(id) != (wanted == 1)) return $"{Unlockables[id].unlockableName} {(saved.Contains(id) ? "would come back" : "would be gone")}";
                    return ES3.KeyExists("ShipUnlockMoved_Television", save) == (tvs == 1) ? null : tvs == 1 ? "the Television's spot is gone" : "the Television's old spot is still saved";
                });
            }
            // everything was just lost, so a TV is the only thing left to lose. The Orange suit seems to always be on the saved list
            // (the game never clears a suit's moved or in storage mark), so the list probably isn't empty in normal play. This
            // clears its marks to test a list that really is empty, in case another mod does the same, then puts them back
            var orange = Unlockables[0];
            var marks = (orange.hasBeenUnlockedByPlayer, orange.hasBeenMoved, orange.inStorage);
            Note($"{orange.unlockableName}: owned {marks.hasBeenUnlockedByPlayer}, moved {marks.hasBeenMoved}, in storage {marks.inStorage}, comes with the ship {orange.alreadyUnlocked}");
            orange.hasBeenUnlockedByPlayer = orange.hasBeenMoved = orange.inStorage = false;
            Settings.Fired.Value = "PixL.KeepFurniture";
            Settings.Separately.Value = "fired.furniture=lost";
            const string last = "the only thing left is lost";
            Check($"{last}: KeepFurniture decides, and only furniture is lost", () => Deciders.On(When.Fired).Count == 1 && Splitting.IsOn && Splitting.Write(Splitting.Chosen(When.Fired)) == "fired.furniture=lost"
                ? null : $"{Deciders.On(When.Fired).Count} on, {Splitting.IsOn}, {Splitting.Write(Splitting.Chosen(When.Fired))}");
            yield return Buy(tv);
            GameNetworkManager.Instance.SaveGame();
            yield return new WaitForSecondsRealtime(1f);
            Check($"{last}: set up: the save's list only has the Television", () =>
            {
                var saved = ES3.KeyExists("UnlockedShipObjects", save) ? ES3.Load<int[]>("UnlockedShipObjects", save) : new int[0];
                return saved.Length == 1 && saved[0] == tv ? null : "it has " + string.Join(", ", saved.Select(i => Unlockables[i].unlockableName));
            });
            yield return GetFired(last);
            yield return new WaitForSecondsRealtime(4f);
            GameNetworkManager.Instance.SaveGame();
            yield return new WaitForSecondsRealtime(1f);
            Check($"{last}: the Television is gone, and wouldn't come back after a reload", () => Copies(tv) > 0 || Unlockables[tv].hasBeenUnlockedByPlayer ? "it's still here"
                : ES3.KeyExists("UnlockedShipObjects", save) && ES3.Load<int[]>("UnlockedShipObjects", save).Contains(tv) ? "it would come back" : null);
            Check($"{last}: the list really was empty, so it was deleted", () => ES3.KeyExists("UnlockedShipObjects", save) ? "it has " + string.Join(", ", ES3.Load<int[]>("UnlockedShipObjects", save)) : null);
            (orange.hasBeenUnlockedByPlayer, orange.hasBeenMoved, orange.inStorage) = marks;

            Settings.Separately.Value = "";
            Settings.Fired.Value = "";
            Check("with nothing chosen separately, none of those patches are on", () => Deciders.PatchesOn(Deciders.Furniture).Any(p => p.patch.owner.StartsWith(Plugin.Guid)) ? "some are" : null);
            Check("no warnings, and nothing failed to switch", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings) : Deciders.Failed.Any() ? "something did" : null);
        }

        /// <summary>Where the owned test last moved the TV.</summary>
        static Vector3 movedTo;

        /// <summary>One mod saves all the scrap, and another saves about half. You pick by what happens, not by which mod does it.</summary>
        static IEnumerator TwoRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            Check("no warnings", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings) : null);
            Check("team deaths: only one of the two is on", () => Deciders.On(When.EveryoneDied).Count == 1 && Deciders.For(When.EveryoneDied).Count == 2 ? null
                : $"{Deciders.On(When.EveryoneDied).Count} of {Deciders.For(When.EveryoneDied).Count}");
            Is("only the lines these mods affect are shown", LinesShown(), "wipe.scrap, fired.furniture, fired.suits, fired.upgrades, fired.placement");
            Is("scrap after a team death: what can be picked", Offered("wipe.scrap"), "all, half, none");
            Check("the choices say what happens, without naming a mod", () =>
            {
                var texts = Line("line|wipe.scrap").Picks.Select(p => p.Text).ToList();
                return texts.SequenceEqual(new[] { "All of it is saved", "Each piece has about a 50% chance of being saved", "All of it is lost, like the normal game" }) ? null : string.Join(" | ", texts);
            });
            ReadMenu();
            foreach (var (choice, mod) in new[] { (null, null), ("half", "Lethal Company Enhancer"), ("all", null), ("none", null), ("half", null) })
            {
                string what = choice == null ? "before anyone picks" : "scrap = " + choice;
                if (choice != null) Choose("wipe.scrap", choice, mod);
                yield return Stock(5);
                yield return EveryoneDies(what);
                if (choice == "half") Check($"{what}: the same number are left as its random numbers save", () => Flips().Contains(Aboard(ScrapName).Count) && Aboard(GearName).Count == 10 ? null : $"{Counts()}, not {string.Join(" or ", Flips())}");
                else Left(what, choice == "none" ? 0 : 10, 10);
            }

            int suit = Find("Hazard suit");
            foreach (bool keep in new[] { true, false })
            {
                Choose("fired.suits", keep ? "kept" : "lost");
                yield return Buy(suit);
                yield return GetFired("suits " + (keep ? "kept" : "lost"));
                yield return new WaitForSecondsRealtime(8f);
                Check($"suits are {(keep ? "kept" : "lost")}", () => (keep ? Kept(suit) : Copies(suit) == 0) ? null : $"there are {Copies(suit)}");
            }
            Check("nothing failed to switch", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
        }

        // ---------------- three more team death mods ----------------

        static IEnumerator MoreRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            const string LCE = "Lethal Company Enhancer", CW = "ConfigurableWipe", DLAS = "DontLoseAllScrap";
            var more = Deciders.All.Where(d => new[] { LCE, CW, DLAS }.Contains(d.Name)).ToList();
            Check("all three are installed, with every patch we expect", () => more.Count == 3 && more.All(Deciders.Supported) ? null
                : string.Join(", ", more.Where(Deciders.Supported).Select(d => d.Name)) + " only");
            Check("at the start, they're switched off, and one other mod decides", () => more.Any(AnyPatchOn) ? more.First(AnyPatchOn).Name + " is on" : Deciders.On(When.EveryoneDied).Count == 1 ? null : "not just one is on");
            Check("ScienceBird Tweaks finished loading, so these results include its patches", () => OtherMods.Setting("ScienceBird", Moon) is Found f && OtherMods.InUse(f) ? null : "it didn't");
            Check("ConfigurableWipe uses game code that's gone, and none of the other mods do", () =>
            {
                string broken = string.Join(", ", Deciders.All.Where(Deciders.Installed).Where(d => Deciders.Broken(d) != null).Select(d => d.Name));
                return broken == CW ? null : broken == "" ? "none were found" : broken;
            });
            Check("the host is warned about it, and that's the only warning", () => Support.Warnings.Count() == 1 && Support.Warnings.First().StartsWith("ConfigurableWipe doesn't work with this version of the game")
                && Support.Warnings.First().Contains("switched off") ? null : string.Join("; ", Support.Warnings));
            Settings.Died.Value = "Exund.ConfigurableWipe";
            Check("it stays off, even if it's the mod chosen in our config", () => AnyPatchOn(Deciders.All.First(d => d.Name == CW)) ? "it's on" : Deciders.InCharge(When.EveryoneDied)?.Name == CW ? "it's deciding" : null);
            Check("the menu doesn't offer anything that only it can do", () => Line("line|wipe.gear").Picks.Any(p => p.Id == "eachkept") ? "it does" : null);
            if (failed > 0) yield break;

            foreach (var (owner, name, choice) in new[]
            {
                ("Jacobmpp.DontLoseAllScrap", DLAS, "all"),
                ("mom.llama.enhancer", LCE, "all"), ("mom.llama.enhancer", LCE, "half"), ("mom.llama.enhancer", LCE, "none"),
            })
            {
                string what = $"{name}, scrap = {choice}";
                Settings.Died.Value = owner;
                Choose("wipe.scrap", choice, name);
                yield return Stock(5);
                yield return EveryoneDies(what);
                if (choice == "half") Check($"{what}: the same number are left as its random numbers save", () => Flips().Contains(Aboard(ScrapName).Count) && Aboard(GearName).Count == 10 ? null : $"{Counts()}, not {string.Join(" or ", Flips())}");
                else Left(what, choice == "all" ? 10 : 0, 10);
                Check($"{what}: it's still the only one on", () => OnlyThisIsOn(Deciders.All.First(d => d.Owner == owner)));
            }

            Settings.Enabled.Value = false;
            // turning us off puts everything back, even a broken mod. Nothing is landed or fired while it's on
            Check("turned off, all three are back on, and every patch is in its original order", () => more.FirstOrDefault(d => !PatchesOn(d))?.Name ?? PatchOrder.Difference());
            Settings.Enabled.Value = true;
            Check("turned on again, only one is on, and it isn't ConfigurableWipe", () => AnyPatchOn(more.First(d => d.Name == CW)) ? "ConfigurableWipe is on" : Deciders.On(When.EveryoneDied).Count == 1 ? null : string.Join(", ", Deciders.On(When.EveryoneDied).Select(d => d.Name)));
            Check("nothing failed to switch", () => Deciders.Failed.Any() ? string.Join(", ", Deciders.Failed) : null);
        }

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

        // ---------------- the real terminal, and who can make changes ----------------

        static Found KeepGear => OtherMods.Setting("CompanyRnD", "Getting fired|KeepGear");

        /// <summary>Asks to turn Company R&D's KeepGear on or off as this player. Returns "done", or the answer if nothing changed.</summary>
        static string AskAs(ulong player, string pin = null)
        {
            string before = KeepGear.Entry.GetSerializedValue(), to = before == "true" ? "false" : "true";
            string answer = Options.Change(player, new Ask { Id = "setting|" + KeepGear.Id, Value = to, Pin = pin });
            string now = KeepGear.Entry.GetSerializedValue();
            return now == to ? "done" : now == before ? answer : $"it's {now}, and the answer was: {answer}";
        }

        static void Rule(string what, string got, string want) => Check("who can make changes: " + what, () => got == want ? null : $"got \"{got}\", not \"{want}\"");

        static void AccessRules()
        {
            const ulong Host = NetworkManager.ServerClientId, SomeGuest = 5, OtherGuest = 6;
            const string NotGuests = "Only the host can change these.", Off = "Changes at the terminal are turned off.", Locked = "Too many wrong PINs. You can try again in a new lobby.",
                Start = "These can only be changed at the start of a run.";
            Check("who can make changes: by default, only the host, with no PIN, at any time in the run", () =>
                Settings.Terminal.Value == Access.HostOnly && !Settings.RequirePin.Value && Settings.Pin.Value == "0000" && !Settings.OnlyAtStartOfRun.Value ? null
                : $"{Settings.Terminal.Value}, {Settings.RequirePin.Value}, {Settings.Pin.Value}, {Settings.OnlyAtStartOfRun.Value}");
            Rule("host only: the host", AskAs(Host), "done");
            Rule("host only: a guest", AskAs(SomeGuest), NotGuests);
            Settings.Terminal.Value = Access.Off;
            Rule("off: the host", AskAs(Host), Off);
            Rule("off: a guest", AskAs(SomeGuest), Off);
            Settings.Terminal.Value = Access.Everyone;
            Rule("everyone: a guest", AskAs(SomeGuest), "done");

            Settings.RequirePin.Value = true;
            Rule("PIN: none", AskAs(SomeGuest), "PIN needed.");
            Rule("PIN: the host needs it too", AskAs(Host), "PIN needed.");
            Rule("PIN: wrong", AskAs(SomeGuest, "1234"), "Wrong PIN.");
            Rule("PIN: the default, 0000", AskAs(SomeGuest, "0000"), "done");
            Settings.Pin.Value = "4821";
            Rule("PIN: the old one, after it's changed", AskAs(SomeGuest, "0000"), "Wrong PIN.");
            Rule("PIN: the new one. It also resets the wrong tries", AskAs(SomeGuest, "4821"), "done");
            for (int i = 1; i <= 5; i++) Rule($"PIN: wrong try {i}", AskAs(SomeGuest, "0000"), "Wrong PIN.");
            Rule("PIN: after 5 wrong tries, even the right one", AskAs(SomeGuest, "4821"), Locked);
            Rule("PIN: that doesn't lock out anyone else", AskAs(OtherGuest, "4821"), "done");
            Options.NewLobby();
            Rule("PIN: a new lobby unlocks it", AskAs(SomeGuest, "4821"), "done");
            Settings.Terminal.Value = Access.HostOnly;
            Rule("PIN: host only comes first, so a guest can't use it to guess the PIN", AskAs(SomeGuest, "4821"), NotGuests);
            Settings.RequirePin.Value = false;
            Settings.Pin.Value = "0000";

            Settings.OnlyAtStartOfRun.Value = true;
            int days = Ship.gameStats.daysSpent, quotas = TimeOfDay.Instance.timesFulfilledQuota;
            Rule("start of a run: at the start", AskAs(Host), "done");
            Ship.gameStats.daysSpent = 1;
            Rule("start of a run: after the first day", AskAs(Host), Start);
            Ship.gameStats.daysSpent = days;
            TimeOfDay.Instance.timesFulfilledQuota = 1;
            Rule("start of a run: after meeting a quota", AskAs(Host), Start);
            TimeOfDay.Instance.timesFulfilledQuota = quotas;
            Settings.OnlyAtStartOfRun.Value = false;

            Check("the PIN isn't in anything that's sent to guests", () =>
            {
                Settings.Pin.Value = "739182";
                string sent = Newtonsoft.Json.JsonConvert.SerializeObject(new object[] { Options.ForMenu(), GuestSettings.ToSend() });
                Settings.Pin.Value = "0000";
                return sent.Contains("739182") ? "it is" : null;
            });
            Check("turned off in its config, choices can't be picked", () =>
            {
                Settings.Enabled.Value = false;
                string answer = Ask("line|wipe.scrap", "none");
                bool anyOff = Deciders.SwitchedOff.Any();
                Settings.Enabled.Value = true;
                return anyOff ? "some patches are still off" : answer == "That can't be picked: this mod is off in its config." ? null : answer;
            });
        }

        static object OpenMenu => InteractiveTerminalAPI.UI.InteractiveTerminalManager.Instance == null ? null
            : AccessTools.Field(typeof(InteractiveTerminalAPI.UI.InteractiveTerminalManager), "mainApplication").GetValue(InteractiveTerminalAPI.UI.InteractiveTerminalManager.Instance);

        /// <summary>Moves the real menu's cursor down to a line, then picks it. If the line isn't there, it looks on the next page.</summary>
        static IEnumerator PickLine(string startsWith)
        {
            for (int page = 0; page < 6; page++)
            {
                var menu = OpenMenu as Menu;
                int at = menu?.Names.FindIndex(n => n.StartsWith(startsWith)) ?? -1, more = menu?.Names.IndexOf("More") ?? -1;
                if (at < 0 && more < 0)
                {
                    Check($"terminal: pick \"{startsWith}\"", () => menu == null ? "our menu isn't open" : "it isn't there. The lines are: " + string.Join(" | ", menu.Names));
                    yield break;
                }
                for (int i = 0; i < (at >= 0 ? at : more); i++)
                {
                    menu.MoveCursorDown();
                    yield return null;
                }
                menu.Submit();
                yield return new WaitForSecondsRealtime(0.5f);
                if (at >= 0) yield break;
            }
            Check($"terminal: pick \"{startsWith}\"", () => "it isn't on any page");
        }

        static void OnScreen(string what, Terminal terminal, params string[] texts) => Check($"terminal: {what}", () =>
        {
            // the menu wraps its text, with a border on each side, so compare the words
            string Words(string s) => string.Join(" ", System.Text.RegularExpressions.Regex.Replace(s, "<[^>]*>", "").Split(new[] { ' ', '\n', '\r', '│' }, StringSplitOptions.RemoveEmptyEntries));
            string screen = Words(terminal.screenText.text);
            string missing = texts.FirstOrDefault(t => !screen.Contains(Words(t)));
            return missing == null ? null : $"\"{missing}\" isn't on the screen:\n{terminal.screenText.text}";
        });

        static IEnumerator TerminalRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            Check("find Company R&D's KeepGear", () => KeepGear == null ? "it isn't there" : KeepGear.Entry.GetSerializedValue() == "true" ? null : "it's off");
            if (failed > 0) yield break;
            AccessRules();
            if (KeepGear.Entry.GetSerializedValue() != "true") SetOther(Rnd, "KeepGear", "true");

            // now at the real terminal, with the PIN needed
            Settings.RequirePin.Value = true;
            var terminal = Object.FindObjectOfType<Terminal>();
            terminal.BeginUsingTerminal();
            yield return new WaitForSecondsRealtime(3f);
            Check("terminal: it's open", () => terminal.terminalInUse ? null : "it isn't");
            foreach (char c in Menu.Command)
            {
                terminal.screenText.text += c; // the game notices this the same way as typing
                yield return null;
            }
            Check($"terminal: the game sees \"{Menu.Command}\" typed", () => terminal.textAdded == Menu.Command.Length && terminal.screenText.text.EndsWith(Menu.Command) ? null
                : $"it sees {terminal.textAdded} letters, and the text ends with \"{terminal.screenText.text.Substring(Math.Max(0, terminal.screenText.text.Length - 12))}\"");
            terminal.OnSubmit();
            yield return new WaitForSecondsRealtime(1.5f);
            Check("terminal: submitting it opens our menu", () => OpenMenu is Menu ? null : OpenMenu == null ? "nothing opened" : OpenMenu.GetType().FullName);
            if (!(OpenMenu is Menu)) { terminal.QuitTerminal(); yield break; }
            OnScreen("the first page is on the screen", terminal, Plugin.Name, Options.Wiped, Options.Fired, Options.More);
            Note("the terminal shows:\n" + terminal.screenText.text);

            yield return PickLine(Options.Fired);
            yield return PickLine("Company R&D:");
            OnScreen("Company R&D's page is on the screen", terminal, "Keep research: Yes", "Keep active gear effects: Yes");
            yield return PickLine("Keep active gear effects");
            yield return PickLine("No");
            OnScreen("without the PIN, it says it's needed", terminal, "PIN needed.");
            Check("terminal: without the PIN, nothing changed", () => KeepGear.Entry.GetSerializedValue() == "true" ? null : "it did");

            // back to the first page to enter the PIN
            yield return PickLine("Back");
            yield return PickLine("Back");
            yield return PickLine("Back");
            yield return PickLine("Enter the PIN");
            for (int i = 0; i < 4; i++) yield return PickLine("0");
            OnScreen("the PIN is hidden as it's entered", terminal, "PIN: ****");
            yield return PickLine("Done");
            yield return PickLine(Options.Fired);
            yield return PickLine("Company R&D:");
            yield return PickLine("Keep active gear effects");
            yield return PickLine("No");
            OnScreen("with the PIN, it says what it's now", terminal, "Keep active gear effects: No.");
            Check("terminal: with the PIN, it really changed, and was backed up", () => KeepGear.Entry.GetSerializedValue() != "false" ? "it didn't change"
                : OtherMods.Originals().ContainsKey(KeepGear.Id) ? null : "it wasn't backed up");

            // a choice that changes other things has to ask first
            Settings.RequirePin.Value = false;
            string before = string.Join("|", Options.ForMenu().Select(o => o.Id + o.Value));
            yield return PickLine("Back");
            yield return PickLine("Back");
            yield return PickLine("Furniture:");
            yield return PickLine("Most of the base game's furniture is kept");
            OnScreen("a choice that changes other things says which ones first", terminal, "This would also change:", "Suits: Only the green, hazard, pajama and purple suits are kept");
            yield return PickLine("Don't change anything");
            Check("terminal: \"Don't change anything\" changes nothing", () => string.Join("|", Options.ForMenu().Select(o => o.Id + o.Value)) == before ? null : "something changed");

            yield return PickLine("Back");
            yield return PickLine("Back");
            yield return PickLine("Leave");
            yield return new WaitForSecondsRealtime(1f);
            Check("terminal: \"Leave\" closes the menu", () => OpenMenu == null && terminal.terminalInUse ? null : "it didn't");
            terminal.QuitTerminal();
            yield return new WaitForSecondsRealtime(1f);
            Check("terminal: the player can leave it", () => !terminal.terminalInUse && !Ship.localPlayerController.inTerminalMenu ? null : "they can't");
            SetOther(Rnd, "KeepGear", "true");
            Check("no warnings", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings) : null);
        }

        // ---------------- the host's settings, as a guest uses them ----------------

        const string Places = "Ship|SaveShipFurniturePlaces", Suits = "Mechanics|SavePlayerSuits", Moon = "3. General Tweaks|Starting Moon";

        static string Now(string mod, string at) => OtherMods.Setting(mod, at)?.Entry.GetSerializedValue();

        static string OnDisk(string mod, string at) => File.ReadAllText(OtherMods.Setting(mod, at).Entry.ConfigFile.ConfigFilePath);

        static Sent Send(string mod, string at, string value, string version = null) =>
            new Sent { Mod = mod, At = at, Value = value, Version = version ?? OtherMods.Installed(mod).Metadata.Version.ToString() };

        static IEnumerator GuestRun()
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false;
            string saved = Path.Combine(BackupsFolder, "host-values.json");
            var sent = GuestSettings.ToSend();
            foreach (var s in sent) Note($"sent to guests: {s.Mod} {s.Version}, {s.At} = {s.Value}");
            Check("it sends the three settings that need it, and no others", () => string.Join(", ", sent.Select(s => s.At).OrderBy(a => a)) == string.Join(", ", new[] { Places, Suits, Moon }.OrderBy(a => a)) ? null : string.Join(", ", sent.Select(s => s.At)));
            string places = Now("GeneralImprovements", Places), suits = Now("GeneralImprovements", Suits), moon = Now("ScienceBird", Moon), crd = Now("CompanyRnD", "Getting fired|KeepScrap");
            Check("the settings start at their defaults", () => places == "StartingFurniture" && suits == "true" && moon == "Experimentation" && crd == "true" ? null : $"{places}, {suits}, {moon}, {crd}");
            Check("ScienceBird Tweaks finished loading", () => OtherMods.InUse(OtherMods.Setting("ScienceBird", Moon)) ? null : "its starting moon patch isn't on");
            string gi = OnDisk("GeneralImprovements", Places), sb = OnDisk("ScienceBird", Moon);
            int cupboard = Find("Cupboard"), assurance = Array.FindIndex(Ship.levels, l => l.PlanetName.Contains("Assurance"));
            Check("find the cupboard and Assurance", () => cupboard >= 0 && assurance >= 0 && Ship.defaultPlanet != assurance ? null : $"{cupboard}, {assurance}, {Ship.defaultPlanet}");
            if (failed > 0) yield break;

            // what a guest has to turn down
            foreach (var (what, bad, why) in new[]
            {
                ("another version of the mod", Send("GeneralImprovements", Places, "None", "0.0.1"), new int?(GuestSettings.WrongVersion)),
                ("a value it can't be", Send("GeneralImprovements", Places, "Nonsense"), GuestSettings.WrongSetting),
                ("no value", new Sent { Mod = "GeneralImprovements", At = Places, Version = OtherMods.Installed("GeneralImprovements").Metadata.Version.ToString() }, GuestSettings.WrongSetting),
                ("a setting that isn't on the list", Send("CompanyRnD", "Getting fired|KeepScrap", "false"), null),
                ("a setting that isn't a real one", Send("GeneralImprovements", "no section", "false"), null),
            })
                Check($"a guest turns down {what}, and nothing changes", () =>
                {
                    var refused = GuestSettings.UseAll(new List<Sent> { bad });
                    string got = string.Join(", ", refused.Select(r => r.Why)), want = why == null ? "" : why.ToString();
                    return got != want ? $"refused for {got}, not {want}" : Now("GeneralImprovements", Places) != places || Now("CompanyRnD", "Getting fired|KeepScrap") != crd ? "something changed"
                        : GuestSettings.Count > 0 || File.Exists(saved) ? "it saved something" : null;
                });

            // what a guest uses
            Check("a guest uses the host's values", () =>
            {
                var refused = GuestSettings.UseAll(new List<Sent> { Send("GeneralImprovements", Places, "None"), Send("GeneralImprovements", Suits, "false"), Send("ScienceBird", Moon, "Assurance") });
                return refused.Count > 0 ? "refused: " + string.Join(", ", refused.Select(r => $"{r.At} {r.Why}"))
                    : Now("GeneralImprovements", Places) == "None" && Now("GeneralImprovements", Suits) == "false" && Now("ScienceBird", Moon) == "Assurance" ? null : "they didn't all change";
            });
            Check("the host's values aren't in the guest's config files", () => OnDisk("GeneralImprovements", Places) == gi && OnDisk("ScienceBird", Moon) == sb ? null : "a file changed");
            Check("the guest's own values are saved first", () => GuestSettings.Count == 3 && File.Exists(saved) && new[] { places, moon }.All(File.ReadAllText(saved).Contains) ? null : $"{GuestSettings.Count}, {File.Exists(saved)}");
            Check("the starting moon changes in this lobby", () => Ship.defaultPlanet == assurance ? null : $"it's {Ship.levels[Ship.defaultPlanet].PlanetName}");

            yield return NormalGame(When.Fired);
            yield return MoveAndGetFired("with the host's values", cupboard, false, assurance);

            Check("leaving puts everything back", () =>
            {
                GuestSettings.PutAllBack();
                return Now("GeneralImprovements", Places) == places && Now("GeneralImprovements", Suits) == suits && Now("ScienceBird", Moon) == moon ? null : "it didn't";
            });
            Check("the config files still haven't changed, and nothing is left in our file", () => OnDisk("GeneralImprovements", Places) != gi || OnDisk("ScienceBird", Moon) != sb ? "a file changed"
                : GuestSettings.Count > 0 || File.Exists(saved) ? "something is left" : null);
            Check("the starting moon is the game's own again", () => Ship.defaultPlanet == OtherMods.GamesPlanet && Ship.defaultPlanet != assurance ? null : $"it's {Ship.levels[Ship.defaultPlanet].PlanetName}");
            yield return MoveAndGetFired("with the guest's own values", cupboard, true, OtherMods.GamesPlanet);

            // something else saves the config file, and then the game crashes
            Check("after a crash, even if the host's value was saved, the guest's own value comes back", () =>
            {
                GuestSettings.UseAll(new List<Sent> { Send("GeneralImprovements", Places, "None") });
                OtherMods.Setting("GeneralImprovements", Places).Entry.ConfigFile.Save();
                if (!OnDisk("GeneralImprovements", Places).Contains("SaveShipFurniturePlaces = None")) return "the host's value wasn't saved, so this doesn't test anything";
                GuestSettings.ForgetLikeACrash();
                GuestSettings.PutAllBack();
                return Now("GeneralImprovements", Places) != places ? "it's " + Now("GeneralImprovements", Places)
                    : !OnDisk("GeneralImprovements", Places).Contains("SaveShipFurniturePlaces = " + places) ? "the file still has the host's value" : File.Exists(saved) ? "something is left" : null;
            });
            Check("if the host changes it twice, the guest's first value still comes back", () =>
            {
                GuestSettings.UseAll(new List<Sent> { Send("GeneralImprovements", Places, "None") });
                GuestSettings.UseAll(new List<Sent> { Send("GeneralImprovements", Places, "All") });
                if (Now("GeneralImprovements", Places) != "All") return "it didn't use the second one";
                GuestSettings.UseAll(new List<Sent>()); // the host turned this off
                return Now("GeneralImprovements", Places) == places && GuestSettings.Count == 0 ? null : "it's " + Now("GeneralImprovements", Places);
            });
            Check("a change the player makes themselves is kept", () =>
            {
                var entry = OtherMods.Setting("GeneralImprovements", Places).Entry;
                GuestSettings.UseAll(new List<Sent> { Send("GeneralImprovements", Places, "None") });
                entry.SetSerializedValue("All");
                GuestSettings.PutAllBack();
                string now = entry.GetSerializedValue();
                entry.SetSerializedValue(places);
                return now == "All" && GuestSettings.Count == 0 && !File.Exists(saved) ? null : $"it's {now}, with {GuestSettings.Count} left";
            });

            // the host changes it outside our menu
            Check("on the host, a change made outside our menu works straight away, and can be changed back", () =>
            {
                var entry = OtherMods.Setting("ScienceBird", Moon).Entry;
                entry.SetSerializedValue("Assurance");
                int now = Ship.defaultPlanet;
                string willSend = GuestSettings.ToSend().First(s => s.At == Moon).Value;
                entry.SetSerializedValue(moon);
                return now != assurance ? $"it's {Ship.levels[now].PlanetName}" : willSend != "Assurance" ? "guests would get " + willSend
                    : Ship.defaultPlanet == OtherMods.GamesPlanet ? null : $"it's still {Ship.levels[Ship.defaultPlanet].PlanetName}";
            });
            Check("no warnings", () => Support.Warnings.Any() ? string.Join("; ", Support.Warnings) : null);
        }

        /// <summary>Moves the cupboard, which comes with the ship, then gets fired. GeneralImprovements decides whether it stays there.</summary>
        static IEnumerator MoveAndGetFired(string what, int cupboard, bool stays, int moon)
        {
            var start = Spot(cupboard);
            var placed = Object.FindObjectsOfType<PlaceableShipObject>().First(p => p.unlockableID == cupboard);
            var to = start + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(Ship.shipInnerRoomBounds.bounds.center - start, Vector3.up), 1.5f);
            ShipBuildModeManager.Instance.PlaceShipObject(to, placed.mainMesh.transform.eulerAngles, placed, false);
            yield return new WaitForSecondsRealtime(1f);
            var moved = Spot(cupboard);
            Check($"{what}: the cupboard has been moved", () => Vector3.Distance(start, moved) > 0.5f ? null : $"from {start} to {moved}");
            yield return GetFired(what);
            var now = Spot(cupboard);
            Note($"{what}: the cupboard was at {start}, was moved to {moved}, and is now at {now}. The ship is at {Ship.currentLevel.PlanetName}");
            Check($"{what}: the cupboard {(stays ? "is still where it was moved to" : "is back where it started")}", () => Vector3.Distance(now, stays ? moved : start) < 0.5f ? null : $"it's at {now}");
            Check($"{what}: the ship is at {Ship.levels[moon].PlanetName}", () => Ship.currentLevelID == moon ? null : Ship.currentLevel.PlanetName);
        }

        /// <summary>Checks Harmony's own list of patches, not just our record of them.</summary>
        static string OnlyThisIsOn(Decider chosen)
        {
            if (chosen == null) return "no mod is in charge";
            if (Deciders.InCharge(chosen.When) != chosen) return $"{Deciders.InCharge(chosen.When)?.Name} is in charge";
            if (!PatchesOn(chosen)) return $"some of {chosen.Name}'s patches are off";
            var others = Deciders.For(chosen.When).Where(d => d != chosen && AnyPatchOn(d)).Select(d => d.Name).ToList();
            return others.Count == 0 ? null : "also on: " + string.Join(", ", others);
        }

        static void PutInCharge(Decider d)
        {
            Settings.Enabled.ConfigFile.SaveOnConfigSet = false; // who's in charge isn't kept for the next run
            Settings.InCharge(d.When).Value = d.Owner;
            Check($"{d.Name}: it's the only one on", () => OnlyThisIsOn(d));
        }

        static void SetOther(string guid, string key, string value) => Check($"change {key} to {value} in this lobby", () =>
        {
            var found = OtherMods.Find().FirstOrDefault(f => f.Mod.Metadata.GUID == guid && f.Entry.Definition.Key == key);
            if (found == null) return "it wasn't found";
            string before = found.Entry.GetSerializedValue(), id = "setting|" + found.Id,
                answer = Ask(id, value, Line(id)?.Picks.FirstOrDefault(p => p.Id == value)?.Changes), now = found.Entry.GetSerializedValue();
            if (now != value) return $"it's {now}. The answer was: {answer}";
            return before == value || OtherMods.Originals().ContainsKey(found.Id) ? null : "it wasn't backed up";
        });
    }
}
