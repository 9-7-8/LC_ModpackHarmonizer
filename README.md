# Modpack Harmonizer

**A patch for modpacks, not a stand-alone mod.** It makes the mods in a Lethal Company modpack work together where they get in
each other's way: mods that change what's lost **when your whole team dies or you're fired**, mods that change what happens
**when an enemy dies**, small **tweak and fix mods** that can do the same thing twice, and **suit packs** loaded by More Suits
(which can give players different suits under the same ID).

**It does nothing on its own.** It has no rules, items, rewards or tweaks of its own. With none of the mods below installed,
nothing changes. **If you want what another mod does, you still need that mod.**

This page is the developer documentation: what each part does, how it works, every game method and other mod's method it
patches, and how it was tested. **Players:** the short version is [release/README.md](release/README.md) (the page that goes
in the release zip).

> ## ⚠️ Read this first
> **This hasn't been tested with more than one player.** Only automated two-copy runs on one PC, and nobody has played it by
> hand, alone or together. It's the code of three older harmonizers put together, plus a new
> suits part (see [Testing](#testing)). Each older harmonizer was checked on its own, as far as its own README said. Modpack
> Harmonizer itself has only been started in automated two-copy LAN runs: two on 2026-12-03, which checked the suits part (the
> other three parts started without errors there, but what they do wasn't checked), and four on 2026-12-06, which checked the
> Join and leave handlers, Terminal after a leaver and LethalHands tulip snakes parts, and two more that evening for the 0.1.16 parts. Expect problems, and please report them.
>
> - **Back up your saves before you use it,** especially in multiplayer. They're in
>   `%USERPROFILE%\AppData\LocalLow\ZeekerssRBLX\Lethal Company`.
> - **Everyone should have this mod,** with the same versions of it and their other mods.
> - **If something goes wrong,** or everything works, please [open an issue](https://github.com/9-7-8/LC_ModpackHarmonizer/issues/new)
>   and tell us your mods and how many players you had. It really helps.

## Mods it makes work on v81
Mods that were broken on Lethal Company v81 (or in a big pack) in a way a small patch can fix. Each fix only gives the mod back
what it was meant to do; nothing new is added. Every fix has its own `Enabled` setting (on by default), and does nothing when its
mod isn't installed. "Automated" means our Modpack Builder smoke test on one PC, one player (see [Testing](#testing)); **nobody has
checked any of these by hand or with two players yet.**

| Mod | Version | Author | What was broken | What Modpack Harmonizer does | Turn it off | How it was checked |
|---|---|---|---|---|---|---|
| [Anomalous Ducks](https://thunderstore.io/c/lethal-company/p/Sconeys/AnomalousDucks/) | 1.1.5 | Sconeys | Its gnome and duck AIs call `EnemyAI.PlayerIsTargetable`, `EnemyAI.TargetClosestPlayer` and `PlayerControllerB.HasLineOfSightToPosition` with their pre-v81 parameters (20 call sites), so that code can't run (`MissingMethodException`); and every duck RPC throws `KeyNotFoundException` (old NetcodePatcher) | The [v81 call fixer](#v81-call-fixer) loads a fixed copy with those calls swapped for v81's and the duck's RPCs registered the v81 way | [v81 call fixer](#v81-call-fixer) - General / Enabled | Rewrite checked offline (no unresolved game reference left); the fixed copies load in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)); the two problems that run found were fixed 2026-12-05 and checked offline, not run again yet |
| [Brutal Company Minus](https://thunderstore.io/c/lethal-company/p/DrinkableWater/Brutal_Company_Minus/) | 0.13.22 | DrinkableWater | Not a v81 break: at every take-off it despawns its Warzone object even when there was no Warzone, and logs `Failed to destroy network objects.` (4 times per landing in the friends pack) | Only despawns a spawned Warzone object, on the server; otherwise just ends Warzone as the original does first | [Brutal Company Minus](#brutal-company-minus) - General / Enabled | one-player game run 2026-12-05 with all five mods ([before](test-logs/2026-12-05-MB-MH5l-nofix), [with the parts](test-logs/2026-12-05-MB-MH5l-run3)): 4 errors before, 0 with the part |
| [Coroner](https://thunderstore.io/c/lethal-company/p/EliteMasterEric/Coroner/) | 2.4.2 | EliteMasterEric | Not a v81 break: its stun grenade prefix reads `__instance.playerHeldBy`, but the game's `StunGrenadeItem.StunExplosion` is static, so `__instance` is always null: a caught `NullReferenceException` at every stun grenade explosion, and a player killed by a grenade in their hand never gets its stun grenade cause of death (live play, 2026-12-18) | Gives Coroner's prefix the `playerHeldBy` the game passes to `StunExplosion` | [Coroner stun grenades](#coroner-stun-grenades) - General / Enabled | **Code only, not run in the game yet.** Decompiled Coroner 2.4.2 (IL of the prefix: one `ldfld playerHeldBy` after `ldarg.0`) and the game's `StunGrenadeItem`; builds with 0 errors |
| [EnemyLoot](https://thunderstore.io/c/lethal-company/p/N4ghtwolf/EnemyLoot/) | 0.3.4 | N4ghtwolf | Not a v81 break: its spoon postfix on `PlayerControllerB.DamagePlayer` does `(held as SpoonBehaviour).IsSpoonActive`, a `NullReferenceException` whenever the hurt player holds anything else; it also stops what hurt them: Surfaced's urchin, Fair AI's turrets, UsualScrap's rose in the middle of a grab (9 times in live play, 2026-12-18) | Skips EnemyLoot's spoon postfix unless the player holds its spoon | [EnemyLoot spoon with other items](#enemyloot-spoon-with-other-items) - General / Enabled | **Code only, not run in the game yet.** Decompiled EnemyLoot 0.3.4 (IL_0013: `isinst SpoonBehaviour`, then `callvirt get_IsSpoonActive` on the result); builds with 0 errors |
| [Fair AI](https://thunderstore.io/c/lethal-company/p/TheFluff/FairAI/) | 1.6.2 | TheFluff | Not a v81 break: its `TurretAIPatch.BerserkFunction` checks the `fadeBulletAudioCoroutine` FieldInfo instead of its value before `StopCoroutine`, so a turret going berserk with no sound fade running throws "routine is null" and skips the rest of that frame (once in live play, 2026-12-18) | Skips that stop when there is no coroutine, as the game's own `Turret.Update` does | [Fair AI berserk turrets](#fair-ai-berserk-turrets) - General / Enabled | **Code only, not run in the game yet.** Decompiled Fair AI 1.6.2 (one `StopCoroutine(Coroutine)` call in `BerserkFunction`) and the game's `Turret`; builds with 0 errors |
| [ItemSCPs](https://thunderstore.io/c/lethal-company/p/ProjectSCP/ItemSCPs/) (SCP-207) | 0.1.5 | ProjectSCP | Not a v81 break: `SCP207Behavior.DiscardItem` resets `previousPlayerHeldBy`, which only a drink sets, so dropping a bottle nobody drank from throws a `NullReferenceException`: the drop never reaches the other players, and when a player left holding one the host's `StartOfRound.OnPlayerDC` stopped halfway ("Error while handling player disconnect!"; live play, 2026-12-18) | Sets that holder to the player dropping the bottle; the [Item drop guard](#item-drop-guard) lets the drop finish for any item whose drop code throws | [SCP-207 dropped undrunk](#scp-207-dropped-undrunk) and [Item drop guard](#item-drop-guard) - General / Enabled | **Code only, not run in the game yet.** Decompiled ItemSCPs 0.1.5 and the game's `GrabbableObject.DiscardItemOnClient`, `PlayerControllerB.DropAllHeldItems` / `DropHeldItem`; the guest's log from 2026-12-18; builds with 0 errors |
| [Quick Drop freeze](#quick-drop-freeze) | (new, 0.1.52) | Quick Drop's next-item switch runs only for the local player, can't loop forever, and is sent to the others |
| [Quick Drop](https://thunderstore.io/c/lethal-company/p/Nases/Quick_Drop/) | 1.0.1 | Nases | Not a v81 break: `quickDropItemsPatch`, a prefix on `PlayerControllerB.Discard_performed`, runs for every player object (the game's own body returns for all but the local one) and loops `for (num = NextItemSlot(true); num != currentItemSlot; num = (num + 1) % ItemSlots.Length)`; with `currentItemSlot` outside the slots (50, the belt, after its tool is gone) and every slot empty it never ends: a permanent freeze on the drop key (2026-12-23, twice on one guest). It also switches other players' slots locally only | Skips it and does the switch bounded, for the local player only, sent with `SwitchToSlotServerRpc` |
| [Every weapon fits the weapon slot](#every-weapon-fits-the-weapon-slot) | (new, 0.1.53) | Every weapon in the game (items that hit or shoot) goes into ReservedWeaponSlot's weapon slot, not only its list of names |
| [ReservedWeaponSlot](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedWeaponSlot/) (on ReservedItemSlotCore 2.0.55) | 1.1.5 | FlipMods | Not a v81 break: what counts as a weapon is a fixed list of item names made in its `Awake` (Shovel, Stop sign, Yield sign, Kitchen knife, Toy Hammer, Australium Shovel, Shotgun, Zap gun, Rocket Launcher, Flaregun, Revolver) plus its `AdditionalMeleeWeaponsInSlot` setting, so scrap weapons (UsualScrap's Antique Sword) and researched ones (Company R&D's Arc Rifle, Breaching Hammer) went into the normal slots | When a game starts, the host adds every weapon it finds to that slot through ReservedItemSlotCore's `AddItemToReservedItemSlot` (guests get the host's list) |
| [Brutal Company Minus](https://thunderstore.io/c/lethal-company/p/DrinkableWater/Brutal_Company_Minus/) | 0.13.22 | DrinkableWater | Not a v81 break: with Emergency Dice Updated 1.14.2 and Moonswept 1.4.0, its Bad Dice, Cleaners, Moving Turrets and No turrets events look for those mods' assets by old names (`GetItem(MysteryDiceItem) failed` and four more) and get blank items and enemies | Swaps each old name for the current one when only the current one is loaded ([details](#brutal-company-minus-names)) | Brutal Company Minus names - General / Enabled | Automated one-player run 2026-12-05: all five names found, the events' items and enemies have prefabs, 0 errors |
| [CreepyBrackens](https://thunderstore.io/c/lethal-company/p/J_Mods/CreepyBrackens/) | 1.0.0 | J_Mods | Loads its sound from `plugins\ColtG5-CreepyBrackens\`, a folder mod managers no longer make (it installs as `J_Mods-CreepyBrackens`), so the sound never plays and it logs `InvalidOperationException: HTTP/1.1 404 Not Found` when a Bracken comes near | Points it at the `creepy-bracken-sound.mp3` next to its own DLL; if the old folder exists, nothing changes | [CreepyBrackens](#creepybrackens) - General / Enabled | Automated: error with 0.1.2, gone with 0.1.3 (Bracken spawned near the player). Hearing the sound not checked |
| [Crest](https://thunderstore.io/c/lethal-company/p/Guodan/Crest/) | 1.1.2 | Guodan | Its moon's item dropship was made before the Company Cruiser update and has no ropes, which v81's `ItemDropship.Update` reads every frame: a `NullReferenceException` every frame on the moon (10,233 in one landing, lag), and bought items never arrive there | Gives that dropship a hidden stand-in rope (any moon with this problem, not only these two) | [Older moons dropship](#older-moons-dropship) - General / Enabled | Automated one-player game runs ([2026-12-05-B solo runs](test-logs/2026-12-05-B-TESTING.md)): with the part off, 10,830 (Outpost 31) and 9,559 (Crest) `ItemDropship.Update` errors and an order never delivered; with it on, 0 errors and the order delivered after 28 s, on both moons and in the whole friends pack. Also: both moons' scene files read (their dropship has no `ropes` or `ropeDestinations`); the first error counts are from a friends session (2026-12-05) |
| [Emergency Dice Updated](https://thunderstore.io/c/lethal-company/p/slayer6409/Emergency_Dice_Updated/) | 1.14.2 | slayer6409 | Not a v81 break: leaving a game, `Networker.OnNetworkDespawn` clears its `Instance` before its reset uses it: a `NullReferenceException`, and the rest of the reset (flying, meteors, lever shake, ...) never runs | Runs the reset first, then clears `Instance` | [Emergency Dice](#emergency-dice) - General / Enabled | one-player game run 2026-12-05 with all five mods ([before](test-logs/2026-12-05-MB-MH5l-nofix), [with the parts](test-logs/2026-12-05-MB-MH5l-run3)): 1 error while quitting before, 0 with the part |
| [Fairer Fire Exits](https://thunderstore.io/c/lethal-company/p/MikuOreo/Fairer_Fire_Exits/) | 2.0.2 | MikuOreo | Not a v81 break: closing the game while hosting logs `NullReferenceException` ("Error while disconnecting"): its `Disconnect` prefix looks for Netcode's `NetworkManager` after it's gone | Skips that step when there's no network left | [Fairer Fire Exits](#fairer-fire-exits) - General / Enabled | one-player game run 2026-12-05 ([log](test-logs/2026-12-05-MB-MHApparatus-value)): the game was closed while hosting, the part skipped the step, no error (before: the friends pack test of 2026-12-05 logged "Error while disconnecting" from `FFENetworkManager.DespawnNetworkHandler`) |
| [Boombox Controller](https://thunderstore.io/c/lethal-company/p/KoderTeh/Boombox_Controller/) | 1.2.7 | KoderTeh | Its prefix replaces the game's pick-up tip (`SetHoverTipAndCurrentInteractTrigger`) and calls its own pre-v81 copy of `FirstEmptyItemSlot`, which reads `ItemSlots[currentItemSlot]`; with an item on the v81 belt slot (slot 50) that throws `IndexOutOfRangeException` every frame you look at an item (host log, 2026-12-06: hundreds) | Its slot check gets the same answer without reading past the end | [Boombox Controller belt slot](#boombox-controller-belt-slot) - General / Enabled | Test `tools/boomboxbelt/sim` (2026-12-07): the real Boombox Controller 1.2.7 DLL, the game's `PlayerControllerB` and this part's built prefix under the pack's HarmonyX: 18/18 pass; without the part (unpatched, switched off, or the 0.1.13 `__instance` prefix) the belt slot throws the logged `IndexOutOfRangeException`. Play logs: 0 of these errors in every log on 0.1.14 or newer (the user's host log and a friend's log from 2026-12-06 16:23-16:28, and 15 later test runs), against 163 in the friend's 0.1.13 log and 203 in the host's 0.1.12 log |
| [EnemyLoot](https://thunderstore.io/c/lethal-company/p/N4ghtwolf/EnemyLoot/) with GetLootForKills 1.2.5 | 0.3.4 | N4ghtwolf | Not a v81 break: both drop loot when an enemy dies, so a killed Thumper dropped a Thumper Sample and an Orange Orb; EnemyLoot's settings can't turn its drops off per enemy | EnemyLoot drops only for enemies without their own unique GetLootForKills drop | [EnemyLoot with GetLootForKills](#enemyloot-with-getlootforkills) - General / Enabled | Automated one-player run (2026-12-06): four killed enemies dropped only GetLootForKills' items |
| [FasterItemDropship](https://thunderstore.io/c/lethal-company/p/FlipMods/FasterItemDropship/) | 1.3.1 | FlipMods | When its own copy of the ship's terminal is missing (it only takes one in a prefix on `Terminal.Start`), its `ItemDropship.Update` prefix throws a `NullReferenceException` every frame on a moon (3,541 in one run of a ~125-mod pack), and the dropship isn't faster | Gives it the terminal (and delivery list) the dropship itself uses, only when its copy is missing | [FasterItemDropship](#fasteritemdropship) - General / Enabled | Code only: alone it never throws (0 errors before and after; the dropship came after 10 s instead of 20). The big pack where it threw couldn't host in our run, so the fix wasn't seen working there |
| [FastStartup](https://thunderstore.io/c/lethal-company/p/flerouwu/LC_FastStartup/) | 1.1.2 | flerouwu | In a big pack it gives up skipping the splash screens at once and logs `Failed to remove splash screen: 15 seconds has passed since startup!` (it counts its 15 seconds from game start, and mod loading alone takes longer) | Its splash loop counts its 15 seconds from when the game has finished loading (the first scene) instead. Its settings aren't changed | [Startup](#startup) - General / Enabled | Automated: error with 0.1.1 in a ~125-mod pack (run A), gone with 0.1.2 (run D). Whether the splash visibly ends sooner wasn't watched |
| [ItemSCPs](https://thunderstore.io/c/lethal-company/p/ProjectSCP/ItemSCPs/) | 0.1.5 | ProjectSCP | Not a v81 break: SCP-498, the alarm clock, rings two minutes after every snooze and its `CalculateVolumes` raises it to full volume over five minutes (its clip `ExtraLoudAlarm` is -1.3 dBFS for its loudest 0.4 s, louder than any vanilla sound, -6.25); ItemSCPs has no setting to silence it (only `Snooze Time` and `Time To Max Volume`) | Mutes its alarm sources on every player's game; it stays scrap and snoozable, its other effects unchanged | [SCP-498 mute](#scp-498-mute) - General / Enabled | Automated two-copy LAN runs, 2026-12-07 ([log](test-logs/2026-12-07-0119-TESTING.md)): with its alarm started, on: playing and muted (and its 4 door sources) on host and client, still "Snooze [E]"; off: playing, not muted. Code read: its decompiled `SCP498Behavior` |
| [GetLootForKills](https://thunderstore.io/c/lethal-company/p/TheFluff/GetLootForKills/) | 1.2.5 | TheFluff | Not a v81 break: the loot a killed enemy drops gets its value only on the host's game; its `SyncScrapValuesClientRpc` is a plain static method (the DLL was never run through Netcode's patcher), so guests see that loot as $0 (scan, "collected" box, the round's total) | The host sends each loot item's value to the guests | [GetLootForKills values for guests](#getlootforkills-values-for-guests) - General / Enabled | Automated two-copy LAN runs (2026-12-06): on, the guest's loot was worth $77 like the host's; off, $0 |
| [Gnomes](https://thunderstore.io/c/lethal-company/p/Sconeys/Gnomes/) | 2.1.21 | Sconeys | Its gnome AIs call `EnemyAI.PlayerIsTargetable`, `TargetClosestPlayer` and `PlayerControllerB.HasLineOfSightToPosition` with pre-v81 parameters and `DropAllHeldItemsServerRpc`, which v81 removed, so that code can't run (`MissingMethodException`); its gnome item's RPCs use the old NetcodePatcher table | The [v81 call fixer](#v81-call-fixer) loads a fixed copy | [v81 call fixer](#v81-call-fixer) - General / Enabled | Automated one-player run (2026-12-06): a spawned gnome ran its AI with no error |
| [HeavyItemSCPs](https://thunderstore.io/c/lethal-company/p/ProjectSCP/HeavyItemSCPs/) | 2.0.0 | ProjectSCP | Not a v81 break: when SCP-427-1 throws a player it freezes them for 2 seconds with a coroutine (`SCP4271AI.FreezePlayer`), and its `KillEnemy` calls `StopAllCoroutines`. Killed inside those 2 seconds, the unfreeze never runs: the player can't move, look or interact until revived at the end of the day (live play, 2026-12-05: a shovel kill; even the spectator camera stayed stuck) | When SCP-427-1 is killed or removed, the player it was still holding still is unfrozen (only if the flags are still set) | [SCP-427-1](#scp-427-1) - General / Enabled | Automated one-player game runs ([2026-12-05-B solo runs](test-logs/2026-12-05-B-TESTING.md)): SCP-427-1 spawned, its `FreezePlayer` called, killed 0.5 s later: with the part off the player was still frozen 3 s later, with it on unfrozen (also in the whole friends pack). Also: the session's log and the decompiled `SCP4271AI` |
| [Huntdown](https://thunderstore.io/c/lethal-company/p/doggosuki/Huntdown/) | 1.6.5 | doggosuki | Not a v81 break: it finds reward items by exact asset name, and Emergency Dice Updated names its dice differently (`SacrificerItem`, ...), so picking one throws `NullReferenceException` and the reward comes late or never | Finds those items again (name ignoring case, spaces and a trailing "Item"); drops any still missing from the pool | [Huntdown](#huntdown) - General / Enabled | one-player game run 2026-12-05 with all five mods ([before](test-logs/2026-12-05-MB-MH5l-nofix), [with the parts](test-logs/2026-12-05-MB-MH5l-run3)): Thumper mission only (its pool has the Sacrificer die); the part found "Sacrificer (Item)" as `SacrificerItem`, the reward spawned, 0 errors |
| [Lethal Casino](https://thunderstore.io/c/lethal-company/p/mrgrm7/LethalCasino/) | 1.1.3 | mrgrm7 | `MissingMethodException` at the main menu (`MenuManager.DisplayMenuNotification(string, string)` gained a parameter), and placing a roulette bet throws `MissingFieldException` (`HUDManager.loadingDarkenScreen` is gone). lethal_coder's [Casino v81 Patch](https://thunderstore.io/c/lethal-company/p/lethal_coder/Casino_v81_Patch/) only skips the first | Its main-menu check uses v81's call; the roulette's bet list is shown by our copy without the removed line. **The Casino v81 Patch isn't needed**; with it installed too, both work | [Lethal Casino](#lethal-casino) - General / Enabled | one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)): the main menu has no error; one-player game run 2026-12-05 with lethal_coder's Casino v81 Patch also installed ([log](test-logs/2026-12-05-MB-MHCasino2)): a bet of 40 on 7 placed at the Company's roulette through its own PlaceBetServerRpc, the bet list showed on the HUD, 0 errors |
| Lethal Company itself (the game, not a mod) | v81 | Zeekerss | With moons and items that bring many lights with their own cookie (the pattern a lamp throws), HDRP's cookie atlas overflows: "No more space in the 2D Cookie Texture Atlas" every frame (355 times on 84 Junic in a guest's log, 2026-12-06) and some lights draw wrong | The farthest lights draw plain, the nearest keep their cookie; all come back when the ship leaves. The atlas is not made bigger | [Light cookie overflow](#light-cookie-overflow) - General / Enabled | Automated runs (2026-12-06): 64 test lights with their own cookie: on, 15 errors in the first second then none, the 4 nearest kept theirs; off, errors every second |
| Lethal Company itself (the game, not a mod) | v81 | Zeekerss | A decal projector with no material (Liminal Pools 1.0.17 has two, in its room `1E5B27`) makes HDRP throw `ArgumentNullException` in `DecalSystem` (`DecalSet.SetCullResult`) and stop that frame's drawing part-way: about 50 times a landing in the friends pack, thousands in a small profile; Blame Finder can't name a mod (no mod code in the stack) | A decal with no material draws nothing, as it would anyway; the part names such decals in the log once per landing | [Decals with no material](#decals-with-no-material) - General / Enabled | Automated one-player runs (2026-12-07), Liminal Pools forced: off 11,795 and 5,677 errors; on 0 in three runs, and a forced empty result set was caught every time |
| Lethal Company itself (the game, not a mod) | v81 | Zeekerss | A game bug: using the terminal marks it busy on every game (`InteractTrigger.UpdateUsedByPlayerClientRpc`), and only the user's own game frees it again. `StartOfRound.OnPlayerDC` never does, so a player who leaves (or whose game freezes and drops out) while at the terminal keeps it busy for everyone until the lobby is hosted again: nobody can use it (live play, 2026-12-05) | Every game frees the leaver's terminal (and its light), or any other trigger they were locked into, the way the game does when a player steps off it | [Terminal after a leaver](#terminal-after-a-leaver) - General / Enabled | Automated two-copy LAN runs, 2026-12-06 ([log](test-logs/2026-12-06-LAN-TESTING.md)): with it on, the host could use the terminal after the client's game was closed at it; off, it stayed busy. The game's decompiled `InteractTrigger`, `Terminal` and `StartOfRound` |
| Lethal Company itself (the game, not a mod) | v81 | Zeekerss | A game bug: the Company desk finishes a sale only when every player's game has answered it (`CheckAllPlayersSoldItemsServerRpc` counts answers up to `GameNetworkManager.connectedPlayers`, and checks only when an answer comes). A player who leaves or crashes right after the pay, before their game answers, leaves the desk waiting for ever: hand out, no pay shown, nothing more can be sold (play night, 2026-12-12, at 71 Gordion) | The host finishes such a sale once the players still there have all answered, or 10 seconds after the pay; nothing is paid twice | [Company desk finishes a sale](#company-desk-finishes-a-sale) - General / Enabled | Code only: the game's decompiled `DepositItemsDesk` and the 2026-12-12 host log; not run in the game yet |
| Lethal Company itself (the game, not a mod) | v81 | Zeekerss | The Snare Flea's only hitbox (`CentipedeModel`'s trigger box: 0.52 x 1.14 x 0.75 m) sits round its head and reaches 0.62 m under the floor, while its body runs about 1.7 m further back; it never follows the model's pose on the ceiling or a face. Most shovel swings, punches and shots at the body missed (play night, 2026-12-23: "the snare flea still has a weirdly awful hitbox") | Each flea also gets a hit-only hitbox: six capsules along its spine bones, moved with them every frame; it never grabs anyone, so grabbing is unchanged. With LethalHands a punch also reaches a flea a shovel would | [Snare flea hitbox](#snare-flea-hitbox) - General / Enabled | **Code only, not run in the game yet.** The prefab read from the game's files (sharedassets1) and the decompiled `CentipedeAI`, `EnemyAICollisionDetect`, `Shovel`, `ShotgunItem`; builds with 0 errors |
| [LethalPlaytime](https://thunderstore.io/c/lethal-company/p/Nuclear_Fox/LethalPlaytime/) | 1.3.6 | Nuclear_Fox | Deprecated in 2024. Its monsters' AIs call `EnemyAI.TargetClosestPlayer`, `PlayerIsTargetable`, `ChooseFarthestNodeFromPosition` and `PlayerControllerB.HasLineOfSightToPosition` / `DropAllHeldItems` with pre-v81 parameters (`MissingMethodException` every frame), its four RPC-using types use the old NetcodePatcher table (grabs, jumpscares, animations, Boxy Boo's music box and Huggy's roar never reach other players), Miss Delight's door postfix throws on doors without three parents, and her light flicker drops frames | The [v81 call fixer](#v81-call-fixer) loads a fixed copy (its own setting); [LethalPlaytime v81 fixes](#lethalplaytime-v81-fixes) guards the door postfix and spaces the flicker | [LethalPlaytime v81 fixes](#lethalplaytime-v81-fixes) - General / Enabled | Fixed copies checked offline (every game reference resolves on v81; same changes as a private test patch); **not run in the game yet** |
| [LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/) | 1.7.13 | IAmBatby | Not a v81 break: with interiors or moons that bring their own copies of the game's traps (Tomb, LiminalPools, Liminal House, the FNAF moon), its `ContentRestorer` deletes those copies but leaves them on the network prefab list; Mirage's `StartOfRound.Awake` hook then throws a `NullReferenceException` and the host loads into fog with no ship, every time. And since the deleted copy drops out of the list Netcode compares at every later start, a player who restarted their game got "error while joining" (`NetworkConfig mismatch`) with a host who had hosted before in the same game, or the other way round | Gives each deleted copy an empty stand-in on the list right after it is deleted (0.1.35; before, it took them off) | [LethalLevelLoader restored traps](#lethallevelloader-restored-traps) - General / Enabled | Automated one-player runs of the full friends pack (2026-12-06): [without it](test-logs/2026-12-06-D12-friends-pack-off) no ship (stuck in fog); [with it](test-logs/2026-12-06-D12-friends-pack-on) every step passed |
| [LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/) with [LateLanding](https://thunderstore.io/c/lethal-company/p/Tweenz/LateLanding/) (and [DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/)) | 1.7.13 (LateLanding 1.0.5, DawnLib 0.9.27) | IAmBatby (Tweenz, TeamXiaolan) | Not a v81 break: LethalLevelLoader registers its bundle moons' scenes with Netcode by name only. A player joining while the ship is landed on one (LateLanding lets them) makes Netcode ask for the moon's scene by its full path, which nobody registered: "Scene '...AquatisPlanetScene.unity' couldn't be loaded because it has not been added to the build settings", then "An item with the same key has already been added" every frame; that joiner never got in, and the error went on every frame (30,000 times in a few minutes), in orbit too, until the host hosted again (live play, 2026-12-18, 112 Aquatis) | Finds the scene by its name, as the landing did; a join that still throws is dropped and that player disconnected once, so the error stops instead of repeating every frame | [Late join on a modded moon](#late-join-on-a-modded-moon) - General / Enabled | **Tested 2026-12-19, two copies on one PC, 112 Aquatis:** 0.1.46 fixed the host's side only (the guest failed: LethalLevelLoader hadn't loaded the moon's scene bundle yet); with 0.1.47, which loads it first, the guest got in and left with the ship. Written from: Decompiled LethalLevelLoader 1.7.13, DawnLib 0.9.27, LateLanding 1.0.5 and the game's Unity Netcode; the host's error lines from 2026-12-18; builds with 0 errors |
| [LethalHands](https://thunderstore.io/c/lethal-company/p/SlapItNow/LethalHands/) | 23.0.2 | SlapItNow | Not a v81 break: its punch (`PunchThrow`) sweeps a 0.8 m sphere straight ahead of the camera for `PunchRange` (1.2 m) and stops at the first thing it can hit; the Tulip Snake's only hitbox is a 0.7 m box on the ground, so a punch only reached it right at your feet, looking straight down, and never behind a friend it rides (live play, 2026-12-05: "should let you hit tulip snakes") | A punch that didn't hit a Tulip Snake also hits the nearest one a shovel swing would reach, with LethalHands' own punch | [LethalHands tulip snakes](#lethalhands-tulip-snakes) - General / Enabled | Automated two-copy LAN runs, 2026-12-06 ([log](test-logs/2026-12-06-LAN-TESTING.md)): one punch at a snake only a shovel reached killed it with the part on, missed it off. LethalHands' decompiled `PunchThrow`, the game's `Shovel.HitShovel`, the Tulip Snake prefab's hitbox |
| [Lethal Radiation](https://thunderstore.io/c/lethal-company/p/gamehog44/LethalRadiation/) | 1.2.2 | gamehog44 | Not a v81 break: its `EntranceTeleport.Update` postfix writes the entrance's hover tip every frame, so the game's "[Near activity detected!]" warning never shows, and once the apparatus is pulled its one shared on/off flag makes the outside entrances take turns (some say "[Radiation detected!]", others "Enter: [LMB]", or it flickers) | Takes that postfix out and adds one that does what it means: the radiation text while the apparatus is out and no enemy is near the door, otherwise the game's own tip | [Lethal Radiation](#lethal-radiation) - General / Enabled | one-player game run with Facility Meltdown 2026-12-05 ([before](test-logs/2026-12-05-MB-MHApparatus-nofix): a monster at the door, the tip stayed "Enter: [LMB]"; [with the part](test-logs/2026-12-05-MB-MHApparatus)): apparatus pulled (Facility Meltdown's meltdown started), "[Radiation detected!]" steady at both outside entrances, and with a monster at the door the game's "[Near activity detected!]" warning shows; 0 errors |
| [MemeSoundboard](https://thunderstore.io/c/lethal-company/p/Flof/MemeSoundboard/) | 1.1.2 | Flof | Its shop item's terminal info page is empty, so DawnLib throws a `NullReferenceException` when the terminal starts (DawnLib's side reported as [TeamXiaolan/DawnLib#155](https://github.com/TeamXiaolan/DawnLib/issues/155)) | Fills in that info page once, as the game starts | [MemeSoundboard](#memesoundboard) - General / Enabled | Automated: error without it (run E), gone with it (runs B, C). `info soundboard` and buying it not tried |
| [MirrorDecor](https://thunderstore.io/c/lethal-company/p/quackandcheese/MirrorDecor/) | 1.3.3 | quackandcheese | `Releasing render texture that is set as Camera.targetTexture!` (with MoreCompany cosmetics, and when its resolution slider is built) | Only a live mirror holds the render texture; resizing takes it off the camera first | [MirrorDecor](#mirrordecor) - General / Enabled | Automated: error without it (run E), gone with it (runs B, C). Buying and placing a mirror not tried |
| [Mystery Button](https://thunderstore.io/c/lethal-company/p/Tubbbe/Mystery_Button/) | 1.2.2 | Tubbbe | Not a v81 break: on the host, each button subscribes to Netcode's `OnClientConnectedCallback` and only unsubscribes when the first player joins, never on despawn. A button gone before anyone joined leaves a dead handler that throws `NullReferenceException` on every later join, and Netcode then skips every join handler after it. After the host quit to menu and re-hosted, the game's own (which gives the joiner their body) was one of those: the joiner got a black screen and couldn't move (live play, 2026-12-05) | Calls each join and leave handler on its own, the game's first; a handler whose object was destroyed is taken off the event (any mod) | [Join and leave handlers](#join-and-leave-handlers) - General / Enabled | Automated two-copy LAN runs, 2026-12-06 ([log](test-logs/2026-12-06-LAN-TESTING.md)): a button despawned, the host quit and hosted again; with it on the client joined and moved, off it never got a player. The session's logs; Mystery Button's and Netcode's decompiled code |
| [Observer](https://thunderstore.io/c/lethal-company/p/Reiko88/Observer/) | 2.1.0 | Reiko88 | `NullReferenceException` in `ObserversAI.PlayAtmosphereClientRpc` when a chaser that didn't spawn the Observer plays its atmosphere (its sound source was never set), and the sound is lost | Gives that chaser the Observer's sound source | [Observer](#observer) - General / Enabled | loads and patches with no error in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)) (SCP-3199 started with no tag error); the rest not set off in the game yet |
| [Outpost 31](https://thunderstore.io/c/lethal-company/p/LethalMatt/Outpost_31/) | 2.0.0 | LethalMatt | The same as Crest: its dropship has no ropes, so a `NullReferenceException` every frame on the moon (22,007 and 18,713 in two landings, lag), and bought items never arrive there | The same: a hidden stand-in rope | [Older moons dropship](#older-moons-dropship) - General / Enabled | Automated one-player game runs ([2026-12-05-B solo runs](test-logs/2026-12-05-B-TESTING.md)): with the part off, 10,830 (Outpost 31) and 9,559 (Crest) `ItemDropship.Update` errors and an order never delivered; with it on, 0 errors and the order delivered after 28 s, on both moons and in the whole friends pack. Also: both moons' scene files read (their dropship has no `ropes` or `ropeDestinations`); the first error counts are from a friends session (2026-12-05) |
| [PjonkGoose](https://thunderstore.io/c/lethal-company/p/XuXiaolan/PjonkGoose/) | 2.0.1 | XuXiaolan | It reads `EntranceTeleport.exitPoint`, which v81 removed (at spawn, and to go through doors), and calls `DropAllHeldItems(bool, bool)` with pre-v81 parameters (moving a body): `MissingFieldException` / `MissingMethodException`. Also (not a v81 break) its network helper was never registered, so a guest couldn't create it when joining | The [v81 call fixer](#v81-call-fixer) loads a fixed copy; [PjonkGoose for guests](#pjonkgoose-for-guests) registers the helper | [v81 call fixer](#v81-call-fixer) - General / Enabled; [PjonkGoose for guests](#pjonkgoose-for-guests) - General / Enabled | Automated one-player run (2026-12-06): a spawned goose ran with no error, its door code ran |
| [ProgressiveDeadline](https://thunderstore.io/c/lethal-company/p/LethalOrg/ProgressiveDeadline/) with [Lategame Upgrades](https://thunderstore.io/c/lethal-company/p/malco/Lategame_Upgrades/) | 2.0.0 and 3.14.3 | LethalOrg, malco | Not a v81 break: ProgressiveDeadline's postfix on `TimeOfDay.SetBuyingRateForDay` sets `companyBuyingRate` outright, wiping Sigurd Access's bonus (Lategame Upgrades adds it in a transpiler on that method and, on days before the last, in a postfix that may run before ProgressiveDeadline's), so the bought upgrade does nothing (found in code, ECM config plan 1.8, 2026-12-18) | Around ProgressiveDeadline's postfix only: what other mods added to the game's own rate before it is added back on top of its rate | [Sigurd Access with ProgressiveDeadline](#sigurd-access-with-progressivedeadline) - General / Enabled | **Code only, not run in the game yet.** Decompiled ProgressiveDeadline 2.0.0, Lategame Upgrades 3.14.3 (`TimeOfDayPatcher`, `TimeOfDayTranspilerPatcher`, `Sigurd.GetBuyingRate`) and the game's `SetBuyingRateForDay`; builds with 0 errors |
| [Rats](https://thunderstore.io/c/lethal-company/p/Snowlance/Rats/) | 1.4.2 | Snowlance | Not a v81 break: SnowyLib 1.30.0 (2026-12-09) changed `GetFloorPosition(Vector3, float)`, so a rat dropping what it carried threw `MissingMethodException` (248 times in one four-player evening, 2026-12-11) | The [v81 call fixer](#v81-call-fixer) loads a fixed copy that calls SnowyLib's new overload with its own defaults, and copies Rats' asset folders beside it | [v81 call fixer](#v81-call-fixer) - General / Enabled | Offline: the fixed DLL calls `GetFloorPosition(pos, 0f, 80f, 268437761)`. Automated one-player run with Rats, SnowyLib 1.30.0 and DawnLib (2026-12-11): Blame Finder found nothing missing and no errors from Rats ([logs](test-logs/2026-12-11-rats-snowylib)) |
| [Rats](https://thunderstore.io/c/lethal-company/p/Snowlance/Rats/) | 1.4.2 | Snowlance | Not a v81 break: closing the game, each item destroyed after the network is gone throws `NullReferenceException` in its `GrabbableObject.OnDestroy` postfix (`Plugin.IsServerOrHost` has no null check) | No network = not the host, so those items are skipped | [Rats](#rats) - General / Enabled | one-player game run 2026-12-05 with all five mods ([before](test-logs/2026-12-05-MB-MH5l-nofix), [with the parts](test-logs/2026-12-05-MB-MH5l-run3)): 2 errors while quitting before, 0 with the part |
| [ReservedItemSlotCore](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedItemSlotCore/) | 2.0.55 | FlipMods | Quitting the game from a lobby logs `Error while disconnecting: NullReferenceException` (its save hook runs after the network manager is gone). Actively maintained: reported upstream as [cmooref17/Lethal-Company-ReservedItemSlotMods#74](https://github.com/cmooref17/Lethal-Company-ReservedItemSlotMods/issues/74) | Skips that hook only while the game is quitting | [Saving](#saving) (no setting) | Automated (0.1.1, one player, quitting from a lobby) |
| [Rolling Giant](https://thunderstore.io/c/lethal-company/p/SoftDiamond/RollingGiant/) | 2.6.3 | SoftDiamond | Not a v81 break: closing the game logs "Error while disconnecting" (`NullReferenceException` in `CustomConfig.SetCurrentAi`, no null check on `NetworkManager.Singleton`) | No network = not the host (no giants to reset); its settings are restored as before | [Rolling Giant](#rolling-giant) - General / Enabled | one-player game run 2026-12-05 with all five mods ([before](test-logs/2026-12-05-MB-MH5l-nofix), [with the parts](test-logs/2026-12-05-MB-MH5l-run3)): 1 error while quitting before, 0 with the part |
| [RouteRandomRedexed](https://thunderstore.io/c/lethal-company/p/Index154/RouteRandomRedexed/) | 1.7.0 | Index154 | Its `route random` and `route randomfilterweather` terminal pages have no text (`displayText` null). Players never see them, but mods that read every page's text can throw on them (as DawnLib did on MemeSoundboard's). Actively maintained: a bug report to its author is being drafted | Gives those two pages an empty text (`""`); turns itself off when a RouteRandomRedexed version gives them text | [RouteRandomRedexed](#routerandomredexed) - General / Enabled | Automated: Blame Finder's two "page with no text" lines with 0.1.2, gone with 0.1.3; `route random` still picks a moon |
| [Scary Coil Head](https://thunderstore.io/c/lethal-company/p/Goobius/Scary_Coil_Head/) | 1.0.1 | Goobius | Calls `EnemyAI.PlayerIsTargetable` and `PlayerControllerB.HasLineOfSightToPosition` with their pre-v81 parameters, so its "moves while you watch" code can't run | The [v81 call fixer](#v81-call-fixer) loads a fixed copy | [v81 call fixer](#v81-call-fixer) - General / Enabled | Rewrite checked offline; the fixed copies load in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)); the two problems that run found were fixed 2026-12-05 and checked offline, not run again yet |
| [SCP-3199](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP3199/) | 1.0.3 | ProjectSCP | `UnityException: Tag: treat is not defined` in its AI's `Start`, so the monster's AI never starts | Skips the undefined tag (nothing used it) | [SCP-3199](#scp-3199) - General / Enabled | loads and patches with no error in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)) (SCP-3199 started with no tag error); the rest not set off in the game yet |
| [SCP-939](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP939/) | 1.0.4 | ProjectSCP | Not a v81 break: it sends its destination to every player and each game asks its agent for a path, also where the agent can't walk; Unity logs "CalculatePolygonPath can only be called on an active agent" each time (~360 in a guest's log, 2026-12-06) | Such a request gets "no path" straight away, the game's own answer, without the error | [Enemies off the navmesh](#enemies-off-the-navmesh) - General / Enabled | Automated runs (2026-12-06): SCP-939 near the ship for 25 s in a two-copy LAN run: the guest logged the error 31 times off, 0 times on; a path request with the agent turned off: 1 error off, 0 on |
| [SCP-4666](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP4666/) | 1.2.0 | ProjectSCP | With SnowyLib 1.28.0, **every player death** throws `MissingMethodException` (it calls `ChangePlayerSizeRpc(ulong, float)`, which SnowyLib changed) | Makes that call the new way | [SCP-4666](#scp-4666) - General / Enabled | loads and patches with no error in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)) (SCP-3199 started with no tag error); the rest not set off in the game yet |
| [SCP-1507](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP1507/) | 1.1.5 | ProjectSCP | Not a v81 break: when an Alpha orders its flock to charge or stop (`Scp1507Alpha.StartCrusade` / `StopMoving`), it starts one identical order coroutine per flamingo on the map, so every flamingo gets the order N times, each time with two ClientRpcs, plus N+1 `FindObjectsOfType` in one frame (two Alphas of 31: ~3,800 RPCs per order, 124 in one frame). Two players' games stopped while big flocks were alive (live play, 2026-12-23; cause not proven) | One order coroutine per Alpha: each flamingo gets the same order at the same moment, once. Flock size and spawning unchanged | [SCP-1507 flock orders](#scp-1507-flock-orders) - General / Enabled | **Code only, not run in the game yet.** Decompiled SCP1507 1.1.5 and the game's `EnemyAI`; builds with 0 errors |
| [SCP-682](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP682/) | 1.0.6 | ProjectSCP | Not a v81 break: it scales itself 2.3x inside / 4x outside, which scales its NavMeshAgent radius (0.6 -> 1.4 / 2.4 m) on a human-sized nav mesh, and its states never notice standing still. Fixed by [SCP-682 pathfinding](#scp-682-pathfinding) |
| [SCP-939](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP939/) | 1.0.4 | ProjectSCP | Its noise state ends only within 0.1 m of an unsnapped random point near the noise, so it stands in corners for good; stopping distance 0. Fixed by [SCP-939 stuck spots](#scp-939-stuck-spots) |
| [SCP-966](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP966/) | 1.1.7 | ProjectSCP | Hit by another monster (EverythingCanDieAlternative), it attacks with no target: a `NullReferenceException` every AI tick, and it stands still; again when it dies | Goes back to roaming, as when it loses a player | [SCP-966](#scp-966) - General / Enabled | loads and patches with no error in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)) (SCP-3199 started with no tag error); the rest not set off in the game yet |
| [SCP-999](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP999/) with [SnowyLib](https://thunderstore.io/c/lethal-company/p/Snowlance/SnowyLib/) | 2.4.0 with 1.29.0 | ProjectSCP, Snowlance | SnowyLib's `EnemyAIExtensions.TargetClosestEnemy` (with line of sight; SCP-999 calls it every AI interval) and `CheckLineOfSightForClosestEnemy` read every spawned enemy's `eye`, which many enemies don't have (25 types in the friends pack, among them the game's Ghost Girl, Earth Leviathan, Cadaver Growths and Docile Locust Bees, and Biodiversity's Prototax, which spawns on most moons): a `NullReferenceException` on every AI interval (7,605 in one play session, 2,243 in a test run) and SCP-999 stops thinking | An enemy with no eye is looked at by its body (its transform) | [SnowyLib: enemies with no eyes](#snowylib-enemies-with-no-eyes) - General / Enabled | Automated one-player runs (2026-12-08), a copy of the friends pack + SCP-999, SCP-999 spawned: off 2,243 errors; on 0, with two Prototax on the map |
| [ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) | 2.0.10 | LethalCompanyModding | Not a v81 break: while anything sits in the chute's tray (a check box bigger than the tray looks), the chute takes nothing and shows no prompt at all, so it looks broken | Looking at a blocked chute shows "[Chute blocked: take out the ...]" naming what's in the way; the chute is unchanged | [ShipInventory chute blocked tip](#shipinventory-chute-blocked-tip) - General / Enabled | Automated runs (2026-12-06, one player and two-copy LAN): the tip shows from where you use the chute, not through the wall, and the normal prompt is back once the tray is empty |
| [ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) | 2.0.10 | LethalCompanyModding | Not a v81 break as such: the chute (`ChuteStore.StoreHeldItem`) stores the held item, then removes `player.currentItemSlot`, trusting that the selected slot holds it; with the v81 belt slot and mods that add or change slots, they can differ (a friend's game crashed right after the host stored a belt item, 2026-12-06) | The chute removes the slot the stored item is really in | [ShipInventory chute](#shipinventory-chute) - General / Enabled | Automated two-copy LAN runs, 2026-12-07 ([log](test-logs/2026-12-07-0119-TESTING.md)): host and client each stored a belt-slot tool, and the host a normal-slot item; each was removed and nothing else. With the selected slot and the held item disagreeing, on: the held item stored and removed, the other kept; off: the other item destroyed and the held one kept as well (a copy). Not checked: an item in ReservedItemSlotCore's reserved slot. Code read: decompiled mod and the game's v81 `PlayerControllerB` |
| [Shiba Bat Inu](https://thunderstore.io/c/lethal-company/p/ReavsStuff/ShibaBatInu/) | 0.0.7 | ReavsStuff | One `PlayerControllerB.HasLineOfSightToPosition` call with its pre-v81 parameters (its sight check can't run), and its six RPCs (its bat hits among them) use the old NetcodePatcher table, so they never arrive | The [v81 call fixer](#v81-call-fixer) loads a fixed copy | [v81 call fixer](#v81-call-fixer) - General / Enabled | Fixed copy checked offline (no unresolved game reference left); **not run in the game yet** |
| [SmilingCritters](https://thunderstore.io/c/lethal-company/p/Nuclear_Fox/SmilingCritters/) | 2.1.2 | Nuclear_Fox | Deprecated in 2024 (LethalPlaytime needs it). The Ruined Critters' AI calls `TargetClosestPlayer`, `ChooseFarthestNodeFromPosition` and `HasLineOfSightToPosition` with pre-v81 parameters, and its RPCs use the old NetcodePatcher table | The [v81 call fixer](#v81-call-fixer) loads a fixed copy | [LethalPlaytime v81 fixes](#lethalplaytime-v81-fixes) - General / Enabled | Fixed copies checked offline (every game reference resolves on v81; same changes as a private test patch); **not run in the game yet** |
| [SolidLib](https://thunderstore.io/c/lethal-company/p/SolidStone/SolidLib/) | 1.3.1 | SolidStone | Its prefix on `SoundManager.PlayRandomOutsideMusic` reads and writes `timeSincePlayingLastMusic`, which is private in v81; SolidLib was built against a publicized game DLL without an `IgnoresAccessChecksTo` attribute, so the prefix throws `FieldAccessException` every time: no outdoor music, and the dead `TimeOfDay` coroutine cancels every later time-of-day sting that lobby (live play, 2026-12-18) | Takes that prefix out and puts in one that does the same safely: a moon with SolidLib's `API_MoonMusic` plays its own cues, any other moon runs the game's method | [SolidLib outdoor music](#solidlib-outdoor-music) - General / Enabled | **Code only, not run in the game yet.** Decompiled SolidLib 1.3.1 and the game's `SoundManager` / `TimeOfDay`; builds with 0 errors |
| [Soul Devourer Enemy](https://thunderstore.io/c/lethal-company/p/bcs4313/Soul_Devourer_Enemy/) | 1.3.5 | bcs4313 | Not a v81 break: its bundle has two `EnemyType` assets named "SoulDev"; the mod registers one (enemyName "Soul Devourer") but its outside prefab points to the other ("Soul_Devourer"), so the game logs "prefab does not have the same enemyType set as enemy-to-spawn! Fix immediately" at every outside spawn, and mods that look monsters up by type miss it (Extermination Crew's full-clear reward counted it as 1 point; live play, 2026-12-18) | Points the outside prefab at the registered type once at start | [Soul Devourer outside type](#soul-devourer-outside-type) - General / Enabled | **Code only, not run in the game yet.** Decompiled Soul Devourer Enemy 1.3.5, its bundle's `EnemyType` assets read with UnityPy, the game's `RoundManager.SpawnRandomOutsideEnemy`; builds with 0 errors |
| [Stealthy Masks (DramaMask)](https://thunderstore.io/c/lethal-company/p/necrowing/DramaMask/) | 2.1.4 | necrowing | "Undefined target method" for its mask-use patch (`GrabbableObject.ActivateItemServerRpc` is `ActivateItemRpc` in v81) and a `TypeLoadException` for `DunGen.CoroutineHelper` (moved to DunGen.dll) in `HUDManager.Start`, so the stealth meter breaks; and its Clay Surgeon patch is invalid on v81, which stops the rest of its patching: a `NullReferenceException` every frame and **deaths that never finish** | The [v81 call fixer](#v81-call-fixer) loads a fixed copy: the patch aimed at `ActivateItemRpc`, the type pointed at DunGen.dll, its "every other use on the host" skip taken out (v81's call runs once there, not twice), the Clay Surgeon patch's call given v81's 4th argument, its RPCs registered the v81 way | [v81 call fixer](#v81-call-fixer) - General / Enabled | Rewrite checked offline; the fixed copies load in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)); the two problems that run found were fixed 2026-12-05 and checked offline, not run again yet |
| [Surfaced](https://thunderstore.io/c/lethal-company/p/SurfacedTeam/Surfaced/) | 1.7.1 | SurfacedTeam | A clownfish's effects (speed, jump, reach) stayed **for good** when the fish was destroyed while they ran (its `OnDisable` undo throws after the first effect, and the death boost was never undone) | Takes back exactly what each effect added, when the fish goes or the round ends | [Surfaced clownfish](#surfaced-clownfish) - General / Enabled | one-player automated game run 2026-12-05 ([log](test-logs/2026-12-05-MB-MHMid)) |
| [Surfaced](https://thunderstore.io/c/lethal-company/p/SurfacedTeam/Surfaced/) | 1.7.1 | SurfacedTeam | Not a v81 break: with [HazardControl](https://thunderstore.io/c/lethal-company/p/Sehelitar/HazardControl/) 1.0.1 (its `EnemiesTriggerMines`, on by default) the game's landmines go off when a monster walks onto them, but Surfaced's sea mine has its own copy of the landmine's trigger code (players, bodies and held items only), so HazardControl never reaches it: monsters walked over sea mines (live play, 2026-12-05) | A monster sets off a sea mine the way HazardControl's landmines go off, while HazardControl's setting is on | [Surfaced sea mines](#surfaced-sea-mines) - General / Enabled | Automated one-player game runs ([2026-12-05-B solo runs](test-logs/2026-12-05-B-TESTING.md)): a sea mine and a Hoarding bug spawned, the mine's `OnTriggerEnter` called with the bug's collider: with the part off it did not go off, with it on it did (also in the whole friends pack). Also: the decompiled `Seamine`, HazardControl's `LandminePatch` and the game's `Landmine`; the sea mine prefab |
| [Symbiosis](https://thunderstore.io/c/lethal-company/p/NiceHairs/Symbiosis/) | 1.0.8 | NiceHairs | Two of its calls go to `HoarderBugAI` methods v81 made private (`DropItemAndCallDropRPC`, `DropItem`): `MethodAccessException` whenever a hoarding bug dies holding an item (its "Item Death Drop", on by default), which also stops the rest of the bug's `KillEnemy`, so the dead bug keeps the item where nobody can take it; and when a bug uses an extension ladder | Sends both calls through a helper that calls the same game method, so Symbiosis works as written | [Symbiosis](#symbiosis) - General / Enabled | one-player game run with FairAI 2026-12-05 ([before](test-logs/2026-12-05-MB-MHSymb-nofix): a landmine killed a bug carrying a spray can, `MethodAccessException`, the can stayed on the dead bug; [ladder error found](test-logs/2026-12-05-MB-MHSymb-fix1); [with the part](test-logs/2026-12-05-MB-MHSymb)): a bug killed holding a spray can dropped it, a bug used an extension ladder (dropped and set up, no error), FairAI's turret killed a bug holding a can and the can dropped; Symbiosis' item use ran; 0 errors |
| [Tokucade Scrap](https://thunderstore.io/c/lethal-company/p/Caigan/Tokucade_Scrap/) | 1.7.0 | Caigan | Its Golden Cheese has no scan node: `Scan node is missing for item!: goldencheese(Clone)` when one spawns, and it can't be scanned | Gives each spawned Tokucade item that has no scan node one like its siblings' (their range and layer; its own name, its value, scrap type) | [Tokucade Scrap](#tokucade-scrap) - General / Enabled | Automated: error with 0.1.2, gone with 0.1.3; the spawned cheese has a scan node like the Bnuuy Plush's. Scanning it by hand not tried |

**Not fixed here:** [Voodoo Enemy](https://thunderstore.io/c/lethal-company/p/Cantan/VoodooEnemy/) 2.1.0 (Cantan) and [Vile Vending Machine](https://thunderstore.io/c/lethal-company/p/MeatBallDemon/VileVendingMachine/)
1.1.2 (MeatBallDemon). Both call game code v81 changed (7 game members between them: `EnemyAI.TargetClosestPlayer` and
`EnemyAI.EnableEnemyMesh` gained parameters, so did `PlayerControllerB.HasLineOfSightToPosition`, `PlayerControllerB.KillPlayer` and
`RoundManager.PlayRandomClip`; `PlayerControllerB.DropAllHeldItemsAndSync()` and the field `EntranceTeleport.exitPoint` are gone),
so their AI stops with `MissingMethodException`. A patch from here can't reach that code reliably: rewriting their methods while
the game runs fails (Harmony and MonoMod first copy the original method, and that copy can't be made while it points at code
that isn't there; tried, 2026-12-04), and adding the old methods back to the game would break other mods' patches that name
`KillPlayer` and the others without their parameters. They'd need a fixed copy of each mod's DLL (a fork) instead.

## What's in it
It has fifty-five parts. The first three are older harmonizers of ours, with their code changed as little as possible; the others are new, or small v81 patches of ours moved in:

| Part | Was | What it makes work together |
|---|---|---|
| [Firing and team wipes](#firing-and-team-wipes) | [Firing & Team Wipe Patcher](https://github.com/9-7-8/LC_FiringAndTeamWipePatcher) 0.1.2 | Mods that change what's kept or lost when everyone dies or you're fired |
| [Kill enemies](#kill-enemies) | [Kill Enemies Harmonizer](https://github.com/9-7-8/LC_KillEnemiesHarmonizer) 0.1.0 | Mods that change what happens when an enemy dies (drops, bodies, corpse removers, death animations) |
| [Tweaks](#tweaks) | [Tweaks Harmonizer](https://github.com/9-7-8/LC_TweaksHarmonizer) 0.1.0 | Small tweak and fix mods that can do the same thing |
| [Suits](#suits) | (new, 2026-12-03) | Suit packs loaded by More Suits, with each other and between players; the rack's order |
| [Saving](#saving) | (new, 2026-12-04) | Other mods' save hooks with the game quitting (ReservedItemSlotCore) |
| [Startup](#startup) | (new, 2026-12-04) | FastStartup's splash skipping with a big modpack's loading time |
| [MemeSoundboard](#memesoundboard) | MemeSoundboard v81 Patch 81.0.0 (2026-12-04) | MemeSoundboard's empty terminal page with DawnLib |
| [MirrorDecor](#mirrordecor) | MirrorDecor v81 Patch 81.0.0 (2026-12-04) | MirrorDecor's mirror picture with the game's cameras (MoreCompany cosmetics) |
| [Tokucade Scrap](#tokucade-scrap) | (new, 0.1.3) | Tokucade Scrap's Golden Cheese with the game's scanner |
| [CreepyBrackens](#creepybrackens) | (new, 0.1.3) | CreepyBrackens' sound with the folder mod managers install it in |
| [FasterItemDropship](#fasteritemdropship) | (new, 0.1.3) | FasterItemDropship with the ship's terminal |
| [RouteRandomRedexed](#routerandomredexed) | (new, 0.1.3) | RouteRandomRedexed's route random pages with mods that read every terminal page |
| [Quota](#quota) | (new, 0.1.4; deprecated 2026-12-05; last change 0.1.20, untested) | MoneyForKills keeping the quota until the deadline, with ProgressiveDeadline, Lategame Upgrades and Emergency Dice; its carried-over quota sent to guests; its last day no longer looping at the Company |
| [Kill money](#kill-money) | (new, 0.1.5; deprecated 2026-12-05) | MoneyForKills' bounties with the game's despawns: it pays only for real deaths, once per enemy |
| [Surfaced clownfish](#surfaced-clownfish) | (new, 0.1.6) | Surfaced's clownfish effects with the fish being destroyed (they stayed for good) |
| [Moon page](#moon-page) | (new, 0.1.6) | Brutal Company Minus' numbers on the moons page with one line saying what they mean |
| [Moon filter](#moon-filter) | (new, 0.1.12) | LethalLevelLoader's `filter weather` and `filter price` with DawnLib's `filter` command and moons page |
| [Enemies off the navmesh](#enemies-off-the-navmesh) | (new, 0.1.6; path requests 0.1.16) | Modded enemies and moons with the navmesh: an enemy left off it is put back; a path request it can't make gets "no path" without an error (SCP-939) |
| [Join and leave handlers](#join-and-leave-handlers) | (new, 0.1.12) | Every mod's join and leave handlers with each other and the game's: one broken handler can't stop the rest |
| [Terminal after a leaver](#terminal-after-a-leaver) | (new, 0.1.12) | The game's terminal with players leaving: one who leaves while at it no longer keeps it busy for everyone (a v81 game bug) |
| [Older moons' dropship](#older-moons-dropship) | (new, 0.1.12) | Moons made before the Company Cruiser update (Outpost 31, Crest) with v81's dropship code: no error every frame, deliveries arrive |
| [Outside spawn hold](#outside-spawn-hold) | (new, 0.1.6; off by default since 0.1.28) | If set to "No": every mod's dangerous monsters with vanilla's rule, none outside before vanilla's hour |
| [Death fines](#death-fines) | (new, 0.1.6) | CustomDeathPenalty's fines with Lategame Upgrades' Life Insurance: its fine until Life Insurance is bought, then Life Insurance on top |
| [Fines window](#fines-window) | (new, 0.1.12) | CustomDeathPenalty's fines (and Life Insurance) with the game's end-of-day penalty window: no "DUE: $0" window when nothing is taken |
| [SCP-3199](#scp-3199), [SCP-966](#scp-966), [Observer](#observer), [SCP-4666](#scp-4666), [Lethal Casino](#lethal-casino) | (new, 0.1.6) | Small v81 and bug fixes for one mod each |
| [Symbiosis](#symbiosis), [Lethal Radiation](#lethal-radiation), [Fairer Fire Exits](#fairer-fire-exits) | (new, 0.1.7) | Small fixes for one mod each: Symbiosis on v81 (common with FairAI), Lethal Radiation's entrance text and apparatus value (with Facility Meltdown: the higher value wins), Fairer Fire Exits' error when the game is closed while hosting |
| [Deadline](#deadline) | (new, 0.1.9) | Deadline mods with each other: ExtraDaysToDeadline steps aside, Configurable Quota and ProgressiveDeadline's longer deadline wins, one buy-days command |
| [Keybinds](#keybinds) | (new, 0.1.8) | Every mod's keys with the game's and the core mods': a clashing key moves to a free key near S, left hand first; the flashlight stays on F |
| [Brutal Company Minus](#brutal-company-minus), [Rats](#rats), [Rolling Giant](#rolling-giant), [Emergency Dice](#emergency-dice), [Huntdown](#huntdown) | (new, 0.1.11) | Small fixes for one mod each: errors at take-off (Brutal Company Minus) and when closing the game (Rats, Rolling Giant, Emergency Dice, whose dice effects now reset fully), and Huntdown rewards that went missing with Emergency Dice |
| [Brutal Company Minus names](#brutal-company-minus-names) | (new, 0.1.11) | Brutal Company Minus' events with Emergency Dice Updated's dice and Moonswept's Cleaning Drone and Moving Turret, under their current names |
| [SCP-427-1](#scp-427-1) | (new, 0.1.12) | Small fix for one mod: HeavyItemSCPs' SCP-427-1 killed right after it threw a player left them frozen |
| [Surfaced sea mines](#surfaced-sea-mines) | (new, 0.1.12) | Surfaced's sea mines with HazardControl: monsters set them off, like HazardControl's landmines |
| [LethalHands tulip snakes](#lethalhands-tulip-snakes) | (new, 0.1.12) | Small fix for one mod: LethalHands' punches reach a Tulip Snake where a shovel would |
| [Snare flea hitbox](#snare-flea-hitbox) | (new, 0.1.51) | Snare Fleas can be hit wherever their body is drawn, on the floor, the ceiling and a player's head |
| [ShipInventory chute](#shipinventory-chute) | (new, 0.1.13) | Small fix for one mod: ShipInventoryUpdated's chute removes the slot the stored item is really in (the v81 belt slot included) |
| [Item slot guard](#item-slot-guard) | (new, 0.1.13) | A mod asking to remove an item from a slot that doesn't exist is skipped, instead of an error on every player's game |
| [Boombox Controller belt slot](#boombox-controller-belt-slot) | (new, 0.1.13; fixed 0.1.14) | Small v81 fix for one mod: Boombox Controller's pick-up tip knows the belt slot (no error every frame) |
| [SCP-498 mute](#scp-498-mute) | (new, 0.1.15) | ItemSCPs' SCP-498 alarm clock makes no sound (still scrap, still snoozable) |
| [Loudness cap](#loudness-cap) | (new, 0.1.15; levelling 0.1.18) | Replaced game sounds at most 3 dB louder than the game's; new modded sounds no louder than the game's loudest of their kind (enemy, item, ambience, music, UI); only turns down, ramps held too |
| [ShipInventory chute blocked tip](#shipinventory-chute-blocked-tip) | (new, 0.1.16) | A blocked ShipInventoryUpdated chute says so, naming what's in its tray, instead of showing no prompt |
| [Light cookie overflow](#light-cookie-overflow) | (new, 0.1.16) | When the game's light-cookie atlas is full, the farthest lights draw plain instead of an error every frame |
| [Decals with no material](#decals-with-no-material) | (new, 0.1.22) | A decal with no material (Liminal Pools has two) draws nothing instead of an error that interrupts drawing |
| [Scrap gone before its value is sent](#scrap-gone-before-its-value-is-sent) | (new, 0.1.37) | Scrap removed before its value reaches everyone (Heavy Item SCPs' SCP-323 copies) is left out of the game's value sync instead of a "Failed to get networkobject reference for scrap" error per item |
| [Late join on a modded moon](#late-join-on-a-modded-moon) | (new, 0.1.38) | A player joining while the ship is landed on a LethalLevelLoader moon (LateLanding) gets the moon's scene instead of an error every frame; a join that still goes wrong is dropped once instead of an error every frame until the host hosts again |
| [SCP-1507 flock orders](#scp-1507-flock-orders) | (new, 0.1.50) | An SCP-1507 Alpha's charge and stop orders reach each flamingo once instead of once per flamingo on the map |
| [SCP-682 pathfinding](#scp-682-pathfinding) | (new, 0.1.54) | SCP-682 keeps a normal-sized avoidance radius at any size, and gets a new path and small steps along it when it stands still with somewhere to go |
| [SCP-939 stuck spots](#scp-939-stuck-spots) | (new, 0.1.55) | SCP-939 moves on after reaching a noise as near as it can, and has a 0.4 m stopping distance instead of 0 |
| [No interior twice in a row](#no-interior-twice-in-a-row) | (new, 0.1.56) | With a modded interior installed, the host leaves the last landing's interior out of LethalLevelLoader's next pick when the moon has another one; kept per save file |
| [ShipInventory lost items](#shipinventory-lost-items) | (new, 0.1.57) | An item ShipInventoryUpdated can't find again when it comes out of the chute (its stored code no longer matches) is found by every way its code could have been made, instead of being lost |
| [NiceChat and texts with no font](#nicechat-and-texts-with-no-font) | (new, 0.1.57) | When NiceChat's chat scroll makes the game redraw another mod's text that has no font, that text gets the game's default font instead of an error |
| [Men stalker roaming](#men-stalker-roaming) | (new, 0.1.57) | men_stalker no longer throws each time it starts stalking a crouching or walking player |
| [SpectateEnemies zoom with no camera](#spectateenemies-zoom-with-no-camera) | (new, 0.1.57) | SpectateEnemies skips its zoom for a frame when the spectate camera isn't there, instead of an error |
| [LethalPlaytime v81 fixes](#lethalplaytime-v81-fixes) | (new, 0.1.58) | LethalPlaytime 1.3.6 and SmilingCritters 2.1.2 load as v81-fixed copies; Miss Delight's door check skips doors it can't use and her light flicker runs at most once a second |
| [EnemyLoot spoon with other items](#enemyloot-spoon-with-other-items) | (new, 0.1.39) | EnemyLoot's spoon check no longer throws when a player holding anything else is hurt (and no longer stops the urchin, turret or rose code that hurt them) |
| [Fair AI berserk turrets](#fair-ai-berserk-turrets) | (new, 0.1.39) | Fair AI's berserk turrets no longer throw "routine is null" when there is no sound fade to stop |
| [Coroner stun grenades](#coroner-stun-grenades) | (new, 0.1.39) | Coroner's stun grenade check gets the grenade's holder from the game's explosion call instead of an error at every explosion |
| [SCP-207 dropped undrunk](#scp-207-dropped-undrunk) | (new, 0.1.39) | Dropping an SCP-207 nobody drank from no longer throws; a player leaving with one is handled fully |
| [Suit change while joining](#suit-change-while-joining) | (new, 0.1.41) | A suit change while a player joins no longer throws on the joining player's game; it is applied once they're set up |
| [SolidLib outdoor music](#solidlib-outdoor-music) | (new, 0.1.43) | SolidLib's outdoor-music code no longer throws on v81; moons with SolidLib music play their own tracks, every other moon the game's |
| [Soul Devourer outside type](#soul-devourer-outside-type) | (new, 0.1.44) | Soul Devourer Enemy's outside monster uses the type the mod registered: no "does not have the same enemyType" error, and other mods find it by its type |
| [Sigurd Access with ProgressiveDeadline](#sigurd-access-with-progressivedeadline) | (new, 0.1.45) | ProgressiveDeadline's buying rate keeps Lategame Upgrades' Sigurd Access bonus on top |
| [Mirage startup](#mirage-startup) | (new, 0.1.40) | Mirage's startup can't be stopped by a slow game moving on from the launch-options screen (joining no longer says Mirage is missing) |
| [Mirage libraries](#mirage-libraries) | (new, 0.1.61) | Mirage's helper DLLs (FSharp.Core and others) still load, and its startup still runs, when one of them was already loaded early |
| [Lethal Hands after rehosting](#lethal-hands-after-rehosting) | (new, 0.1.40) | Hosting again without restarting, Lethal Hands uses its new network helper instead of an error and the destroyed one |
| [SnowyLib night vision after rehosting](#snowylib-night-vision-after-rehosting) | (new, 0.1.40) | Hosting or joining again without restarting, SnowyLib's night vision is made again instead of an error |
| [Item drop guard](#item-drop-guard) | (new, 0.1.39) | An item whose own drop code throws (any mod) is still dropped for everyone; the error is still logged |
| [SnowyLib: enemies with no eyes](#snowylib-enemies-with-no-eyes) | (new, 0.1.23) | SnowyLib monsters (SCP-999) look at an enemy with no eyes by its body instead of throwing an error every moment |
| [SCP-999: items DawnLib doesn't know](#scp-999-items-dawnlib-doesnt-know) | (new, 0.1.30) | SCP-999 no longer throws an error every frame while a player holds an item made at run time (monster bodies, cosmetics as scrap, Company R&D gear): it just isn't candy |
| [Weapons name who fired them](#weapons-name-who-fired-them) | (new, 0.1.30) | Explosive items (Easter egg, Company R&D's Frag Grenade, JLL throwables, UsualScrap's fuel cylinder, Gold Scrap's bombs) name the player who set them off in their monster hits, so Extermination Crew and Hitmarker credit that player instead of a trap |
| [Monitor Label tool icons](#monitor-label-tool-icons) | (new, 0.1.31) | Monitor Label Continued's icon for held tools no longer throws an error that broke item switching, grabbing, storing in the ship and dropping a leaving player's items |
| [SCP-3166 lasagna value](#scp-3166-lasagna-value) | (new, 0.1.32) | The lasagnas SCP-3166 brings with it are no longer worth $0 |
| [Moon names at the terminal](#moon-names-at-the-terminal) | (new, 0.1.34) | `route gordion` routes to Gordion, not to a moon whose word starts with the same three letters (Gorgonzola) |
| [Refused routes say why](#refused-routes-say-why) | (new, 0.1.34) | When the host's game refuses a route (the ship is already landing, for one), the player who asked sees why on the terminal instead of nothing |
| [AutoFlyToCompany during a landing](#autoflytocompany-during-a-landing) | (new, 0.1.34) | AutoFlyToCompany no longer switches the moon to the Company under a landing that is already loading, which left the crew on another moon with no sell desk |
| [Smart Cupboard keeps what's kept](#smart-cupboard-keeps-whats-kept) | (new, 0.1.27) | SelfSortingStorage's Smart Cupboard keeps the stored items your team wipe or firing choice keeps, instead of forgetting all its scrap when everyone dies |
| [GetLootForKills values for guests](#getlootforkills-values-for-guests) | (new, 0.1.16) | Small fix for one mod: guests see the real value of GetLootForKills' loot, not $0 |
| [EnemyLoot with GetLootForKills](#enemyloot-with-getlootforkills) | (new, 0.1.18) | EnemyLoot drops loot only for enemies that have no unique GetLootForKills drop of their own |
| [PjonkGoose for guests](#pjonkgoose-for-guests) | (new, 0.1.18) | Registers PjonkGoose's network helper, which the mod never does, so a guest can create it when joining |
| [LethalPosters with CustomPosters](#lethalposters-with-customposters) | (new, 0.1.19) | LethalPosters leaves the ship alone when CustomPosters has replaced its poster board (without it the ship never landed) |
| [LethalLevelLoader restored traps](#lethallevelloader-restored-traps) | (new, 0.1.17; changed 0.1.35) | Trap copies LethalLevelLoader deletes get an empty stand-in on the network prefab list, so a save loads (no "fog, no ship") and a player who restarted their game can still join (no "error while joining") |
| [Company desk finishes a sale](#company-desk-finishes-a-sale) | (new, 0.1.35) | A sale at the Company desk no longer waits for ever for a player who left right after the pay |
| [v81 call fixer](#v81-call-fixer) | (new, 0.1.6; Gnomes and PjonkGoose 0.1.18) | Older mods that call game methods v81 changed (Scary Coil Head, Stealthy Masks, Anomalous Ducks, Gnomes, PjonkGoose, Rats, Shiba Bat Inu 0.1.58; LethalPlaytime and SmilingCritters 0.1.58, under their own setting): a fixed copy loads |

- **At the ship's terminal, type `harmonize`.** It shows the fifty-five parts, and each part's own menu opens under it. The old
  commands still work: `firing` opens the first part's menu and `tweaks` the third's. The suits part has no command of its own
  (so it can't take a word another mod uses). The kill enemies part's choices are in LethalConfig or the settings file, as before;
  its page at the terminal only shows them.
- **The terminal menu is the only part of it you see.** It never shows messages on screen, during play or when a lobby starts.
  Problems and warnings go to the log (`BepInEx/LogOutput.log`) and to the part's page in the `harmonize` menu.
- **Each part has its own safety switch.** If a part can't start, or goes wrong while starting, only that part turns itself off
  and takes out its own patches. The other parts keep working. It's in the log, and the terminal page says why.
- Each part only does anything when the mods it supports are installed.

### Moving from the older harmonizers
- **Remove the old ones.** If Firing & Team Wipe Patcher, Kill Enemies Harmonizer or Tweaks Harmonizer is still installed, the
  matching part of this mod stays off and writes a red error in the BepInEx log saying to remove the old mod. The old mod keeps
  working as before, so nothing happens twice.
- **Your settings come with you.** The first time it runs (when it has no settings file of its own yet), it copies every value
  from the old mods' settings files (`nine78.firingteamwipepatcher.cfg`, `nine78.killenemiesharmonizer.cfg` and
  `nine78.tweaksharmonizer.cfg` in `BepInEx/config`) to the same settings in its own file. It lists what it copied in the log
  (but not the terminal PIN). The old files are never changed or deleted.
- The backups the old mods made of other mods' settings stay where they were, and this mod keeps using them:
  `BepInEx/config/FiringTeamWipePatcher-backups` and `BepInEx/config/TweaksHarmonizer-backups`.
- Its messages between players have new names, so **everyone in a lobby needs the same mod**: a guest with an older harmonizer
  doesn't get the host's choices from this one, and the other way round.

## Firing and team wipes
<!-- part: firing -->
Was [Firing & Team Wipe Patcher](https://github.com/9-7-8/LC_FiringAndTeamWipePatcher) 0.1.2. Lethal Company has lots of mods that change what's kept or lost when **your whole team dies** or **you're fired**. With several installed, they often conflict. This part gets them working together, and lets you choose what happens at the ship's terminal.

## How it works
1. At the ship's terminal, type `harmonize` and pick **Firing and team wipes** (or type the old command, `firing`).
2. Pick **What happens when you team wipe** or **What happens when you're fired**. There's a line for everything that your
   installed mods affect, even if only one mod affects it.
3. Choose **what happens**, not which mod does it. For example, if one mod saves all your scrap and another saves about half,
   you can pick "All of it is saved", "Each piece has about a 50% chance of being saved", or the normal game's result.

- **You don't need to restart for these choices.** They change in your current lobby, but not while you're being fired or the ship is leaving.
- **No surprises.** If a choice changes anything else in these two sections, the menu lists it and asks first. If the result isn't
  what it said, it tries to undo it, and says so on the menu if it can't.
- **It only switches off the patches that get in the way,** and only while the game is running. It never changes other mods' files,
  apart from their settings (see below).
- **Only choices that have passed a game test can be picked.** The rest say "not ready yet".
- **Until you choose,** if two or more supported mods do the same job, it uses the one that's meant to keep the most. With
  only one, it leaves that mod alone.
- **More settings from your mods** has other settings that might be about this. They're found by their wording, or because their mod patches this
  code, so some might not be related, and some might need a restart.
- **If it can't start properly, this part turns itself off** and says why in the log and on its menu page. Your other mods, and the other two parts, keep working as usual, so these mods might conflict.

#### Who can make changes
By default, only the host can, with no PIN. In `BepInEx/config/nine78.modpackharmonizer.cfg` (the sections that start with "Firing and team wipes"), you can let everyone make
changes, turn off changes at the terminal, ask for a PIN (`0000` by default, so change it), or only allow changes at the start of a run.

#### Other mods' settings
It only changes another mod's settings when someone picks a choice that needs it, or changes a setting at the terminal. Before
each file is changed for the first time, it's copied to `BepInEx/config/FiringTeamWipePatcher-backups`. The original values
are also in `original-values.json` there. Uninstalling this mod doesn't change them back. Some of the host's settings are also
[used in guests' games](#settings-for-guests) while they're in the lobby, but guests' own values are put back.

### Choices
**Each mod has the exact Thunderstore version we checked, and how we checked it.** All of it was checked with Firing & Team Wipe Patcher, before it became this part: this merged mod hasn't been run (see [Testing](#testing)). Other versions haven't been checked. Every game
test was automated and had **one player**, with Lethal Company v81 and BepInEx 5.4.23.5. Other versions, mod combinations and
settings might work differently.

| How we checked it | What it means |
|---|---|
| **In game** | We ran it, used every choice we offer for it, and checked what was really left afterward. Its other settings might not be tested |
| **Partly in game** | We ran it, but only tested some of it. See "What we tested" |
| **In game (it broke)** | We ran it, and it went wrong. Its choices can't be used |
| **Installed only** | It was installed and loaded during game tests, but what it does after a team wipe or being fired wasn't tested |
| **Early tests only** | We only ran it with an early version of this mod, not the current one |
| **Code and scan** | **We never ran it.** We read some or all of its code, and scanned its patches for game code that's gone. A scan can't show that a mod works |
| **Code only** | **We never ran it.** We read some or all of its code. The scan didn't find any patches it could check |

The [other mods in the tests](#other-mods-in-the-tests) were only installed. The fixes and separate choices below each say what was
tested in the game. [Settings for guests](#settings-for-guests) have only been tested with one player.

#### When you team wipe
| Mod | Version | How we checked it | What you can choose | What we tested |
|---|---|---|---|---|
| [NoDeathDespawn](https://thunderstore.io/c/lethal-company/p/RaspberryProgramming/NoDeathDespawn/) | 1.0.0 | **In game** | All scrap is saved | All of these |
| [KeepScrap](https://thunderstore.io/c/lethal-company/p/Dammsugare/KeepScrap/) by Dammsugare | 1.0.0 | **In game** | All scrap is saved | All of these |
| [LCNoPropsLost](https://thunderstore.io/c/lethal-company/p/guy7cc/LCNoPropsLost/) | 1.0.0 | **In game** | All scrap is saved | All of these |
| [DontLoseAllScrap](https://thunderstore.io/c/lethal-company/p/Jacobmpp/DontLoseAllScrap/) (deprecated) | 1.0.0 | **In game** | All scrap is saved | All of these |
| [Lethal Company Enhancer](https://thunderstore.io/c/lethal-company/p/Mom_Llama/Lethal_Company_Enhancer/) (deprecated) | 1.0.4 | **In game** | All, about half or none of the scrap is saved | All of these |
| [Save Our Loot](https://thunderstore.io/c/lethal-company/p/MrHydralisk/SaveOurLoot/) | 1.5.4 | **In game** | Scrap: all, none, a chance for each piece, or only the cheapest. You can also have a chance of losing each piece of gear. Its Bug Mafia is left alone | All of these |
| [ScrapLossBalancer](https://thunderstore.io/c/lethal-company/p/ascendtv/ScrapLossBalancer/) | 1.0.0 | **Partly in game** | Some of the scrap's value is lost, in total or for each player | Its choice to save no scrap hasn't been tested |
| [SafeSoloScrap](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/SafeSoloScrap/) | 2.1.1 | **In game** | Only scrap from earlier rounds is saved, in small lobbies (solo by default) | All of these |
| [PreventLoosingScrap](https://thunderstore.io/c/lethal-company/p/neahyu_friends/PreventLoosingScrap/) | 1.0.2 | **Partly in game** | Nothing. Its settings can't be read, but it can be switched off so it doesn't conflict | Only switching it off |

#### When you're fired
| Mod | Version | How we checked it | What you can choose | What we tested |
|---|---|---|---|---|
| [KeepFurniture](https://thunderstore.io/c/lethal-company/p/PixL/KeepFurniture/) by PixL | 1.0.0 | **In game** | Furniture, suits, ship upgrades, scrap and gear are kept (see [Separate choices](#separate-choices)) | All of these |
| [KeepUnlocks](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/KeepUnlocks/) | 1.0.5 | **In game** | Furniture, suits and ship upgrades, each kept or lost. By default, kept furniture goes in storage | All of these |
| [PersistentPurchasesRewritten](https://thunderstore.io/c/lethal-company/p/Skydust/PersistentPurchasesRewritten/) (deprecated) | 1.0.0 | **Partly in game** | Keeps most of the base game's furniture, and the green, hazard, pajama and purple suits | Its choice to lose furniture hasn't been tested |

#### Other lines
These mods have settings in the menu, but don't decide what happens to everything. They keep working whichever mod decides. If it says
"not tested" in the last column, that part only comes from reading the mod's code or its settings, even if other parts were tested in the game.

| Mod | Version | How we checked it | What's in the menu | What we tested |
|---|---|---|---|---|
| [Company R&D](https://thunderstore.io/c/lethal-company/p/9_7_8/CompanyRnD/) | 0.5.3 | **Partly in game** | Fired: research, active gear effects, items stored at the Company, and unfinished research. [Pegasus in a Jar](https://thunderstore.io/c/lethal-company/p/9_7_8/PegasusInAJar/) (0.1.0 is the newest, but none has been tested) also follows its stored items setting | Yes: each setting only changed its own thing |
| [Lategame Upgrades](https://thunderstore.io/c/lethal-company/p/malco/Lategame_Upgrades/) | 3.14.3 | **Partly in game** | Fired: whether its upgrades are kept. Team wipe: Scrap Keeper | Keeping upgrades: yes, with one upgrade. Scrap Keeper: not tested |
| [GeneralImprovements](https://thunderstore.io/c/lethal-company/p/ShaosilGaming/GeneralImprovements/) | 1.5.5 | **Partly in game** | Fired: which furniture stays where it was, and remembering suits. Team wipe: extra quota money | Furniture: yes, without a restart. The rest: not tested |
| [ScienceBird Tweaks](https://thunderstore.io/c/lethal-company/p/ScienceBird/ScienceBird_Tweaks/) | 4.7.5 | **Partly in game** | Fired: the starting moon (the menu shows it, but can't change it yet). Team wipe: scrap worth nothing, and scrap on a list | The moon: yes. The rest: not tested. See the warning below |
| [LethalWashing](https://thunderstore.io/c/lethal-company/p/Snowlance/LethalWashing/) | 1.4.1 | **Partly in game** | Team wipe: scrap worth nothing | Its default, yes. Changing it: not tested |
| [Scrap Insurance](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Scrap_Insurance/) | 1.0.3 | **Partly in game** | Team wipe: its price. If the crew has bought it, it still works | It works: yes, but the tests turned it on without buying it. The price: not tested |
| [Self Sorting Storage](https://thunderstore.io/c/lethal-company/p/Zigzag/SelfSortingStorage/) | 1.5.3 | **Installed only** | Team wipe: whether its smart cupboard keeps its list of items | Not tested |
| [ShipInventory](https://thunderstore.io/c/lethal-company/p/WarperSan/ShipInventory/) (deprecated) | 1.2.6 | **Code and scan** | What's kept in its storage | Not tested |
| [ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) | 2.0.10 | **Code and scan** | What's kept in its storage after a team wipe. It always loses everything in it when you're fired | Not tested |
| [Remnants](https://thunderstore.io/c/lethal-company/p/KawaiiBone/Remnants/) | 1.4.4 | **Code and scan** | Team wipe: whether the items it adds are lost | Not tested |
| [NoQuota](https://thunderstore.io/c/lethal-company/p/AlexTheDragonnn/NoQuota/) | 1.0.1 | **Installed only** | Says that missing the quota doesn't get you fired. It has no settings | Installed in the tests, but missing a quota wasn't tested |
| [CupboardWipeProtection](https://thunderstore.io/c/lethal-company/p/TheWilczur/CupboardWipeProtection/) | 1.2.0 | **Code and scan** | Team wipe: what it protects in the cupboard, and the most that can be worth | **Not supported yet.** Its settings are shown, but it might conflict |
| [SimpleTeamLives](https://thunderstore.io/c/lethal-company/p/Rudeman/SimpleTeamLives/) | 1.5.1 | **Code only** | Team wipe: team lives, and whether scrap is saved | **Not supported yet.** Its settings are shown, but it might conflict |

**With any other mod that can change this, the host gets a warning (in the log and on the menu's first page) if we find one.** Its patches are left alone, and the menu says
that results might be wrong. We tested this with a small pretend mod. Not every mod can be found, such as ones that
remove items in an unusual way. Fines aren't included, because the game charges them whenever anyone dies.
Mods whose code we read and found can't change what's lost get no warning; one of them is LethalLevelLoader 1.7.13 (it only
clears its own save data and saves each moon's mold under the moon's name).

### Fixes
Some mods break each other, or put things in the wrong place. These fixes don't add any rules of their own. **They only work with the exact
versions listed.** With other versions, choices that need a fix can't be picked. If a known problem affects your mods, the host gets a warning in the log and on the menu.

| Mods | The problem | The fix | Tested in the game? |
|---|---|---|---|
| [LCNoPropsLost](https://thunderstore.io/c/lethal-company/p/guy7cc/LCNoPropsLost/) 1.0.0 and [Scrap Insurance](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Scrap_Insurance/) 1.0.3 (the game shows it as 1.0.2) | Scrap Insurance changes the code LCNoPropsLost looks for, so LCNoPropsLost saves nothing | LCNoPropsLost's patch runs first | Yes: it saves all the scrap. It saves it all with insurance too, so this doesn't show that insurance still works with it |
| [SafeSoloScrap](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/SafeSoloScrap/) 2.1.1 and [Scrap Insurance](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Scrap_Insurance/) 1.0.3 (the game shows it as 1.0.2) | Scrap Insurance changes the code SafeSoloScrap looks for, so SafeSoloScrap saves nothing | SafeSoloScrap's patch runs first | Yes: it only saves the older scrap, and insurance still saves it all |
| [Save Our Loot](https://thunderstore.io/c/lethal-company/p/MrHydralisk/SaveOurLoot/) 1.5.4 and [LethalWashing](https://thunderstore.io/c/lethal-company/p/Snowlance/LethalWashing/) 1.4.1 | LethalWashing protects everything worth nothing, and that includes gear. So Save Our Loot can't make you lose any | After a team wipe, LethalWashing only protects scrap if Save Our Loot decides what's lost | Yes: with a 100% chance of losing gear, it was all lost, and LethalWashing still saved scrap worth nothing |
| [PersistentPurchasesRewritten](https://thunderstore.io/c/lethal-company/p/Skydust/PersistentPurchasesRewritten/) 1.0.0 | When you're fired, kept furniture that you've never moved ends up outside the ship | That furniture stays where the game puts it | Yes: an unmoved TV and table stayed inside the ship, and a TV that had been moved went back to its spot |

#### Warning: ScienceBird Tweaks and Self Sorting Storage
[ScienceBird Tweaks](https://thunderstore.io/c/lethal-company/p/ScienceBird/ScienceBird_Tweaks/) 4.7.5 can't finish loading with
[Self Sorting Storage](https://thunderstore.io/c/lethal-company/p/Zigzag/SelfSortingStorage/) 1.5.3 if any of these ScienceBird
settings are on: Keep Worthless Scrap, Keep Specific Scrap, or SSS Smart Cupboard + Mrov Terminal Stock (with TerminalFormatter).
**Many of its tweaks stay off, even without this mod.** We don't have a fix, but the host should get a warning in the log and on the menu (not tested). In our
tests, it loaded fully after Keep Worthless Scrap and the terminal stock setting were turned off before starting the game. Keep
Specific Scrap was already off. The main tests were run again with it fully loaded, and they all passed.

### Separate choices
Some mods decide several things at once. This lets you choose them one at a time, but **you still need the mod that does it.**

| Mod | What you can choose separately | Tested in the game? |
|---|---|---|
| [KeepFurniture](https://thunderstore.io/c/lethal-company/p/PixL/KeepFurniture/) by PixL 1.0.0 | Scrap and gear. KeepFurniture, KeepUnlocks, PersistentPurchasesRewritten or the normal game can decide the rest | Yes: 13 combinations, with items on a table |
| KeepFurniture by PixL 1.0.0, while it decides | Furniture, suits and ship upgrades too. Furniture that comes with the ship always stays | Yes: 9 combinations, including what was saved. The save wasn't reloaded, and furniture and suits from mods weren't tested |

In the game, items on furniture are lost if that furniture is removed. While something is chosen separately, kept items are moved to the
floor first. Items in Self Sorting Storage's smart cupboard haven't been tested, and one can stand for a whole stack. If our code
hits an error while deciding whether to keep an item that's about to be removed, the item is kept.

### Settings for guests
The host decides. **Everyone should have this mod, and the same versions of their other mods.** Most of these mods' settings are only used by the host, or their own
mod sends them to guests. Every player's game uses its own copy of the settings below, so the host's are sent when someone
joins and whenever they change. They're only used in that lobby, and guests get their own back when they leave. After
a crash, they're put back the next time the game opens. If a guest can't use one, they keep their own, and both players should get a warning in the log.

| Mod | Settings |
|---|---|
| [GeneralImprovements](https://thunderstore.io/c/lethal-company/p/ShaosilGaming/GeneralImprovements/) 1.5.5 | Which furniture stays where it was when you're fired, and whether players' suits are remembered |
| [ScienceBird Tweaks](https://thunderstore.io/c/lethal-company/p/ScienceBird/ScienceBird_Tweaks/) 4.7.5 | The moon you start at after being fired. Without this, players could go to different moons |

**None of this has been tested between two players.** With one player, we tested using the settings, refusing bad ones, not saving the host's
values to the config, and putting the player's own settings back, including after a pretend crash. If we don't know how a
mod uses a setting, the menu says it might not change for guests.

### Mods that can't be used
The menu never offers these mods' choices.

| Mod | Version | How we checked it | Why |
|---|---|---|---|
| [ConfigurableWipe](https://thunderstore.io/c/lethal-company/p/Exund/ConfigurableWipe/) | 0.1.0 | **In game (it broke)** | Version 0.1.0 uses game code that's gone. In our test, **the round never finished** after everyone died. Any round can get stuck, because its patch runs at the end of all of them. **This mod finds the problem, keeps that patch off and warns the host** (tested). If you turn this mod off, that patch comes back, so we suggest removing ConfigurableWipe |
| [Keep Scrap](https://thunderstore.io/c/lethal-company/p/Bob123/Keep_Scrap/) (deprecated) and [LethalCompanyKeepScrap](https://thunderstore.io/c/lethal-company/p/Bob123/LethalCompanyKeepScrap/) (deprecated), both by Bob123 | 1.0.1 | **Code and scan** | They use game code that's gone. This should be found, with a warning for the host, but that's only been checked outside the game. They also share a plugin ID with Dammsugare's KeepScrap, so BepInEx only loads one of the three |
| [SaveShipItemsOnDeath](https://thunderstore.io/c/lethal-company/p/Kirpichyov/SaveShipItemsOnDeath/) | 1.0.2 | **Code and scan** | It might write to the wrong place in the game's memory, so we haven't run it |
| [LethalUtilities](https://thunderstore.io/c/lethal-company/p/kyxino/LethalUtilities/) (deprecated) | 1.2.21 | **Code and scan** | From reading its code: if it's set to lose nothing, it tells the game that nobody died, and never changes that back. The scan also found game code that's gone in its teleporter patch |
| [PersistentPurchases](https://thunderstore.io/c/lethal-company/p/TheBeeTeam/PersistentPurchases/) (deprecated) | 1.2.0 | **Early tests only** | It breaks the code that resets your save when the game starts, so other mods' patches on that code can't be switched. We suggest using PersistentPurchasesRewritten or KeepUnlocks instead |

Before a supported mod can decide, this mod checks whether its patches use game code that's gone. If they do, they're kept off.
For mods it doesn't support, the host only gets a warning in the log and on the menu (that part isn't tested). It only checks each patch's own code.

### Other mods in the tests
These were in the firing and team wipes tests (as Firing & Team Wipe Patcher). **Installed only:** we didn't test what these do. Not every test had all of them, and most are only there because other mods need
them. Being listed doesn't mean we support them.

- [Interactive Terminal API](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Interactive_Terminal_API/) 1.3.3
- [ButteryFixes](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/ButteryFixes/) 1.17.26
- [PersistentShipObjects](https://thunderstore.io/c/lethal-company/p/VivianGreen/PersistentShipObjects/) 0.2.1
- [DestroyItemInSlotFix](https://thunderstore.io/c/lethal-company/p/JacobG5/DestroyItemInSlotFix/) 1.0.0
- [ConfigurableCompany](https://thunderstore.io/c/lethal-company/p/AMRV/ConfigurableCompany/) 3.7.0
- [DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/) 0.9.27
- [LethalLib](https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/) 1.2.0
- [CSync](https://thunderstore.io/c/lethal-company/p/Sigurd/CSync/) 5.0.1
- [FixPluginTypesSerialization](https://thunderstore.io/c/lethal-company/p/Evaisa/FixPluginTypesSerialization/) 1.1.4
- [LethalCompany InputUtils](https://thunderstore.io/c/lethal-company/p/Rune580/LethalCompany_InputUtils/) 0.7.14
- [SnowyLib](https://thunderstore.io/c/lethal-company/p/Snowlance/SnowyLib/) 1.28.0
- [PathfindingLib](https://thunderstore.io/c/lethal-company/p/Zaggy1024/PathfindingLib/) 2.4.2
- [MonkeyInjectionLibrary](https://thunderstore.io/c/lethal-company/p/mattymatty/MonkeyInjectionLibrary/) 1.0.3
- [MonoDetour](https://thunderstore.io/c/lethal-company/p/MonoDetour/MonoDetour/) 0.7.1900
- [MonoDetour BepInEx 5](https://thunderstore.io/c/lethal-company/p/MonoDetour/MonoDetour_BepInEx_5/) 0.7.1900
- [HookGenPatcher](https://thunderstore.io/c/lethal-company/p/Evaisa/HookGenPatcher/) 0.0.5
- [AutoHookGenPatcher](https://thunderstore.io/c/lethal-company/p/Hamunii/AutoHookGenPatcher/) 1.1.1
- [DetourContext Dispose Fix](https://thunderstore.io/c/lethal-company/p/Hamunii/DetourContext_Dispose_Fix/) 1.0.9
- [TypeLoadExceptionFixer](https://thunderstore.io/c/lethal-company/p/Hamunii/TypeLoadExceptionFixer/) 1.0.4
<!-- /part: firing -->

## Kill enemies
<!-- part: kills -->
Was [Kill Enemies Harmonizer](https://github.com/9-7-8/LC_KillEnemiesHarmonizer) 0.1.0. It makes mods that change what happens when an enemy dies work together. With fewer than two of the mods below installed, this part doesn't patch anything or add any settings. It adds no items, rewards or rules of its own: it only fixes clashes between those mods, and lets the host choose when several of them pay for the same kill.

### What it fixes
- **Drops lost under the map.** Enhanced Monsters hides a dead enemy far below the map the moment it dies, so it can be picked up as
  scrap. MobDrops, EnemyLoot and Huntdown's mission reward then spawn their items where the enemy *is*, and they end up down there too.
  They now land where the enemy died.
- **Bodies that never come.** SellBodies spawns its body a few seconds after a kill (4 s by default), from the dead enemy itself.
  Body Remover (after 3 s) and EverythingCanDie (Blobs, after 0.1 s) remove the enemy first, so the body never comes.
  EverythingCanDieAlternative waits a fixed 4.5 s when SellBodies is installed, so it only works while SellBodies' delay is shorter.
  They now wait until the body has spawned, then carry on as usual.
- **Death animations cut short.** DeathAnimations' animations for the Jester, Old Bird, Barber, Ghost Girl, Hygrodere, Coil-head and
  Spore Lizard need the dead enemy to stay. The same three mods remove or hide it within a second or so. They now wait until the
  animation has ended. You no longer need to turn off despawning in EverythingCanDieAlternative by hand.

### Choices for the host
Some mods pay for the same kill, and some let enemies die without a player. When at least two of your mods do this, the host gets a
menu, **What happens on a kill**, in this mod's settings (section "Kill enemies - What happens on a kill"; the terminal's `harmonize` page shows it, and LethalConfig shows it in game; changes count straight away, even in a lobby).
Each line only shows choices your installed mods can give, and the first choice of each line always keeps every mod as it is.

| Line | Shown when | Choices |
|---|---|---|
| **What a kill gives** | two or more kinds of item drop from one kill | Everything each mod gives, all together (default) · Only the enemy's body, to sell · Only a Hunter sample · Only a drop from the enemy's loot list · Only a random piece of scrap · Only the enemy's special item |
| **Which kills pay** | a mod pays for kills, and a mod lets enemies die without a player | Every kill, as now (default) · Only kills by players |

- Credits for a kill (MoneyForKills) aren't items, so "What a kill gives" never stops them. "Which kills pay" does.
- Separately, the [Kill money](#kill-money) part (0.1.5) stops MoneyForKills paying for despawns (daytime enemies leaving, enemies removed) and paying twice, with or without this part.
- A player counts as the killer if they hit the enemy in the 5 seconds before it died. Traps, turrets, other enemies and the clean-up of
  stuck enemies (LostEnemyFix) don't.
- A choice marked **(not ready)** hasn't passed our game checks with that mod yet. It can't be picked: the line stays on the default.
- Huntdown's reward is for a mission, not a kill, so neither line changes it.
- **Traps pay nothing (0.1.36).** With Extermination Crew 0.4.20 or later, a mob it counts as a trap (can't move at all: Vile Vending
  Machine, Spark Tower, Tour Bus, Cadaver Growths, its Counting/Traps list) gets no payment from any of the mods above, items or credits,
  whatever the menu says (the owner, 2026-12-13: such mobs "count as a trap by all of our mods instead of a monster"). Read by reflection
  from `ExterminationCrew.Api.IsTrap(EnemyType)` (`Kills/Rewards.cs`); without Extermination Crew nothing changes. This part then patches
  the paying mods even with no menu line, so it also works with only one of them installed.

### Supported mods
All of these were checked with Kill Enemies Harmonizer 0.1.0, before it became this part: this merged mod hasn't been run (see [Testing](#testing)). How each was checked: **Our game check** = an automated single-player game run of ours with this version, which spawned and killed enemies and checked where everything ended up; **Code only** = we read its code (decompiled), but haven't run it with this mod yet. None of them has been tested by hand (two players over LAN) yet.

| Mod | Version | Checked | What we do with it |
|---|---|---|---|
| [SellBodiesFixed](https://thunderstore.io/c/lethal-company/p/Entity378/SellBodiesFixed/) | 1.14.1 | **Our game check** | Removers wait for its body. Its body (and its mask and corpse-hiding for that kill) can be stopped by the menu. |
| [Enhanced Monsters](https://thunderstore.io/c/lethal-company/p/VELD/Enhanced_Monsters/) | 1.4.0 | **Our game check** | Items other mods spawn at its hidden corpses land where the enemy died. Its sellable corpse can be stopped by the menu. |
| [Lategame Upgrades (Hunter)](https://thunderstore.io/c/lethal-company/p/malco/Lategame_Upgrades/) | 3.14.3 | **Our game check** | Its Hunter sample can be stopped by the menu. (Our check bought no Hunter upgrade, so no sample was due: it showed that LGU's code for the sample was skipped.) |
| [GetLootForKills](https://thunderstore.io/c/lethal-company/p/TheFluff/GetLootForKills/) | 1.2.5 | **Our game check** | Its loot drop can be stopped by the menu. |
| [MobDrops](https://thunderstore.io/c/lethal-company/p/MamboDancer/MobDrops/) | 1.3.0 | **Our game check** | Its drops land where the enemy died, not under the map. Its drop can be stopped by the menu. |
| [EnemyLoot](https://thunderstore.io/c/lethal-company/p/N4ghtwolf/EnemyLoot/) | 0.3.4 | **Our game check** | Its items land where the enemy died, not under the map. Its item can be stopped by the menu. |
| [MoneyForKills](https://thunderstore.io/c/lethal-company/p/Plotection/MoneyForKills/) | 1.4.4 | **Our game check** | Its credits can be stopped for kills without a player. |
| [Huntdown](https://thunderstore.io/c/lethal-company/p/doggosuki/Huntdown/) | 1.6.5 | **Our game check** | Its mission reward lands where the last target died, not under the map. Not changed by the menu. |
| [Body Remover](https://thunderstore.io/c/lethal-company/p/Pandemonius/BodyRemover/) | 1.0.1 | **Our game check** | Waits for SellBodies' bodies and DeathAnimations' animations, then removes as usual. |
| [EverythingCanDieAlternative](https://thunderstore.io/c/lethal-company/p/Lutschlon/EverythingCanDieAlternative/) | 1.1.83 | **Our game check** | Waits for SellBodies' bodies (any Body Spawn Delay) and DeathAnimations' animations, then removes as usual. Its kills without a player count as such. |
| [EverythingCanDie](https://thunderstore.io/c/lethal-company/p/TheFluff/EverythingCanDie/) | 1.3.1 | **Our game check** | Waits for DeathAnimations' animations before hiding the corpse, and for SellBodies' Hygrodere body before removing a Blob. |
| [DeathAnimations](https://thunderstore.io/c/lethal-company/p/chillosopher/DeathAnimations/) | 0.1.5 | **Our game check** | Its animations play to the end before a corpse is removed or hidden. |
| [FairAI](https://thunderstore.io/c/lethal-company/p/TheFluff/FairAI/) | 1.6.1 | **Code only** | Its trap kills count as kills without a player. |
| [Natural Selection](https://thunderstore.io/c/lethal-company/p/Fandovec03/Natural_selection/) | 0.4.19 | **Code only** | Enemies killing enemies count as kills without a player. |
| [LostEnemyFix](https://thunderstore.io/c/lethal-company/p/JacobG5/LostEnemyFix/) | 1.1.1 | **Code only** | Its clean-up of stuck enemies counts as a kill without a player. |

### Not fixed
- **Enhanced Monsters and SellBodies can't be used together.** Enhanced Monsters tells BepInEx it's incompatible with SellBodies, so it isn't loaded. Pick one.
- EnemyLoot's "Drop Mask" setting works the wrong way round (its mask drops only when it's off). That's inside EnemyLoot, and it's left as it is.
- Extermination Crew (ours) drops one piece of vanilla scrap for each killed monster. It needs nothing from this part and gets no warning. Its drops aren't unique items, so EnemyLoot still drops its own loot next to them.
- KillableEnemies kills enemies without the game's usual kill, so no other mod pays for those kills. That's how it works, and it's left as it is.
- Body Remover 1.0.1 logs an error each time it removes an enemy ("Collection was modified"): it changes its list while going through it. That's inside Body Remover; enemies are still removed, a frame apart.
- Mods we don't support that change enemy deaths get a warning in the log and on this part's terminal page. Their patches and settings are never changed.

### Planned
Kill Enemies Harmonizer's plans for its 0.2.0, which now belong to this part. Each needs a test with two players first:
- GetLootForKills: when a guest's game owns the enemy, its drop only appears for that guest.
- MobDrops: every guest gets an extra copy of each drop that only they can see.
- MoneyForKills: each player's game adds the credits by itself, with its own settings, so players can end up with different amounts.
<!-- /part: kills -->

## Tweaks
<!-- part: tweaks -->
Was [Tweaks Harmonizer](https://github.com/9-7-8/LC_TweaksHarmonizer) 0.1.0. **Never run in the game.** It makes small **tweak and fix mods** work together. Many of them can do the same thing — a flashlight hotkey, picking
items up in order, the dropship item limit — and with two installed, it can happen twice (the flashlight turns on and
straight off again) or one mod's setting silently does nothing.

For each thing two or more of your installed mods can do, this part gives you **one setting**. You set it once (at the
ship terminal: `harmonize`, then **Tweaks**, or the old command `tweaks`), it writes the value into every installed mod that has that setting, and lets
**only one mod do it**, so it never happens twice. You can pick which mod does it.

**It does nothing on its own.** It has no tweaks of its own: a line only appears when two or more supported mods that
can do it are installed. With one or none, nothing is changed. If you want a tweak, you still need the mod that has it.

### What it changes in your other mods
- The first time it changes a mod's settings file, a copy is kept in `BepInEx/config/TweaksHarmonizer-backups/`.
- After that, the terminal's choices are written into those mods' settings, so they stay the same after a restart.
- Its own settings are in `BepInEx/config/nine78.modpackharmonizer.cfg` (section `Tweaks - Lines`). The first time, each line
  is taken from what your mods are doing already, so installing it changes as little as possible. If two mods were
  both doing the same thing, one of them is turned off.

### Lines
| Line | Mods that can do it | Who sets it |
|---|---|---|
| Pick up items into the leftmost free slot | GeneralImprovements, NicheTweaks | each player |
| Move items left after dropping one | GeneralImprovements, NicheTweaks | each player |
| Two-handed items go in slot one | GeneralImprovements, NicheTweaks | each player |
| Invert the inventory scroll direction | GeneralImprovements, NicheTweaks | each player |
| Time between inventory slot swaps | GeneralImprovements, NicheTweaks | each player |
| Number keys select inventory slots | GeneralImprovements, NicheTweaks | each player |
| Flashlight toggle key | GeneralImprovements, NicheTweaks | each player |
| Walkie-talkie key | GeneralImprovements, NicheTweaks | each player |
| Only one flashlight on at a time | GeneralImprovements, NicheTweaks | each player |
| Keys unlock doors from any inventory slot | GeneralImprovements, NicheTweaks | each player |
| Hide names above players | GeneralImprovements, NicheTweaks | each player |
| Charge batteries when going into orbit | GeneralImprovements, NicheTweaks | each player |
| Hide the ship cabinet doors | GeneralImprovements, NicheTweaks | each player |
| Ship map camera direction | GeneralImprovements, NicheTweaks | each player |
| Ship speaker plays the intro voice | GeneralImprovements, NicheTweaks | each player |
| Scan node on the ship light switch | GeneralImprovements, NicheTweaks | each player |
| Pick up any item before the game starts | GeneralImprovements, NicheTweaks | host |
| Most items in one dropship order | GeneralImprovements, NicheTweaks | host |
| No cooldown at the Company desk | GeneralImprovements (always on), NicheTweaks | each player |
| Teleporter button and glass tooltips | GeneralImprovements (always on), NicheTweaks | each player |
| Hide empty scan node subtext | GeneralImprovements, NicheTweaks, GoodItemScan | each player |
| Warn which item lightning is about to hit | GeneralImprovements, NicheTweaks | each player |
| No value shown for non-scrap items | GeneralImprovements (always on), NicheTweaks | each player |
| Visor condensation in Flooded weather | ButteryFixes (always on), NicheTweaks | each player |
| Stop lightning static buzzing indoors | ScienceBird Tweaks, NicheTweaks | each player |
| Freeze the camera while using the terminal | GeneralImprovements, ButteryFixes | each player |
| Terminal `scan` result | ButteryFixes, GeneralImprovements, LethalFixes, QualityCompany | host |
| Sprinting on ladders | ButteryFixes, GeneralImprovements | each player |
| Radar exit line for players in the mineshaft | ButteryFixes (always on), LCLocalFixes, ScienceBird Tweaks | each player |
| Remove leftover radar icons of ship loot | LCLocalFixes, Matty's Fixes | each player |
| Close the ShipWindows shutters on take-off | ScienceBird Tweaks, NicheTweaks (both need ShipWindows) | each player |
| Centre the signal translator message | GeneralImprovements, LethalHUD | each player |
| Show your health as a number | GeneralImprovements, LethalHUD | each player |
| Scrap value on each inventory slot | QualityCompany, LethalHUD | each player |
| Total value of what you're holding | QualityCompany, LethalHUD | each player |
| Ping to the host | QualityCompany, LethalHUD | each player |
| Exploded mines can't be scanned | GeneralImprovements (always on), GoodItemScan | each player |
| Shotgun's loaded shell count | BetterShotgun, ScienceBird Tweaks | each player |
| Animation to check the shotgun's shells | BetterShotgun, ScienceBird Tweaks | each player |
| Ship items don't fall through the floor on load | GeneralImprovements, Matty's Fixes | host |
| Re-roll bee hive prices | ButteryFixes, Configurable Quota | host |
| Interior size grows with crew or quota | CustomDeathPenalty, Configurable Quota | host |

"Always on" means that mod does it with no setting to turn it off, so it's the one that does it and the other mods'
copies are kept off. "Host" lines are the host's choice and are sent to everyone in the lobby.

Some changes work straight away; others need you to rejoin, a new lobby or a restart, because the mod only reads its
setting then. The terminal tells you which.

It leaves alone everything the other two parts (firing and team wipes, kill enemies) manage (quota rollover penalty,
what is kept when fired, kill rewards): those stay with them.

### Mod picks (work after a restart)
Some mods can't both run and have no setting to turn their part off. For these you pick one at the terminal (or in
LethalConfig); the changes the others make to the game are removed when the game starts.

| Pick | Choices | Default |
|---|---|---|
| Who changes how the shotgun works | the game's own shotgun (other mods' shotgun upgrades work), HexiBetterShotgun, BetterShotgun | the game's own |
| Who handles joining a game late | VeryLateCompany (LobbyControl off, as LobbyControl does itself next to VeryLateCompany), LobbyControl | VeryLateCompany |
| Nebulaetrix ScanFix (it stops the other terminal scan fixes working) | off, on | off |

### Clashes it can only report
When two installed mods break each other in a way no setting can fix (for example two mods that both put the shotgun in
the store), it writes a red error in the BepInEx log naming them. The game carries on.

### Supported mods
**code only** = we read its code (decompiled), checking every setting and patch the roster names. **None of these mods has been run with this part, or with Tweaks Harmonizer before it** (see [Testing](#testing)).

| Mod | Version | How it was checked |
|---|---|---|
| [GeneralImprovements](https://thunderstore.io/c/lethal-company/p/ShaosilGaming/GeneralImprovements/) | 1.5.5 | code only |
| [NicheTweaks](https://thunderstore.io/c/lethal-company/p/mr_hat/NicheTweaks/) | 0.5.8 | code only |
| [ButteryFixes](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/ButteryFixes/) | 1.17.27 | code only |
| [ScienceBird Tweaks](https://thunderstore.io/c/lethal-company/p/ScienceBird/ScienceBird_Tweaks/) | 4.7.5 | code only |
| [LethalFixes](https://thunderstore.io/c/lethal-company/p/Dev1A3/LethalFixes/) | 1.3.3 | code only |
| [LCLocalFixes](https://thunderstore.io/c/lethal-company/p/SimonTendo/LCLocalFixes/) (deprecated) | 0.0.5 | code only |
| [Matty's Fixes](https://thunderstore.io/c/lethal-company/p/mattymatty/Matty_Fixes/) | 1.1.41 | code only |
| [QualityCompany](https://thunderstore.io/c/lethal-company/p/Um_no/QualityCompany/) | 1.5.2 | code only |
| [LethalHUD](https://thunderstore.io/c/lethal-company/p/s1ckboy/LethalHUD/) | 1.6.3 | code only |
| [GoodItemScan](https://thunderstore.io/c/lethal-company/p/TestAccount666/GoodItemScan/) | 2.2.0 | code only |
| [Configurable Quota](https://thunderstore.io/c/lethal-company/p/seechela/Configurable_Quota/) | 2.0.0 | code only |
| [CustomDeathPenalty](https://thunderstore.io/c/lethal-company/p/SillySquad/CustomDeathPenalty/) | 1.9.5 | code only |
| [BetterShotgun](https://thunderstore.io/c/lethal-company/p/Hypick/BetterShotgun/) | 1.4.7 | code only |

The NicheTweaks hotkey lines need [InputUtils](https://thunderstore.io/c/lethal-company/p/Rune580/LethalCompany_InputUtils/), as NicheTweaks itself does.
<!-- /part: tweaks -->

## Suits
<!-- part: suits -->
**The problem.** [More Suits](https://thunderstore.io/c/lethal-company/p/x753/More_Suits/) loads every suit picture it finds in any
`moresuits` folder and gives each the next free unlockable ID, in the order of the folders' paths and then the file names. The rack
and the game send only the ID between players. So if two players have different suit packs, a different load order, or one has
disabled a suit, **the same ID is a different suit for each of them**: a guest sees the host in the wrong suit, and wears the wrong
one. Two packs with a suit of the same name are loaded as two suits with one name. There's no way to choose where a pack's suits
hang on the rack.

**What this part does** (only when More Suits is installed; otherwise it's off and its menu page says so):
- **The same suit IDs for everyone.** When a guest joins, the host sends its names for More Suits' IDs, and the guest moves its own
  suits so each has the host's ID. A suit the host has and the guest doesn't shows as the plain suit with the host's suit's name;
  suits only the guest has are left off the guest's list (the host never hangs them). Players already wearing a suit are redrawn.
  Setting `MatchHostSuitIds` (each player's own, on by default).
- **Shop suits stay buyable.** More Suits writes a shop suit's ID into its terminal pages; after any move, those pages point at the
  suit's new ID.
- **The rack's order** (host): the free suits More Suits adds, as loaded (default, More Suits' own order) or by name, with chosen
  packs first (`Order`, `PackOrder`; also in the terminal menu). More Suits and TooManySuits hang suits in ID order, so this
  swaps the free suits' IDs among themselves. The game's own suits, shop suits and spare IDs never move, and nothing outside More
  Suits' IDs changes (so Suit Tailor's IDs and every other unlockable stay put). Works the next time you host.
- **Reports clashes:** two packs with the same suit name (a warning in the log and on the terminal page), and what a guest's match
  did (how many moved, what's missing, what's extra).
- Each time the ship loads, More Suits' IDs are first put back the way More Suits made them, so a guest's match with one host
  never carries over to the next lobby.

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [More Suits](https://thunderstore.io/c/lethal-company/p/x753/More_Suits/) | 1.5.4 | Our automated two-copy LAN run (2026-12-03), and its code |
| [TooManySuits](https://thunderstore.io/c/lethal-company/p/Verity/TooManySuits/) | 2.0.4 | In the same run (it pages the rack by ID, so it follows the new order), and its code |

**How it works.** It patches More Suits' own prefix on `StartOfRound.Start` (`MoreSuits.MoreSuitsMod+StartOfRoundPatch.StartPatch`,
found by name): a prefix notes how long the unlockables list is before More Suits adds its suits, and a postfix records More Suits'
stretch of IDs (its suits, then its spare copies up to Max Suits) the first time, puts the stretch back as made, sorts the free
suits, and points shop pages at their IDs. Which pack a suit is from is found the way More Suits finds them (each `moresuits`
folder under `BepInEx/plugins`; the pack is the plugin folder). Messages `ModpackHarmonizer.Suits.Hello` (guest to host) and
`ModpackHarmonizer.Suits.Ids` (host to guest: the first ID and the names) are registered in a postfix on
`PlayerControllerB.ConnectClientToPlayerObject`. A guest matches only when the host's stretch starts at the same ID and has the
same length (otherwise other mods' IDs differ anyway, and it says so). Files: `src/ModpackHarmonizer/Suits/` (Plugin, Settings,
Safety, Packs, Ids, Net, Menu; `SelfTest/` is Debug only).

**Limits.** Suits with the same name in two packs can't be told apart by name: the match pairs them in order. Changing the order
mid-lobby waits for the next time you host (the rack's IDs are already given out). Suit mods that add suits without More Suits
aren't handled.
<!-- /part: suits -->

## Saving
<!-- part: saving -->
**The problem.** When you quit the game while in a lobby, the game saves once more (`GameNetworkManager.OnApplicationQuit` ->
`Disconnect` -> `SaveGame` -> `SaveGameValues`), after Unity has already destroyed the `NetworkManager`.
[ReservedItemSlotCore](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedItemSlotCore/) 2.0.55 has a postfix there
(`ReservedItemSlotCore.SessionManager.OnSaveGameValues`) that reads `NetworkManager.Singleton.IsHost`, so every quit from a lobby
logged `Error while disconnecting: System.NullReferenceException` (found with the Modpack Builder smoke test, 2026-12-04: it
happens with ReservedItemSlotCore and one slot mod alone).

**What this part does** (only when ReservedItemSlotCore is installed; otherwise it's off and its menu page says so): a prefix on
that hook skips it only when `NetworkManager.Singleton` is null. Then the lobby is being torn down and the game's own save of the
round has already happened; ReservedItemSlotCore's own check would only save for a host in orbit anyway. Every other save runs
its hook as before. It has no settings; its page under `harmonize` shows how many times it skipped the hook this session.

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [ReservedItemSlotCore](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedItemSlotCore/) | 2.0.55 | Its code, and the Modpack Builder smoke test (one player, quit from a lobby) |

**How it works.** `AccessTools.Method("ReservedItemSlotCore.SessionManager:OnSaveGameValues")`, patched with a prefix
(`Saving.Safety.SkipWhenQuitting`). If the method isn't found (another version), the part turns off and logs why. Files:
`src/ModpackHarmonizer/Saving/` (Plugin, Safety, Menu).
<!-- /part: saving -->

## Startup
<!-- part: startup -->
> **0.1.46: FastStartup's splash skip is blocked** (`BlockSplashSkip`, on). Even without the loop fix, 1 of 40 starts froze with
> FastStartup's own loop (same dump: main thread in PerformDrawSplashscreenLoop waiting on the preloader while the loop thread
> spins). The preloader now puts a prefix on `FastStartup.TimeSavers.SplashSaver.Start` that returns false, so the task is never started.
>
> **Retired in 0.1.42.** Two starts on 2026-12-18 froze for good after "Additional LethalLevelLoader Compatibilities Done",
> before the first scene, with no CPU or disk use. In the first, the loop's give-up line came about 135 s after mod loading
> (NoSceneAfter 120 + Duration 15), so FastStartup's background thread was still calling `SplashScreen.Stop` while the main
> thread was stuck loading the first scene. Calling Unity from another thread during scene loading is the suspect (not proven).
> 0.1.42 patches nothing: the preloader only logs that the part is retired, and the plugin binds no setting and ignores the old
> `Startup - General / Enabled` line. FastStartup gives up on its first turn again (its "Failed to remove splash screen" error
> is expected) and the splash screens show for a few seconds. The text below describes 0.1.2 to 0.1.41.
> 0.1.63 took that old loop fix's code out of the preloader (nothing had called it since 0.1.42); `StartupFix`'s public members stay.
>
> **0.1.47: other mods' types are looked up by `TypeFinder`, not `AccessTools.TypeByName`.** Harmony's version lists every type of every
> loaded assembly on each call. `TypeFinder.Find` asks each assembly for the one name and remembers the answer. In a 267-plugin pack
> (one run each, 2026-12-19) this mod's loading went from 44.9 s to 5.0 s. `Awake` logs how long the parts took and the slowest of them.
> 0.1.62: the last two string lookups (`AccessTools.Method("Type:Method")`, which calls `TypeByName` inside Harmony) went the same
> way: the Saving part's ReservedItemSlotCore hook and the Suits part's More Suits patch. The loudness cap's two per-clip tables
> (`levels`, `isVanilla`) start over past 20,000 entries, like `owners`.

**The problem.** [FastStartup](https://thunderstore.io/c/lethal-company/p/flerouwu/LC_FastStartup/) 1.1.2 skips the splash
screens: in its `Awake` it starts a loop on a background thread that calls `SplashScreen.Stop` until the game reaches its launch
screen (`PreInitSceneScript.SkipToFinalSetting`), and gives up after its `Splashes / Duration` setting ("Duration in seconds of how
long the loop runs for before cancelling", 15 by default). But the loop compares `Time.realtimeSinceStartup`, the seconds since
**the game** started, with that Duration. Its `Awake` only runs when BepInEx reaches it in the load order, and in a big modpack
more than 15 seconds have passed by then. So the loop gave up on its first turn, logged
`[Error  :FastStartup.Savers.Splash] Failed to remove splash screen: 15 seconds has passed since startup!` (seen in the friends
pack, ~125 mods, 2026-12-04, straight after "Trying to stop splash screen. Cancelling after 15 seconds."), and the splash screens
weren't skipped. Raising Duration in FastStartup's settings only hid this for packs that load faster than the new number.
Counting from when BepInEx has finished loading mods isn't enough either (tried first, run B below): in that pack the game then
loads for a long while more (LethalLevelLoader's moon bundles, then its first scene) before the launch screen, and the loop gave
up again.

**What this part does** (only when FastStartup is installed): in that one loop, the clock it reads stays at 0 while the game is
still loading (BepInEx loading mods, then the game loading its first scene, the launch screen's) and counts from the moment that
first scene has loaded. So the loop keeps stopping the splash screen while the game is genuinely loading, and still gives up
Duration seconds later if the launch screen never comes (what its timeout is for: with FastStartup's own `LaunchMode / Enabled`
off, nothing ever ends the loop). FastStartup's settings, its settings file and the rest of its code are not changed.

**How it works.** FastStartup starts the loop in its own `Awake`, long before Modpack Harmonizer loads (Modpack Harmonizer waits for
every mod it supports), so a normal plugin can't reach it in time. The zip has a small preloader, `BepInEx/patchers/ModpackHarmonizer/ModpackHarmonizer.Preloader.dll`
(`src/ModpackHarmonizer.Preloader`). It **changes no game file** (its `TargetDLLs` is empty). In `Finish` it reads this part's
`Enabled` line from `nine78.modpackharmonizer.cfg` and, if it's on, waits for FastStartup's DLL to load (`AppDomain.AssemblyLoad`;
it also checks the DLLs already loaded), which happens before FastStartup's `Awake`. Then it finds the method in
`FastStartup.TimeSavers.SplashSaver`'s compiler-made nested class that calls both `SplashScreen.Stop` and
`Time.get_realtimeSinceStartup` exactly once (the loop's lambda) and adds a Harmony transpiler that swaps that one call for
`StartupFix.SecondsSinceGameLoaded`. That returns 0 until BepInEx's `Chainloader` has loaded every plugin and the plugin's
`Startup` part has said the first scene has loaded (`SceneManager.sceneLoaded`, first time; it calls `StartupFix.FirstSceneLoaded`),
then the seconds since. If that signal never comes (the plugin missing or broken), the clock starts 2 minutes after the mods have
loaded, so the loop still ends. If the loop method isn't found (another FastStartup version), nothing is patched and it says so.
The plugin's `Startup` part binds the setting, shows it in LethalConfig, and logs what the preloader did (the preloader's own log
line, written while FastStartup's DLL loads, didn't reach `LogOutput.log` in our runs) and shows it on its `harmonize` page. If the
preloader file is missing, the part says so and is off. Files: `src/ModpackHarmonizer.Preloader/Patcher.cs`,
`src/ModpackHarmonizer/Startup/` (Plugin, Settings, Safety, Menu).

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [FastStartup](https://thunderstore.io/c/lethal-company/p/flerouwu/LC_FastStartup/) (`dev.flero.lethal.FastStartup`) | 1.1.2 | Its decompiled code, and the smoke test in a ~125-mod pack with its default settings, with and without this part (see [Testing](#startup-memesoundboard-and-mirrordecor-2026-12-04-automated-smoke-runs-one-player)) |
<!-- /part: startup -->

## MemeSoundboard
<!-- part: memesoundboard -->
This part was our **MemeSoundboard v81 Patch** 81.0.0 (in [LC_ModForks](https://github.com/9-7-8/LC_ModForks)), moved here
unchanged except that MemeSoundboard's and LethalLib's types are found by name. That patch's LethalConfig sliders for
MemeSoundboard's own settings were not brought over: they were something new, not a fix.

**The problem.** [MemeSoundboard](https://thunderstore.io/c/lethal-company/p/Flof/MemeSoundboard/) 1.1.2 registers its shop item
with LethalLib together with a new, empty `TerminalNode` as its info page (no name, `displayText` null). LethalLib only makes a
default page when it gets no node at all, so `info soundboard` has no text, and code that reads every info page when the terminal
starts ([DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/)'s `TerminalCommandRegistration.AssignTerminalPriorites`,
on `Terminal.Start`) threw a `NullReferenceException` on every host.

**What this part does** (only when MemeSoundboard is installed): once, as the game starts (after MemeSoundboard has registered its
item, long before any terminal exists), it fills in that same node: a name in LethalLib's style (`Soundboard-InfoNode`), and a
short info page written like the game's own (what it is, R/Q to change the sound, use to play it). Nothing in the game is patched.
If the page already has text, or MemeSoundboard registered no page, it does nothing. Files: `src/ModpackHarmonizer/Soundboard/`.

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [MemeSoundboard](https://thunderstore.io/c/lethal-company/p/Flof/MemeSoundboard/) (`florianbutz.memesoundboard`) | 1.1.2 | Its code, LethalLib 1.2.0's code and its asset bundle; the smoke test with DawnLib, with and without this part |
<!-- /part: memesoundboard -->

## MirrorDecor
<!-- part: mirrordecor -->
This part was our **MirrorDecor v81 Patch** 81.0.0 (in [LC_ModForks](https://github.com/9-7-8/LC_ModForks)), moved here unchanged.

**The problem.** [MirrorDecor](https://thunderstore.io/c/lethal-company/p/quackandcheese/MirrorDecor/) 1.3.3 logs
`Releasing render texture that is set as Camera.targetTexture!`. Its mirror prefab (in its asset bundle) has a camera whose
`targetTexture` is the mirror's render texture, so the texture is "in use" even when no mirror exists; and its `Plugin.Resize`
(called when its resolution slider is built) releases the texture while a camera still draws into it. It showed after going back to
the main menu with MoreCompany and its cosmetics (SimpleHats).

**What this part does** (only when MirrorDecor is installed):
1. As the game starts (after MirrorDecor has loaded its bundle), it takes the render texture off the prefab's camera and adds a
   small component (`MirrorCameraTarget`) that gives it back only to a live mirror in a scene, and takes it away when that mirror
   is disabled or destroyed.
2. A prefix on `MirrorDecor.Plugin:Resize(RenderTexture, int, int)` replaces it: nothing to do if the size is the same; otherwise it
   takes the texture off every camera using it, releases and resizes it, and gives it back.
Files: `src/ModpackHarmonizer/Mirror/`.

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [MirrorDecor](https://thunderstore.io/c/lethal-company/p/quackandcheese/MirrorDecor/) (`quackandcheese.mirrordecor`) | 1.3.3 | Its code and asset bundle; the smoke test with MoreCompany and SimpleHats, with and without this part |
<!-- /part: mirrordecor -->

## Tokucade Scrap
<!-- part: tokucade -->
**The problem.** [Tokucade Scrap](https://thunderstore.io/c/lethal-company/p/Caigan/Tokucade_Scrap/) 1.7.0 (Caigan; a
LethalLevelLoader bundle, `tokucade_scrap.lethalbundle`, with no DLL of its own) ships its **Golden Cheese** (prefab `goldencheese`)
without a `ScanNodeProperties`. When one spawns, the game's `GrabbableObject.SetScrapValue` logs
`Scan node is missing for item!: goldencheese(Clone)`, and the cheese can't be scanned. Its other items have one.

**What this part does** (only when LethalLevelLoader is loaded and `tokucade_scrap.lethalbundle` is in the plugins folder): a prefix
on `GrabbableObject.SetScrapValue(int)`. The first time it runs after LethalLevelLoader has loaded the bundle, it reads
`LethalLevelLoader.PatchedContent.ExtendedItems` (by name) for the items of the mod `tokucade_scrap` (its ExtendedMod asset; its ModName is "Tokucade Scrap") whose prefab has no scan
node, and takes a scan node of a sibling Tokucade item as the model. From then on, a spawned Tokucade item in that list gets a
`ScanNode` child before the game looks for it: the model's layer (`ScanNode`), collider, `minRange`/`maxRange` and
`requiresLineOfSight`; its own item name as the header, `Value: ` as the subtext and node type 2 (scrap), as the game's scrap has.
The game's `SetScrapValue` then writes the value as usual. Prefabs aren't changed, and any other item is left alone. It runs on the
host and on every guest (the game calls `SetScrapValue` on each, for new scrap and for scrap loaded from a save).
Files: `src/ModpackHarmonizer/Tokucade/`.

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [Tokucade Scrap](https://thunderstore.io/c/lethal-company/p/Caigan/Tokucade_Scrap/) (bundle `tokucade_scrap.lethalbundle`, mod name `tokucade_scrap`) | 1.7.0 | LethalLevelLoader 1.3.10's code; the smoke test spawning a Golden Cheese and a Bnuuy Plush, with and without this part (see [Testing](#tokucade-scrap-creepybrackens-fasteritemdropship-and-routerandomredexed-2026-12-04-automated-smoke-runs-one-player)) |
<!-- /part: tokucade -->

## CreepyBrackens
<!-- part: creepybrackens -->
**The problem.** [CreepyBrackens](https://thunderstore.io/c/lethal-company/p/J_Mods/CreepyBrackens/) 1.0.0 (J_Mods; plugin
`ColtG5.CreepyBrackens`) plays a creepy sound when a Bracken is near. Its `BrackenUpdatePatch.UpdatePatch` (a prefix on
`FlowermanAI.Update`) loads it from `"file://" + Paths.PluginPath + "\ColtG5-CreepyBrackens\creepy-bracken-sound.mp3"`, but mod
managers install it as `J_Mods-CreepyBrackens`. So the sound never plays, and `DownloadHandlerAudioClip.GetContent` throws
`InvalidOperationException: HTTP/1.1 404 Not Found` the first time a Bracken comes near.

**What this part does** (only when CreepyBrackens is installed and `creepy-bracken-sound.mp3` is next to its DLL): a transpiler on
`UpdatePatch`'s state machine (`MoveNext`; it's an `async` method). Right after the address is built (the `string.Concat` after the
`ColtG5-CreepyBrackens` constant), it goes through `RealAddress`: if that file exists (someone installed it by hand in the old
folder), it's used unchanged; otherwise the address becomes the sound next to `CreepyBrackens.dll`, as a `file:///` URI. Nothing
else in the mod changes. If that constant or the `Concat` isn't found (another version), the part turns itself off.
Files: `src/ModpackHarmonizer/Brackens/`.

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [CreepyBrackens](https://thunderstore.io/c/lethal-company/p/J_Mods/CreepyBrackens/) (`ColtG5.CreepyBrackens`) | 1.0.0 | Its decompiled code; the smoke test with a Bracken spawned near the player, with and without this part |
<!-- /part: creepybrackens -->

## FasterItemDropship
<!-- part: fasteritemdropship -->
**The problem.** [FasterItemDropship](https://thunderstore.io/c/lethal-company/p/FlipMods/FasterItemDropship/) 1.3.1 (FlipMods,
last updated 2024-08-25) keeps two static copies: the ship's `Terminal` (taken in its prefix on `Terminal.Start`) and the
dropship's `itemsToDeliver` (taken in its prefix on `ItemDropship.Start`). Its prefix and postfix on `ItemDropship.Update` read the
terminal every frame. When its copy is missing, they throw a `NullReferenceException` every frame on a moon (the dropship is in
every moon scene), and the dropship isn't faster. In a ~125-mod pack that was 3,541 errors in one run; alone it doesn't happen.
Its prefix reads nothing else that can be null there, so the missing copy is the terminal; what kept its `Terminal.Start` prefix
from running in that pack wasn't found (read from the code; the run that showed it had no saved log).

**What this part does** (only when FasterItemDropship is installed): a prefix on `ItemDropship.Update` that runs before theirs
(`Priority.First`). If FasterItemDropship's terminal copy is missing (null, or a destroyed object), it gets the one the dropship
itself uses (`ItemDropship.terminalScript`, which the game sets in `ItemDropship.Start`); the same for its delivery list. When both
are there, it does nothing. FasterItemDropship's own timings and settings are untouched.
Files: `src/ModpackHarmonizer/Dropship/`.

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [FasterItemDropship](https://thunderstore.io/c/lethal-company/p/FlipMods/FasterItemDropship/) (`FlipMods.FasterItemDropship`) | 1.3.1 | Its decompiled code and the game's `ItemDropship`; the smoke test buying a shovel, alone and in a copy of the ~125-mod pack |
<!-- /part: fasteritemdropship -->

## RouteRandomRedexed
<!-- part: routerandomredexed -->
**The problem.** [RouteRandomRedexed](https://thunderstore.io/c/lethal-company/p/Index154/RouteRandomRedexed/) 1.7.0 (Index154,
actively maintained, MIT) adds `route random` and `route randomfilterweather`. Its `TerminalPatch.AddNewTerminalWords` (a postfix
on `Terminal.Awake`) makes their two pages, `routeRandom` and `routeRandomFilterWeather`, without setting `displayText`, so it's
null. Players never see these pages: its `ParsePlayerSentence` postfix always swaps them for the moon it picks (or its own "No
suitable planets found" page). But mods that read every page's text, as DawnLib did with MemeSoundboard's empty page (see
[MemeSoundboard](#memesoundboard)), can throw on them. Blame Finder flags both. A bug report to its author is being drafted.

**What this part does** (only when RouteRandomRedexed is installed): a postfix on `Terminal.Awake` that runs after
RouteRandomRedexed's (`HarmonyAfter` its Harmony ID, `Priority.Last`). It reads the two pages from its static
`routeRandomCompatibleNoun` and `routeRandomFilterWeatherCompatibleNoun` and sets `displayText = ""` on each one whose text is
null. The pages' names, which RouteRandomRedexed matches on, aren't touched. If both pages already have text (a newer
RouteRandomRedexed), it does nothing and the part's page says so: it checks the text each time, not a version number.
Files: `src/ModpackHarmonizer/RouteRandom/`.

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [RouteRandomRedexed](https://thunderstore.io/c/lethal-company/p/Index154/RouteRandomRedexed/) (`Index154.RouteRandomRedexed`) | 1.7.0 | Its decompiled code; Blame Finder's terminal check and the smoke test typing `route random` at the terminal, with and without this part |
<!-- /part: routerandomredexed -->

## Quota
<!-- part: quota -->
> **Deprecated (2026-12-05). Last change 0.1.20 (2026-12-07), untested; 0.1.21 only makes the part start (0.1.20's setting name stopped it).** MoneyForKills support gets no more releases or tests. 0.1.20 added one last pair of fixes, built only (they compile with no warnings) and never run in a game, so anyone who finds this can use or copy them: guests get the quota MoneyForKills carries over (before, only the host had it), and the last day no longer loops at the Company with AutoFlyToCompany. If they don't work for you, turn them off in the settings, or turn MoneyForKills' quota features off, or leave the mod out.

**The problem.** [MoneyForKills](https://thunderstore.io/c/lethal-company/p/Plotection/MoneyForKills/) 1.4.4 (Plotection) has a prefix on `TimeOfDay.SetNewProfitQuota`, `MoneyPatch.ResetQuota`, that returns
false (skips the game's method) while `timeUntilDeadline > 0`. That's on purpose: it keeps the quota until the deadline, instead of
the game's early new quota (on v81, `StartOfRound.EndOfGame` calls `SetNewProfitQuota` at the end of every day on which
`quotaFulfilled >= profitQuota`). But HarmonyX still runs every other prefix and every postfix on that call, so mods that act on
"a new quota started" act although none did, every day the quota is met:

- [ProgressiveDeadline](https://thunderstore.io/c/lethal-company/p/LethalOrg/ProgressiveDeadline/) 2.0.0 (LethalOrg): its postfix `ProfitQuotaPatch.ProgressiveDeadline` sets `timeUntilDeadline = totalTime * newDays` and
  sends it to everyone (`SyncTimeClientRpc`). With the quota met early, the deadline is set back every day and **never comes**
  (seen in a real four-day session, 2026-12-04: "1 day left to meet quota" three days in a row; its log line
  `[Progressive Deadline] You're host, new deadline: 2` after every day, while the quota never changed).
- [Lategame Upgrades](https://thunderstore.io/c/lethal-company/p/malco/Lategame_Upgrades/) 3.14.3 (malco): its prefix `TimeOfDayPatcher.SetNewProfitQuotaPrefix` gives the quota's Player Credits
  (`CurrencyManager.AddCurrencyAmountFromQuotaClientRpc(quotaFulfilled)`) and, with alternative item progression, an upgrade
  (`ItemProgressionManager.CheckNewQuota`). Every day the met quota is kept, it gives them **again**, for the whole amount sold so far.
- [Emergency Dice Updated](https://thunderstore.io/c/lethal-company/p/slayer6409/Emergency_Dice_Updated/) 1.14.2 (slayer6409): its postfix `TimeOfDayPatch.OnNewProfitQuota` ends the "Increased Rate" dice effect (described as
  "Increased company buying rate for this quota") **while the quota goes on**.

**What this part does** (only with MoneyForKills installed; each piece below only when its mod is installed, each found by its plugin GUID; the two 0.1.20 fixes further down with MoneyForKills alone):
- A prefix on `TimeOfDay.SetNewProfitQuota` at `Priority.First` (and `HarmonyBefore` the four mods) notes `timesFulfilledQuota`,
  which the game's method adds one to whenever it runs on the host; a finalizer clears the note.
- A prefix on ProgressiveDeadline's `ProgressiveDeadline` and on Emergency Dice's `OnNewProfitQuota` returns false (skips them for
  this call) when `timesFulfilledQuota` hasn't changed, i.e. no new quota started. When the deadline comes, MoneyForKills lets the
  game's method run, the count goes up, and both run as before: ProgressiveDeadline sets the new deadline, the dice effect ends.
- Lategame Upgrades acts in a prefix, before the game's method, so the count can't tell yet. Instead the part asks MoneyForKills
  itself: it calls MoneyForKills' `ResetQuota(ref quotaFulfilled, ref profitQuota, out state)` on copies of the two numbers (it only
  reads them and `timeUntilDeadline`) and skips Lategame Upgrades' prefix only when MoneyForKills is about to skip the game's method.
  So Lategame Upgrades gives the Player Credits once, at the deadline, for what was sold for that quota.
- Nothing else changes: MoneyForKills still keeps the quota, ProgressiveDeadline still picks its own deadline length, and on a
  guest nothing is touched (the game's method only runs on the host). Any error of ours lets the other mod's code run as before.
- Its patches on the three mods' methods are added before its own patch on `SetNewProfitQuota`, so Harmony builds that method's
  replacement after them. Done the other way round, the simulation below showed Emergency Dice's tiny method inlined unpatched.

**0.1.21 fix:** in 0.1.20 the whole Quota part never started: the setting `Leaving the Company ends a met quota's last day` has an apostrophe, which BepInEx refuses in setting names (`ConfigDefinition.CheckInvalidConfigChars`, ArgumentException at game start), so the part turned itself off. 0.1.21 renames it `Leaving the Company ends a met quota on its last day`; a solo game run confirmed the part starts. `tools/check_config_names.py` (also run by `package_release.py`) now fails the release if any setting key has a character BepInEx refuses (sections already go through `Part.SectionName`).

**Added in 0.1.20 (untested; the last MoneyForKills change).** Both load with MoneyForKills alone; since 0.1.20 the part no longer
needs one of the three mods above.

- **Guests get the carried-over quota** (setting `Guests get the carried-over quota`, queue 5em). The problem: at the deadline
  MoneyForKills' prefix `ResetQuota` saves `quotaFulfilled - profitQuota` and its postfix `SetQuotaFulfilledHost` writes that
  surplus back into `quotaFulfilled` after the game's method. `SetNewProfitQuota` only runs on the host, and the game's
  `TimeOfDay.SyncNewProfitQuotaClientRpc` sets every guest's `quotaFulfilled` to 0. So from the second quota on, the host's
  "quota so far" was higher than every guest's by the last surplus, and selling adds the same on both, so the gap stayed (seen in
  a two-player session, 2026-12-05). What the part does: a prefix on `TimeOfDay.SetNewProfitQuota` (`Priority.First`) notes
  `timesFulfilledQuota` on the host; a postfix (`Priority.Last`, after MoneyForKills) sends the host's `quotaFulfilled` and the new
  count to every guest in one Harmonizer message (`ModpackHarmonizer.QuotaCarryover`) when the count went up (a new quota really
  started). A guest sets its `quotaFulfilled` to that number once its own game has started the same quota: at once if
  `SyncNewProfitQuotaClientRpc` came first, or in a postfix of ours on `SyncNewProfitQuotaClientRpc` if the message came first;
  then `UpdateProfitQuotaCurrentTime` redraws the monitor. The handler is registered after `PlayerControllerB.ConnectClientToPlayerObject`.
  A player who joins later gets the host's number from the game itself (`StartOfRound.OnPlayerConnectedClientRpc`). Guests need the
  Harmonizer too; without it they see 0, as before.
- **Leaving the Company ends a met quota's last day** (setting `Leaving the Company ends a met quota on its last day`, queue 5dr). The
  problem (a live session, 2026-12-05): with the quota met (503 / 495) and less than a day left, [AutoFlyToCompany](https://thunderstore.io/c/lethal-company/p/blink9803/AutoFlyToCompany/)
  1.0.1 (its `StartMatchLever.Update` prefix changes the level to Gordion and starts the game whenever `daysUntilDeadline == 0`)
  sent the ship to the Company again and again. `StartOfRound.PassTimeToNextDay` subtracts `globalTimeAtEndOfDay - globalTime`
  from `timeUntilDeadline` when `daysUntilDeadline <= 0`, but at the Company the day's clock never starts, so
  `globalTimeAtEndOfDay` is stale (0 after loading a save) while `globalTime` is 100: each departure **added** 100 to the time
  left. The deadline never came, so MoneyForKills never let the new quota start (fixed by hand in her save that night). What the
  part does: a prefix on `PassTimeToNextDay` notes `timeUntilDeadline`; a postfix, only after a moon with no clock
  (`planetHasTime` false: the Company) and never in a challenge file, puts the time back if it went up, and when
  `quotaFulfilled >= profitQuota` with more than 0 but less than one day (`totalTime`) left, sets it to 0, then
  `UpdateProfitQuotaCurrentTime`. Right after, the host's `StartOfRound.EndOfGame` sees the quota met and calls `SetNewProfitQuota`,
  which MoneyForKills now lets run (the deadline has come), and the new quota and deadline reach everyone. It runs on every
  player's game (each runs `PassTimeToNextDay`). An unmet quota on the last day is not touched beyond "never adds time" (the
  game then fires the crew at the deadline, as without mods).
- How it was checked: read against the decompiled game (v81 `TimeOfDay`, `StartOfRound`), MoneyForKills 1.4.4 and AutoFlyToCompany
  1.0.1. **Built only; never run in a game** (her call, 2026-12-05: "don't test it. I just want to push the fix in, so anyone else
  who stumbles across it can find it").

Files: `src/ModpackHarmonizer/Quota/` (`Carryover.cs` and `CompanyDeadline.cs` for 0.1.20).

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [MoneyForKills](https://thunderstore.io/c/lethal-company/p/Plotection/MoneyForKills/) (`Jack.MoneyForKills`) | 1.4.4 | Its decompiled code; the simulation below. Not in game |
| [ProgressiveDeadline](https://thunderstore.io/c/lethal-company/p/LethalOrg/ProgressiveDeadline/) (`LethalOrg.ProgressiveDeadline`) | 2.0.0 | Its decompiled code; a player's log from the session where the deadline never came; the simulation. Not in game |
| [Lategame Upgrades](https://thunderstore.io/c/lethal-company/p/malco/Lategame_Upgrades/) (`com.malco.lethalcompany.moreshipupgrades`) | 3.14.3 | Its decompiled code; the simulation. Not in game |
| [Emergency Dice Updated](https://thunderstore.io/c/lethal-company/p/slayer6409/Emergency_Dice_Updated/) (`Theronguard.EmergencyDice`) | 1.14.2 | Its decompiled code; the simulation. Not in game |
| [AutoFlyToCompany](https://thunderstore.io/c/lethal-company/p/blink9803/AutoFlyToCompany/) (`Blink.AutoFlyToCompany`) | 1.0.1 | Its decompiled code (0.1.20). Not in game; the fix doesn't patch it, it only ends the loop it caused |
<!-- /part: quota -->

## Deadline
<!-- part: deadline -->
Her answers (queue 5cb part 2, 2026-12-05): "Patch it" (one deadline, the longer one) and "Turn one command off" (one way to buy
extra days). Found in a one-player run of the quota mods together ([log](test-logs/2026-12-05-MB-MHQuota-nofix)).

**The problem.**
- Three mods set the deadline when a new quota starts, and the last one by load order won.
  [Configurable Quota](https://thunderstore.io/c/lethal-company/p/seechela/Configurable_Quota/) 2.0.0 sets it in its prefix on
  `TimeOfDay.SetNewProfitQuota` (which replaces the game's method), and
  [ProgressiveDeadline](https://thunderstore.io/c/lethal-company/p/LethalOrg/ProgressiveDeadline/) 2.0.0 and
  [ExtraDaysToDeadline](https://thunderstore.io/c/lethal-company/p/Anubis/ExtraDaysToDeadline/) 2.2.2 set it again in their postfixes.
  ExtraDaysToDeadline's `ResetDeadline` means to leave the deadline alone when another deadline mod is installed, but its test is
  "not A or not B or ...", which is true unless all of them are installed, so it always set 3 days.
- In the run the days counter once said 3 while 4 days were left (ProgressiveDeadline sets the time left but not the counter), and
  Configurable Quota's 3 starting days became ProgressiveDeadline's 2.
- [Extend Deadline](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Extend_Deadline/) 1.0.4 (`extend deadline`) and
  ExtraDaysToDeadline (`buyday`) both sell extra days at the terminal, each with its own enemy spawn workaround for long deadlines.

**What this part does** (host only; each piece only when its mods are installed):
- **ExtraDaysToDeadline steps aside** when Configurable Quota or ProgressiveDeadline (or one of the mods its own check lists:
  DynamicDeadline, Brutal Company, Brutal Company Plus) is installed: its `SetNewProfitQuota` postfix is taken off the game's method.
  Its `buyday`, its ship reset when fired and its enemy spawn workaround stay.
- **Configurable Quota and ProgressiveDeadline: the longer deadline wins** (her rule: when in doubt, easier). At each new quota a
  prefix of ours notes `timesFulfilledQuota`, a postfix of ours that runs first notes the time left Configurable Quota chose, and a
  postfix that runs last keeps the longer of that and ProgressiveDeadline's. At the start of a run (no day spent, no quota met), after
  `StartOfRound.SetTimeAndPlanetToSavedSettings`, Configurable Quota's starting days (its own `GetDeadlineSelection` and
  `GetDeadlineBonus`) against ProgressiveDeadline's. Then the days counter is set from the time left
  (`TimeOfDay.UpdateProfitQuotaCurrentTime`), the time is sent to everyone (`SyncTimeClientRpc`, which ProgressiveDeadline follows for
  its buying rate), Configurable Quota's days sync is sent, and ProgressiveDeadline's saved `deadlineAmount` gets the same days, so a
  reload keeps them. Nothing happens when no new quota started (MoneyForKills keeping the quota, Configurable Quota's rollover hold).
- **One buy-days command:** with Extend Deadline and ExtraDaysToDeadline both installed, Extend Deadline's terminal parser and its
  enemy spawn workaround are taken off; ExtraDaysToDeadline's `buyday` stays. Why that one (her rule: what a player expects, else
  easier): it is cheaper (about half the current quota per day, against a flat 800), and the better known of the two (on
  2026-12-05: 292,577 downloads and a rating of 21, against 260,987 and 7). The log says so when the game starts.
- The Tweaks part no longer reports the `deadline-length` and `extra-deadline-days` clashes when this part handles them.
- Taken-off patches stay off until the next game start. Any error of ours leaves the deadline as the mods set it.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [Configurable Quota](https://thunderstore.io/c/lethal-company/p/seechela/Configurable_Quota/) | 2.0.0 | `com.seeya.configurablequota` | one-player game run 2026-12-05 with the other 13 quota mods and Blame Finder ([log](test-logs/2026-12-05-MB-MHQuota)): starting deadline 3 days (Configurable Quota) instead of 2; four new quotas kept the longer (3, 3, 3, 4 days) with the days counter matching; the patches taken off were gone from the game's methods; no errors except ExtraDaysToDeadline's own "Could not find save file" on a new save |
| [ProgressiveDeadline](https://thunderstore.io/c/lethal-company/p/LethalOrg/ProgressiveDeadline/) | 2.0.0 | `LethalOrg.ProgressiveDeadline` | one-player game run 2026-12-05 with the other 13 quota mods and Blame Finder ([log](test-logs/2026-12-05-MB-MHQuota)): starting deadline 3 days (Configurable Quota) instead of 2; four new quotas kept the longer (3, 3, 3, 4 days) with the days counter matching; the patches taken off were gone from the game's methods; no errors except ExtraDaysToDeadline's own "Could not find save file" on a new save |
| [ExtraDaysToDeadline](https://thunderstore.io/c/lethal-company/p/Anubis/ExtraDaysToDeadline/) | 2.2.2 | `ExtraDaysToDeadline` | one-player game run 2026-12-05 with the other 13 quota mods and Blame Finder ([log](test-logs/2026-12-05-MB-MHQuota)): starting deadline 3 days (Configurable Quota) instead of 2; four new quotas kept the longer (3, 3, 3, 4 days) with the days counter matching; the patches taken off were gone from the game's methods; no errors except ExtraDaysToDeadline's own "Could not find save file" on a new save |
| [Extend Deadline](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Extend_Deadline/) | 1.0.4 | `com.github.WhiteSpike.ExtendDeadline` | one-player game run 2026-12-05 with the other 13 quota mods and Blame Finder ([log](test-logs/2026-12-05-MB-MHQuota)): starting deadline 3 days (Configurable Quota) instead of 2; four new quotas kept the longer (3, 3, 3, 4 days) with the days counter matching; the patches taken off were gone from the game's methods; no errors except ExtraDaysToDeadline's own "Could not find save file" on a new save |

Setting **Deadline - General / Enabled**. Files: `src/ModpackHarmonizer/Deadline/`.
<!-- /part: deadline -->

## Kill money
<!-- part: killmoney -->
> **Deprecated (2026-12-05). Last change 0.1.20 (2026-12-07), untested; 0.1.21 only makes the part start (0.1.20's setting name stopped it).** MoneyForKills support gets no more releases or tests. 0.1.20 added one last pair of fixes, built only (they compile with no warnings) and never run in a game, so anyone who finds this can use or copy them: guests get the quota MoneyForKills carries over (before, only the host had it), and the last day no longer loops at the Company with AutoFlyToCompany. If they don't work for you, turn them off in the settings, or turn MoneyForKills' quota features off, or leave the mod out.

**The problem.** [MoneyForKills](https://thunderstore.io/c/lethal-company/p/Plotection/MoneyForKills/) 1.4.4 (Plotection, plugin `Jack.MoneyForKills`) pays its bounty in a postfix on
`EnemyAI.KillEnemy`, `MoneyPatch.KillEnemyPatch`, with no check at all. So it pays for **every** call of `KillEnemy`, not only deaths:

- **Daytime enemies leaving.** At dusk, Manticoils (`DoublewingAI`), Tulip Snakes (`FlowerSnakeEnemy`) and the roaming bees
  (`DocileLocustBeesAI`) fly off; v81's `EnemyAI.CheckTimeOfDayToLeave` sets
  `daytimeEnemyLeaving` and calls `DaytimeEnemyLeave`, and a few seconds later the owner calls `KillEnemyOnOwnerClient(overrideDestroy: true)`.
  That reaches `KillEnemy(destroy: true)` on the host, which only `Despawn()`s the enemy. MoneyForKills paid for each one. In a
  real friends session (2026-12-04) most of its "Enemy killed: ... Enemy bounty" log lines were these: Manticoil 32 times, Tulip
  Snake 12, Docile Locust Bees 6, each right after the game's `Kill enemy called on server, destroy true`.
- **Enemies removed by the game or other mods** the same way (`KillEnemyOnOwnerClient(true)` or `KillEnemy(true)`): a Kidnapper Fox
  with no weeds left, a Snare Flea that can't find the floor, mods that clean up or remove enemies, and corpse removers.
- **Calls that kill nothing:** `KillEnemy` on an enemy type that can't die returns at once, but the postfix still ran.
- **Twice for one enemy:** any second `KillEnemy` call on an enemy that's already dead (another mod's, or a corpse remover's
  `KillEnemy(true)`) paid again.
- A despawn runs `KillEnemy` on the host only, so those bounties went to the host's terminal only: the host's and guests'
  credits disagreed until the next sync.

**What this part does** (only with MoneyForKills installed, found by its plugin GUID; setting **Kill money - General / Enabled**, on by
default). The rule is her choice, "Any real death": a real death pays, whatever caused it (players, traps, landmines, turrets, other
monsters); a despawn doesn't; and each enemy pays once.
- A prefix on `EnemyAI.KillEnemy` at `Priority.First` (and `HarmonyBefore` MoneyForKills) notes the enemy's `isEnemyDead` and
  whether this call only despawns it (`destroy` and `enemyType.canBeDestroyed`, the case where v81's base method calls `Despawn()`
  and never sets `isEnemyDead`). A finalizer takes the note off. Subclass overrides (`HoarderBugAI.KillEnemy` etc.) call the base
  method, where both patches are; several (Hoarding Bug, Snare Flea, Bracken, Thumper...) call `base.KillEnemy()` without `destroy`,
  so for them even a `destroy` call is a real death.
- A prefix on MoneyForKills' `KillEnemyPatch` skips it, for that call only, unless (`KillMoney/Rule.cs`):
  - this enemy hasn't been paid for on this game yet, and it wasn't dead when the call started; and
  - `isEnemyDead` is now true (the game's death code ran: any cause), **or** it's a despawn that kills: inside
    `SandWormAI.OnCollideWithEnemy` (the Earth Leviathan eats it) or `KillLocalPlayer.OnTriggerEnter` with `destroyEnemies` (a kill
    trigger), or an enemy type with `destroyOnDeath` (its real deaths are despawns) that isn't a daytime enemy past its time to
    leave and wasn't removed by `KillEnemyOnOwnerClient(overrideDestroy: true)`.
  Small prefixes with finalizers on `KillEnemyOnOwnerClient`, `SandWormAI.OnCollideWithEnemy` and `KillLocalPlayer.OnTriggerEnter`
  mark the calls inside them; they change nothing.
- **Every player's game.** MoneyForKills adds the bounty to each game's own terminal (`groupCredits`, and with "Add To Quota",
  `quotaFulfilled`): a real death runs `KillEnemy` on every game (the owner's, then `KillEnemyClientRpc` on the rest, skipped
  where it's already dead), so each game adds it once and they agree; that's not a bug, and the part runs on every game with the
  same rule. A despawn runs only on the host, so when the part lets one pay (the Earth Leviathan, a kill trigger, `destroyOnDeath`),
  the host then sends its credits to everyone with the game's own `Terminal.SyncGroupCreditsClientRpc(groupCredits, -1)` (as the
  game does after a purchase). MoneyForKills' "Add To Quota" for those few is still added on the host only (off in its default
  settings; the game has no small sync for `quotaFulfilled`).
- Nothing else changes: the bounty amounts, MoneyForKills' notifications and its player-death payment are its own. Any error of
  ours lets MoneyForKills pay as before. The [Kill enemies](#kill-enemies) part's "Which kills pay" still works on top of it.
- Its patch on MoneyForKills' method is added before its patch on `KillEnemy` (the quota part's inlining lesson).
Files: `src/ModpackHarmonizer/KillMoney/`.

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [MoneyForKills](https://thunderstore.io/c/lethal-company/p/Plotection/MoneyForKills/) (`Jack.MoneyForKills`) | 1.4.4 | Its decompiled code (the DLL in the friends pack is the same file as Thunderstore's 1.4.4, SHA-256 checked); a player's log from the friends session; the simulation (see [Testing](#kill-money-2026-12-04-simulation-only-not-in-game)). Not in game |
<!-- /part: killmoney -->

## Surfaced clownfish
<!-- part: clownfish -->
**The problem.** [Surfaced](https://thunderstore.io/c/lethal-company/p/SurfacedTeam/Surfaced/) 1.7.1's clownfish (`NemoAI`) gives a
player effects with coroutines (`DoIncreaseMovementSpeed`, `DoIncreaseJumpHeight`, `DoIncreaseReach`, `DoMassiveSpeedIncrease`,
`DoDecreaseJumpHeight`, `DoSensitivityDecrease`, `DoStopMoving`, and `DoFishDeathBoost` when it dies): each adds to the player's
`movementSpeed`, `jumpForce` or `grabDistance` (or locks look/move input), waits, then takes it back. If the fish is destroyed while
one runs (EverythingCanDieAlternative despawns a dead Nemo; the round ending), the coroutine never finishes. Its `NemoAI.OnDisable`
is meant to undo them, but it changes its own lists inside a `foreach`, so it throws `InvalidOperationException` after the first
undo and the rest stay; and the death boost (+10 speed, +8 jump for 30 s) isn't in those lists at all. In a friends session a
player kept the speed for the rest of the night.

**What this part does** (only with Surfaced, plugin `Surfaced`; setting **Surfaced clownfish - General / Enabled**, on by default):
- On each of those coroutines' `MoveNext`, a prefix (first step) notes the player's values and a postfix records exactly what the
  effect changed, until the coroutine ends.
- A prefix replaces `NemoAI.OnDisable`: for each effect of that fish still running it stops the coroutine and takes back exactly
  what it added (and unlocks input), then clears the fish's own lists as its `OnDisable` meant to. If that goes wrong, the original runs.
- A postfix on `StartOfRound.ReviveDeadPlayers` (ship leaving or in orbit) takes back anything still recorded.
Files: `src/ModpackHarmonizer/Clownfish/`.

| Mod | Version | How it was checked |
|---|---|---|
| [Surfaced](https://thunderstore.io/c/lethal-company/p/SurfacedTeam/Surfaced/) | 1.7.1 | Its code; one-player automated game run 2026-12-05 ([log](test-logs/2026-12-05-MB-MHMid)): with the part off, speed/jump stayed after the fish was destroyed (as in the friends session); with it on, they went back to the start values, and the reach boost was taken back at the end of the round. No two-player test |
<!-- /part: clownfish -->

## Moon page
<!-- part: moonpage -->
**The problem.** [Brutal Company Minus](https://thunderstore.io/c/lethal-company/p/DrinkableWater/Brutal_Company_Minus/) 0.13.22
prints its weather multipliers next to each moon on the terminal's `moons` page as `(x1.20, x0.90)`, explained only by
`Format: (xScrapValue, xScrapAmount)`. Her ask: "Keep them, but use our modpack harmonizer to add a single line to the top of the moon page explaining them".

**What this part does** (only with Brutal Company Minus, plugin `Drinkable.BrutalCompanyMinus`, and its "Enable terminal text?" and
weather multipliers on; setting **Moon page - General / Enabled**): a postfix (`Priority.Last`) on `Terminal.TextPostProcess` puts
one line above the moons page's header and takes out Brutal Company Minus' `Format:` line:
`(xA, xB) by a moon: its weather today makes scrap worth A times as much, and B times as many pieces.`
It works with LethalLevelLoader's moons page (Brutal Company Minus then uses its `ModifyTextNonVanilla`); TerminalConflictFix only
hooks the terminal's word parsing, so it doesn't meet this. Files: `src/ModpackHarmonizer/MoonPage/`.

| Mod | Version | How it was checked |
|---|---|---|
| [Brutal Company Minus](https://thunderstore.io/c/lethal-company/p/DrinkableWater/Brutal_Company_Minus/) | 0.13.22 | Its code (and LethalLevelLoader's, TerminalConflictFix's). The 2026-12-05 game run ([log](test-logs/2026-12-05-MB-MHMid)) found the part turned itself off: Brutal Company Minus binds its two settings after its Awake, so they were still null at our start-up; now read when the page is drawn. Rerun 2026-12-05 ([log](test-logs/2026-12-05-MB-MHMid)): the line is on the moons page |
<!-- /part: moonpage -->

## Moon filter
<!-- part: moonfilter -->
**The problem** (queue 5eb, her words 2026-12-05: "we need a way to list all the moons with no weather on the terminal", then
"filter weather does not appear to work"). [LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/)
1.7.13 adds the terminal verb `filter` with `weather` (only moons with no weather), `price` (only moons the crew can afford), `none`
and its content tags (`TerminalManager.CreateMoonsFilterTerminalAssets`); the choice goes into `Settings.levelPreviewFilterType`, and
`FilterMoonsCataloguePage` hides moons whose `currentWeather` isn't `None`, or whose `RouteNode.itemCost` is more than
`Terminal.groupCredits`. [DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/) 0.9.27 registers its own `filter`
command (`DawnCommands.CreateFilterCommand`, keyword `filter`, handler `DawnCommands.FilterCommand(string)`): it filters the moons
list by content tag (adding a `TagFilterStep` to `MoonRegistrationHandler.MoonGroupAlgorithm.FilterSteps` for every tag starting with
the word), and `filter none` / `filter reset` clear it. DawnLib's keyword wins (the log says "DawnTryResolveKeyword has only one
matching keyword [filter]"), so `filter weather` looked for a tag called weather and answered "Please enter a valid tag". DawnLib also
draws the moons page itself (its `DynamicMoonCatalogue` hook on `Terminal.TextPostProcess`, from `MainGroupAlgorithm.Group`), so
LethalLevelLoader's filter couldn't show there even if its word got through.

**What this part does** (setting **Moon filter - General / Enabled**, on by default; only when both are installed). Everything is found
by name; neither mod is referenced.
- A prefix on DawnLib's `DawnCommands.FilterCommand` takes `weather` and `price` (the whole word, any case) and answers "Filtering
  for moons with no weather" / "Filtering for moons you can afford"; every other word goes to DawnLib as before.
- A transpiler on `MainGroupAlgorithm.Group` puts one call at its start that drops, from DawnLib's own moon list
  (`MoonRegistrationHandler.MoonGroupAlgorithm` only), the moons LethalLevelLoader's rule would hide: weather not `None`, or
  `RouteNode.itemCost` above the crew's credits. So the moons page shows the filtered list.
- LethalLevelLoader's own `Settings.levelPreviewFilterType` is set too (the last one chosen; `None` on reset), so its page filters the
  same way when it is the one drawn (DawnLib's Vanilla Compatibility setting on). If that setting isn't found, only DawnLib's page is
  filtered (logged).
- A postfix clears both on `filter none` / `filter reset`, and adds the two words to DawnLib's "Please enter a valid tag" answer.

Like DawnLib's tag filters, `weather` and `price` add up (both = no weather and affordable) until `filter none`. They are read when the
page is drawn, so the list follows the day's weather and the credits. Each player's terminal has its own filter (as in both mods);
nothing is sent. Not changed: with LethalConstellations installed, it draws the moons page itself, and neither filter shows there.
No new filter: both words are LethalLevelLoader's own, with its rules. Files: `src/ModpackHarmonizer/MoonFilter/`.

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/) (`com.github.teamxiaolan.dawnlib`) | 0.9.27 | Its decompiled `DawnCommands`, `MainGroupAlgorithm`, `MoonRegistrationHandler`, `DawnMoonInfo`. Automated one-player game runs ([2026-12-05-B solo runs](test-logs/2026-12-05-B-TESTING.md)): with the part off, `filter weather` got DawnLib's "valid tag" error and the moons page didn't change; with it on, 12 -> 10 moons (none with weather), `filter none` back to 12; in the whole friends pack 19 -> 9 |
| [LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/) (`imabatby.lethallevelloader`) | 1.7.13 | Its decompiled `TerminalManager` (filter words and rules) and `Settings`. Run in the same automated games ([2026-12-05-B solo runs](test-logs/2026-12-05-B-TESTING.md)): `filter weather`, then `moons`: only moons with no weather; `filter none`: all again |
<!-- /part: moonfilter -->

## Enemies off the navmesh
<!-- part: offmesh -->
**The problem.** v81's `EnemyAI.DoAIInterval` logs `Agent '…' #…: Agent not on nav mesh when trying to set destination` when an
enemy tries to walk while its `NavMeshAgent` isn't on the navmesh, and the enemy stands still. In a friends session one Surfaced
Horse on 1983 Pizzeria logged it 2,280 times. A modded moon whose navmesh doesn't reach where enemies are placed, a push, or a mod
that spawns an enemy at a player's feet can all cause it. Her choice: "All enemies, all moons".

**What this part does** (setting **Enemies off the navmesh - General / Enabled**): a prefix on `EnemyAI.DoAIInterval` (on the game
that controls the enemy) checks exactly the condition the game logs: walking towards a destination, agent enabled, not on the
navmesh. For an enemy that's fine that's two flags and one property per AI tick. On the second tick in a row, it looks for the
nearest navmesh within 10 m (`NavMesh.SamplePosition`, the agent's own area mask) and puts the agent there (`NavMeshAgent.Warp`),
logging one warning per enemy. If there's none, it logs that once and leaves the enemy. Enemies whose agent is off (flying,
burrowing, carried) or that aren't walking anywhere are never touched. Files: `src/ModpackHarmonizer/OffMesh/`.

**Path requests (0.1.16, queue 5fq).** `EnemyAI.SetDestinationToPosition(position, checkForPath: true)` asks the agent for a path
(`NavMeshAgent.CalculatePath`). When the agent is turned off or not on the navmesh, Unity logs `"CalculatePolygonPath" can only be
called on an active agent that has been placed on a NavMesh.` and the call returns false. [SCP-939](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP939/) 1.0.4
(`SCP939.Scripts.SCP939EnemyAI.SetDestinationClientRpc`) sends its destination to every player and each game makes that call; in a
guest's log of 2026-12-06 Blame Finder named it for ~360 of those errors (first on 164 Dreck). A prefix (first) on
`SetDestinationToPosition` answers false at once, changing nothing, when `checkForPath` is true and the agent is missing, turned off
or off the navmesh: the same answer without the error. Once the agent is back on the navmesh (the AI-tick prefix above), requests
go through as before. Calls without `checkForPath` ask no path and are left alone. Logged once per enemy type. Runs on every game.
Checked (2026-12-06, [one player](test-logs/2026-12-06-0116-solo3), [two copies over LAN](test-logs/2026-12-06-0116-lan), [LAN with the parts off](test-logs/2026-12-06-0116-lan-off)): a Hoarding bug
with its agent turned off asked for a path: on, false and 0 errors; off, false and 1 error. SCP-939 ran 25 s near the ship: the
guest's game logged the error 31 times with the part off and 0 times with it on (the host 0 both times).

Checked: loads and patches in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)); not yet seen putting an enemy back
<!-- /part: offmesh -->

## Older moons' dropship
<!-- part: moondropship -->
**The problem.** Every moon scene has its own copy of the item dropship (`ItemDropship`). The Company Cruiser update (v55) gave
the dropship two new fields, `ropes` (`LineRenderer[]`) and `ropeDestinations` (`Transform[]`), for the cables that hold the
Cruiser. Moons saved before that update have neither, so on v81 both are null. v81's `ItemDropship.Update` starts with
`if (ropes[0].gameObject.activeInHierarchy)` on **every** game, before its host check, so it throws a `NullReferenceException`
every frame for the whole time you're on the moon. Logging an exception with its stack every frame is the lag. And because it
throws first, the rest of `Update` (the host's delivery timer) never runs: items bought there never arrive (read from the code). In a friends session
(2026-12-05) that was 22,007 and 18,713 errors on [Outpost 31](https://thunderstore.io/c/lethal-company/p/LethalMatt/Outpost_31/)
(two landings) and 10,233 on [Crest](https://thunderstore.io/c/lethal-company/p/Guodan/Crest/); none on vanilla moons or on newer
modded ones. No mod is in the stack: the game's own code reads the moon's incomplete dropship. Reading both moons' scene files
(UnityPy) shows their `ItemDropship` has `shipAnimator`, `itemSpawnPositions` and `triggerScript`, and no `ropes`,
`ropeDestinations` or `deliverVehiclePoint`.

**What this part does** (setting **Older moons dropship - General / Enabled**, on by default; any moon): a postfix on
`ItemDropship.Start` (every game, once per landing). If the dropship's `ropes` is null or empty, or has a missing entry, it gets
one stand-in: a `LineRenderer` on a new child object that is inactive. The game's rope code then sees
`ropes[0].gameObject.activeInHierarchy == false` and skips it, as it does on a vanilla moon whose ropes are hidden, and the rest of
`Update` runs again. A missing rope destination gets the dropship's own transform (only read for an active rope). A dropship whose
ropes are there is never touched. Nothing is shown and nothing new is added: the stand-in is never active. It logs one line per
fixed dropship. Files: `src/ModpackHarmonizer/MoonDropship/`.

**Not fixed:** the Company Cruiser on such a moon. These dropships also have no `deliverVehiclePoint` and no Cruiser animation,
so a Cruiser ordered there would still go wrong; that would need the moon itself updated.

**Supported mods** (any moon with the problem; these are the two seen)

| Mod | Version | How it was checked |
|---|---|---|
| [Outpost 31](https://thunderstore.io/c/lethal-company/p/LethalMatt/Outpost_31/) | 2.0.0 | Its scene file read (`outpost31_scene.lethalbundle`); the friends session's log (no mod in the stack); the game's decompiled `ItemDropship`. Automated one-player game runs ([2026-12-05-B solo runs](test-logs/2026-12-05-B-TESTING.md)): with the part off, 10,830 (Outpost 31) and 9,559 (Crest) `ItemDropship.Update` errors and an order never delivered; with it on, 0 errors and the order delivered after 28 s, on both moons and in the whole friends pack. |
| [Crest](https://thunderstore.io/c/lethal-company/p/Guodan/Crest/) | 1.1.2 | Its scene file read (`crestscene.lethalbundle`); the same log and code. Run in the same automated games ([2026-12-05-B solo runs](test-logs/2026-12-05-B-TESTING.md)) |
<!-- /part: moondropship -->

## Join and leave handlers
<!-- part: joinhandlers -->
**The problem.** Mods (and the game) learn that a player joined or left by subscribing to Netcode's
`NetworkManager.OnClientConnectedCallback` and `OnClientDisconnectCallback`. v81's Netcode raises each one in
`NetworkConnectionManager.InvokeOnClientConnectedCallback` / `InvokeOnClientDisconnectCallback` as one multicast delegate inside one
`try`/`catch`: the first handler that throws is logged, and **every handler after it is skipped**. One of those handlers is the
game's own, `GameNetworkManager.Singleton_OnClientConnectedCallback` (it calls `StartOfRound.OnClientConnect`, which gives the joining
player their body). In live play (2026-12-05), [Mystery Button](https://thunderstore.io/c/lethal-company/p/Tubbbe/Mystery_Button/)
1.2.2's `MysteryButtonAI` subscribed on the host in `OnNetworkSpawn` and only unsubscribed in its first-join code, never in
`OnNetworkDespawn`. A button gone before anyone joined left a dead handler that threw a `NullReferenceException`
(`InitNetworkVariables`) on every later join. Netcode's manager outlives quit-to-menu, so after the host quit and hosted again, the
game re-subscribed its own handler **after** the dead one: the joiner got a black screen with the HUD, could talk, couldn't move
(the host's log had no `Client connected callback in gamenetworkmanager` for clients 2 and 3). Any mod with the same mistake does the same.

**What this part does** (setting **Join and leave handlers - General / Enabled**, on by default; any mod): a transpiler on those two
Netcode methods swaps the one `Invoke` call for a call that runs each handler on its own, in its own `try`/`catch`:
- the game's handlers first (Assembly-CSharp, Assembly-CSharp-firstpass and Netcode itself), then every other handler in the order
  it subscribed. That's the order of a fresh host, where the game subscribes as it starts hosting, before any mod's object spawns;
- a handler whose object is a destroyed Unity object is taken off the event and not called, with one error line naming its type,
  method and DLL (and an `at` line, so Blame Finder blames that mod);
- any other handler that throws is logged as an error with its type, DLL and the full exception, and the next handler still runs.

The rest of both methods (Netcode's `OnConnectionEvent`) is unchanged. Nothing changes while no handler throws, apart from the game's
handlers going first. Nothing is hidden: every failing handler is still in the log. Files: `src/ModpackHarmonizer/JoinHandlers/`.

**Not fixed:** the mod's own bug (Mystery Button never unsubscribing on despawn; this part only takes the dead handler off).
Other Netcode events raised the same way (`OnConnectionEvent`, `OnTransportFailure`, `OnServerStarted`,
`OnClientStarted`, `OnServerStopped`, `OnClientStopped`) are left as they are: the game doesn't subscribe to any of them, and no
mod's broken handler has been seen there.

**Supported mods** (any mod; this is the one seen)

| Mod | Version | How it was checked |
|---|---|---|
| [Mystery Button](https://thunderstore.io/c/lethal-company/p/Tubbbe/Mystery_Button/) | 1.2.2 | Its decompiled `MysteryButtonAI`; the host's and the joiner's logs from the 2026-12-05 session; Netcode's decompiled `NetworkConnectionManager` (IL of both methods). Automated two-copy LAN runs, 2026-12-06 ([log](test-logs/2026-12-06-LAN-TESTING.md)): a Mystery Button spawned and despawned, the host quit to the menu and hosted again. On: the dead handler was taken off when the host started (one error line naming it) and the client got its player and moved. Off: the game's join handler never ran and the client never got a player |
<!-- /part: joinhandlers -->

## Terminal after a leaver
<!-- part: leaver -->
**The problem** (a v81 game bug; no mod needed). The terminal is an `InteractTrigger` with `stopAnimationManually` set. When a player
starts using it (`InteractTrigger.specialInteractAnimation`), their game sends `UpdateUsedByPlayerServerRpc`, and on every game
`UpdateUsedByPlayerClientRpc` sets the trigger's `isPlayingSpecialAnimation = true` and that player's `currentTriggerInAnimationWith`
to the trigger. While `isPlayingSpecialAnimation` is true, `InteractTrigger.Interact` refuses everyone. Only the user's own game frees
it: `StopSpecialAnimation` sends `StopUsingServerRpc`, and `StopUsingClientRpc` clears it on the other games. The terminal also turns
its `placeableObject.inUse` and `terminalLight` on through `Terminal.SetTerminalInUseClientRpc`. When that player leaves, or their game
freezes and drops out, nothing is sent: `StartOfRound.OnPlayerDC` (which runs on every game for a leaver) drops their items and
moves their body away, but never touches the trigger. So the terminal stays busy for everyone until the lobby is hosted again. In
live play (2026-12-05) a friend froze and dropped out at the terminal, and nobody could type at it afterwards.

**What this part does** (setting **Terminal after a leaver - General / Enabled**, on by default): a prefix and postfix on
`StartOfRound.OnPlayerDC`, on every game. The prefix checks the same things as `OnPlayerDC`'s early returns (the player is still in
`ClientPlayerList`, it isn't this game's own player leaving, no shutdown), so it only acts when the game really handles a leaver. The
postfix takes the leaver's `currentTriggerInAnimationWith` (or the terminal's trigger, if its `lockedPlayer` is the leaver) and does
what the game's `StopUsingClientRpc` does for a player who steps off: `inVehicleAnimation` off, `lockedPlayer` and
`playerScriptInSpecialAnimation` cleared when they are the leaver, then the game's own `SetInteractTriggerNotInAnimation(leaver)`
(`isPlayingSpecialAnimation` off, `currentTriggerInAnimationWith` cleared). If it was the terminal and this game's player isn't using it,
`Terminal.SetTerminalNoLongerInUse()` turns `placeableObject.inUse` and the terminal light off. A trigger held by someone else is
never touched. It logs one line per freed trigger. Files: `src/ModpackHarmonizer/Leaver/`.

**Other triggers a leaver can hold** (checked in the v81 code, 2026-12-05):
- **Any other `stopAnimationManually` trigger** (Cruiser seats and the like) is freed the same way, since the fix follows the leaver's
  `currentTriggerInAnimationWith`. Triggers without `stopAnimationManually` free themselves on other games after their animation time
  (`isSpecialAnimationPlayingTimer`), so they never stay stuck.
- **Ladders** are not shared: `ladderClimbAnimation` and `usingLadder` only run on the climber's own game and send nothing, so a leaver
  can't lock a ladder for anyone else.
- **Ship lever** (`StartMatchLever`): its trigger is a hold interaction, with no per-player lock to clear. If it ever holds a leaver in a
  special animation, the fix above covers it.
- **Not fixed: the Cruiser's own seat state.** `VehicleController` keeps `currentDriver` / `currentPassenger` (and turns
  `passengerSeatTrigger.interactable` off on other games) until the player gets out; a leaver never does. That is the Cruiser's own
  code, not the trigger, so a seat a leaver sat in may still look taken. Not seen in play yet.

**Supported:** the game itself (v81). Checked: the game's decompiled `InteractTrigger`, `Terminal`, `StartOfRound` and
`VehicleController`. Automated two-copy LAN runs, 2026-12-06 ([log](test-logs/2026-12-06-LAN-TESTING.md)): the client opened the terminal and its game was
closed. On: "Player #1 left while using the terminal; freed it on this game", and the host opened the terminal and typed `help`. Off:
the trigger stayed busy and the light on, and the host could not open it. Not played by people yet; Cruiser seats not tried.
<!-- /part: leaver -->

## Outside spawn hold
<!-- part: outsidehold -->
**The problem.** In vanilla, dangerous monsters don't arrive outside in the morning: the game's hourly outside spawning
(`RoundManager.SpawnEnemiesOutside` → `SpawnRandomOutsideEnemy`) weighs each outside monster by its `probabilityCurve` and the moon's
`outsideEnemySpawnChanceThroughDay`, both low early in the day. Modded monsters and modded spawners don't always follow that: on
2026-12-04 ProjectSCP's Wendigo (SCP-323-1) and Flesh Beast (SCP-427-1) from HeavyItemSCPs 2.0.0 appeared outside in the morning.
Her words: "this is us restoring vanilla behavior: dangerous mobs don't spawn outside before a certain hour"; "it should apply
univerally ... by default they don't / cant't spawn in until the vanilla time"; and "dangerous" means "it actively pursues the
player in some way AND can deal direct damage to the player".

**Which hour.** v81's `RoundManager.Update` runs a spawn batch when `TimeOfDay.hour` passes `currentHour`, which then goes up by
`hourTimeBetweenEnemySpawnBatches` (2): batches at 7:00, 9:00, 11:00 and so on (18 in-game hours of 60 s from 6:00).
`SpawnEnemiesOutside` spawns `Clamp(Random((int)(c + d - 3), (int)(c + 3)), minOutsideEnemiesToSpawn, 20)` monsters, where `c` is the
moon's `outsideEnemySpawnChanceThroughDay` at `currentHour / 18`, so a monster can come only once `c` is at least -1. On the vanilla
moons' curves (read in the game on 2026-12-04) that's first at 11:00 on Artifice; 13:00 on Assurance, Rend, Offense, Titan, Liquidation
and Embrion; 15:00 on Vow, March, Adamance and Dine; 19:00 on Experimentation. So the default is **11:00**, the earliest any vanilla moon
allows. In an **eclipse** (`EclipseWeather` sets `minOutsideEnemiesToSpawn`) vanilla brings outside monsters from the 7:00 batch, so
there's no hold then.

**Off by default since 0.1.28.** Her words 2026-12-12: "either no or let my mods decide"; "the automatically downloaded behavior of mod
pack harmonizer, should have let my mods decided checked ... otherwise that would be mod pack harmonizer doing a new thing without
saying so". The setting **Allow outside monsters before the hour** is "Let my mods decide" (default: no patches, monsters come
outside whenever their mods bring them, Extermination Crew included) or "No" (everything below). The old `Enabled` key is ignored.

**What this part does** with "No" (on the host; settings in **Outside spawn hold - General**: `Allow outside monsters before the hour`, `Hold until hour`
(default 11), `Also hold` and `Never hold` (comma-separated monster names that override the list below; these three count at once)).
**Only outside monsters are held:** ones the game or their mod marks as outside or daytime monsters (`isOutsideEnemy`,
`isDaytimeEnemy`), or that can spawn from some moon's outside or daytime list (in it with a weight above 0: moons' lists also hold
monsters at weight 0, such as SCP-4666 in every outside list). Inside monsters (Coil-head, Nutcracker, Hygrodere, the Observer ...)
are never touched, wherever a mod puts them. The log line for a held monster says why it counted as an outside one:
- **Vanilla's hourly outside spawning**, which every content mod feeds (DawnLib, LethalLib, LethalLevelLoader moons): before the hour,
  a prefix on `RoundManager.SpawnRandomOutsideEnemy` sets `spawningDisabled` on the dangerous monsters in the moon's outside list (the
  way the game itself skips a monster), and a finalizer sets it back. The game then picks among the rest, or spawns nothing.
- **Any other way a mod brings a monster in:** a postfix on `EnemyAI.Start`. Before the hour, a dangerous monster that appears
  outside (above y = -80, the game's own outside test) is despawned on the next frame (the game's own `OnDestroy` then takes it off
  the enemy list and gives its spawn power back). Whether it's an outside, dangerous monster is decided on that next frame, not in the
  postfix: DawnLib's own hook on `EnemyAI.Start` (`EnsureCorrectEnemyVariables`) marks the monster's type as an outside one for as long
  as `Start` runs whenever it stands nearer an outside AI node, and sets the mark back afterwards; read during `Start`, that borrowed
  mark held the Observer (an inside monster a test plugin had spawned outside) in the 2026-12-05 rerun. Not held: monsters placed in the moon's scene, monsters that appear within 10 m of a
  player or a body (a die roll, a mask taking a body over: something a player set off), and anything on the Company moon or in orbit.

**Which outside monsters count as dangerous** (Claude's reading of each one's code; an outside monster not listed is held unless the game marks it a daytime creature):

| Monster (name in the game) | Held? | Why |
|---|---|---|
| ForestGiant | yes | Forest Keeper: chases players it sees, grabs and eats them |
| MouthDog | yes | Eyeless Dog: hunts by sound, kills with a bite |
| RadMech | yes | Old Bird: hunts players, shoots, grabs and burns them |
| Earth Leviathan | yes | goes for the player it targets underground and kills them when it surfaces |
| Bush Wolf | yes | Kidnapper Fox: stalks a player, drags them off and bites them |
| Feiopar | yes | stalks players and attacks them |
| Baboon hawk | yes | groups go after players and hit them |
| Manticoil | no | passive bird, flies off |
| Docile Locust Bees | no | harmless swarm, scatters |
| Red Locust Bees | no | only defends its hive; chases only whoever takes it |
| GiantKiwi | yes | Giant Sapsucker: charges players near its nest and pecks them |
| Hoarding bug | yes | chases a player who takes its loot and bites them (held only where a moon lists it outside; decided 2026-12-05) |
| Puffer | no | Spore Lizard: bites only when cornered, doesn't go after players |
| Tulip Snake | no | carries players off; no direct damage (only a fall can hurt) |
| Cadaver Growths | no | a plant: doesn't move after players |
| SCP-323-1 | yes | ProjectSCP Wendigo: hunts players and attacks them |
| SCP-427-1 | yes | ProjectSCP Flesh Beast: chases players and attacks them |
| Nemo | no | Surfaced clownfish: gives effects, doesn't hurt |
| Horse | no | Surfaced horse: wanders, a mount |
| Duck | no | a companion |
| VileVendingMachine | no | stands still |

Files: `src/ModpackHarmonizer/OutsideHold/` (`Danger.cs` has the list). Checked: the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)) held dangerous monsters as meant, but also inside monsters a test plugin put outside; fixed 2026-12-05 (only outside monsters, eclipse, the 11:00 hour), not run in the game again yet
<!-- /part: outsidehold -->

## Death fines
<!-- part: insurance -->
**The problem.** v81's `HUDManager.ApplyPenalty` starts with `float num = 0.2f` (the fine for each dead player, 20% of the credits;
a recovered body pays `num / 2.5`). Two mods change that same `0.2f` with a transpiler:
- [CustomDeathPenalty](https://thunderstore.io/c/lethal-company/p/SillySquad/CustomDeathPenalty/) 1.9.5 (SillySquad, plugin `impulse.CustomDeathPenalty`): `ChangeFineAmount` replaces the `ldc.r4 0.2`
  with a call to its `GetCurrentFineAmount` (and the `2.5` with `GetCurrentInsuranceReduction`).
- [Lategame Upgrades](https://thunderstore.io/c/lethal-company/p/malco/Lategame_Upgrades/) 3.14.3 (malco): `HudManagerPatcher.ApplyPenaltyTranspiler` looks for that `ldc.r4 0.2` and adds a call to
  `LifeInsurance.ReduceCreditCostPercentage` after it (the Life Insurance upgrade).

Which runs first depends on the load order. With CustomDeathPenalty first, Lategame Upgrades finds no `0.2` (it logs "Couldn't find
the multiplier used to decrease the amount of Company Credits") and **Life Insurance does nothing**. The Tweaks part used to report
this as a clash it couldn't fix.

**What this part does** (only when both are installed; decided 2026-12-05): CustomDeathPenalty's fine counts until Life Insurance is
bought; then Life Insurance is applied on top of it, in the most generous way. A transpiler on `HUDManager.ApplyPenalty` at
`Priority.Last` (after both, in either order) takes out Lategame Upgrades' call if it's there and puts ours after CustomDeathPenalty's
call (or after the game's `0.2` if CustomDeathPenalty's transpiler didn't find it). Ours reads Life Insurance's cut from Lategame
Upgrades' own `LifeInsurance.CalculateDecreaseMultiplier` (0 until it's bought, or when it's off) and returns:
- no Life Insurance: CustomDeathPenalty's fine, unchanged;
- with it, the **lower** of the two ways it can stack (our reading of "most generous"): the fine cut by Life Insurance's percentage
  (fine x (1 - cut), Lategame Upgrades' own rule), or the fine minus the saving Life Insurance gives in the vanilla game (fine - 20% x
  cut). Never below 0.

Recovered bodies still pay CustomDeathPenalty's share of that fine, and the end-of-day text shows the fine used, as before. Nothing
is sent: `ApplyPenalty` runs on every player's game with the same synced settings (CSync) and upgrade level (Lategame Upgrades'
own sync). If ours goes wrong, CustomDeathPenalty's fine is used as it is. With this part on, the Tweaks part no longer reports the
`life-insurance` clash. Files: `src/ModpackHarmonizer/Insurance/` (`Rule.cs` has the rule).

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [CustomDeathPenalty](https://thunderstore.io/c/lethal-company/p/SillySquad/CustomDeathPenalty/) (`impulse.CustomDeathPenalty`) | 1.9.5 | Its decompiled code; the simulation below; one-player automated game run 2026-12-05 ([log](test-logs/2026-12-05-MB-MHMid)) with CustomDeathPenalty at a 10% fine: on 1000 credits with 2 dead (1 recovered), 860 left without Life Insurance, 930 at a 25% cut, 1000 at 50% and 100% (Life Insurance's level faked by a test plugin; buying it wasn't played); no Lategame Upgrades error |
| [Lategame Upgrades](https://thunderstore.io/c/lethal-company/p/malco/Lategame_Upgrades/) (`com.malco.lethalcompany.moreshipupgrades`) | 3.14.3 | Its decompiled code; the simulation below; one-player automated game run 2026-12-05 ([log](test-logs/2026-12-05-MB-MHMid)) with CustomDeathPenalty at a 10% fine: on 1000 credits with 2 dead (1 recovered), 860 left without Life Insurance, 930 at a 25% cut, 1000 at 50% and 100% (Life Insurance's level faked by a test plugin; buying it wasn't played); no Lategame Upgrades error |

Simulation: `dotnet run -c Release --project tools/insurance/sim` compiles the part's real `Safety.cs` and `Rule.cs` with HarmonyX,
v81's `ApplyPenalty` body and both mods' transpiler logic, and checks the credits left in both load orders (18 cases, 2026-12-05:
all pass; without the part it reproduces Life Insurance doing nothing when CustomDeathPenalty goes first). In the game run the
mods loaded Lategame Upgrades first, so its call was there and was replaced.
<!-- /part: insurance -->

## Fines window
<!-- part: fineswindow -->
**The problem** (queue 5eh, her ask 2026-12-05: "if we have turned off fines for not recovering dead bodies / for dying, can you just
hide that window entirely?"). In v81, `StartOfRound.EndOfGame` (on every game) does, when anyone died and it isn't a challenge file:
`endgameStatsAnimator.SetTrigger("displayPenalty")`, then `HUDManager.ApplyPenalty(playersDead, bodiesInsured)`, then waits 4 seconds.
The trigger brings up the penalty window; `ApplyPenalty` takes the fine from the terminal's `groupCredits` and writes the window's
"casualties" and "DUE: $..." text. [CustomDeathPenalty](https://thunderstore.io/c/lethal-company/p/SillySquad/CustomDeathPenalty/)
1.9.5 can set its fines to 0 (transpiler on `ApplyPenalty`) and its quota raise for bodies left behind to 0 (`StartOfRound.ShipHasLeft`
postfix), but the window still came up after every death, saying "DUE: $0".

**What this part does** (setting **Fines window - General / Enabled**, on by default; only with CustomDeathPenalty installed): a
prefix on `StartOfRound.ShipHasLeft` (first, before CustomDeathPenalty's quota raise) notes the quota; a prefix on
`HUDManager.ApplyPenalty` (first) notes the credits, and a postfix (last, after CustomDeathPenalty's and the [Death fines](#death-fines)
part's changes) compares. If **no credits were taken and the quota is what it was when the ship left**, it calls
`endgameStatsAnimator.ResetTrigger("displayPenalty")`. The trigger was set in the same coroutine step, before the Animator could use
it, so the window never comes up: the same as the game's own path for a day with no deaths. Whenever any credits are taken or the
quota goes up, the window shows as before, with CustomDeathPenalty's quota line. The fine and the quota are worked out exactly as
before (nothing in `ApplyPenalty` or CustomDeathPenalty changes), and the 4-second wait stays, so every game keeps the same timing.
Nothing is sent: `ApplyPenalty` and `ShipHasLeft` run on every game (the host and each guest), and each game only decides whether to
show its own window. If `ApplyPenalty` throws, the postfix doesn't run and the window shows. Files: `src/ModpackHarmonizer/FinesWindow/`.

**Which zero fines it hides** (Claude's reading of her ask, by: claude, reviewed: no): the check is on what was actually taken, so the
window is also skipped when Life Insurance covers the whole fine, when CustomDeathPenalty's Gordion fine (0 by default) applies, or
when the crew's credits are too low for the game to take anything (it never takes them below $60). **Without CustomDeathPenalty the part
does nothing:** in the vanilla game a death always costs 20% (8% for a recovered body), so the window only says "DUE: $0" when the
crew has almost no credits, and that is the game's own window, left alone.

**Supported mods**

| Mod | Version | How it was checked |
|---|---|---|
| [CustomDeathPenalty](https://thunderstore.io/c/lethal-company/p/SillySquad/CustomDeathPenalty/) (`impulse.CustomDeathPenalty`) | 1.9.5 | Its decompiled code and v81's decompiled `StartOfRound.EndOfGame`, `ShipHasLeft` and `HUDManager.ApplyPenalty`. Automated one-player game runs ([2026-12-05-B solo runs](test-logs/2026-12-05-B-TESTING.md)): with the part off and fines at 0, the window came up saying "DUE: $0"; with it on and fines at 0, no window; with a 10% fine and 1,000 credits, the window came up with "DUE: $40"; with a 10% fine and 60 credits (nothing taken), no window |
<!-- /part: fineswindow -->

## SCP-3199
<!-- part: scp3199 -->
[SCP-3199](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP3199/) 1.0.3 (ProjectSCP, plugin `ProjectSCP.SCP3199`):
`SCP3199AI.Start` sets `gameObject.tag = "treat"`, a tag the game doesn't define, so Unity throws before `base.Start()` and the AI
never starts; the next line, `GameObject.FindGameObjectsWithTag("treat")`, throws the same way and its result isn't used. A
transpiler on `SCP3199AI.Start` takes out both (the setter becomes two `pop`s, the search a `pop` and `null`); it turns itself off
if it doesn't find exactly those two. SCP-682 still finds SCP-3199 through the mod's own list. Setting **SCP-3199 - General / Enabled**.
Files: `src/ModpackHarmonizer/ModFixes/Scp3199.cs`. Checked: loads and patches with no error in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)) (SCP-3199 started with no tag error); the rest not set off in the game yet
<!-- /part: scp3199 -->

## SCP-966
<!-- part: scp966 -->
[SCP-966](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP966/) 1.1.7 (ProjectSCP, plugin `ProjectSCP.SCP966`):
`Scp966.HitEnemy` always calls `SendIfTargetHasLowStamServerRpc`, which switches it to its attack state; hit by another monster it
has no target player, and `DoAIInterval`'s states 1 and 2 read `Scp966TargetPlayer.isInsideFactory` (a `NullReferenceException`
every AI tick); its death's `SetWeightPlayerClientRpc(Scp966TargetPlayer.playerClientId, 0f)` throws the same way. Three patches,
only where the target is missing: a prefix on `DoAIInterval` (state 1 or 2 with no target: stop, search, back to state 0, as its own
"lost the player" branch does), a prefix on `SendIfTargetHasLowStamServerRpc` (no target: skip), and a transpiler on `HitEnemy`
(the death's weight reset is skipped with no target). Setting **SCP-966 - General / Enabled**.
Files: `src/ModpackHarmonizer/ModFixes/Scp966.cs`. Checked: loads and patches with no error in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)) (SCP-3199 started with no tag error); the rest not set off in the game yet
<!-- /part: scp966 -->

## Observer
<!-- part: observer -->
[Observer](https://thunderstore.io/c/lethal-company/p/Reiko88/Observer/) 2.1.0 (Reiko888, plugin `Reiko888.Observer`):
`ObserversAI.PlayAtmosphereClientRpc` plays through `spectreVoice`, which only the chaser that spawned the shared Observer object
sets; the others get `activeObserver` but not `spectreVoice`, so when one becomes master its atmosphere throws a
`NullReferenceException` on every client and the sound is lost. A prefix fills `spectreVoice` the way the spawner does (the
`AtmosphereAudioSourceIndex`-th `AudioSource` under `activeObserver`) when it's missing; with no Observer object at all, the
received call is skipped. Setting **Observer - General / Enabled**. Files: `src/ModpackHarmonizer/ModFixes/Observer.cs`. Checked: loads and patches with no error in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)) (SCP-3199 started with no tag error); the rest not set off in the game yet
<!-- /part: observer -->

## SCP-4666
<!-- part: scp4666 -->
[SCP-4666](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP4666/) 1.2.0 (ProjectSCP, plugin `ProjectSCP.SCP4666`) with
SnowyLib 1.28.0: `ChildSackBehavior.OnPlayerDeath` calls `SnowyLib.NetworkHandler.ChangePlayerSizeRpc(ulong, float)`, which
SnowyLib changed to `(ulong, float, bool hideScavengerHelmet = false)`. The game can't compile `OnPlayerDeath`, so every death throws
`MissingMethodException` from its `PlayerControllerB.KillPlayer` postfix (`ChildSackPatches.KillPlayerPostfix`). Harmony can't
patch `OnPlayerDeath` (it would copy the broken call), so a prefix on its only caller, `KillPlayerPostfix`, does what it does with
the 3-argument call (`false`, SnowyLib's default) and skips the original. With an older SnowyLib that still has the 2-argument
method, it does nothing. Setting **SCP-4666 - General / Enabled**. Files: `src/ModpackHarmonizer/ModFixes/Scp4666.cs`. Checked: loads and patches with no error in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)) (SCP-3199 started with no tag error); the rest not set off in the game yet
<!-- /part: scp4666 -->

## Lethal Casino
<!-- part: casino -->
[Lethal Casino](https://thunderstore.io/c/lethal-company/p/mrgrm7/LethalCasino/) 1.1.3 (mrgrm7, plugin `mrgrm7.LethalCasino`,
unmaintained). Her plan: "write our own harmonizer patch directly for lethal casino (but it should play nice with the lethal casino v81
patch, that patch just shouldn't be required)". Scanning its DLL against v81 finds two references v81 no longer has (every other call
and Harmony target resolves):
- `MenuManagerPatch.CheckModConflicts` calls `MenuManager.DisplayMenuNotification(string, string)`; v81's has a third parameter
  (`setSelected = true`), so its `MenuManager.Start` postfix `StartPatch` throws `MissingMethodException` at the main menu. A prefix
  on `StartPatch` does what `CheckModConflicts` does (warns if LC_API is installed) with v81's call, and skips the original.
- `Roulette.UpdateLocalPlayerBetHUD` sets `HUDManager.loadingDarkenScreen.enabled`; v81 removed that field, so placing a bet at the
  roulette throws `MissingFieldException` in `PlaceBetClientRpc` and the bet list doesn't show. A transpiler on its only caller,
  `PlaceBetClientRpc`, calls our copy instead: the same per-strategy totals on `HUDManager.loadingText`, without the removed line.

**lethal_coder's [Casino v81 Patch](https://thunderstore.io/c/lethal-company/p/lethal_coder/Casino_v81_Patch/) 1.0.0 is optional.**
It only skips `StartPatch` (and doesn't fix the roulette). With both installed, its prefix and ours both stop the original, and
ours makes the check once; nothing is done twice. Setting **Lethal Casino - General / Enabled**.
Files: `src/ModpackHarmonizer/ModFixes/Casino.cs`. Checked: one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)): the main menu has no error; one-player game run 2026-12-05 with lethal_coder's Casino v81 Patch also installed ([log](test-logs/2026-12-05-MB-MHCasino2)): a bet of 40 on 7 placed at the Company's roulette through its own PlaceBetServerRpc, the bet list showed on the HUD, 0 errors
<!-- /part: casino -->

## Symbiosis
<!-- part: symbiosis -->
[Symbiosis](https://thunderstore.io/c/lethal-company/p/NiceHairs/Symbiosis/) 1.0.8 (NiceHairs, plugin `niceh.Symbiosis`, with
NuclearLibrary 1.0.7): hoarding bugs use the items they carry. Her ask (queue, 2026-12-05): "explicitly making sure symbiosis and
fairai work together through our harmonizer".

**The problem.** Two Symbiosis methods call `HoarderBugAI` methods that are private in v81 (Symbiosis was built against a copy of
the game with everything public), so the game refuses them with `MethodAccessException`:
- `Mod_HoarderBug.PostKillEnemy` (its "Item Death Drop" setting, on by default) runs inside `EnemyAI.KillEnemy` whenever a hoarding
  bug holding an item dies, and calls `DropItemAndCallDropRPC`. The exception also stops the rest of `HoarderBugAI.KillEnemy`, whose
  own drop never runs: the dead bug keeps the item in its mandibles, where nobody can take it.
- `Mod_ExtensionLadder.PreItemActivate` (a bug "using" an extension ladder it carries drops it) calls `DropItem`, and throws the same way.

It happens with Symbiosis alone, whenever a bug carrying something dies. [FairAI](https://thunderstore.io/c/lethal-company/p/TheFluff/FairAI/)
makes it common: its turrets and landmines kill hoarding bugs (in the test before the fix, a landmine killed a bug carrying a spray
can: one error, and the can stayed on the dead bug).

**What this part does.** A transpiler on each of those two Symbiosis methods sends the call through a small helper that calls the
same game method by reflection. What Symbiosis does is unchanged. If either call isn't found (another Symbiosis version), the part
turns itself off. Once a bug has dropped a ladder that way, the game's `ExtensionLadderItem.ItemActivate` goes on to set it up and
then calls `playerHeldBy.DiscardHeldObject()` with no player holding it: a `NullReferenceException` every time (Symbiosis' own logic,
seen in the rerun). A third transpiler, on `ExtensionLadderItem.ItemActivate`, skips only that call when no player holds the ladder;
with a player holding it (the only way the game itself gets there) nothing changes. It is only added when Symbiosis is installed.

**Symbiosis and FairAI otherwise.** Their code was read side by side (decompiled, 2026-12-05): they patch different methods
(FairAI replaces `HoarderBugAI.HitEnemy` and adds turret, landmine and quicksand patches; Symbiosis/NuclearLibrary patch
`EnemyAI.DoAIInterval`, `EnemyAI.KillEnemy`, `HoarderBugAI.DropItem`, `GrabbableObject.ItemActivate` and the `Start` methods), and
a bug FairAI kills still goes through `KillEnemy`, where Symbiosis' drop runs. Nothing else clashes. FairAI 1.6.1 was in all three runs;
this part doesn't change it.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [Symbiosis](https://thunderstore.io/c/lethal-company/p/NiceHairs/Symbiosis/) | 1.0.8 | `niceh.Symbiosis` | one-player game run with FairAI 2026-12-05 ([before](test-logs/2026-12-05-MB-MHSymb-nofix): a landmine killed a bug carrying a spray can, `MethodAccessException`, the can stayed on the dead bug; [ladder error found](test-logs/2026-12-05-MB-MHSymb-fix1); [with the part](test-logs/2026-12-05-MB-MHSymb)): a bug killed holding a spray can dropped it, a bug used an extension ladder (dropped and set up, no error), FairAI's turret killed a bug holding a can and the can dropped; Symbiosis' item use ran; 0 errors |

Setting **Symbiosis - General / Enabled**. Files: `src/ModpackHarmonizer/ModFixes/Symbiosis.cs`.
<!-- /part: symbiosis -->

## Lethal Radiation
<!-- part: lethalradiation -->
[Lethal Radiation](https://thunderstore.io/c/lethal-company/p/gamehog44/LethalRadiation/) 1.2.2 (gamehog44, plugin `LethalRadiation`):
pulling the apparatus makes the building radioactive (damage and blur over time). Her ask (queue, 2026-12-05): "We'll also need to add
these two mods to modpack harmonizer as well" (Facility Meltdown and Lethal Radiation).

**The problem.** Its postfix on `EntranceTeleport.Update` (`EntranceTeleportPatch.UpdatePatch`) writes the entrance's hover tip on
every frame: "[Radiation detected!]" once the apparatus is out, otherwise "Enter: [LMB]". The game sets "[Near activity detected!]"
when a monster is within 7.7 m of the inside of the door (checked once a second), so the postfix wipes that warning out on the next
frame, with or without the apparatus pulled (seen in the game run before the fix: a monster at the door, the tip stayed "Enter: [LMB]").
And its on/off flag is one value shared by all outside entrances, so once the apparatus is out they take turns: with a main
entrance and one fire exit, one always says radiation and the other "Enter: [LMB]"; with an odd number, each flips every frame.
This happens with Lethal Radiation alone.

**What this part does.** It takes that postfix out of `EntranceTeleport.Update` and adds its own, which does what it means to: while
the apparatus is out and no monster is near the door, every outside entrance says "[Radiation detected!]"; otherwise the game's own tip stands (the monster warning, or "Enter: [LMB]"). Its damage,
blur and apparatus value are unchanged.

**With Facility Meltdown.** [Facility Meltdown](https://thunderstore.io/c/lethal-company/p/loaforc/FacilityMeltdown/) 2.7.5 and
Lethal Radiation were read side by side (decompiled, 2026-12-05). They don't patch the same methods in a way that breaks either:
both add to `LungProp.EquipItem` (Facility Meltdown starts the meltdown, Lethal Radiation marks the apparatus as pulled), and both
run. Pulling the apparatus starts both: the meltdown countdown and explosion, and radiation damage and blur, which add up (each mod's
own effect, kept as they are). Both can set the apparatus' value: Facility Meltdown by default (240, times WeatherRegistry's
multiplier, in a `LungProp.Start` prefix); Lethal Radiation only when its "override apparatus value" setting is turned on (default
off, 80), in a `LungProp.Start` postfix that always won. Her rule (2026-12-05): "The higher value wins". This part takes Lethal
Radiation's `LungProp.Start` postfix out and adds its own: with Facility Meltdown's override on, the higher of the two values stays;
without Facility Meltdown (or with its override off), Lethal Radiation's value is set as before. Checked: one-player game run 2026-12-05 ([log](test-logs/2026-12-05-MB-MHApparatus-value)): with Lethal Radiation's override on at 80, a spawned apparatus kept Facility Meltdown's 240; the case where Lethal Radiation's value is higher wasn't seen in the game (no apparatus on that map).

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [Lethal Radiation](https://thunderstore.io/c/lethal-company/p/gamehog44/LethalRadiation/) | 1.2.2 | `LethalRadiation` | one-player game run with Facility Meltdown 2026-12-05 ([before](test-logs/2026-12-05-MB-MHApparatus-nofix): a monster at the door, the tip stayed "Enter: [LMB]"; [with the part](test-logs/2026-12-05-MB-MHApparatus)): apparatus pulled (Facility Meltdown's meltdown started), "[Radiation detected!]" steady at both outside entrances, and with a monster at the door the game's "[Near activity detected!]" warning shows; 0 errors |

Setting **Lethal Radiation - General / Enabled**. Files: `src/ModpackHarmonizer/ModFixes/Radiation.cs`.
<!-- /part: lethalradiation -->

## Fairer Fire Exits
<!-- part: fairerfireexits -->
[Fairer Fire Exits](https://thunderstore.io/c/lethal-company/p/MikuOreo/Fairer_Fire_Exits/) 2.0.2 (MikuOreo, plugin
`OreoM.FairerFireExits`): moves fire exits deeper into the building. Her answer (queue 5cd, 2026-12-05): "Harmonizer patch".

**The problem.** Its prefix on `GameNetworkManager.Disconnect` calls `FFENetworkManager.DespawnNetworkHandler`, which reads
`NetworkManager.Singleton.IsServer`. When the game is closed while hosting, `Disconnect` runs from `GameNetworkManager.OnApplicationQuit`
after Netcode's `NetworkManager` is already gone: a `NullReferenceException` ("Error while disconnecting"). The game catches it, so
it's one error in the log on the way out.

**What this part does.** A prefix on `DespawnNetworkHandler` skips it when there's no `NetworkManager` (or no handler to despawn); then
there's nothing spawned to take down. Otherwise it runs as before. Nothing else in Fairer Fire Exits changes.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [Fairer Fire Exits](https://thunderstore.io/c/lethal-company/p/MikuOreo/Fairer_Fire_Exits/) | 2.0.2 | `OreoM.FairerFireExits` | one-player game run 2026-12-05 ([log](test-logs/2026-12-05-MB-MHApparatus-value)): the game was closed while hosting, the part skipped the step, no error (before: the friends pack test of 2026-12-05 logged "Error while disconnecting" from `FFENetworkManager.DespawnNetworkHandler`) |

Setting **Fairer Fire Exits - General / Enabled**. Files: `src/ModpackHarmonizer/ModFixes/FireExits.cs`.
<!-- /part: fairerfireexits -->

## Brutal Company Minus
<!-- part: bcmwarzone -->
[Brutal Company Minus](https://thunderstore.io/c/lethal-company/p/DrinkableWater/Brutal_Company_Minus/) 0.13.22 (DrinkableWater, plugin `Drinkable.BrutalCompanyMinus`, maintained). Found in the friends pack test of 2026-12-05 (queue 5l).

**The problem.** `DDay.DestroyInstance` despawns the Warzone event's `DDay` object inside a try/catch that logs `Failed to destroy
network objects.` on any failure. It runs at every ship leave (`Warzone.OnShipLeave` runs for every event, picked or not, from
`EventManager.ExecuteOnShipLeave`) and from its own `StartOfRound.EndGameServerRpc` prefix. With no Warzone this round `DDay.instance`
is null, so each landing logs the error (4 times in the friends pack, where No Unfair Traps keeps Warzone out).

**What this part does.** A prefix on `DDay.DestroyInstance`: when a spawned `DDay` exists and this is the server, the original runs as
before. Otherwise it does only the original's first step (`Warzone.Active = false`) and skips the despawn, since there's nothing
to despawn. Warzone itself is unchanged.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [Brutal Company Minus](https://thunderstore.io/c/lethal-company/p/DrinkableWater/Brutal_Company_Minus/) | 0.13.22 | `Drinkable.BrutalCompanyMinus` | one-player game run 2026-12-05 with all five mods ([before](test-logs/2026-12-05-MB-MH5l-nofix), [with the parts](test-logs/2026-12-05-MB-MH5l-run3)): 4 errors before, 0 with the part |

Setting **Brutal Company Minus - General / Enabled**. Files: `src/ModpackHarmonizer/ModFixes/BrutalWarzone.cs`.
<!-- /part: bcmwarzone -->

## Brutal Company Minus names
<!-- part: bcmnames -->
[Brutal Company Minus](https://thunderstore.io/c/lethal-company/p/DrinkableWater/Brutal_Company_Minus/) 0.13.22 with
[Emergency Dice Updated](https://thunderstore.io/c/lethal-company/p/slayer6409/Emergency_Dice_Updated/) 1.14.2 and
[Moonswept](https://thunderstore.io/c/lethal-company/p/MoonsweptTeam/Moonswept/) 1.4.0 (its Cleaning Drone and Moving Turret come with
TestAccountCore 1.18.0). Found in the friends pack's launch logs (queue 5ag, 2026-12-05).

**The problem.** Some of Brutal Company Minus' events find other mods' items and enemies by asset name: `Assets.GetItem(string)` and
`Assets.GetEnemy(string)` look the name up in its `Assets.ItemList` / `EnemyList` (every loaded `Item` and `EnemyType`, by name), and
`Manager.RemoveSpawn(string)` removes an enemy by name. Those mods have renamed the assets since:

| Brutal Company Minus asks for | Used by | Current name |
|---|---|---|
| `MysteryDiceItem` | Bad Dice event (scrap turns into dice) | `Emergency Dice Script` (Emergency Dice Updated's `LoadAsset<Item>("Emergency Dice Script")`) |
| `Sacrificer` | Bad Dice event | `SacrificerItem` |
| `Rusty` | a dice event | `RustyItem` |
| `Cleaner` | Cleaners event | `EnemyCleaningDrone` |
| `WalkerTurret` | Moving Turrets event; its No turrets event's `RemoveSpawn` | `EnemyMovingTurret` |

A failed lookup logs `GetItem(...) failed` / `GetEnemy(...) failed` and returns a blank `Item` or `EnemyType` with no prefab, so the
Bad Dice event turned scrap into blank items, the Cleaners and Moving Turrets events had no monster, and the No turrets event left the
moving turrets in.

**What this part does.** Prefixes on `Assets.GetItem(string)`, `Assets.GetEnemy(string)` and `Manager.RemoveSpawn(string)` swap an old
name in the table above for the current one, only when the old name isn't in Brutal Company Minus' list and the current one is (so a
Brutal Company Minus update that fixes the names, or a pack without those mods, runs as before). Each swap is logged once.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [Brutal Company Minus](https://thunderstore.io/c/lethal-company/p/DrinkableWater/Brutal_Company_Minus/) | 0.13.22 | `Drinkable.BrutalCompanyMinus` | one-player game run 2026-12-05 with Emergency Dice Updated 1.14.2 and Moonswept 1.4.0 ([log](test-logs/2026-12-05-MB-DoorTurret-bcmnames)): all five names swapped, no "failed" lines; the Bad Dice event's items and the Cleaners and Moving Turrets events' enemies have their prefabs; 0 errors. The events themselves weren't picked in the run |

Setting **Brutal Company Minus names - General / Enabled**. Files: `src/ModpackHarmonizer/ModFixes/BrutalNames.cs`.
<!-- /part: bcmnames -->

## Rats
<!-- part: ratsquit -->
[Rats](https://thunderstore.io/c/lethal-company/p/Snowlance/Rats/) 1.4.2 (Snowlance, plugin `Snowlance.Rats`).

**The problem.** Its `GrabbableObject.OnDestroy` postfix asks `Plugin.IsServerOrHost`, which reads `NetworkManager.Singleton.IsServer`
and `.IsHost` with no null check. Items destroyed while the game closes, after Netcode's `NetworkManager` is gone, throw a
`NullReferenceException` each.

**What this part does.** A transpiler on `Plugin.IsServerOrHost` swaps both reads for the same reads with a null check (no network:
not the server or host). With a network it answers as before.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [Rats](https://thunderstore.io/c/lethal-company/p/Snowlance/Rats/) | 1.4.2 | `Snowlance.Rats` | one-player game run 2026-12-05 with all five mods ([before](test-logs/2026-12-05-MB-MH5l-nofix), [with the parts](test-logs/2026-12-05-MB-MH5l-run3)): 2 errors while quitting before, 0 with the part |

Setting **Rats - General / Enabled**. Files: `src/ModpackHarmonizer/ModFixes/QuitFixes.cs`.
<!-- /part: ratsquit -->

## Rolling Giant
<!-- part: rollinggiantquit -->
[Rolling Giant](https://thunderstore.io/c/lethal-company/p/SoftDiamond/RollingGiant/) 2.6.3 (SoftDiamond, plugin `nomnomab.rollinggiant`).

**The problem.** Its `GameNetworkManager.StartDisconnect` postfix (`NetworkPatches.PlayerLeave`) reverts the synced settings and calls
`CustomConfig.SetCurrentAi`, which then reads `NetworkManager.Singleton.IsHost` / `.IsServer` with no null check before resetting
live giants. When the game is closed the network is already gone: "Error while disconnecting" (`NullReferenceException`).

**What this part does.** A transpiler on `CustomConfig.SetCurrentAi` swaps those two reads for the same reads with a null check (no
network: not the host, so no giants to reset). Its settings are set as before.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [Rolling Giant](https://thunderstore.io/c/lethal-company/p/SoftDiamond/RollingGiant/) | 2.6.3 | `nomnomab.rollinggiant` | one-player game run 2026-12-05 with all five mods ([before](test-logs/2026-12-05-MB-MH5l-nofix), [with the parts](test-logs/2026-12-05-MB-MH5l-run3)): 1 error while quitting before, 0 with the part |

Setting **Rolling Giant - General / Enabled**. Files: `src/ModpackHarmonizer/ModFixes/QuitFixes.cs`.
<!-- /part: rollinggiantquit -->

## Emergency Dice
<!-- part: dicequit -->
[Emergency Dice Updated](https://thunderstore.io/c/lethal-company/p/slayer6409/Emergency_Dice_Updated/) 1.14.2 (slayer6409, plugin `Theronguard.EmergencyDice`).

**The problem.** `Networker.OnNetworkDespawn` sets `Networker.Instance = null` and then calls `StartOfRoundPatch.ResetSettingsShared`,
which uses `Networker.Instance` part-way through. So leaving a game throws a `NullReferenceException` there, and the resets after
that line (flying, meteors, the ship-lever shake, the select menu, neck effects, the networker's coroutines) never run.

**What this part does.** A prefix on `Networker.OnNetworkDespawn` does the same two steps in the order the mod needs (reset while the
networker is still there, then clear `Instance`) and skips the original. The base `NetworkBehaviour.OnNetworkDespawn` it called last
is empty. An error from the reset itself is still logged as before.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [Emergency Dice Updated](https://thunderstore.io/c/lethal-company/p/slayer6409/Emergency_Dice_Updated/) | 1.14.2 | `Theronguard.EmergencyDice` | one-player game run 2026-12-05 with all five mods ([before](test-logs/2026-12-05-MB-MH5l-nofix), [with the parts](test-logs/2026-12-05-MB-MH5l-run3)): 1 error while quitting before, 0 with the part |

Setting **Emergency Dice - General / Enabled**. Files: `src/ModpackHarmonizer/ModFixes/QuitFixes.cs`.
<!-- /part: dicequit -->

## Huntdown
<!-- part: huntdownrewards -->
[Huntdown](https://thunderstore.io/c/lethal-company/p/doggosuki/Huntdown/) 1.6.5 (doggosuki, plugin `doggosuki.Huntdown`).

**The problem.** Each reward pool entry finds its game item once, at `StartOfRound.Start`, by the item asset's exact name
("Sacrificer (Item)"). Emergency Dice Updated 1.14.2 names its dice `SacrificerItem`, `RustyItem` and `surfaceddieitem`, so those
entries keep no item. When one is picked, `RoundManagerPatch.SpawnMissionReward` throws a `NullReferenceException` before anything
spawns; the mission isn't ended, so it picks again next frame (a late reward), and a pool with no item found would never pay out
and throw every frame (friends pack 5d test, Thumper mission).

**What this part does.** A prefix on `SpawnMissionReward` looks each missing entry up again in the game's item list (the same name
ignoring case, spaces, "(Clone)" and a trailing "Item") and drops from the pool any still not there (one warning naming them).
If nothing is left, the reward is skipped with a warning and the mission still ends.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [Huntdown](https://thunderstore.io/c/lethal-company/p/doggosuki/Huntdown/) | 1.6.5 | `doggosuki.Huntdown` | one-player game run 2026-12-05 with all five mods ([before](test-logs/2026-12-05-MB-MH5l-nofix), [with the parts](test-logs/2026-12-05-MB-MH5l-run3)): only the Thumper mission on (its pool has the Sacrificer die); the part found "Sacrificer (Item)" as `SacrificerItem`, the reward spawned, 0 errors. The before run drew a pool with no missing item. |

Setting **Huntdown - General / Enabled**. Files: `src/ModpackHarmonizer/ModFixes/HuntdownRewards.cs`.
<!-- /part: huntdownrewards -->

## SCP-427-1
<!-- part: scp4271 -->
[HeavyItemSCPs](https://thunderstore.io/c/lethal-company/p/ProjectSCP/HeavyItemSCPs/) 2.0.0 (ProjectSCP, plugin `ProjectSCP.HeavyItemSCPs`), its monster SCP-427-1 (`HeavyItemSCPs.SCP.SCP427.SCP4271AI`).

**The problem.** When SCP-427-1 runs into the local player fast enough to throw them, `OnCollideWithPlayer` calls
`FreezePlayer(player, 2f)`. That starts a coroutine which sets the player's `disableInteract`, `disableLookInput` and
`disableMoveInput`, waits 2 seconds, then clears them. `SCP4271AI.KillEnemy` calls `StopAllCoroutines()`, so if it's killed inside
those 2 seconds the coroutine stops before the clearing step: the player can't move, look around or use anything until the game
revives them at the end of the day (`StartOfRound`'s revive resets those flags). In live play (2026-12-05) a player shovel-killed it
right after being thrown and stayed frozen, then could not move the spectator camera either; "Respawning fixed it".

**What this part does** (setting **SCP-427-1 - General / Enabled**, on by default; nothing without HeavyItemSCPs, found by its plugin
GUID; HeavyItemSCPs is a soft dependency, so it always loads first). A postfix on `SCP4271AI.FreezePlayer` notes the player and when their freeze ends. Postfixes on `SCP4271AI.KillEnemy` and
`SCP4271AI.OnDestroy` (destroying also stops the coroutine) clear the three flags for each player whose freeze from that SCP-427-1 was
still running, only if one of them is still set, and only if no other SCP-427-1's freeze on that player is still running (that one
clears them itself). A freeze that already ended is never touched, so other code that sets those flags isn't undone. It runs where the
freeze ran: the thrown player's own game. Only `SCP4271AI`'s own methods are patched (never `EnemyAI`'s); if any is missing (another
HeavyItemSCPs version), the part turns itself off with one error line and patches nothing. Files: `src/ModpackHarmonizer/ModFixes/Scp4271.cs`.

**Not fixed:** its grab's failsafe (`Grab`'s 5-second `FailsafeCoroutine`, which calls SnowyLib's `FreezePlayer(player, false)`) is
stopped the same way, but nothing in `SCP4271AI` freezes a player for it to undo, so it was left alone.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [HeavyItemSCPs](https://thunderstore.io/c/lethal-company/p/ProjectSCP/HeavyItemSCPs/) | 2.0.0 | `ProjectSCP.HeavyItemSCPs` | Automated one-player game runs ([2026-12-05-B solo runs](test-logs/2026-12-05-B-TESTING.md)): off still frozen after the kill, on unfrozen; its decompiled `SCP4271AI`; the session's log (frozen after the kill) |
<!-- /part: scp4271 -->

## Surfaced sea mines
<!-- part: seamines -->
[Surfaced](https://thunderstore.io/c/lethal-company/p/SurfacedTeam/Surfaced/) 1.7.1 (SurfacedTeam, plugin `Surfaced`), its Old Seamine (`Seamine`, global namespace), with
[HazardControl](https://thunderstore.io/c/lethal-company/p/Sehelitar/HazardControl/) 1.0.1 (Sehelitar, plugin `HazardControl`). Queue 5dm, her words: "sea mines from that
mod should explode when monsters hit it".

**The problem.** The game's own landmine (`Landmine.OnTriggerEnter` / `OnTriggerExit`, v81) only reacts to the local player, a dead
body or an item someone holds; monsters walk over it. HazardControl's setting `General / EnemiesTriggerMines` (on by default) adds
postfixes on both: on the host, a collider on layer 19 (Enemies) that isn't a player, item or body presses the mine
(`PressMineServerRpc`) and sets it off when it steps off (`TriggerMineOnLocalClientByExiting`). Surfaced's sea mine is a separate
class with its own copy of the landmine's `OnTriggerEnter` (it goes off on entering, not on leaving), so HazardControl's patches
never reach it: in the same pack landmines blew up under monsters and sea mines didn't. Its prefab is set up like the landmine
(layer 21 MapHazards, a kinematic Rigidbody and a trigger sphere), so monsters' colliders do reach its trigger; it just ignores them.
Without HazardControl, landmines ignore monsters too, and there's nothing to line up.

**What this part does** (setting **Surfaced sea mines - General / Enabled**, on by default; nothing unless Surfaced and HazardControl
are both installed). A postfix on `Seamine.OnTriggerEnter` does for the sea mine what HazardControl does for landmines, reading
HazardControl's own `EnemiesTriggerMines` entry each time (its config sync writes the host's value there): on the host only, a
collider on layer 19 that isn't tagged `Player`, `PhysicsProp` or `PlayerRagdoll*`, and isn't a dead monster's, calls the mine's own
`TriggerMineOnLocalClientByExiting` when it hasn't gone off yet and is active. That is the same call a player stepping on it makes: it
plays the trigger sound, marks it exploded and sends `ExplodeMineServerRpc`, whose ClientRpc sets it off on every game (blast,
damage, the 0.5 s delay and removal unchanged). If another mod's prefix kept the original from running (Biodiversity's Aloe carrying
a player, with its `LandminesBlowUpAloe` off), the postfix does nothing either. Found by name from Surfaced's own assembly; if a
member is missing (another Surfaced version), the part turns itself off with one error line and patches nothing.
Files: `src/ModpackHarmonizer/ModFixes/Seamines.cs`.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [Surfaced](https://thunderstore.io/c/lethal-company/p/SurfacedTeam/Surfaced/) | 1.7.1 | `Surfaced` | Automated one-player game runs ([2026-12-05-B solo runs](test-logs/2026-12-05-B-TESTING.md)): off the mine stayed, on it went off for a monster; its decompiled `Seamine`; the sea mine prefab in its `seamineassets` bundle (layer 21, kinematic Rigidbody, trigger sphere) |
| [HazardControl](https://thunderstore.io/c/lethal-company/p/Sehelitar/HazardControl/) | 1.0.1 | `HazardControl` | Its decompiled `LandminePatch` and settings |
<!-- /part: seamines -->

## LethalHands tulip snakes
<!-- part: tulippunch -->
[LethalHands](https://thunderstore.io/c/lethal-company/p/SlapItNow/LethalHands/) 23.0.2 (SlapItNow, plugin `SlapitNow.LethalHands`). Queue 5cx, her words: "the lethal hands mod ...
should let you hit tulip snakes".

**The problem.** A punch (`LethalHands.LethalHands.PunchThrow`, run on the puncher's game) sweeps a 0.8 m sphere straight ahead from
the camera for its `PunchRange` (1.2 m by default), with the game's shovel layer mask, and hits only the **first** thing it can hit.
The vanilla shovel (`Shovel.HitShovel`, v81) sweeps the same sphere from 0.35 m left of the camera for 1.5 m and hits **everything**
in it. The Tulip Snake (`FlowerSnakeEnemy`) has one small hitbox: its child `Collider` (layer 19, a 0.69 x 0.60 x 0.69 m trigger box
centred 0.19 m above the ground), the smallest and lowest of any monster. With the camera about 2.36 m up, a punch only reaches a
snake on the ground right at your feet while looking almost straight down; a shovel reaches it about 1.6 m away. A snake riding a
friend's head sits behind the friend, whom the punch hits first and stops at. Once a punch lands, it works: the snake dies on any
hit (`FlowerSnakeEnemy.HitEnemy` kills it on its owner's game), so the problem is only reaching it. A snake on your own head was
already hit (LethalHands' `PunchOffClingersChance`, 100% by default).

**What this part does** (setting **LethalHands tulip snakes - General / Enabled**, on by default; nothing without LethalHands).
A prefix (first) on `EnemyAI.HitEnemyOnLocalClient` notes when the punch itself hit a Tulip Snake. A postfix on `PunchThrow`: if it
didn't, it sweeps the shovel's shape (origin 0.35 m left of the camera, radius 0.8 m, 1.5 m, the shovel's layer mask, and the
shovel's own checks: nothing solid in between, not through the closed ship doors) and hits the nearest living Tulip Snake in it (not
one clinging to you: LethalHands' own setting decides those) through its `EnemyAICollisionDetect` with LethalHands' own punch force
(-22), the same call LethalHands' punch makes. So the damage, the sync to the other players and other mods' handling of a punch
(EverythingCanDie's health, its LethalHands support) stay LethalHands' own. At most one extra snake per punch; other monsters,
players and items are punched exactly as before, with LethalHands' reach. If `PunchThrow` is missing (another LethalHands version),
the part turns itself off with one error line and patches nothing. Files: `src/ModpackHarmonizer/ModFixes/TulipPunch.cs`.

**How to use LethalHands** (its keys, from its DLL): press **J** to square up (raise your fists; the Keybinds part moves it to **7**
when J is taken, as in the friends pack, where DinguPet has J); press it again to lower them. Squaring up drops what you hold
(`ItemDropMode` All, `AllowItems` off). Left click punches with the left hand, the scan key (right click) with the right.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [LethalHands](https://thunderstore.io/c/lethal-company/p/SlapItNow/LethalHands/) | 23.0.2 | `SlapitNow.LethalHands` | Automated two-copy LAN runs, 2026-12-06 ([log](test-logs/2026-12-06-LAN-TESTING.md)): a test plugin put a Tulip Snake 0.6 m ahead with the camera 50 degrees down, where LethalHands' own sweep misses and a shovel's reaches, and called `PunchThrow` once: the snake died with the part on and stayed alive with it off. Not punched by a person yet. Its decompiled `PunchThrow`, `EnemyAIPatch` and settings; the game's `Shovel.HitShovel`, `EnemyAICollisionDetect` and the Tulip Snake prefab |
<!-- /part: tulippunch -->

## Snare flea hitbox
<!-- part: fleahitbox -->
The game's Snare Flea (`CentipedeAI`, v81). Her words (play night, 2026-12-23, build D33): "the snare flea still has a weirdly awful
hitbox". ("Still": the pack's earlier change, LethalHands' `EnemyPunchDamage = 1`, only made punches do damage; the hitbox was never
touched.)

**The problem**, read from the prefab `Centipede` in the game's `sharedassets1.assets` and the decompiled `CentipedeAI`:
- Its only hitbox is the trigger `BoxCollider` on the child `CentipedeModel` (the AI's `modelContainer`, which also has the
  `EnemyAICollisionDetect`, layer 19, and a `Rigidbody`): size (1, 2.19, 1.44), centre (0, -0.09, 0.27), at scale 0.52 (root 0.62 x
  model 0.84). In metres: 0.52 wide, 1.14 tall, 0.75 long, from 0.62 m below the flea's feet to 0.52 m above, round its head.
- The body is far longer. The spine bones (`Head`, `Body`, `Body.001` ... `Body.003_end`, under `AnimContainer/Armature`, rotated to
  lie along -z) run 4.2 bone units = 2.2 m back from the head, and the mesh's own bounds (`LOD1`/`LOD2`, root bone `Head`) reach from
  1.0 m ahead of the model's centre to 1.76 m behind it. So almost half the box is under the floor, and about two thirds of the body
  isn't in it.
- The box doesn't follow the pose. The Animator moves the bones (on the ceiling, `CentipedeAI.Update` state 1 holds the flea 0.8 m below
  the ceiling; on a face, `LateUpdate` puts it at the victim's camera, or for everyone else at `playerGlobalHead` + 0.38 m up), while
  the box stays where `CentipedeModel` is.
- Hits themselves were never refused: the prefab's `alwaysAllowHitting` is on, so `EnemyAICollisionDetect`'s `IHittable.Hit` accepts
  hits even while `onlyCollideWhenGrounded` is on (states 2 and later). The shovel (`Shovel.HitShovel`: `SphereCastAll`, 0.8 m from
  0.35 m left of the camera, 1.5 m, mask 1084754248, then a line-of-sight check to the hit point), LethalHands' punch (the same sphere
  for `PunchRange`, first hit only) and the shotgun (`SphereCastNonAlloc`, 5 m, 15 m, layer 19, then `EnemyAICollisionDetect` on the
  hit's transform and a line-of-sight check) can only find that box.
- In the pack, nothing else changes its colliders or model: ButteryFixes (doors only), Melee Fixes (reads `alwaysAllowHitting`),
  LethalHands (sets `onlyCollideWhenGrounded` off on a punched flea), Company Armor (the Gorget, `OnCollideWithPlayer`),
  OpenBodyCams (body-cam drawing only), LateLanding (catch-up for joiners) and RandomEnemiesSize (scales the whole flea, box included).

**The fix** (setting **Snare flea hitbox - General / Enabled**, on by default; also `Thickness`, 1, from 0.5 to 2, works at once). A
postfix on `CentipedeAI.LateUpdate` (so after the flea has placed its model on the floor, the ceiling or a head) gives each flea, the
first time, a child `ModpackHarmonizer flea hitbox` on its layer, with its own kinematic `Rigidbody` and six trigger capsules: one from
0.5 bone units ahead of the head to the head bone, then one per spine bone, each 0.6 bone units round (0.31 m at normal size, times
`Thickness`). Every frame they are moved to the bones. Its component is `FleaHitDetect`, a subclass of the game's
`EnemyAICollisionDetect` (`mainScript` the flea, `alwaysAllowHitting` on), so shovels, LethalHands, the shotgun, Melee Fixes and any
weapon that hits through the game's own interface hit it the game's way (`HitEnemyOnLocalClient`, then the server RPC: host and guests
as before). It **only takes hits**: its `OnTriggerStay` does nothing, and a prefix (first) on `EnemyAICollisionDetect.OnTriggerStay`
skips it for this component whatever else patches it, so it never grabs a player or touches another monster; it doesn't hear noises
(`INoiseListener.DetectNoise` does nothing); the zap gun follows the game's box's rule (`onlyCollideWhenGrounded` copied every frame).
The game's own box is left as it is and still does the grabbing, so a flea grabs you exactly where it did. A dead flea's capsules are
turned off. If another mod changed the model so the spine bones aren't there, one box round what's drawn (`SkinnedMeshRenderer.bounds`)
is used instead. The shovel and the shotgun count one hit per monster per swing or shot, so the two boxes never hit twice; a landmine's
blast can find both (6 damage each; a flea has 2 health, so it dies either way).

With [LethalHands](https://thunderstore.io/c/lethal-company/p/SlapItNow/LethalHands/), a punch stops at the first thing it hits, often
the friend a flea is riding. As in [LethalHands tulip snakes](#lethalhands-tulip-snakes): a prefix (first) on
`EnemyAI.HitEnemyOnLocalClient` notes when the punch hit a flea, and a postfix on `PunchThrow` hits the nearest living flea in the
shovel's sweep if it didn't (not one on your own head: LethalHands' `PunchOffClingersChance` decides those), with the shovel's
line-of-sight and ship-door checks and LethalHands' own punch force (-22). Each player's game does all this for itself; nothing is sent.
Files: `src/ModpackHarmonizer/ModFixes/FleaHitbox.cs`. **Code only, not run in the game yet.**

**To test in game** (one player is enough; two to check a flea on a friend's head): on the floor, hit the middle and the tail of a
flea's body with a shovel and with a punch; on the ceiling, hit it where it's drawn before it drops; on a friend's face, hit it with a
shovel and with a punch. Each hit should make it shriek (and show Extermination Crew's hit marker). The log says "A Snare Flea got a
hitbox: 6 capsules along its spine." once per flea (the first five).
<!-- /part: fleahitbox -->

## ShipInventory chute
<!-- part: chuteslot -->
[ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) 2.0.10 (LethalCompanyModding, plugin `org.lethalcompanymodding.shipinventoryupdated`). Queue 5fe, the user's words (2026-12-06):
"We need to be able to use the chute".

**The problem.** `ShipInventoryUpdated.Scripts.ChuteStore.StoreHeldItem(PlayerControllerB)` (run on the storing player's game) adds
`player.currentlyHeldObjectServer` to the ship's inventory, then calls `player.DestroyItemInSlotAndSync(player.currentItemSlot)`:
it trusts that the selected slot is the one the held item is in. v81 added the belt slot (`PlayerControllerB.ItemOnlySlot`, slot
number **50**: a tool you pick up goes there first, "Equip to belt"), and mods add slots (ReservedItemSlotCore) or change what's
selected (LethalHands' fists). In the friends pack on 2026-12-06 the host stored belt items (Rat Poison, then a Pickle On A Stick)
from slot 50; the friend's game closed without an error line right after `Destroying item in slot 50` (that log ends there). Slot 50
was the right slot in that log, so this part alone may not be the whole fix; see [Item slot guard](#item-slot-guard) and
[Boombox Controller belt slot](#boombox-controller-belt-slot), which fix the two other errors in those logs.

**What this part does** (setting **ShipInventory chute - General / Enabled**, on by default; nothing without ShipInventoryUpdated).
A transpiler on `ChuteStore.StoreHeldItem` swaps its one `DestroyItemInSlotAndSync` call for ours, which removes the slot the stored
item is really in: 50 when it's on the belt (`ItemOnlySlot`), else its place in `ItemSlots`. Usually that is the selected slot and
nothing changes. If the item is in no slot at all, nothing is removed and a warning is logged (the item then stays in your hands as
well as in the ship's inventory, rather than another item being lost). If `StoreHeldItem` doesn't call `DestroyItemInSlotAndSync`
exactly once (another version), the part turns itself off with one error line and patches nothing.
Files: `src/ModpackHarmonizer/ModFixes/ChuteSlot.cs`.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) | 2.0.10 | `org.lethalcompanymodding.shipinventoryupdated` | Automated two-copy LAN runs, 2026-12-07 ([log](test-logs/2026-12-07-0119-TESTING.md)): host and client each stored a belt-slot tool, and the host a normal-slot item; each was removed and nothing else. With the selected slot and the held item disagreeing, on: the held item stored and removed, the other kept; off: the other item destroyed and the held one kept as well (a copy). Not checked: an item in ReservedItemSlotCore's reserved slot. Code read: decompiled mod and the game's v81 `PlayerControllerB`; its source (`Scripts/ChuteStore.cs`) and the IL of its DLL (one `callvirt DestroyItemInSlotAndSync`) |
<!-- /part: chuteslot -->

## Item slot guard
<!-- part: slotguard -->
A guard against any mod; the game's own code never trips it. `PlayerControllerB.DestroyItemInSlot(itemSlot)` (v81) starts with
`itemSlot == 50 ? ItemOnlySlot : ItemSlots[itemSlot]`; `DestroyItemInSlotAndSync` runs it on the owner and sends the same number to
every other game (`DestroyItemInSlotServerRpc`, then `DestroyItemInSlotClientRpc`). A mod that passes a slot that doesn't exist (not
50 and outside `ItemSlots`) makes it throw `IndexOutOfRangeException` on every game the message reaches.

**What this part does** (setting **Item slot guard - General / Enabled**, on by default). Prefixes (first) on
`DestroyItemInSlotAndSync` (so no message is sent) and `DestroyItemInSlot` skip the call when the slot doesn't exist, with a warning
naming the mod that called it (from the call stack; "unknown" for a message from another player). For such a slot the game's method
throws on its first line, before it changes anything, so skipping it changes nothing else. Every other call, an empty slot included,
runs as before.
Files: `src/ModpackHarmonizer/ModFixes/SlotGuard.cs`. Checked: Automated two-copy LAN runs, 2026-12-07 ([log](test-logs/2026-12-07-0119-TESTING.md)): `DestroyItemInSlotAndSync(60)` on: skipped with a warning naming the caller, no error on either game; off: `IndexOutOfRangeException` thrown to the caller. Code read: decompiled mod and the game's v81 `PlayerControllerB`.
<!-- /part: slotguard -->

## Grab slot guard
<!-- part: grabslotguard -->
A guard against any mod; the game's own code never trips it. Queue section 2, "Inventory slots out of step between players" (2026-12-23):
`IndexOutOfRangeException` in `PlayerControllerB.SwitchToItemSlot` from `GrabObjectClientRpc`, on the host and a guest. v81's
`GrabObjectClientRpc` runs on every game and does `SwitchToItemSlot(FirstEmptyItemSlot(item), item)`. On a game whose copy of the grabbing
player has every slot full (their own game had room), `FirstEmptyItemSlot` gives -1, and `SwitchToItemSlot`'s first line reads
`HUDManager.itemSlotIconFrames[-1]`. The same line throws for a slot past this game's hotbar (ReservedItemSlotCore's slots out of step).
The exception ends the grab there: on that game the item is never marked held.

**What this part does** (setting **Grab slot guard - General / Enabled**, on by default). A prefix (first) on `SwitchToItemSlot`. Only for a
slot this game doesn't have (not 50, and below 0 or past `ItemSlots` or the hotbar): it logs a warning naming the cause (the player, each slot
as this game sees it, the selected slot, whether ReservedItemSlotCore's `ReservedPlayerData.allPlayerData` has the player, the caller). For
another player's grab (an item to put in) it uses a slot this game has instead: their selected slot, else the first empty one, else 0. Only
this game's copy of their inventory changes. Every other call runs as before.
Files: `src/ModpackHarmonizer/ModFixes/GrabSlotGuard.cs`. **Code only, not run in the game yet.** Code read: the game's v81 `PlayerControllerB`
and ReservedItemSlotCore 2.0.55's `PlayerPatcher` (its `FirstEmptyItemSlot` postfix also gives -1 when every non-reserved slot is full).
<!-- /part: grabslotguard -->

## Boombox Controller belt slot
<!-- part: boomboxbelt -->
[Boombox Controller](https://thunderstore.io/c/lethal-company/p/KoderTeh/Boombox_Controller/) 1.2.7 (KoderTeh, plugin `KoderTech.BoomboxController`). A v81 break.

**The problem.** Its prefix `BoomboxController.Vision.VisionManager.SetHoverTipAndCurrentInteractTrigger_PlayerControllerB` replaces the
game's pick-up tip, and to show "Inventory full!" it calls its own copy of the game's old `FirstEmptyItemSlot`, which starts with
`ItemSlots[currentItemSlot]`. While you hold the item on your v81 belt slot, `currentItemSlot` is 50, so that throws
`IndexOutOfRangeException` every frame you look at an item, and the tip stops updating (the host's log on 2026-12-06 had hundreds).

**What this part does** (setting **Boombox Controller belt slot - General / Enabled**, on by default; nothing without Boombox
Controller). A prefix on `VisionManager.FirstEmptyItemSlot(PlayerControllerB)` gives the same answer without reading past the end:
the selected slot if it's a normal slot and empty, else the first empty slot, else -1 (Boombox Controller then shows "Inventory
full!" as before). Every index is bounds-checked, so any number of slots (ReservedItemSlotCore's extra ones too) and any selected
slot are safe. The method is static and its parameter is named `__instance`, so the prefix takes the player by position (`__0`):
a Harmony parameter named `__instance` gets null on a static method, which is why 0.1.13 logged "Patched" yet the error went on.
Files: `src/ModpackHarmonizer/ModFixes/BoomboxBelt.cs`; test `tools/boomboxbelt/sim`.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [Boombox Controller](https://thunderstore.io/c/lethal-company/p/KoderTeh/Boombox_Controller/) | 1.2.7 | `KoderTech.BoomboxController` | Test `tools/boomboxbelt/sim` (2026-12-07): the real Boombox Controller 1.2.7 DLL, the game's `PlayerControllerB` and this part's built prefix under the pack's HarmonyX: 18/18 pass; without the part (unpatched, switched off, or the 0.1.13 `__instance` prefix) the belt slot throws the logged `IndexOutOfRangeException`. Play logs: 0 of these errors in every log on 0.1.14 or newer (the user's host log and a friend's log from 2026-12-06 16:23-16:28, and 15 later test runs), against 163 in the friend's 0.1.13 log and 203 in the host's 0.1.12 log. Code read: decompiled mod and the game's v81 `PlayerControllerB`; its decompiled `VisionManager` |
<!-- /part: boomboxbelt -->

## SCP-498 mute
<!-- part: scp498 -->
[ItemSCPs](https://thunderstore.io/c/lethal-company/p/ProjectSCP/ItemSCPs/) 0.1.5 (ProjectSCP, plugin `ProjectSCP.ItemSCPs`). The user's words (2026-12-06): "one of the
scps we picked up is an alarm clock constantly beeping and it's super annoying, see if there's a config way to mute it and if not,
build one into mod harmonizer right now"; asked settings file or Harmonizer mute: "harmonizer mute". Not a v81 break: a mute she
asked for in the Harmonizer.

**The problem.** `ItemSCPs.SCP.SCP498Behavior` is the alarm clock. Two minutes (`SCP-498 | Snooze Time`, 120) after it's snoozed,
its `Update` plays `audioSource` (the clip `ExtraLoudAlarm`, -1.3 dBFS for its loudest 0.4 s; vanilla's loudest sound of any kind is
-6.25) and one "audio portal" source behind each entrance (the private `audioSources` dictionary, made in `CreateAudioSources`), all
at volume 0; `CalculateVolumes` raises them every second to the alarm's intensity, which reaches 1 after `SCP-498 | Time To Max
Volume` (300 s), and the range grows with it. Its only settings are those two numbers: nothing silences it.

**What this part does** (setting **SCP-498 mute - General / Enabled**, on by default; nothing without ItemSCPs). A postfix on
`SCP498Behavior.Update` sets `mute` on `audioSource` and on every portal source (ItemSCPs never touches `mute`, so its own volume
changes don't undo it). Each player's game mutes its own copy, so every player needs the Harmonizer (the friends pack has it).
Nothing else changes: it's still scrap, its clock still shows the time, it can still be snoozed (E, or use it), and its other effects
still run: near it at high intensity the screen shakes, you get a little drunk and take small damage, and at full intensity the
ship leaves early. If its fields or `Update` aren't there (another version), the part turns itself off with one error line.
Files: `src/ModpackHarmonizer/ModFixes/Scp498.cs`.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [ItemSCPs](https://thunderstore.io/c/lethal-company/p/ProjectSCP/ItemSCPs/) | 0.1.5 | `ProjectSCP.ItemSCPs` | Automated two-copy LAN runs, 2026-12-07 ([log](test-logs/2026-12-07-0119-TESTING.md)): with its alarm started, on: playing and muted (and its 4 door sources) on host and client, still "Snooze [E]"; off: playing, not muted. Code read: its decompiled `SCP498Behavior` (`Update`, `CalculateVolumes`, `CreateAudioSources`, `SnoozeRpc`, `InitConfigs`) |
<!-- /part: scp498 -->

## Loudness cap
<!-- part: loudnesscap -->
A guard against any mod. Her idea (morning brief 2026-12-06, question 2: only ever turn down), built on her words (2026-12-06): "our
noise level max should've caught this cause it's actually getting dangerously loud" (the SCP-498 alarm above). Widened in 0.1.18
on her answer to the brief's rule ("a replaced clip at most 3 dB louder than the vanilla one it replaces, a ceiling per kind, only
ever turn down"): "Yes, because sounds being too loud makes the game unplayable". The numbers come from the friends-pack
measurement of 2026-12-05, redone for the game's files and the mods added since on 2026-12-06: every vanilla clip (1,308) and every
clip in the pack's bundles, each measured as its **loudest 0.4 seconds** (RMS over a 400 ms window, 100 ms steps, all channels; an
unweighted momentary loudness). Vanilla's loudest clip of any kind is -6.25 dBFS (`StrangeNoise3`); modded clips went up to -1.3
(SCP-498's `ExtraLoudAlarm`), -1.6 (Surfaced's `BerthaBoomLouder`) and -1.8 (the removed SCP-087-B fear stings, which replaced
the game's -31.4 dBFS stings: 30 dB louder).

**What this part does** (settings **Loudness cap - General / Enabled**, on by default; **Ceiling (dB)**, 0, from -6 to 0;
**Replacement headroom (dB)**, 3, from 0 to 3; **Enemy / Item / Ambience / Music / UI ceiling (dB)**, 0, from -12 to 0; all but
Enabled work at once). A sound's level is its clip's loudest 0.4 s plus 20·log10(the source's volume × the one-shot volume scale).
A sound over its ceiling is turned down to it. It only ever turns down. The ceiling depends on the clip:
- **A replacement of a game sound** (a sound-replacer mod such as LCSoundTool or CustomSounds swapped the clip while it was being
  played, or one of the game's own objects plays a clip named like a vanilla clip that isn't that clip): **the replaced vanilla
  clip's level plus the Replacement headroom** (3 dB: at most about 1.4 times as loud), and never above its kind's ceiling.
- **A new modded sound**: **the game's loudest sound of its kind**, plus the Ceiling setting, plus the kind's own setting.
  The kind comes from what holds the sound, else from how it plays:

  | Kind | Which sounds | Ceiling (vanilla's loudest of that kind) |
  |---|---|---|
  | Enemy | the source is on an enemy (an `EnemyAI`) | -7.34 dBFS (`Roar`, 10 s) |
  | Item | the source is on an item (a `GrabbableObject`, not the boombox) | -8.13 (`ShotgunBlast2`) |
  | Music | a clip of 40 s or more, or a source on a mixer group named "music" | -11.44 (`Boombox6QuestionMark`) |
  | Ambience | a looping source | -6.25 (`StrangeNoise3`, outdoor noise) |
  | UI | a flat (2D, not 3D) source that doesn't loop | -11.62 (`FiredVoiceline`, the loudest flat game sound that isn't music) |
  | Other | anything else | -6.25 (`StrangeNoise3`, the loudest vanilla clip) |
- **A vanilla clip**: left alone on the game's own objects (the game's sound as it is); on a modded object, vanilla's loudest
  (-6.25) plus the Ceiling setting, as in 0.1.15.

How it knows:
- **A clip's level and whether it's vanilla** come from two built-in lists, by name and length: the game's 1,308 clips
  (`ModFixes/VanillaClips.cs`) and the 769 modded clips in the friends pack louder than -16 dBFS (`ModFixes/LoudClips.cs`, copies
  of vanilla clips left out); both generated from the measurement. Otherwise the clip is measured once from its samples when the
  game can read them (an uncompressed clip up to 30 s, which includes the .wav files sound-replacer mods load); a compressed clip
  reads as zeros and stays unknown. An unknown clip is left as it is.
- **`AudioSource.Play()`, `Play(ulong)`, `PlayDelayed(float)`, `PlayScheduled(double)`**: two prefixes, one that runs first (notes
  the source's clip) and one that runs last, after any sound replacer's own prefix (LCSoundTool swaps the clip there). A clip that
  changed in between, from a vanilla clip to one that isn't, is a replacement, and is remembered as one. When the sound could go
  over its ceiling, the source goes on a watch list and its volume is turned down now. A `LateUpdate` (one hidden object of ours)
  turns it back down whenever a mod raises it, which is how SCP-498's five-minute ramp (`CalculateVolumes`) is held at the ceiling.
  When the source changes clip, or has been stopped for 10 seconds, it leaves the list and gets back the volume its mod last asked
  for (only if the volume is still the one we set).
- **`AudioSource.PlayOneShot(AudioClip, float)`** (prefix): lowers the volume scale so the one-shot stays under its ceiling; a
  modded object's one-shot of an unknown clip is never played above volume scale 1. **`PlayOneShot(AudioClip)`** (prefix): the same,
  through the two-argument one. **`AudioSource.PlayOneShotHelper`** (the engine call both end in; prefix, last): LCSoundTool swaps a
  one-shot's clip here, so a clip that changed since `PlayOneShot` is held to the game sound it replaces. If that engine method
  can't be patched, the log says so and only replaced one-shots go uncaught. `AudioSource.PlayClipAtPoint` plays through `Play()`,
  so it's covered too.
- **Left alone:** voice chat (any component from Dissonance), Mirage's voice copies, the boombox (`BoomboxItem`), and sounds from our
  own mods (Company R&D, Pegasus in a Jar, Crew Expendable, Ship Painter, our forks, ...). The helper component LCSoundTool puts on
  the game's play-on-awake sources doesn't make them modded.
- Not counted: distance, the mixer and the player's volume setting (they apply to every sound alike). Small engine methods like
  `Play()` can in principle be compiled into a caller before the patch (inlined), and such a call isn't seen; the watch list
  still catches the source the next time it's played through a patched method. Each player's game does its own turning down.

**Measured in the game** (2026-12-06, Release build, one player on a copy of the friends pack, Blame Finder and the core
essentials in it; a local test plugin played known loud clips through new sources and read back the volume or one-shot scale; the
level is the clip's loudest 0.4 s plus 20·log10(volume × scale)). [Part off](test-logs/2026-12-06-0118-solo-off): every sound at
volume 1. [Part on](test-logs/2026-12-06-0118-solo-on):

| Sound (mod) | How it played | Clip level | Off | On (volume) | On (level) | Ceiling |
|---|---|---|---|---|---|---|
| `Laugh2` (CreepyGirl through CustomSounds / LCSoundTool, replacing the Ghost girl's -26.74 dBFS `Laugh2`) | `Play()` on a game object; swapped by LCSoundTool | -20.07 (measured from the .wav) | -20.1 | 0.655 | -23.7 | replacement: -26.7 + 3 |
| the same | `PlayOneShot`; swapped in `PlayOneShotHelper` | -20.07 | -20.1 | scale 0.655 | -23.7 | replacement: -26.7 + 3 |
| `death2 1` (men_stalker) | `Play()` on a modded enemy | -3.52 | -3.5 | 0.644 | -7.3 | enemy -7.34 |
| `alarmcurse` (Emergency Dice) | `PlayOneShot` on a modded item | -3.56 | -3.6 | scale 0.591 | -8.1 | item -8.13 |
| `HarpMusic3` (Haunted Harpist, 135 s) | `Play()`, looping | -7.08 | -7.1 | 0.605 | -11.4 | music -11.44 |
| `dawg` (Emergency Dice) | `Play()`, flat (2D) | -2.68 | -2.7 | 0.357 | -11.6 | UI -11.62 |
| `breathingHaste` (men_stalker, 20 s) | `Play()`, looping, 3D | -4.16 | -4.2 | 0.786 | -6.3 | ambience -6.25 |
| `BerthaBoomLouder` (Surfaced) | `Play()`, 3D | -1.62 | -1.6 | 0.587 | -6.3 | other -6.25 |
| `ShotgunBlast2`, `HighAction1` (vanilla) | `Play()` on a game object, 3D and 2D | -8.13, -31.41 | as is | 1.000 | as is | left alone |

A mod setting the music source's volume back to 1 was turned down again within two frames (0.605). A two-copy LAN run on one PC ([log](test-logs/2026-12-06-0118-lan), a 41-mod profile with these mods, Blame Finder and the core essentials) gave the same volumes on the host and the guest. The smoke test
(new save, land, die, take off) passed in every run, with no error from this part.
Files: `src/ModpackHarmonizer/ModFixes/LoudnessCap.cs`, `src/ModpackHarmonizer/ModFixes/LoudClips.cs`, `src/ModpackHarmonizer/ModFixes/VanillaClips.cs`. Checked: Automated runs only (2026-12-06), see the table above. Code read: the game's `UnityEngine.AudioModule` (`AudioSource`, `AudioClip`), our LCSoundTool v81 fork (`AudioSourcePatch`: where it swaps clips) and the decompiled `SCP498Behavior`; the levels are the 2026-12-05 measurement (`friends-pack/loudness-2026-12-05.md`, not in this repo), redone on 2026-12-06 for the game's files and the mods added since.
Since 0.1.33, an interior's "first time inside" music (the clip the game plays on `HUDManager.UIAudio` the first time a player enters that interior, `dungeonFlowTypes[i].firstTimeAudio`) gets the replacement rule against the game's own interior stingers (loudest: Stinger_EnterMineshaft, -21.79 dBFS), so at most 3 dB louder. Found on the play night of 2026-12-12 (the owner: "the pool rooms interior has loud music, at least when I first go in"): LiminalPools 1.0.17's IntroStinger2 is 26 s at -14.26 dBFS, now about -18.8.
<!-- /part: loudnesscap -->

## ShipInventory chute blocked tip
<!-- part: chuteblocked -->
[ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) 2.0.10 (LethalCompanyModding, plugin `org.lethalcompanymodding.shipinventoryupdated`; still its newest
release on 2026-12-06). Queue 5fc, the user's words (2026-12-06): "there should be an error info where the prompt would be saying the chute is
blocked. The behavior we were seeing is 'look at chute, no prompt at all'", then "Something was blocking it, but it wasn't
intersecting at all. So the MPH fix is the way to go."

**The problem.** `ShipInventoryUpdated.Scripts.ChuteRetrieve.FixedUpdate` looks for anything on the Props layer in a box at the
chute's tray (`Physics.OverlapBoxNonAlloc` into its one-slot `_buffer`) and, while there is something, moves the store trigger to
the "Ignore Raycast" layer, so your look ray passes through it (the item in the tray can be grabbed) and the chute shows nothing at
all. The box is bigger than the tray looks, so the blocker can be an item that doesn't seem to touch the chute.

**What this part does** (setting **ShipInventory chute blocked tip - General / Enabled**, on by default; nothing without
ShipInventoryUpdated). Nothing in the chute changes. A postfix on `ChuteRetrieve.FixedUpdate` notes which chute is blocked and by
what (the item's name from `_buffer`, else the object's name). A postfix (last) on `PlayerControllerB.SetHoverTipAndCurrentInteractTrigger`,
for your own player only, when the game found nothing to show (no trigger, empty tip): if your look ray (`interactRay`, within
`grabDistance`) meets a blocked chute's trigger and nothing in `interactableObjectsMask` is nearer (no tip through a wall), it shows
the game's own crosshair tip `[Chute blocked: take out the Soccer ball]` (the stylebook's state form, no icon). Looking at the
blocking item itself still shows `Grab : [E]`. Each player's game does its own; nothing is sent.
Files: `src/ModpackHarmonizer/ModFixes/ChuteBlocked.cs`.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) | 2.0.10 | `org.lethalcompanymodding.shipinventoryupdated` | Automated runs (2026-12-06, [one player](test-logs/2026-12-06-0116-solo3), [two-copy LAN](test-logs/2026-12-06-0116-lan)): chute bought, a Soccer ball put in its tray; from where the game's own ray hovers the chute: `[Nothing to store]` before, `[Chute blocked: take out the Soccer ball]` while blocked, `[Nothing to store]` again once it was taken out; from behind the ship wall: no tip. Code read: its source (`ChuteRetrieve.cs`, `ChuteTrigger.cs`, `InteractionHelper.cs`) |
<!-- /part: chuteblocked -->

## Light cookie overflow
<!-- part: cookieatlas -->
Lethal Company itself (v81, HDRP), with moons and items that bring many lights. Queue 5fq, the user's pick (2026-12-06): "Wait, queue
both": extra lights drop the cookie and draw plain, the nearest keep theirs; never a bigger atlas (video memory).

**The problem.** HDRP packs the cookie (the pattern a flashlight or lamp throws) of every visible light into one atlas each frame:
`LightCookieManager.NewFrame` forgets the last frame's requests, `ReserveSpace` asks a place for each cookie, and when they don't fit,
`LayoutIfNeeded` re-packs them (`PowerOfTwoTextureAtlas.RelayoutEntries`). If that fails too, it logs `No more space in the 2D Cookie
Texture Atlas. To solve this issue, increase the resolution of the cookie atlas in the HDRP settings.` and sets `m_NoMoreSpace`,
and lights whose cookie found no place draw with a broken one, every frame. A guest's log of 2026-12-06 has it 355 times on 84 Junic.

**What this part does** (setting **Light cookie overflow - General / Enabled**, on by default). A postfix on
`UnityEngine.Rendering.HighDefinition.LightCookieManager.LayoutIfNeeded` reads `m_NoMoreSpace`. When it is set (once per frame at
most), it lowers how many lights may keep a cookie by a fifth (at least one), finds every light with a cookie
(`FindObjectsOfType<Light>`, only on those frames; directional lights, the sun and moon, are never touched), sorts them by
distance from the camera you're looking through (`StartOfRound.activeCamera`), and sets `Light.cookie` to none on the farthest
ones, keeping the old cookie to give back. It fits within a few frames. Every 2 seconds, while some draw plain, the nearest ones
are picked again as you move. When the ship leaves (`StartOfRound.ShipHasLeft` postfix), every cookie is given back and the limit
is lifted. A light whose cookie another mod changed meanwhile is left as it is. The game's own error line still shows for the
frames before it fits, and the part logs a warning on the first three overflows (then every hundredth). The atlas size is not
changed. Each player's game does its own; nothing is sent.
Files: `src/ModpackHarmonizer/ModFixes/CookieAtlas.cs`.

Checked (2026-12-06, [one player](test-logs/2026-12-06-0116-solo3), [two-copy LAN](test-logs/2026-12-06-0116-lan), [parts off](test-logs/2026-12-06-0116-lan-off)): 64 test spot lights, each with
its own 512x512 cookie, in view on 41 Experimentation. On: errors per second over 10 s `[15, 0, 0, 0, 0, 0, 0, 0, 0, 0]`; 60 lights
drew plain and the 4 nearest kept their cookie. Off: the error every frame for the whole 10 s (see Testing).
<!-- /part: cookieatlas -->

## Scrap gone before its value is sent
<!-- part: gonescrap -->
Lethal Company itself (v81), with any mod that spawns scrap and sends its value with the game's
`RoundManager.SyncScrapValuesClientRpc(NetworkObjectReference[], int[])`. Seen 2026-12-13 (queue 30): three SCP-323 copies from
Heavy Item SCPs (ids 430-432) were despawned before that sync ran, and the game logged `Failed to get networkobject reference for
scrap` for each, on the host and on every guest.

**The fix.** A prefix on that method takes out each item whose reference no longer resolves to a spawned `NetworkObject`
(`TryGet` fails, or `IsSpawned` is false), with its value, before the host sends and before each game sets the values. The rest
goes through unchanged; when nothing is gone the arrays aren't touched. Each left-out item is logged once at debug level
(`Scrap value sync: item N is already gone; left out`). Nothing is sent. Settings: General / Enabled (on). Checked in code only.
<!-- /part: gonescrap -->

## Late join on a modded moon
<!-- part: latejoinscene -->
[LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/) 1.7.13 moons, with a mod that lets
players join while the ship is landed ([LateLanding](https://thunderstore.io/c/lethal-company/p/Tweenz/LateLanding/) 1.0.5) and
[DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/) 0.9.27. Seen in live play, 2026-12-18: the ship was landed
on 112 Aquatis (sfDesat's Aquatis 2.2.8), a guest left and someone joined as client 4 ("Late joiner 4 approved while landed"). The
host logged once `Exception: Scene 'Assets/LethalCompany/Mods/sfDesat/AquatisPlanetScene.unity' couldn't be loaded because it has not
been added to the build settings scenes in build list` (from `DawnNetworkSceneManager.HashFromScene` <-
`NetworkSceneManager.SceneHashFromNameOrPath` <- `SynchronizeNetworkObjects` <- `NetworkConnectionManager.HandleConnectionApproval`),
then `ArgumentException: An item with the same key has already been added. Key: 4` from `AddClient` every frame. Client 4 never got
in (Host Lifeline later dropped it as silent), and the error kept repeating every frame, back in orbit too and after that drop
(30,715 times by 16:59:30), until the host hosted again. Other players could still join in orbit.

**Why** (decompiled code):
- LethalLevelLoader registers the scenes in its moon bundles by **name**: `LethalBundleManager.NetworkRegisterCustomScenes` passes
  `AssetBundleInfo.GetSceneNames()` (the name cut from each path) to `NetworkScenePatcher.AddScenePath`; its `GenerateScenesInBuild`
  hook adds `XXHash32(name)` to Netcode's `HashToBuildIndex`, and its IL hook on `SceneHashFromNameOrPath` looks the argument up in
  `scenePathToBuildIndex`, keyed by those names. A landing asks by name (`LoadScene(sceneName)`), so landing works.
- A joining client is sent every loaded scene by `NetworkSceneManager.SynchronizeNetworkObjects`, which asks
  `SceneHashFromNameOrPath(scene.path)`, the **full path**. DawnLib's hook only knows scenes registered with DawnLib
  (`CustomMoonSceneInfo` registers the full path, so DawnLib's own moons work); LethalLevelLoader's lookup has only the name; Unity's
  build list doesn't have it. So Netcode throws. The game's own moons (in the build list) and DawnLib moons are not affected;
  **every LethalLevelLoader moon from a bundle is**, for anyone joining while it's loaded.
- `HandleConnectionApproval` had already run `AddClient` (and `RemovePendingClient`, which stops the join's time-out).
  `ProcessPendingApprovals` catches the exception and logs it, but only takes finished approvals off `ClientsToApprove`, so the
  next frame it tries again and `AddClient` throws on the client already in `ConnectedClients`, every frame, for good.

**The fix** (setting **Late join on a modded moon - General / Enabled**, on by default; does nothing unless LethalLevelLoader or
DawnLib is installed):
- A finalizer on `NetworkSceneManager.SceneHashFromNameOrPath(string)`: only when it threw for a full scene path (`.../Name.unity`),
  it asks again with the scene's name and uses that hash, the one the landing used and every game already knows. If the name isn't
  known either, Netcode's error goes on unchanged. Logged once per scene.
- A safety net, a finalizer on `NetworkConnectionManager.HandleConnectionApproval(ulong, ConnectionApprovalResponse)`: when letting a
  client (never the host itself) in throws on the host, for any reason (the first error, or the "same key" retry), the error is logged
  once with the exception and the join counts as handled, so `ProcessPendingApprovals` takes it off `ClientsToApprove` instead of
  retrying every frame. A postfix on `ProcessPendingApprovals` then disconnects that client with Netcode's `DisconnectClient`
  (which takes the half-added client out of `ConnectedClients`, `ConnectedClientsList`, `ConnectedClientIds`, the transport and the
  pending list), and takes out anything still left in those lists, so no half-added client stays behind. The player can join again.

**Not fixed:** whether the joiner's game can load the moon's scene (LethalLevelLoader has to have that moon's bundle loaded there).
If it can't, LateLanding gives up on its own ("the moon (...) never loaded on this game") and asks them to rejoin.
Files: `src/ModpackHarmonizer/ModFixes/LateJoinScene.cs`. **Code only, not run in the game yet** (see Testing).
<!-- /part: latejoinscene -->

## EnemyLoot spoon with other items
<!-- part: spoondamage -->
[EnemyLoot](https://thunderstore.io/c/lethal-company/p/N4ghtwolf/EnemyLoot/) 0.3.4 (`SilasMeyer.EnemyLoot`). Its
`EnemyLoot.Behaviours.SpoonDamagePatch.Patch(PlayerControllerB, int)`, a postfix on `PlayerControllerB.DamagePlayer`, should give the
damage back while an active spoon is held: `if (held != null && (held as SpoonBehaviour).IsSpoonActive)`. When the hurt player holds
anything that isn't the spoon, `as` gives null and `IsSpoonActive` throws a `NullReferenceException` (IL_0013: `isinst SpoonBehaviour`
then `callvirt get_IsSpoonActive`). A postfix that throws also ends whatever called `DamagePlayer`. Live play, 2026-12-18 (9 times):
Surfaced's `UrchinAI.OnCollideWithPlayer`, Fair AI's turret code, and UsualScrap's `RoseScript.PocketItem` (from `SwitchToItemSlot` in
`GrabObjectClientRpc`, so the host's grab stopped halfway).

**The fix.** A prefix on that postfix: when the player holds something (the same reference check EnemyLoot makes) that isn't EnemyLoot's
`SpoonBehaviour`, EnemyLoot's postfix is skipped; it would do nothing for that item anyway. With the spoon, or nothing held, it runs
unchanged. Settings: General / Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/SpoonDamage.cs`. **Code only, not run in the game yet.**
<!-- /part: spoondamage -->

## SCP-939 stuck spots
<!-- part: scp939spots -->
[SCP-939](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP939/) 1.0.4 (ProjectSCP, plugin `project_scp.scp939`). The owner's words
(2026-12-23): "scp 939 seems particularly given to getting stuck in corners". Read in the decompiled mod and its bundle (`scp939`):
- **Not its size.** `NavMeshAgent`: type 0, radius 0.3, height 1.31, high-quality avoidance, root scale 1. **Stopping distance 0.**
- **The noise state never ends.** `DoAIInterval` state 1 sends `SetDestinationClientRpc(lastNoisePosition)` every AI tick and goes back to
  state 0 only when `Vector3.Distance(lastNoisePosition, position) <= 0.1` (3D), or to state 2 on a second noise. `lastNoisePosition` is
  the noise plus up to 2 m of random offset (`GetClosePositionToPosition`, not put on the nav mesh), so often inside a wall or corner, or
  above the floor; `SetDestinationToPosition` takes the nearest reachable point, and the 939 stands there for good.
- **Exactly zero.** State 2 without a target (in `Update`) and pack followers in state 0 pick a new spot only at `remainingDistance <=
  stoppingDistance` = 0 (followers also have a timer; state 2 doesn't).
- **Followers.** Non-chief 939s walk to random unsnapped points within 10 m of their chief; a stuck chief holds the pack.
- **The fix.** `SCP939EnemyAI.Start` postfix: `agent.stoppingDistance` 0.4 (it was 0; its hitbox still reaches whoever it chases).
  `SCP939EnemyAI.DoAIInterval` postfix, owner only, state 1: within 1 m of `lastNoisePosition` on the floor (and 2.5 m in height), or
  standing within 0.5 m for 3 s with `remainingDistance <= 0.5` → `SwitchToBehaviourState(0)` and `InstantiateFogServerRpc` if
  `makeSmokeTimer <= 0`, as the mod does on arriving.
- **Extermination Crew** 0.4.43's stuck nudge also covers 939 (it fires for it: walk speed, no target, not still by design), and holds its
  destination against the mod's per-tick `SetDestinationClientRpc` while the nudge lasts.
- Not changed, noted: the per-tick `SetDestinationClientRpc` to every player in state 1 (network chatter, harmless).
Settings: **SCP-939 stuck spots - General / Enabled** (on). Files: `src/ModpackHarmonizer/ModFixes/Scp939Spots.cs`. **Code only, not run in the game yet.**
<!-- /part: scp939spots -->

## ShipInventory lost items
<!-- part: chuteids -->
[ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) 2.0.10 (plugin `org.lethalcompanymodding.shipinventoryupdated`).
Queue "D35 night findings" (2026-12-23 play night, at the Company): "Tried to spawn '<garbage bytes>', but no item could have been found for it".
Read in its source (`Helpers.API/ItemIdentifier.cs`, `Dependencies.LethalLib/Dependency.cs`, `Scripts/ChuteRetrieve.cs`):
- **The garbage bytes are the id itself.** Each stored entry keeps only `SHA256(name)` read back as text and cut to 29 bytes
  (`FixedString32Bytes`). The name is `modName/itemName` for an item in LethalLib's lists (ShipInventoryUpdated copies those lists once,
  the first time it is asked) and the plain `itemName` for any other item. Taking an entry out works the id out again for LethalLib's items
  and for `StartOfRound.allItemsList`. An entry is lost whenever the id it went in with isn't one of those any more: a LethalLib item that
  wasn't in the copied lists when it went in (stored under its plain name, looked for under `modName/itemName`), the other way round, or an
  item that isn't in `allItemsList`. The entry is already off the list by then, so it is gone; the others still come out (the spawn queue
  carries on).
- **That night's id** is the hash of the plain name `Body` (checked by hashing every item name in the log): Crew Expendable's bodies (a
  LethalLib item named "Body") and players' own bodies have that name. Neither the chute nor Pegasus's unload stores a player's body
  (both refuse `RagdollGrabbableObject`); Crew Expendable's bodies are stored by both. Nothing in the night's log was stored under that id,
  so the entry came from the save file.
- **The fix.** A postfix on `ItemIdentifier.GetItem(string)`, only when ShipInventoryUpdated found nothing: it works the id out the same way
  (same hash, same fixed string) for every loaded `Item` (`allItemsList` and `Resources.FindObjectsOfTypeAll<Item>()`), each under its plain
  name and, for LethalLib's items, under `modName/itemName`, and returns the match, preferring an item that can be spawned and isn't a
  player's body, then one in `allItemsList`. Each id is looked for once a session; one log line for each found (or still lost) id.
Settings: **ShipInventory lost items - General / Enabled** (on). Files: `src/ModpackHarmonizer/ModFixes/ChuteIds.cs`. **Code only, not run in the game yet.**
<!-- /part: chuteids -->

## NiceChat and texts with no font
<!-- part: nicechatfont -->
[NiceChat](https://thunderstore.io/c/lethal-company/p/taffyko/NiceChat/) 1.2.7 (plugin `taffyko.NiceChat`). Queue "D35 night findings": a
NullReferenceException in `PlayerControllerB.Update`, 20 times. The stack: NiceChat's `Player_Update` postfix sets its chat's
`ScrollRect.verticalNormalizedPosition`, which calls `Canvas.ForceUpdateCanvases`, which rebuilds the TextMeshPro texts waiting for it; one
of them (a world-space `TextMeshPro` of another mod) has no font asset and TMP throws in `MaterialReference`'s constructor. NiceChat only
asked for the redraw, but its exception leaves `Update`, so the postfixes after it don't run that frame.
The fix: a finalizer on NiceChat's `Player_Update`. Only for a NullReferenceException thrown inside TMPro, it gives every text with no font
the game's default TMP font (else the chat's font), names each in the log, and drops that exception. Any other exception is passed on.
Settings: **NiceChat and texts with no font - General / Enabled** (on). Files: `src/ModpackHarmonizer/ModFixes/NiceChatFont.cs`. **Code only, not run in the game yet.**
<!-- /part: nicechatfont -->

## Texts with no font
<!-- part: textfontguard -->
A guard against any mod. Queue 15.10d: `NullReferenceException` in `TMPro.MaterialReference..ctor` <- `TextMeshPro.SetArraySizes` <-
`ParseInputText` <- `GetPreferredValues` <- `TextMeshPro.Rebuild` <- `TMP_UpdateManager.DoRebuilds`, in bursts at each lobby load: some mod's
world-space `TextMeshPro` has no font asset. Whatever asks for the redraw gets the exception (NiceChat's chat scroll in the D35 logs).

**What this part does** (setting **Texts with no font - General / Enabled**, on by default). A prefix (first) on `TextMeshPro.Rebuild` and
`TextMeshProUGUI.Rebuild`: a text whose font is null gets `TMP_Settings.defaultFontAsset` (else the chat's font), with a warning naming it
(path, scene, the non-Unity components on it and its parents with their assemblies, the first 40 characters of its text). Texts with a font
aren't touched. Files: `src/ModpackHarmonizer/ModFixes/TextFontGuard.cs`. **Code only, not run in the game yet.**
<!-- /part: textfontguard -->

## Moon filter words
<!-- part: filterwords -->
[LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/) 1.7.13 (plugin `imabatby.lethallevelloader`). Queue
"Freeze Ray not buyable by name": its moons page makes one FILTER noun per moon content tag (`TerminalManager.CreateTerminalEventNodes("Filter", tags)`:
FREE, PAID, WASTELAND, VALLEY, CANYON, TUNDRA, MARSH, MILITARY, ROCKY, COMPANY, modded tags, and PRICE, WEATHER, NONE), each with `defaultVerb` =
FILTER. The game's `Terminal.ParseWord` cuts the typed word down to match ("freeze" -> "free"), so an item or command whose first word starts with a
tag word, with no longer keyword, opened the moons filter.

**What this part does** (setting **Moon filter words - General / Enabled**, on by default). A postfix (last) on `ParseWord`: only when the result is a
FILTER noun (not a verb, `defaultVerb.word == "filter"`) and the typed word is longer than it, the search is redone without the FILTER nouns (verbs
skipped after a verb, an exact word first, else the keyword sharing the longest start, more than `specificityRequired` letters) and that, or nothing,
is returned. FREE, FRE and FILTER FREE work as before. Files: `src/ModpackHarmonizer/ModFixes/FilterWords.cs`. **Code only, not run in the game yet.**
<!-- /part: filterwords -->

## Men stalker roaming
<!-- part: menstalkerroam -->
[men_stalker](https://thunderstore.io/c/lethal-company/p/YaBoiDucki/men_stalker/) 3.1.2 (plugin `snickerbarYaboiDucki.menstalker_yaboiduckisnickerbar`).
Queue "D35 night findings": a NullReferenceException in `Menstalker_ybdkSKB.DoAIInterval`, 4 times. Decompiled: in its roaming state, when the
nearest player crouches or walks within 14 m, it switches to stalking and then reads `roamMap.inProgress` with no null check; `roamMap` is
never set (its own `StartSearch` call passes `roamMap = null`), so that line always throws, after the switch. Its other use checks for null.
The fix: a prefix on `DoAIInterval` gives `roamMap` an empty `AISearchRoutine` (not in progress) while it is null, so that check reads "not
in progress", the same as its null-checked twin. Nothing else changes.
Settings: **Men stalker roaming - General / Enabled** (on). Files: `src/ModpackHarmonizer/ModFixes/NiceChatFont.cs`. **Code only, not run in the game yet.**
<!-- /part: menstalkerroam -->

## SpectateEnemies zoom with no camera
<!-- part: spectatezoom -->
[SpectateEnemies](https://thunderstore.io/c/lethal-company/p/AllToasters/SpectateEnemies/) 2.9.1 (plugin `SpectateEnemy`). Queue "D35 night
findings": a NullReferenceException in `SpectateEnemies.LateUpdate`, 2 times. The IL offset (0x261) is its last statement, the zoom:
`spectateCameraPivot.GetComponentInChildren<Camera>().transform.localPosition = ...`; there was no camera under the pivot that frame.
The fix: a finalizer on `LateUpdate` that drops only that exception (a NullReferenceException while the local player's spectate pivot has no
camera under it), so only the zoom is skipped for that frame. Any other exception is passed on.
Settings: **SpectateEnemies zoom with no camera - General / Enabled** (on). Files: `src/ModpackHarmonizer/ModFixes/NiceChatFont.cs`. **Code only, not run in the game yet.**
<!-- /part: spectatezoom -->

## LethalPlaytime v81 fixes
<!-- part: lethalplaytime -->
[LethalPlaytime](https://thunderstore.io/c/lethal-company/p/Nuclear_Fox/LethalPlaytime/) 1.3.6 (plugin `Nuclear_Fox.LethalPlaytime`) and
[SmilingCritters](https://thunderstore.io/c/lethal-company/p/Nuclear_Fox/SmilingCritters/) 2.1.2 (`Nuclear_Fox.SmilingCritters`), both
deprecated by their author in 2024. Neither has a licence, so nothing of theirs is copied or shipped here: both must be installed from
Thunderstore, and every change below is made at load time, by name. Don't also install JET's PlaytimeAndCrittersFix or
Lethargique_Creatures (they patch the same things; PlaytimeAndCrittersFix lists StarlancerAIFix as incompatible).
- **Calls and RPCs** (in the preloader's [v81 call fixer](#v81-call-fixer), which this part's setting switches for these two DLLs):
  LethalPlaytime: 6 x `TargetClosestPlayer`, 3 x `ChooseFarthestNodeFromPosition`, 3 x `HasLineOfSightToPosition`, 2 x
  `PlayerIsTargetable`, 2 x `DropAllHeldItems`, four RPC lists (Huggy Wuggy, Miss Delight, Boxy Boo, Crawling Dogday...). SmilingCritters:
  2 x `TargetClosestPlayer`, 3 x `ChooseFarthestNodeFromPosition`, 1 x `HasLineOfSightToPosition`, its RPC list. `Assembly.Location` points
  at the original DLL, so their asset bundles (`lethalplaytime`, `smilingcritters`) load from their own folders; they aren't copied
  into the cache (about 170 MB).
- **Miss Delight's door check.** LethalPlaytime's postfix on `DoorLock.OnTriggerStay` (`LethalPlaytime.DoorLockMissDelight.OnTriggerStay`)
  reads the collider's parent and the door's third parent with no null check, so it throws a NullReferenceException on every physics
  frame for colliders or doors without them (modded doors). A prefix on that postfix skips it when that chain isn't there (it can't be
  Miss Delight at such a door).
- **Miss Delight's light flicker.** `MissDelightAI.fastFlickerLights` runs from an animation event, several times a second while she
  walks near you, and calls `RoundManager.FlickerLights` each time (frame drops on v81). A prefix lets it run at most once a second.
Still as the author made them: Huggy Wuggy, Miss Delight and Boxy Boo can't be killed; `DropAllHeldItems` in the grab RPCs runs on each
player's own game.
Settings: **LethalPlaytime v81 fixes - General / Enabled** (on; off: both load as they are). Files: `src/ModpackHarmonizer/ModFixes/LethalPlaytime.cs`,
`src/ModpackHarmonizer.Preloader/CallFixer.cs`. **Checked offline only** (every game reference in the fixed copies resolves on v81 with
LethalLib 1.2.0); not run in the game yet.
<!-- /part: lethalplaytime -->

## No interior twice in a row
<!-- part: interiorrepeat -->
[LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/) 1.7.13 (plugin `imabatby.lethallevelloader`).
The owner's words (2026-12-23): "make sure that we never get the same interior twice in a row if we have any modded interiors installed".
Read in the decompiled LethalLevelLoader 1.7.13, DawnLib 0.9.27 and the game:
- **Where the interior is picked.** LethalLevelLoader's transpiler on `RoundManager.GenerateNewLevelClientRpc` swaps the game's
  `GenerateNewFloor` call for `DungeonLoader.SelectDungeon` on moons with `spawnEnemiesAndScrap` (the Company building has no interior and
  never gets there). On the host that calls `LethalLevelLoaderNetworkManager.GetRandomExtendedDungeonFlowServerRpc`, which takes
  `DungeonManager.GetValidExtendedDungeonFlows(level)` (every vanilla and custom `ExtendedDungeonFlow` with a non-zero
  `LevelMatchingProperties.GetDynamicRarity`; DawnLib hooks that for its own weights) and sends the flow names and weights to everyone
  (`SetRandomExtendedDungeonFlowClientRpc`). Each game puts that list in the moon's `dungeonFlowTypes` and runs the game's
  `GenerateNewFloor`, which picks by weight with `LevelRandom` (the shared map seed), so all games pick the same flow.
- **The fix.** A postfix on `GetValidExtendedDungeonFlows`, only while the host runs that server RPC (a prefix/finalizer pair on it
  counts), removes the last interior's entries from the returned list when another entry with a weight above 0 is left. The pick is then
  made from the others with their own weights: the same odds as picking again until it differs. With no other choice the list is left
  alone (logged). The changed list is what goes to everyone, so every game still picks the same interior. It removes the entries rather
  than setting their weight to 0 because DawnLib's `GenerateNewFloor` hook (`UpdateDungeonWeightOnLevel`) rewrites the weights of the
  entries in the list, and because the game's weighted pick can fall back to a plain random index.
- **Only with modded interiors:** `PatchedContent.CustomExtendedDungeonFlows` not empty, checked at each pick (LethalLevelLoader
  registers bundle interiors after the plugins load).
- **The last interior:** a postfix on `RoundManager.GenerateNewFloor`, host only, not at the Company, keeps the generated flow's name
  (`dungeonGenerator.Generator.DungeonFlow.name`, the name LethalLevelLoader sends) in the save file under the ES3 key
  `ModpackHarmonizer_LastInterior` (`GameNetworkManager.currentSaveFileName`), so it holds after a reload and each save file has its own.
- One log line each time it picks again ("The last interior was ...: picking again from the other N ...").
Settings: **No interior twice in a row - General / Enabled** (on). Files: `src/ModpackHarmonizer/ModFixes/InteriorRepeat.cs`. **Code only, not run in the game yet.**
<!-- /part: interiorrepeat -->

## SCP-682 pathfinding
<!-- part: scp682path -->
[SCP-682](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP682/) 1.0.6 (ProjectSCP, plugin `ProjectSCP.SCP682`). The owner's words
(2026-12-23): "it's a very large model, and it keeps getting stuck on stuff". Read in the decompiled mod and its asset bundle (`scp682assets`):
- **The agent.** The prefab's `NavMeshAgent`: agent type 0 (the only one the moons are baked for), radius 0.6, height 1.7, speed 3.5,
  acceleration 9, stopping distance 1, low-quality obstacle avoidance, priority 50. `SCP682AI.ChangeEnemyScaleTo` scales the whole enemy
  (root transform) to 2.3 inside and 4 outside (`GetTargetScale`), and Unity scales an agent's radius and height with its transform: inside it
  avoids as a 1.4 m-radius agent, outside a 2.4 m one, on a nav mesh baked for a human-sized agent. Its paths fit; its avoidance doesn't. A
  closed door is a non-carving `NavMeshObstacle` until it opens, and every monster it meets in a hall is an agent to avoid: both push it back
  from much further away, and two monsters meeting in a corridor can both stop for good.
- **The movement code.** Each state (`WanderThroughEntranceState`, `AtFacilityWanderingState`, `InvestigatePlayerState`, `AttackPlayerState`,
  `AttackEnemyState`...) sets a destination and only reacts when `SetDestinationToPosition(..., true)` finds no path. Standing still with a
  path is never noticed. Doors are bashed only in the chase states (`DoorDestroyerCollider`); wandering, it waits for the game's own enemy door
  opening (`DoorLock.OnTriggerStay`, its `EnemyAICollisionDetect`).
- **The fix**: a postfix on `SCP682AI.Start` adds `Scp682Unstick` to each one.
  - Every game, every frame: `agent.radius = AgentRadius / max(|lossyScale.x|, |lossyScale.z|)`, so its avoidance radius is `AgentRadius`
    world metres (0.6, the prefab's own value) at any size, during the scale changes too.
  - Its owner, twice a second: with the agent on, on the mesh, not stopped, speed 0.5 or more, a path (not pending), more than stopping distance
    + 1.5 m to go, no special animation (alone or with a player), not stunned, not roaring, and not in `OnShipAmbushState`,
    `FromAmbushJumpPlayerState`, `DragPlayerState` or `DeadTemporarilyState`: if it stays within 0.5 m for `StuckSeconds` (3), step 1 is
    `ResetPath` + `SetDestination` to the same spot; steps 2-4 move it (`Warp`) up to 1.5 m toward its next corner (`steeringTarget`), cut
    short by `NavMesh.Raycast` at a mesh edge, then the same destination again; after step 4 it waits 10 s. Moving more than 1.5 m starts over.
  - An error turns the help off for that one SCP-682 (logged once); it then moves as before.
- **Extermination Crew** (0.4.42) nudges stuck inside monsters toward the main entrance; it skips any monster with a component whose class
  name ends in `Unstick`, so SCP-682 is left to this part.
Settings: **SCP-682 pathfinding - General / Enabled** (on), **AgentRadius** (0.6 m, 0.3-2.5), **StuckSeconds** (3, 1-15); the last two work at
once. Files: `src/ModpackHarmonizer/ModFixes/Scp682Path.cs`. **Code only, not run in the game yet.**
<!-- /part: scp682path -->

## SCP-1507 flock orders
<!-- part: scp1507flock -->
[SCP-1507](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP1507/) 1.1.5 (ProjectSCP, plugin `ProjectSCP.SCP1507`). The owner keeps
the big flocks (the flock size setting is untouched) and asked that their spawning and movement be spread out. From the decompiled mod:
- **Spawning is already spread out.** An Alpha spawns at most one flamingo per AI tick (`Scp1507Alpha.DoAIInterval` state 1 rolls
  "Spawn speed flamingo", 4%, every 0.2 s: about one every 5 s), with one `SpawnEnemyGameObject` each. Nothing spawns a flock in one go.
- **The AI ticks don't line up.** Each flamingo's AI timer starts when it spawns, and the game adds ±0.015 s to every tick
  (`EnemyAI.Update`), so they're spread over frames already.
- **The orders were N².** `Scp1507Alpha.StartCrusade` (a target found: the flock charges) and `StopMoving` (the target lost: it stops)
  each run `FindObjectsOfType<Scp1507>()` and start one `OrderCrusade` / `OrderStop` coroutine per flamingo found, but the loop variable
  isn't used: the coroutines are all the same. Each runs `FindObjectsOfType` again and walks every flamingo, one every 0.1 s, calling
  `TriggerAlphaCharge` / `StopMoving(alphaId)`; a flamingo of that Alpha's flock answers with two ClientRpcs (`Walking`, and
  `SwitchToBehaviourClientRpc`) to every player. With N flamingos on the map that's N+1 `FindObjectsOfType` in the order's frame, then N
  calls on the same flamingo in one frame every 0.1 s: two Alphas of 31 send about 3,800 RPCs per order, 124 in one frame.

**The fix.** Prefixes on `StartCrusade` and `StopMoving()` start one coroutine that does what each of the identical ones did (one
`FindObjectsOfType`, then one flamingo every 0.1 s, the same call with the Alpha's id) and skip the original; `StartCrusade` still logs
"Calling Crusade!". Each flamingo gets the same order at the same moment as before, once. A flamingo destroyed before its turn is skipped
(before, every copy of the coroutine threw there and stopped). It runs where the mod's did: on the Alpha's owner (the host). Guests are
unchanged. The Alpha's death rampage (one coroutine already) is untouched. Settings: **SCP-1507 flock orders - General / Enabled** (on).
Files: `src/ModpackHarmonizer/ModFixes/Scp1507Flock.cs`. **Code only, not run in the game yet.**

Not changed, noted: each flamingo far from its target picks a new random point near its Alpha every AI tick (a path each 0.2 s), and logs
"We collided with something!" on every trigger it enters. Both are the mod's own behaviour, linear in the flock size.
<!-- /part: scp1507flock -->

## Fair AI berserk turrets
<!-- part: fairberserk -->
[Fair AI](https://thunderstore.io/c/lethal-company/p/TheFluff/FairAI/) 1.6.2 (`GoldenKitten.FairAI`) replaces `Turret.Update` with
`TurretAIPatch.PatchUpdate` and its own `BerserkFunction`. When the berserk wind-up ends it stops the turret's sound fade with
`if (field4 != null) StopCoroutine((Coroutine)field4.GetValue(turret))`: `field4` is the `FieldInfo` of `fadeBulletAudioCoroutine`,
never null, so the value isn't checked. The game's own `Turret.Update` checks the value. A turret that has never returned to detection
after firing (a fresh one, or one just switched on) has no fade, so it throws "routine is null" and the rest of that frame (bullet sound
volume, turning) is skipped. Live play, 2026-12-18: once, on the turret that went berserk after being hit (see Testing, 0.1.39).

**The fix.** A transpiler on `BerserkFunction` swaps that one `MonoBehaviour.StopCoroutine(Coroutine)` call for one that does nothing when
the coroutine is null and stops it as before otherwise. The part turns itself off if it doesn't find exactly one such call. Settings:
General / Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/FairBerserk.cs`. **Code only, not run in the game yet.**
<!-- /part: fairberserk -->

## Coroner stun grenades
<!-- part: coronerstun -->
[Coroner](https://thunderstore.io/c/lethal-company/p/EliteMasterEric/Coroner/) 2.4.2 (`com.elitemastereric.coroner`). Its
`Coroner.Patch.StunGrenadeItemStunExplosionPatch.Prefix(StunGrenadeItem __instance, ref CauseOfDeathPatchState __state)` reads
`__instance.playerHeldBy`, but the game's `StunGrenadeItem.StunExplosion(Vector3, bool, float, float, float, bool isHeldItem,
PlayerControllerB playerHeldBy, PlayerControllerB playerThrownBy, float)` is static, so `__instance` is always null. Every stun grenade
explosion throws a `NullReferenceException` there (Coroner catches it and logs "Caught exception in StunGrenadeItem.StunExplosion:Prefix"),
and a player killed by a grenade in their hand never gets Coroner's stun grenade cause of death. Live play, 2026-12-18: once.

**The fix.** A first-priority prefix (with a finalizer) on `StunExplosion` notes its `playerHeldBy` argument for the length of the call, and
a transpiler on Coroner's prefix swaps its one `ldfld GrabbableObject::playerHeldBy` for that player. A thrown grenade has no holder: Coroner
then logs its own "PlayerController was null" warning, as for anything it can't tie to a player. The part stays off if `StunExplosion` isn't
static or has no `playerHeldBy` parameter. Settings: General / Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/CoronerStun.cs`.
**Code only, not run in the game yet.**
<!-- /part: coronerstun -->

## SCP-207 dropped undrunk
<!-- part: scp207drop -->
[ItemSCPs](https://thunderstore.io/c/lethal-company/p/ProjectSCP/ItemSCPs/) 0.1.5 (`ProjectSCP.ItemSCPs`), SCP-207 (`ItemSCPs.SCP.SCP207Behavior`).
Its `DiscardItem` runs the game's `DiscardItem`, then sets `previousPlayerHeldBy.activatingItem = false` and its `useTZPItem` animation
off. `previousPlayerHeldBy` is only set in `ItemActivate(buttonDown)`, so for a bottle nobody has started drinking it is null and
`DiscardItem` throws a `NullReferenceException` (SCP207Behavior.cs:154). Live play, 2026-12-18: on the holder it ended
`GrabbableObject.DiscardItemOnClient` inside `PlayerControllerB.DiscardHeldObject`, before the drop was sent to anyone; on the host, a
player who left holding one ended `StartOfRound.OnPlayerDC` ("Error while handling player disconnect!", via `DropAllHeldItems` ->
`DropHeldItem` -> `DiscardItemOnClient`), so the rest of that disconnect never ran.

**The fix.** A prefix on `SCP207Behavior.DiscardItem`: when `previousPlayerHeldBy` is null, it is set to the player dropping the bottle
(`playerHeldBy`, still set at that point), so ItemSCPs' own reset applies to that player, as it does after a drink. Settings: General /
Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/Scp207Drop.cs`. The other ItemSCPs items' `DiscardItem` / `PocketItem` overrides
(SCP-012, SCP-1025, SCP-420-J, SCP-689) don't use a holder that can be unset; the 27 `DiscardItem` overrides in the decompiled mods of
the friends pack that read `previousPlayerHeldBy` set it in `EquipItem` first. **Code only, not run in the game yet.**
<!-- /part: scp207drop -->

## Suit change while joining
<!-- part: joinsuitchange -->
Lethal Company itself (v81), and Suit Saver 1.2.1 if installed (2026-12-18: "Unhandled RPC exception" NullReferenceException in
`UnlockableSuit.SwitchSuitClientRpc` on two joining players' games, in orbit).

**The problem.** `SwitchSuitClientRpc(playerID)` (sent to every client when anyone changes suit) reads
`GameNetworkManager.Instance.localPlayerController.playerClientId` to skip the player who changed. A joining player's game receives it
before `PlayerControllerB.ConnectClientToPlayerObject` has set its own player, so it throws; Suit Saver's postfix on the same RPC
(`SyncSuit`) reads the same field and throws too. The change is lost on that game.

**The fix.** Only on a client whose own player isn't set yet: a first prefix holds the change per player (the suit rack it came from; its
`syncedSuitID` is read when applied, so the Suits part's id matching applies) and skips the RPC's receiving half; Suit Saver's `SyncSuit` is
skipped then too. A postfix on `StartOfRound.SyncShipUnlockablesClientRpc` (the host's join sync, which sets every player's suit from the
host's list) drops what is held: the host handled those changes before building the sync, and reliable RPCs keep their order, so the sync is
newer. A postfix on `ConnectClientToPlayerObject` applies what is still held (never to the player themself), as the RPC would have, without
the sound. The host and players already in the game are never affected; no network messages. Settings: General / Enabled (on). Files:
`src/ModpackHarmonizer/ModFixes/JoinSuitChange.cs`. **Code only, not run in the game yet.**
<!-- /part: joinsuitchange -->

## SolidLib outdoor music
<!-- part: solidlibmusic -->
SolidLib 1.3.1 (2026-12-18, live play on Crystallum: "FieldAccessException: Field `SoundManager:timeSincePlayingLastMusic' is inaccessible
from method `SolidLib.Patches.SoundManager_Patch:SPlayRandomOutsideMusic_Prefix'").

**The problem.** SolidLib replaces `SoundManager.PlayRandomOutsideMusic` with a prefix that always returns false: with its `API_MoonMusic`
component on the moon it plays one of `ambientDayCues` / `ambientEveningCues`, otherwise the game's `DaytimeMusic` / `EveningMusic`. The
prefix reads and writes `timeSincePlayingLastMusic`, private in v81. SolidLib was compiled against a publicized game DLL but has no
`IgnoresAccessChecksTo` attribute, so Mono refuses the field access and the prefix throws on every call. `TimeOfDay.playSoundDelayed` (the
caller, 20 % of the time after a time-of-day sting) dies before it clears `playDelayedMusicCoroutine`, so no outdoor music plays and every
later sting that lobby is cancelled ("Already playing music; cancelled starting new music").

**The fix.** SolidLib's prefix is taken out of `PlayRandomOutsideMusic` (patching the prefix itself would need Mono to compile it, which is
what fails) and replaced: on a moon with `API_MoonMusic`, the same 200 s wait and a random cue from that moon's day or evening list; anywhere
else the game's own method runs. Two slips in SolidLib's version are not copied: the evening cue was picked by the day list's length, and an
empty list threw or replayed the last clip (now the game's own music plays). Each player's game does its own; no network messages.
Settings: General / Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/SolidLibMusic.cs`. **Code only, not run in the game yet.**
<!-- /part: solidlibmusic -->

## Soul Devourer outside type
<!-- part: souldevtype -->
Soul Devourer Enemy 1.3.5 (2026-12-18, live play on Thallasic: "Error! Enemy-to-spawn 'Soul Devourer' prefab does not have the same enemyType
set as enemy-to-spawn! Fix immediately", from `RoundManager.SpawnRandomOutsideEnemy`).

**The problem.** The mod's bundle has two `EnemyType` assets named "SoulDev" (plus "SoulDevInside" and "SoulDevDaytime"). Its outside prefab's
`SoulDevourerAI.enemyType` points to the one with enemyName "Soul_Devourer"; `LoadAsset<EnemyType>("SoulDev")` returns the other, enemyName
"Soul Devourer", which the mod gives its configured MaxCount and PowerLevel and registers with LethalLib, so that one is on the moons' lists.
The inside type and prefab match. So every outside Soul Devourer carries a type no moon knows: the game logs the error at each spawn, its power
is taken off at death by the other type's PowerLevel (the same 3 unless the mod's settings change it), and mods that look monsters up by type
miss it: Extermination Crew's danger table (`Reward.Points`), so a killed outside Soul Devourer counted 1 point in the full-clear reward
instead of its tier's. Spawn counts and Extermination Crew's spawn tiers use the moons' lists, so they were already right.

**The fix.** Once at start (Soul Devourer Enemy is a soft dependency, so it has registered by then): every type of Soul Devourer Enemy in
LethalLib's `Enemies.spawnableEnemies` whose prefab's AI points to another type gets the prefab pointed at the registered type. Same prefab,
same AI; nothing else changes. With "Can spawn at daytime" on, the mod registers "SoulDevDaytime" instead, and that one is used. New outside
bodies (Extermination Crew) are named "Soul Devourer body" instead of "Soul_Devourer body"; saved ones still load. Each player's game does its
own; no network messages. Settings: General / Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/SoulDevType.cs`. **Code only, not run in
the game yet.**
<!-- /part: souldevtype -->

## Sigurd Access with ProgressiveDeadline
<!-- part: sigurdrate -->
ProgressiveDeadline 2.0.0 with Lategame Upgrades 3.14.3 (queue 15.7a, ECM config plan 1.8; found in code on 2026-12-18, not seen in a log).

**The problem.** The game's `TimeOfDay.SetBuyingRateForDay` sets the day's rate: 1 on the last day, otherwise from 0.3 upwards. Lategame
Upgrades adds Sigurd Access's bonus (default: 20 % chance, +20 %) twice over: a transpiler on that method wraps its 1 and 0.3 in
`Sigurd.GetBuyingRate` (the last day, or every day in its "AllDays" mode), and a postfix (`TimeOfDayPatcher.SetBuyingRateForDayPatch`) adds to
`companyBuyingRate` on the days before the last. ProgressiveDeadline's postfix (`BuyingRatePatch.SetBuyingRate`) sets `companyBuyingRate` to
its own formula outright. That always wipes the transpiler's bonus, and the postfix's whenever Lategame Upgrades' postfix runs first (load
order), so a crew that bought Sigurd Access gets nothing, or only on some days.

**The fix.** A prefix and postfix on ProgressiveDeadline's postfix only. Before it, the rate is noted; after it, the difference between that
rate and the game's own formula (what other mods added: Sigurd Access) is added on top of ProgressiveDeadline's rate, and logged. If Lategame
Upgrades' postfix runs after ProgressiveDeadline's, it still adds as before, so the bonus counts once either way. No difference, no change.
Every player's game runs `SetBuyingRateForDay` itself (Sigurd's roll uses the shared map seed); no network messages. Not covered:
ProgressiveDeadline also sets the rate in a `SyncTimeClientRpc` postfix when the deadline gets longer mid-quota; that path is unchanged.
Does nothing without Lategame Upgrades. Settings: General / Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/SigurdRate.cs`. **Code only,
not run in the game yet.**
<!-- /part: sigurdrate -->

## Mirage startup
<!-- part: miragestartup -->
Mirage 1.29.1 (its plugin says 1.29.2), with a slow-loading game; seen with FastStartup 1.1.2 skipping the launch options while
LethalLevelLoader was still loading bundles (2026-12-18: LobbyCompatibility refused a join, "required mod Mirage is missing", from a player
with the same mods as the host; "Loaded settings" never appeared in that player's log).

**The problem.** Mirage's postfix on `PreInitSceneScript.Start` (`Mirage.Plugin.InitializeMirage.OnPreInitScene`, async) loads its helper
DLLs on a worker thread, then calls `StartCoroutine(Main.main(...))` on that `PreInitSceneScript`. `Main.main` loads `Mirage.unity3d`, then
registers with LobbyCompatibility, loads its settings and installs its hooks. FastStartup (`SkipToFinalSetting` prefix,
`LaunchOptionsSaver.Start`) loads `InitScene` at once; when the scene changes before the coroutine is done, the `PreInitSceneScript` is
destroyed and Unity stops its coroutines without a message. The same can happen without FastStartup by clicking Online quickly.

**The fix.** A transpiler on the async method's `MoveNext` swaps its one `MonoBehaviour.StartCoroutine(IEnumerator)` call (checked in the
IL; the part turns itself off if it doesn't find exactly one) for one that runs the same coroutine on a `DontDestroyOnLoad` object, so a
scene change can't stop it. Mirage's code, arguments and order are unchanged; it still starts once, from the one `PreInitSceneScript.Start`.
A `MenuManager.Start` postfix logs whether Mirage finished starting before the main menu; if it finishes later, a warning says a lobby
hosted or joined before then may have said Mirage is missing (the main menu isn't held back). No network messages, prefabs or settings sync:
lobby-compatible with players who don't have it. Settings: General / Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/MirageStartup.cs`.
**Code only, not run in the game yet.**
<!-- /part: miragestartup -->

## Mirage libraries
<!-- part: miragelibraries -->
Mirage 1.29.1 with Mirage.Core 1.0.4. Seen in the D36 test (2026-12-24, full pack, one player): an exception at the main menu from
`Assembly.LoadFrom` for `FSharp.Core.dll`, although the file was there.

**The problem.** `Mirage.Plugin.InitializeMirage.LoadDependencies` loads six DLLs from Mirage.Core's folder with `Assembly.LoadFrom`, one after
another, on a worker thread (`System.Threading.Channels`, `FSharp.Core`, `Collections.Pooled`, `IcedTasks`, `SileroVAD`, `FSharpPlus`).
`OnPreInitScene` awaits it and only then starts Mirage's startup coroutine. When one load throws, the rest aren't loaded and the startup never
runs: no settings, no hooks, no LobbyCompatibility registration (guests are told Mirage is missing). Only Mirage.Core ships `FSharp.Core` in
this pack (every package zip of the pack checked, 2026-12-24), so it's not a second version. What was new in D36 is
`RiskofThunder-FixPluginTypesSerialization`, pulled in with `bbepis-BepInExPack` through a cosmetics mod's dependency list. It hands Unity
every .NET DLL under `BepInEx/plugins` and Unity loads them natively at startup, so Mirage's libraries were loaded before Mirage asked
for them. Pack Launcher 0.2.2 no longer installs those loader packs; this part makes Mirage safe against any early load.

**The fix.** A prefix on `LoadDependencies` does the same loads, in the same order, from the same folder (Mirage.Core's
`Plugin.Directory`), but a library already loaded (by name) is used as it is, and a load that fails is logged (file present or not, and
the error) while the rest still load. Then Mirage's startup runs as usual. When nothing was loaded early it does exactly what Mirage does.
One summary line: `Mirage's libraries: N loaded, N already loaded, N failed.` No network messages, prefabs or settings sync:
lobby-compatible with players who don't have it. Settings: General / Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/MirageLibraries.cs`.
**Code only, not run in the game yet.**
<!-- /part: miragelibraries -->

## Lethal Hands after rehosting
<!-- part: handsrehost -->
Lethal Hands 23.0.2, hosting a second lobby without restarting the game (2026-12-18: a NullReferenceException in
`LethalHandsNetworker.OnNetworkSpawn` on both rehosts).

**The problem.** On the host, `OnNetworkSpawn` despawns the old `Instance` with `Instance?.gameObject...Despawn(true)`. The check is a
plain reference check (IL `brtrue`), and the old networker was destroyed with the first lobby, so `.gameObject` throws before
`Instance = this`: the new networker is never used, and the punch sound and item drop RPCs go to the destroyed one.

**The fix.** A prefix on `OnNetworkSpawn` sets a destroyed `Instance` (Unity's own null check) to null first; a live one is never touched.
Settings: General / Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/RehostLeftovers.cs`. **Code only, not run in the game yet.**
<!-- /part: handsrehost -->

## SnowyLib night vision after rehosting
<!-- part: nightvisionrehost -->
SnowyLib 1.30.0, a second lobby without restarting the game (2026-12-18: a NullReferenceException in `NightVision.Init`, NightVision.cs:21,
from its `ConnectClientToPlayerObject` postfix, on both rehosts).

**The problem.** `NightVision.Init` makes its object only when `Instance` is null by reference (IL `brtrue`). Its `Awake` parents it to the
local player's camera, so the `DontDestroyOnLoad` after it does nothing (not a root object) and it is destroyed with the lobby. In the next
lobby `Init` skips making a new one and throws at `.gameObject`; night vision then has no lights.

**The fix.** A prefix on `Init` sets a destroyed `Instance` to null first, so SnowyLib makes a new one as on a fresh start; a live one is
never touched. Settings: General / Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/RehostLeftovers.cs`. **Code only, not run in the
game yet.**
<!-- /part: nightvisionrehost -->

## Item drop guard
<!-- part: dropguard -->
Lethal Company itself (v81), with any item mod. `GrabbableObject.DiscardItemOnClient` calls the item's own `DiscardItem()`, then
`HUDManager.ClearControlTips`, `SyncBatteryServerRpc` and `DiscardItemRpc` (which tells everyone the item was dropped). An item whose
`DiscardItem` override throws ends it there: the other players never see the item dropped, and the exception goes on up through
`PlayerControllerB.DiscardHeldObject` (the holder's drop) or `DropHeldItem` / `DropAllHeldItems` / `StartOfRound.OnPlayerDC` (the host,
when a player leaves holding it: their other items and the rest of the disconnect are skipped). Seen with ItemSCPs' SCP-207, 2026-12-18.

**The fix.** A transpiler on `DiscardItemOnClient` puts its one `DiscardItem()` call in its own try/catch (the part turns itself off if it
doesn't find exactly one). An exception is logged as an error the first time for each item type, with the full exception so Blame Finder
still names the mod (later ones as a one-line warning), and the game's drop sync after it still runs. Nothing changes while no item throws.
Settings: General / Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/DropGuard.cs`. **Code only, not run in the game yet.**
<!-- /part: dropguard -->

## Quick Drop freeze
<!-- part: quickdrop -->
[Quick Drop](https://thunderstore.io/c/lethal-company/p/Nases/Quick_Drop/) 1.0.1 (`Nases.QuickDrop`), `QuickDrop.Patches.PlayerControllerBPatch.quickDropItemsPatch`, a prefix on
`PlayerControllerB.Discard_performed`. The game raises that input callback on every player object; its own body returns at once unless the
object is the local, controlled owner, but the prefix runs before that check. For a player with empty hands it calls `NextItemSlot(true)`
and steps `num = (num + 1) % ItemSlots.Length` until `num == currentItemSlot`, switching to the first filled slot. When `currentItemSlot`
is outside `0..ItemSlots.Length-1` (v81's belt is slot 50, and it stays selected after the belt tool is dropped or used up; or a slot the
local copy of another player doesn't have) and every slot is empty, the loop never ends. Play night 2026-12-23: one guest's game froze
twice this way, each time when she pressed drop, with DropWatch's watchdog showing the main thread inside this prefix for the host's
player object, and a minidump after 8 s. It also called `SwitchToItemSlot` on other players' objects on the local game only, and for the
local player without any message, which put held items out of step between games ("ThrowObjectClientRpc called for an object which is
not the same as currentlyHeldObjectServer").

**The fix.** A prefix (first) on `quickDropItemsPatch` that always skips it and does its job instead: only for the local player, only when
the game's own check at the top of `Discard_performed` passes (and not while typing, at the terminal, dead, grabbing or in a special
animation), one pass over the slots at most (from the next slot round to the current one, or all of them when the current one is outside
the slots), and the switch is sent with `SwitchToSlotServerRpc`, as the game's belt key does. A would-be endless search is counted and
logged as a warning (20 at most). Settings: General / Enabled (on). Files: `src/ModpackHarmonizer/ModFixes/QuickDropLoop.cs`.
**Code only, not run in the game yet.** Test: with Quick Drop, have one player pick up a flashlight (it goes on the belt), drop it with
nothing else in their slots, then another player presses drop: no freeze, and the warning appears on that player's log.
<!-- /part: quickdrop -->

## Every weapon fits the weapon slot
<!-- part: weaponslotall -->
[ReservedWeaponSlot](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedWeaponSlot/) 1.1.5 (`FlipMods.ReservedWeaponSlot`) on [ReservedItemSlotCore](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedItemSlotCore/)
2.0.55. ReservedWeaponSlot makes its slot in `Plugin.CreateReservedItemSlots` with a fixed list of item names (melee: Shovel, Stop sign,
Yield sign, Kitchen knife, Toy Hammer, Australium Shovel; ranged: Shotgun, Zap gun, Rocket Launcher, Flaregun, Revolver; the pack combines
the two into one slot) and adds the names in its `AdditionalMeleeWeaponsInSlot` / `AdditionalRangedWeaponsInSlot` settings (empty in the
pack). ReservedItemSlotCore matches an item by its original `itemName` only (`ReservedItemSlotData.reservedItemData`). The host copies
every slot's names out of `ReservedItemSlotData.allReservedItemSlotData` in its postfix on `PlayerControllerB.ConnectClientToPlayerObject`
and sends them to every guest, who uses the host's list. So the owner's report (2026-12-23): UsualScrap's Antique Sword and Company R&D's
Arc Rifle didn't go into the weapon slot.

**The fix.** A prefix (first) on `ConnectClientToPlayerObject`, on the host only, so before ReservedItemSlotCore's copy: it goes through
every item the game knows (`StartOfRound.allItemsList` and the items of the network prefabs) and adds each weapon's name to
ReservedWeaponSlot's own slot data with ReservedItemSlotCore's `AddItemToReservedItemSlot`, as ReservedWeaponSlot does with the names in
its settings. Neither mod's checks are patched. A weapon, by what the item does:
- its script is the game's `Shovel`, `KnifeItem`, `ShotgunItem` or `PatcherTool`, or a subclass (Company R&D's Breaching Hammer, SCP
  Weapons' katana and knife, Gold Scrap's pickaxe);
- its `Item.isDefensiveWeapon` is set;
- a mod's item script hits things itself: a method of it (its coroutines and lambdas included) calls `IHittable.Hit` or
  `EnemyAI.HitEnemy*` (read from the IL). In the pack (scanned offline, 2026-12-23): UsualScrap's Antique Sword, Crowbar, Fire Axe,
  Sledgehammer, Regal Scepter, Sizable Scissors, Gumball Machine and blowtorch, JLL melee weapons, Gold Scrap's Golden Glove, Wesley's
  custom shotgun, SCP equipment's Jailbird, Biodiversity's musket, and Custom Item Behaviour Library guns;
- Company R&D's battery guns (Arc Rifle, Turret SMG, Shrink Ray, Freeze Ray): a `CompanyRnD.GearItem` whose gear has a `Battery` share,
  which only those four have. Its Company Shotgun and knife are the game's own items, already on the list.

Left out: two-handed items (ReservedItemSlotCore's grab prefix sends the grabbing player's copy to a normal slot, but its
`GrabObjectClientRpc` prefix on the other games doesn't check, so the slots would differ between games; each one is named in the log
once); grenades and throwables (`StunGrenadeItem`, so Company R&D's Frag Grenade and Portable Mine, and any script named like a
throwable or grenade): one-use, and in the one weapon slot they would push the player's melee weapon into the normal slots; items
already in another reserved slot (flashlights, walkie-talkies, ammo); and the names in `Leave out`. The belt slot (50) and the
selected-slot cases are unchanged: ReservedItemSlotCore's own `FirstEmptyItemSlot` postfix places a weapon exactly as it places the shovel.
Pegasus saddlebags drop the held item with `DiscardHeldObject` and ShipInventoryUpdated's chute removes the slot the item is really in
([ShipInventory chute](#shipinventory-chute)), so both work as with a shovel. The added names are logged once per game start and listed
on the part's menu page. Settings: General / Enabled (on), General / Leave out (empty). Files:
`src/ModpackHarmonizer/ModFixes/WeaponSlotAll.cs`. **Code only, not run in the game yet.** Test: host, pick up an Antique Sword, a
Breaching Hammer and an Arc Rifle (with a guest watching): each goes into the weapon slot on both games; a Frag Grenade does not; the
log names the added weapons once.
<!-- /part: weaponslotall -->

## Decals with no material
<!-- part: decalnomaterial -->
Lethal Company itself (v81, HDRP), with any interior, moon or item that brings a decal projector with no material. Found
2026-12-07 while testing a cosmetics set for a pack (queue 5gm), where it was first blamed on a cosmetic: the errors only came
with the [Liminal Pools](https://thunderstore.io/c/lethal-company/p/theMenagerie/LiminalPools/) 1.0.17 interior, whose room
`1E5B27` (and its mirrored copy `Inverse`) has two decal projectors named `Projector` with an empty material slot.

**The problem.** An HDRP `DecalProjector` with no material still joins `DecalSystem` (`DecalSystem.AddDecal` files it under the key
`int.MaxValue`, in a `DecalSet` whose material is null). Every frame, for every camera, HDRP culls each set: `DecalSet.BeginCull` and
`DecalSet.QueryCullResults` skip a set without a material, so that set's `CullResult.Set` never gets a result list. Those `Set`
objects come from a pool (`GenericPool<CullResult.Set>`): a reused one still has its old list, but a new one has none, and then
`DecalSystem.LoadCullResults` calls `DecalSet.SetCullResult`, whose `Array.Copy` throws `ArgumentNullException: Value cannot be
null. Parameter name: sourceArray`. The throw ends that camera's frame part-way. No mod code is in the stack, so Blame Finder can't
name a mod. How often depends on the pool and on what is drawn: about 50 times a landing in the full friends pack (CullFactory hides
rooms you can't see), about 3,000 a landing in a small profile.

**What this part does** (setting **Decals with no material - General / Enabled**, on by default). A prefix on
`UnityEngine.Rendering.HighDefinition.DecalSystem+DecalSet.SetCullResult`: when the result list it is handed is missing
(`CullResult.Set.resultIndices` is null), the set gets zero results (`m_NumResults = 0`) and the copy is skipped. That is what the
set means anyway: with no material there is nothing to draw, and HDRP's draw code already skips a set without a material. A set
with a result list runs the game's code unchanged. The first time per landing, the part names the projectors with no material in
the log (warning, with their path in the scene), so the log says whose they are. It is not tied to Liminal Pools: any interior, moon,
item or cosmetic with such a decal is covered. Each player's game does its own; nothing is sent.
Files: `src/ModpackHarmonizer/ModFixes/DecalNoMaterial.cs`.

Checked (2026-12-07, automated one-player runs, [logs](test-logs/2026-12-07-0122-decals/)): Liminal Pools forced on 41 Experimentation,
six landings per run. Off: 11,795 errors in one run (four of six landings), 5,677 in another (two landings). On: 0 errors in three
runs; a test plugin handed the empty set a new result set on each landing with the room: off it threw `ArgumentNullException` every
time, on the part caught it every time (see Testing).
<!-- /part: decalnomaterial -->

## SnowyLib: enemies with no eyes
<!-- part: snowyeyes -->
[SnowyLib](https://thunderstore.io/c/lethal-company/p/Snowlance/SnowyLib/) 1.29.0 (Snowlance), as used by
[SCP-999](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP999/) 2.4.0 (ProjectSCP), with any enemy that has no `eye`.
Found 2026-12-08 (queue 5m: SCP-999 had been left out of the friends pack for its errors).

**The problem.** SnowyLib's `EnemyAIExtensions.TargetClosestEnemy` goes through every enemy in `RoundManager.SpawnedEnemies` and,
with line of sight asked for (SCP-999 asks), reads the enemy's `eye`; `CheckLineOfSightForClosestEnemy` reads it always. Many
enemies have no eye: a check of every enemy prefab in a copy of the friends pack found 25, among them the game's own Ghost Girl,
Earth Leviathan, Cadaver Growths and Docile Locust Bees, Biodiversity's Prototax and Rock, and Surfaced's critters. As soon as one of
them is on the map, the search throws `NullReferenceException` on every AI interval (7,605 times in one play session, 2,243 in a test
run), and the monster calling it (SCP-999) stops picking targets. Earlier notes blamed enemies removed from the list; the prefab
check showed it is the missing eyes.

**What this part does** (setting **SnowyLib: enemies with no eyes - General / Enabled**, on by default). A transpiler on those two
SnowyLib methods replaces each read of `EnemyAI.eye` with a call that returns the eye, or the enemy's own transform when it has
none (the same code already uses the transform for distance). An enemy with an eye is untouched. The log names each eye-less enemy
the first time it is looked at. Each player's game does its own; nothing is sent.
Files: `src/ModpackHarmonizer/ModFixes/SnowyEyes.cs`.

Checked (2026-12-08, automated one-player runs, [logs](test-logs/2026-12-08-0123-snowyeyes/)): see Testing.
<!-- /part: snowyeyes -->

## Smart Cupboard keeps what's kept
<!-- part: cupboardkeep -->
[SelfSortingStorage](https://thunderstore.io/c/lethal-company/p/Zigzag/SelfSortingStorage/) 1.5.3 (Zigzag), its Smart Cupboard,
with any mod that keeps scrap when everyone dies (KeepScrap and the others the firing part knows) or keeps gear when the crew is
fired (KeepFurniture). Found 2026-12-11 (queue 5ez, her priority one).

**The problem.** The cupboard keeps a list of what is stored in it, and shows each stored item on its shelves. Its
`RoundManagerPatch.EndOfRoundCupboardEffects` (a postfix on `RoundManager.DespawnPropsAtEndOfRound`) drops every stored scrap
entry from that list when the whole crew died, and every entry when `despawnAllItems` (the firing); its
`StartOfRoundPatch.ResetSmartCupboard` (a postfix on `StartOfRound.ResetShip`) clears the whole list when fired. It does this
whatever another mod kept, unless its own "Prevent memory reset on death" setting is on. So with KeepScrap, the scrap on the ship's
floor survived a team wipe, but the cupboard forgot the scrap stored in it, although that item was still in the ship.

**What this part does** (setting **Smart Cupboard keeps what's kept - General / Enabled**, on by default). Prefixes replace both
methods with one rule: an entry whose item is on show in the cupboard stays exactly when that item still exists after the game and
the other mods have despawned what they despawn; entries with nothing on show keep the mod's own rule. So the cupboard follows
the team wipe and firing choice (all, half or none kept) instead of having a rule of its own. What stays is marked "kept through
the round", as the mod does. Host only (the mod's code runs on the host); nothing new is sent. If the part fails at the end of a
round it logs the error and lets the mod's own code run.
Files: `src/ModpackHarmonizer/ModFixes/CupboardKeep.cs`.

Checked (2026-12-11, automated one-player runs on a copy of the Extermination Company Modpack, a team wipe on Experimentation,
with a local test plugin that stores one scrap item in the cupboard, one in ShipInventoryUpdated and leaves one on the floor,
[logs](test-logs/2026-12-11-0127-cupboardkeep/)): without the part the cupboard went 1 -> 0 (floor and ShipInventory kept);
with it 1 -> 1. A first run with the part showed it not loaded (the Harmonizer loaded before SelfSortingStorage; fixed with a soft
dependency). Not yet checked: a firing, a two-player game.
<!-- /part: cupboardkeep -->

## SCP-999: items DawnLib doesn't know
<!-- part: scp999feed -->
[SCP-999](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP999/) 2.4.0 (ProjectSCP) with
[DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/) 0.9.27, and any item made while the game runs. Found
2026-12-12 (queue "Bugs to find": 3,046 `NullReferenceException` in `SCP999AI.SetFeedTrigger` in one play night).

**The problem.** `SCP999AI.Update` calls `SetFeedTrigger` every frame, on every player's game, for every SCP-999 on the map. When
the local player holds an item, it asks DawnLib for the item's info (`Dawn.ItemExtensions.GetDawnInfo(item)`) and reads its tags,
without checking for null. DawnLib gives info only to the `Item` assets it registered when the game started (everything in
`StartOfRound.allItemsList` with a spawn prefab); its `DawnInfo` is an injected, non-serialized field, so an `Item` copied with
`Object.Instantiate` or made with `ScriptableObject.CreateInstance` has none. The pack has many: Extermination Crew's monster bodies
(one `Item` copy per kind of body), Cosmetics As Scrap's cosmetics, Company R&D's weapons and tools. So while anyone holds one with
an SCP-999 spawned, that player's game throws every frame (and SCP-999's feed prompt is never updated).

**What this part does** (setting **SCP-999: items DawnLib doesn't know - General / Enabled**, on by default). A prefix on
`SetFeedTrigger`: when the held item has no DawnLib info, the feed prompt is turned off and the original is skipped. Such an item
can't be one of SCP-999's candies anyway (its candy lists are DawnLib keys and tags). Every other case runs SCP-999's own code. The
log names each such item once. Each player's game does its own; nothing is sent.
Files: `src/ModpackHarmonizer/ModFixes/Scp999Feed.cs`.

Checked: code (decompiled SCP-999 2.4.0 and DawnLib 0.9.27), then in the game on 2026-12-12 (one player, Core essentials, Blame Finder, SCP-999 and its libraries, Extermination Crew's Debug `--ec-mhtest`): holding a Hoarding bug body beside SCP-999 for 10 s logged "Hoarding bug body isn't known to DawnLib, so it isn't candy" and no SetFeedTrigger error (`test-logs/2026-12-12-0.1.30/`).
<!-- /part: scp999feed -->

## Weapons name who fired them
<!-- part: weaponhitters -->
For mods that credit monster kills: [Extermination Crew](https://github.com/9-7-8/LC_ExterminationCrew) (ours),
[Hitmarker](https://thunderstore.io/c/lethal-company/p/Zehs/Hitmarker/) 1.2.3 and
[EverythingCanDieAlternative](https://thunderstore.io/c/lethal-company/p/Lutschlon/EverythingCanDieAlternative/). The owner's ask
(2026-12-12): "maybe we have mod harmonizer write a patch to always make weapons show who fired them?"

**The problem.** Kill-credit mods read the `playerWhoHit` of a monster's hit. Items that explode through the game's
`Landmine.SpawnExplosion` pass no player: it calls `EnemyAI.HitEnemyOnLocalClient(6)`. So Extermination Crew counts their kills as
a trap's ("by a trap or explosion") and Hitmarker names nobody. A scan of every mod in the Extermination Company Modpack
(2026-12-12, 360 of its 366 packages; the six not scanned are our own GitHub-only forks of monsters and fixes: every call to `HitEnemy`, `HitEnemyOnLocalClient`, `HitEnemyServerRpc`, `IHittable.Hit` and
`SpawnExplosion`) found these weapons with no player in their hits:

| Weapon | Mod (version checked) | Method | Who it names |
|---|---|---|---|
| Easter egg; Company R&D's Frag Grenade (its explosion is a postfix on the same method) | Lethal Company v81; Company R&D | `StunGrenadeItem.ExplodeStunGrenade` | The thrower (`playerThrownBy`) |
| JLL throwables (items moons and interiors build on JLL) | JLL 1.10.1 (`JLLItemsModule`) | `JThrowableItem.CreateExplosion` | The thrower (`playerThrownBy`) |
| Fuel cylinder | UsualScrap 2.1.1 | `FuelCylinderScript.ExplodeClientRpc` | Its holder, else the last player who dropped it |
| Golden Guardian (with the host's tool rebalance) | LCGoldScrapMod 2.2.7 | `GoldenGuardianScript.Explode` | Its holder |
| Goldmine | LCGoldScrapMod 2.2.7 | `GoldmineScript.ExplodeAndSetValues` | Its holder, else the last player who dropped or threw it |
| Jack-in-the-Gold | LCGoldScrapMod 2.2.7 | `JackInTheGoldScript.ExplodeUponEndingClientRpc` | Its holder (who wound it) |
| Strange dog (a developer item) | Biodiversity 0.2.95 | `StrangeDogBehaviour.Explosion` | The last player who threw it |

Left as they are, because they already name their player: the Shovel, Shotgun and knives, UsualScrap's melee weapons, SCP
Weapons, the Chargeable Jailbird, JLL melee items, Biodiversity's rifle and bayonet, Gold Scrap's Maneater glove, Company R&D's SMG
and arc gun, LethalHands' punches, the Cruiser. Left as "nobody", because no player fires them (or who did can't be known on the
machine that makes the hit): turrets and landmines (also Company R&D's research that turns them on monsters, and its Portable Mine
once it has become a landmine), FairAI's turrets, mines and Boomba, Lategame Upgrades' Discombobulator, Malware Broadcaster and
contracts, JLL and Biodiversity map hazards, Emergency Dice effects, monsters hitting monsters.

**What this part does** (setting **Weapons name who fired them - General / Enabled**, on by default; nothing to do unless
Extermination Crew, Hitmarker or EverythingCanDieAlternative is installed). A prefix (first) and postfix/finalizer on each method
above mark "this item is going off" with its player: the holder, else the thrower (`playerThrownBy` or `previousPlayerHeldBy`), else
the last player who dropped it (a prefix on `GrabbableObject.DiscardItem` remembers who). Only a living player who is in the game.
A prefix (first, before the kill mods' own) on `EnemyAI.HitEnemyOnLocalClient` puts that player in a hit that names nobody, only
inside that method and in the same frame. A hit that already names a player is never changed. Runs on the game that makes the hit
(the monster's owner, usually the host); the game's own `HitEnemyServerRpc` carries the player to the host. Side effect, as with a
shotgun: monsters that react to their attacker (a Hoarding bug, a Bracken) react to that player. The log names each weapon and
player once. Files: `src/ModpackHarmonizer/ModFixes/WeaponHitters.cs`.

Checked: code (the scan above), then in the game on 2026-12-12 for the Easter egg (same run as SCP-999 above): an egg thrown by the player went off by a Hoarding bug, the hit was credited to that player and Extermination Crew counted the kill as theirs, not a trap's. The other weapons are checked in code only.
<!-- /part: weaponhitters -->

## Monitor Label tool icons
<!-- part: mlctoolicon -->
[Monitor Label Continued](https://thunderstore.io/c/lethal-company/p/Legoman/Monitor_Label_Continued/) 3.2.1
(`LethalCompany.Lego.MonitorLabelContinued`), with its setting `showIconOnTools` on. Found on the pack's play night of 2026-12-12
(the owner: "weird bugs around holding shovels").

**The problem.** For a held tool (a shovel and the like), Monitor Label Continued makes a radar icon with
`ToolIconSpawner.SpawnIcon(GrabbableObject)`, which runs `Object.Instantiate(iconPrefab, RoundManager.Instance.mapPropsContainer.transform)`.
The game only finds `mapPropsContainer` (tag `MapPropsContainer`) when a moon's map objects spawn, and it is gone in orbit, so
`SpawnIcon` throws `NullReferenceException` (at `IL_000A`). It is called from Monitor Label Continued's postfixes on
`PlayerControllerB.SwitchToItemSlot`, `GrabObjectClientRpc` and `SetItemInElevator`, so the throw breaks the game's own method halfway:
"Unhandled RPC exception" on item switches and grabs, and when a player dropped out holding a shovel the game stopped dropping his items
part-way ("Error while handling player disconnect!"), leaving the shovel half-dropped.

**What this part does** (setting **Monitor Label tool icons - General / Enabled**, on by default). A prefix (first) on `SpawnIcon`:
when the container is missing it is looked up by its tag, as the game itself does; if there is still none, or the item or Monitor Label
Continued's icon prefab is missing, the icon is skipped for now (the tool gets one at a later switch, once there is a map). A finalizer on
`SpawnIcon` swallows any other error from it (warning in the log, first five), so the game's code that called it always finishes. No
config change: `showIconOnTools` stays as the pack has it. Each player's game does its own; nothing is sent.
Files: `src/ModpackHarmonizer/ModFixes/MlcToolIcon.cs`.

Checked: built and read against Monitor Label Continued 3.2.1's code and the 2026-12-12 host log (three stacks, all `IL_000A` in
`SpawnIcon`). Not run in the game yet.
<!-- /part: mlctoolicon -->

## SCP-3166 lasagna value
<!-- part: lasagnavalue -->
[SCP-3166](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP3166/) 1.1.1 (`ProjectSCP.SCP3166`). Found on the pack's play night
of 2026-12-12 (the owner: "the lasagne especially went to 0").

**The problem.** When SCP-3166 comes out of a vent, `SCP3166AI.SpawnLasagna` puts lasagnas at random AI nodes through PSCPLibrary's
`Utils.SpawnItem`, which spawns the item but never sets its value. Those lasagnas are worth $0 for the rest of the game (host log of
2026-12-12: five lasagnas spawned with SCP-3166 on Crystallum, all $0 when the ship left), while a lasagna the moon spawns as floor scrap
has its normal value ($47 on Bozoros the same night).

**What this part does** (setting **SCP-3166 lasagna value - General / Enabled**, on by default). A postfix on `LasagnaBehavior.Start`: on
the host, a second later, a lasagna still worth $0 gets a value the way the game values floor scrap (a random number in the lasagna's own
min-max range, times the round's scrap value multiplier) and the host sends it to every guest (one Harmonizer message). A lasagna that
already has a value is left alone, and so is one that loads from a save with its value.
Files: `src/ModpackHarmonizer/ModFixes/LasagnaValue.cs`.

Checked: built and read against SCP-3166 1.1.1's code and the 2026-12-12 host log. Not run in the game yet.
<!-- /part: lasagnavalue -->

## Moon names at the terminal
<!-- part: moonnames -->
A guard for any moon mod. Found on the pack's deadline day of 2026-12-12 (the owner, as host: "It won't let me route to gordion").

**The problem.** The game's terminal word for 71 Gordion is `company`; there is no `gordion`. `Terminal.ParseWord` takes an exact
keyword first, and otherwise a keyword that starts with the first three or more letters of the typed word
([TerminalConflictFix](https://thunderstore.io/c/lethal-company/p/SylviBlossom/TerminalConflictFix/) 1.2.2 makes that the longest such
match, which is right for every other case). With the moon Gorgonzola installed,
`gordion` matched `gor` of `gorgonzola`: TerminalConflictFix logged `Parsed "gorgonzola" with 3 letters`, the game
`noun keyword: gorgonzola ; verb keyword: route`, and the terminal offered Gorgonzola's route.

**What this part does** (setting **Moon names at the terminal - General / Enabled**, on by default). A prefix (first) on
`Terminal.ParseWord`: when no keyword is the typed word exactly, and the typed word (four letters or more) is the start of a moon's own
name (its planet name without the number: `71 Gordion` is `gordion`) by more letters than any keyword matches, the word becomes that
moon's route keyword (the noun `route` takes to the page that confirms that moon). So `gordion`, `gordi` and `company` all mean Gordion.
An exact keyword, a keyword that matches as many letters, two moons that both fit, and every other word are left to the game (and
TerminalConflictFix). Each player's game does its own; nothing is sent.
Files: `src/ModpackHarmonizer/ModFixes/MoonNames.cs`.

Checked: built and read against the game's `Terminal` (v81), TerminalConflictFix 1.2.2's IL hooks and the owner's host log. Not run in
the game yet.
<!-- /part: moonnames -->

## Refused routes say why
<!-- part: routerefused -->
A guard for any mod that starts a landing. Found on the same deadline day ("or any other moon").

**The problem.** The terminal itself only refuses a route while the ship is landed or already flying
(`Terminal.LoadNewNodeIfAffordable`: not `inShipPhase`, or `travellingToNewLevel`). The host's `StartOfRound.ChangeLevelServerRpc`
also refuses when a landing has begun (`beganLoadingNewLevel`), the moon is still being made (`dungeonIsGenerating`), the credits have
gone or it's a challenge moon, and then only sends `CancelChangeLevelClientRpc`, which gives the credits back without a word. From the
lever to the doors opening, `inShipPhase` is still true, so in that time the terminal says "Routing autopilot to ..." and nothing happens.
On the deadline day [AutoFlyToCompany](https://thunderstore.io/c/lethal-company/p/blink9803/AutoFlyToCompany/) starts that landing by
itself (at the Company), so every route then failed silently: host log `Changing level server rpc 13` with no `Changing level` after it.
Neither the game nor Progressive Deadline refuses routes because of the deadline.

**What this part does** (setting **Refused routes say why - General / Enabled**, on by default). A postfix on
`Terminal.LoadNewNodeIfAffordable` notes a route this player's terminal asked the host for (it turned `useCreditsCooldown` on for a
`buyRerouteToMoon` page). A postfix on `CancelChangeLevelClientRpc` then shows that player, two frames later (after the game's own
"Routing autopilot" page), a terminal page: "The route to <moon> was refused: <why>. No credits were spent." The reason follows the
host's checks as far as that player's game can see them: the ship is already flying to / has landed on / is already landing on a moon
(naming AutoFlyToCompany on the deadline day at the Company), the moon is still being made, or else the host's game refused it. If the
player has left the terminal, it's a warning tip. `ChangeLevelClientRpc` (the route went through) clears the note. Routes that go
through are not changed. Each player's game does its own; nothing is sent.
Files: `src/ModpackHarmonizer/ModFixes/RouteRefused.cs`.

Checked: built and read against the game's `Terminal` and `StartOfRound` (v81) and the owner's host log. Not run in the game yet.
<!-- /part: routerefused -->

## AutoFlyToCompany during a landing
<!-- part: autoflylanding -->
[AutoFlyToCompany](https://thunderstore.io/c/lethal-company/p/blink9803/AutoFlyToCompany/) 1.0.1 (`Blink.AutoFlyToCompany`). Found on
the same deadline day: LethalLevelLoader logged `[Fatal] Critical Failure! Scene 'Outpost31_scene' has no selection entry for
ExtendedLevel Gordion!`, then Buttery Fixes `Landed on unknown moon`, and the [Older moons' dropship](#older-moons-dropship) part gave
"the dropship on 71 Gordion" a stand-in rope (Gordion's own dropship has ropes; Outpost 31's doesn't).

**The problem.** AutoFlyToCompany has a prefix on `StartMatchLever.Update`. On every player's game, every frame, when
`daysUntilDeadline` is 0, the level isn't Gordion (3) and `StartOfRound.CanChangeLevels()` (not travelling, and `inShipPhase`), it calls
`StartOfRound.ChangeLevel(3)` on that game alone (no RPC, no planet change) and then `StartMatchLever.StartGame()`. In orbit that lands
the ship at the Company at once, which is what the mod is for. But `inShipPhase` stays true from the lever until the ship's doors open,
so it also does it while a landing on another moon is already loading: the moon's scene finishes loading on a level that says Gordion.
LethalLevelLoader's check on `SceneManager_OnLoadComplete1` finds that scene isn't one of Gordion's and logs the fatal; the crew stands
on Outpost 31 while the game, the terminal and other mods believe it's the Company (no sell desk; Gordion's settings for scrap and
enemies); its own `StartGame()` does nothing there (the game won't start a landing while a moon scene is loaded or loading).

**What this part does** (setting **AutoFlyToCompany during a landing - General / Enabled**, on by default). A prefix (first) on
AutoFlyToCompany's own `StartMatchLeverPatch.autoFlyToCompany` skips it while a landing is under way on this game: the host has begun
one (`beganLoadingNewLevel`), a moon scene is loaded or loading (more than one scene: the game's own test in `StartMatchLever.StartGame`),
or the moon is being made. In orbit it runs as before, so on the deadline day it still sends the ship to the Company as soon as the game
could start a landing there. Each player's game does its own; nothing is sent.
Files: `src/ModpackHarmonizer/ModFixes/AutoFlyLanding.cs`.

Checked: built and read against AutoFlyToCompany 1.0.1's code, LethalLevelLoader 1.7.13's `StartOfRoundOnLoadComplete_Prefix`, the
game's `StartOfRound` and `StartMatchLever` (v81), and the owner's logs (a clean deadline day on 2026-12-12 shows AutoFlyToCompany's
switch: `AQ 3 0`, `level id: 3`, `Start game successful`, `Scene that began loading: CompanyBuilding`). Not run in the game yet.
<!-- /part: autoflylanding -->

## Swimming Lessons and Company R&D (retired in 0.1.25)
This part (0.1.24 only) let a pack choose who unlocks swimming when Swimming Lessons and Company R&D are both installed. Swimming
Lessons 0.2.0 does that itself (`SwimmingLessonsUnlockedBy` / `SandLessonsUnlockedBy`: Store, Free or CompanyRnD, its own research
project), so the part was taken out (her answer, 2026-12-08). Its `SwimmingUnlockedBy` setting does nothing now; set the lessons in
Swimming Lessons instead.

## GetLootForKills values for guests
<!-- part: lootvalues -->
[GetLootForKills](https://thunderstore.io/c/lethal-company/p/TheFluff/GetLootForKills/) 1.2.5 (TheFluff, plugin `GoldenKitten.GetLootForKills`). Queue 5er, the user's words (2026-12-06):
"[my friend] is seeing 0 value for scrap when she drops it in the ship, I'm seeing the correct value". Not a v81 break: a multiplayer bug in
the one mod (the user's ruling 2026-12-02: fixing a supported mod's multiplayer drop bugs is allowed).

**The problem.** `GetLootForKills.Patches.KillPatch.DropItemHost` (on the host) spawns the loot item, sets its value, then calls
`KillPatch.SyncScrapValuesClientRpc(PlayerControllerB, NetworkObjectReference[], int[])`. That method (and `DropItemServerRpc`) is a
static method that only carries the `[ClientRpc]` attribute: the DLL was never run through Netcode's patcher (no `__rpc_handler`,
no `__beginSendClientRpc`), so it is an ordinary local call on the host. Guests get the item but not its value: its scan node, the
"collected" box when it's put in the ship and the round's total show $0. The host log of 2026-12-06 has 127 "clientRPC scrap values
length" lines; every log of the guest has none.

**What this part does** (setting **GetLootForKills values for guests - General / Enabled**, on by default; every player needs it
on). A postfix on `SyncScrapValuesClientRpc`, on the host, sends each item's network id and value to every guest (named message
`ModpackHarmonizer.LootValues`). Each guest's game sets them as that method would have: `itemProperties.isScrap`, `SetScrapValue`
(scan node text) and `RoundManager.totalScrapValueInLevel`. An item that hasn't arrived yet gets its value when it starts
(`GrabbableObject.Start` postfix). Messages that don't come from the host are ignored. Nothing changes on the host. The random
mesh/material variant GetLootForKills picks is not sent (looks only). Not fixed: when a guest's game owns the dying enemy,
GetLootForKills runs `DropItemHost` there and the spawn fails ("Problem Dropping Item"); not seen in the logs.
Files: `src/ModpackHarmonizer/ModFixes/LootValues.cs`.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [GetLootForKills](https://thunderstore.io/c/lethal-company/p/TheFluff/GetLootForKills/) | 1.2.5 | `GoldenKitten.GetLootForKills` | Automated two-copy LAN runs (2026-12-06): the host dropped an Old phone through `DropItemHost` with value 77; [on](test-logs/2026-12-06-0116-lan), the guest's copy was worth 77 (scan node `Value: $77`); [off](test-logs/2026-12-06-0116-lan-off), 0. Code read: decompiled mod (`KillPatch`) |
<!-- /part: lootvalues -->

## EnemyLoot with GetLootForKills
<!-- part: enemylootunique -->
[EnemyLoot](https://thunderstore.io/c/lethal-company/p/N4ghtwolf/EnemyLoot/) 0.3.4 (N4ghtwolf, plugin `SilasMeyer.EnemyLoot`) with
[GetLootForKills](https://thunderstore.io/c/lethal-company/p/TheFluff/GetLootForKills/) 1.2.5 (plugin `GoldenKitten.GetLootForKills`).
Queue 5gh, the user's words (2026-12-06): "Keep both, but make it so that our enemy loot only drops loot for enemies which don't
already have their own unique loot drop". Not a v81 break: two mods doing the same job on the same enemy.

**The problem.** Both drop loot when an enemy dies. EnemyLoot has eleven postfixes on vanilla enemies' `KillEnemy` (Butler spoon,
Eyeless dog eye, Maneater, Tulip snake, Bracken black orb, Baboon hawk, Hoarding bug Guilty Gear case, Masked mask, Snare flea white
orb, Bunker spider egg, Thumper orange orb); GetLootForKills drops what its `[Mobs]` table says. A killed Thumper dropped a Thumper
Sample and an Orange Orb (2026-12-06 run). EnemyLoot's own settings can't turn its drops off per enemy: its "Drop ..." switches are
shared between enemies (the Eyeless dog's eye follows "Drop Spider Egg") and "Drop Mask" works backwards.

**What this part does** (setting **EnemyLoot with GetLootForKills - General / Enabled**, on by default; only the host's counts, both
mods drop on the host). A prefix on each of EnemyLoot's drop postfixes (`EnemyLoot.Patches.ButlerDrop.Patch`, `EyelessDogDrop`,
`ManeaterDrop`, `SnakeDrop`, `BrakenDrop`, `HawkDrop`, `HoarderBugDrop`, `MaskedDrop`, `SnareFleaDrop`, `SpiderDrop`, `ThumperDrop`)
skips it when GetLootForKills gives that enemy its own unique drop: an item in the enemy's `[Mobs]` entry, with a chance above 0,
that no other enemy's entry has. Read live from GetLootForKills' settings and matched the way it matches (the enemy's name, letters
and digits only, any case). An enemy with no such drop (a "None" entry, no entry, or only items other enemies share) still gets
EnemyLoot's. In the friends pack every one of EnemyLoot's eleven enemies has its own GetLootForKills drop, so EnemyLoot drops nothing
there; its items still exist (shop, other spawns). Without GetLootForKills installed the part does nothing.
Files: `src/ModpackHarmonizer/ModFixes/EnemyLootUnique.cs`.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [EnemyLoot](https://thunderstore.io/c/lethal-company/p/N4ghtwolf/EnemyLoot/) | 0.3.4 | `SilasMeyer.EnemyLoot` | Automated one-player run on a copy of the friends pack ([log](test-logs/2026-12-06-0118-solo-on-kills), 2026-12-06): a killed Thumper, Hoarding bug, Bunker spider and Masked each dropped only GetLootForKills' items (Thumper Sample, Hoarding Bug Sample, Bunker Spider Sample, Comedy and Tragedy), no Orange Orb, Guilty Gear case, egg or mask; two-copy LAN run ([log](test-logs/2026-12-06-0118-lan)): the same skips on host and guest; there a Thumper's and a Hoarding bug's unique GetLootForKills items are mod items that profile doesn't have, which first made EnemyLoot drop nothing for them, so since then only an item the game has counts. Code read: decompiled mod (its drop patches, `MyConfig`) |
| [GetLootForKills](https://thunderstore.io/c/lethal-company/p/TheFluff/GetLootForKills/) | 1.2.5 | `GoldenKitten.GetLootForKills` | Its settings read, not patched. Code read: decompiled mod (`Plugin.GetMobItems`, `KillPatch`) |
<!-- /part: enemylootunique -->

## PjonkGoose for guests
<!-- part: pjonkgooseutils -->
[PjonkGoose](https://thunderstore.io/c/lethal-company/p/XuXiaolan/PjonkGoose/) 2.0.1 (XuXiaolan, plugin `PjonkGoose`). Queue 5gf, the
user's words (2026-12-06): "Yes please" (make it work on v81). Found in the two-copy LAN run after the v81 call fixer had made the goose
itself run.

**The problem.** The host spawns PjonkGoose's network helper (`PjonkGooseEnemyUtils`, from `StartOfRoundPatch.CreateNetworkManager` when
the round starts), but the mod never registers it as a network prefab. A guest can't create it: "[Netcode] Failed to create object
locally ... NetworkPrefab could not be found" while joining (hash 794407476, the helper's), and everything the goose sends through it
(its scrap's scan values) never reached the guest.

**What this part does** (setting **PjonkGoose for guests - General / Enabled**, on by default; everyone needs it). A prefix on
`GameNetworkManager.Start` (where the game and LethalLib fill the network prefab list) adds the helper (`PjonkGooseEnemy.Plugin.UtilsPrefab`)
to `NetworkManager`'s prefab list, once, unless it's already there. Nothing else of the mod is touched.
Files: `src/ModpackHarmonizer/ModFixes/PjonkGooseUtils.cs`.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [PjonkGoose](https://thunderstore.io/c/lethal-company/p/XuXiaolan/PjonkGoose/) | 2.0.1 | `PjonkGoose` | Two-copy LAN run on one PC (2026-12-06): without it the guest logged "Failed to create object locally [globalObjectIdHash=794407476]" when joining ([log](test-logs/2026-12-06-0118-lan1)); with it the host and the guest each logged the helper registered (hash 794407476) and the guest logged no such error ([log](test-logs/2026-12-06-0118-lan)). Code read: decompiled mod (`Plugin.Awake`, `StartOfRoundPatch.CreateNetworkManager`, `PjonkGooseEnemyUtils`) |
<!-- /part: pjonkgooseutils -->

## LethalLevelLoader restored traps
<!-- part: deadnetworkprefabs -->
[LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/) 1.7.13 (IAmBatby, plugin `imabatby.lethallevelloader`), with interiors or moons whose bundles carry their own copies of
the game's traps. Queue 5ft (friends pack update D12, 2026-12-06): with Tomb, LiminalPools, Liminal House and the FNAF moon added, the host
loaded into fog and HUD with no ship, every time. Not a v81 break: a clash between LethalLevelLoader and every mod that reads the network
prefab list (Mirage here).

**The problem.** An interior's `IndoorMapHazards` can point at its own copies of `Landmine`, `SpikeRoofTrapHazard` and `TurretContainer`
(Tomb's bundle has all three; LiminalPools', Liminal House's and the FNAF moon's have some). LethalLevelLoader registers them as network
prefabs (`AssetBundleLoader.NetworkRegisterDungeonContent`, then `LethalLevelLoaderNetworkManager.RegisterPrefabs` from its
`GameNetworkManager.Start` prefix; the "duplicate GlobalObjectIdHash source entry value of: 0" errors at the menu). In its
`StartOfRound.Awake` prefix, `ContentRestorer.DestroyRestoredAssets` swaps those copies for the game's own traps and deletes them
(`Object.DestroyImmediate`), but their entries stay in `NetworkManager.NetworkConfig.Prefabs`, now pointing at deleted objects. Mirage's
`StartOfRound.Awake` hook (`Mirage.Hook.Config.syncConfig`) calls `GetComponent<EnemyAI>()` on every entry and throws a
`NullReferenceException`, which ends `StartOfRound.Awake` for the hooks around it: the local player is never set up, and the log repeats
`soumdmanager: True; False` every frame. Found with a local probe plugin that logged each registration and deletion with its stack trace.

**The second problem: "error while joining" (found 0.1.35).** On the pack's play night (2026-12-12) one guest kept getting "error
while joining" and the host log said `[Netcode] NetworkConfig mismatch` for each try. Netcode's `NetworkConfig.GetConfig` hashes the keys of
`NetworkPrefabs.NetworkPrefabOverrideLinks` (the `GlobalObjectIdHash` of every registered prefab), and `NetworkPrefabs.Initialize`
rebuilds those keys at every `StartHost` and `StartClient`, leaving out any entry whose prefab is gone. The first trap copy (the Landmine,
hash 0; the spike trap and turret copies are refused as duplicates of 0) is still there at a game's first start, so key 0 is in its hash.
Once that game has loaded a lobby (where `ContentRestorer` deletes the copy), every later start leaves key 0 out, with or without this
part. So a host and a guest matched only if both had, or both hadn't, been in a lobby since starting the game: in the host logs, the
mismatches came when the host had hosted before in the same game and the guest had just restarted after a crash, or the other way round,
while the guests who had stayed in the game joined fine. DawnLib's per-interior prefabs (`SyncSpawnSyncedObjects`) are registered and
taken off again around each interior, so they don't change it.

**What this part does** (setting **LethalLevelLoader restored traps - General / Enabled**, on by default). A postfix on
`LethalLevelLoader.Tools.ContentRestorer.DestroyRestoredAssets` gives every entry of `NetworkConfig.Prefabs` (no override) whose prefab
has been deleted an empty stand-in: an inactive, hidden `GameObject` kept for the whole game, with only a `NetworkObject` carrying the
hash the entry is registered under (read from `NetworkPrefabOverrideLinks`, since the deleted prefab can't be read). The entry stays on
the list, so every start of every game hashes the same keys whether or not it has been in a lobby before, and mods that walk the list
(Mirage) find a live object. The copies are never spawned (the game's own traps are used instead), so nothing that worked is lost. The
menu-time "duplicate GlobalObjectIdHash" errors still show (they come before the deletion). Each player's game does its own; nothing is
sent. Before 0.1.35 it took the entries off the list (`NetworkPrefabs.Remove`), which fixed the missing ship but not the joining. Every
player needs 0.1.35: a game with 0.1.34 that has been in a lobby since it started still leaves key 0 out.
Files: `src/ModpackHarmonizer/ModFixes/DeadNetworkPrefabs.cs`.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/) | 1.7.13 | `imabatby.lethallevelloader` | Automated one-player runs of the full friends pack (2026-12-06, 277 mods, Blame Finder 0.2.0): [without the part](test-logs/2026-12-06-D12-friends-pack-off) "new save, in the ship" FAILED (Mirage's NullReferenceException, `soumdmanager` every frame); [with it](test-logs/2026-12-06-D12-friends-pack-on) one deleted entry (Landmine) was taken off and every step passed (in the ship, landed on 41 Experimentation, died, took off, alive in orbit). Code read: decompiled LethalLevelLoader 1.7.13 and Unity Netcode's `NetworkPrefabs.Remove`. The 0.1.35 stand-in: code only (Netcode 1.12's `NetworkConfig.GetConfig`, `NetworkPrefabs.Initialize` and `NetworkPrefab.Validate`, and the 2026-12-12 host logs); not run in the game yet |
<!-- /part: deadnetworkprefabs -->

## Company desk finishes a sale
<!-- part: desksale -->
Lethal Company itself (v81, a game bug any lobby can hit). Found on the pack's play night (2026-12-12), the owner hosting at 71 Gordion:
"the company seems stuck thinking processing what we just tried to sell?"

**The problem.** `DepositItemsDesk` sells in two steps. On the host, `SellItemsOnServer` adds the pay to the terminal's credits, sends
`SellItemsClientRpc` and runs `SellAndDisplayItemProfits`, which adds to the quota and starts `delayedAcceptanceOfItems` (it waits for
`inGrabbingObjectsAnimation` to end before it shows the pay). Every game, the host's too, then answers with
`CheckAllPlayersSoldItemsServerRpc`; the host counts the answers in `clientsRecievedSellItemsRPC` and only when the count reaches
`GameNetworkManager.connectedPlayers` does it despawn the sold items and send `FinishSellingItemsClientRpc`, which ends the grab and lets
the pay show. The count is only checked when an answer arrives. So when a guest leaves or crashes after the pay but before their game
answers, the answers already in are one short of the old player count and no more come: the desk waits for ever, the hand stays out, the
items stay on the counter, no pay is shown, and nothing more can be sold (`PlaceItemOnCounter` needs the grab to be over). A player who
joins during a sale never gets it, so never answers either. In the host log: the desk's countdown ran out, LCGoldScrapMod's prefix on
`SellAndDisplayItemProfits` logged "sold goldstore items at total value of: 0" (so the host had paid), a guest's game dropped a moment
later (clientId 5), and nothing more happened at the desk until the owner left the lobby. None of the pack's desk mods (LCGoldScrapMod
2.2.7, SellMyScrap 1.15.3, Buttery Fixes 1.17.27; LethalFixes 1.3.3 doesn't patch the desk) cause or handle it.

**What this part does** (setting **Company desk finishes a sale - General / Enabled**, on by default; host only). A prefix on
`SellAndDisplayItemProfits` notes, on the host, the items that sale paid for. A postfix on the desk's `Update` watches them: as soon as the
answers in reach the current player count (someone left), or 10 seconds after the pay with answers still missing (someone's game never
answered), it does what the game does when the last answer comes, for those items only: despawns them, takes them off the counter, clears
the count and sends `FinishSellingItemsClientRpc`. It never pays: the game's own `SellItemsOnServer` already added the pay, and the items
it was paid for are gone afterwards, so they can't be sold again. A sale that finishes by itself is left alone. Items put on the counter
after the pay (SellMyScrap can do that) stay for the next sale.
Files: `src/ModpackHarmonizer/ModFixes/DeskSale.cs`.

Checked: built and read against the game's decompiled `DepositItemsDesk` and `GameNetworkManager` and the 2026-12-12 host log. Not run in
the game yet.
<!-- /part: desksale -->

## LethalPosters with CustomPosters
<!-- part: posters -->
[LethalPosters](https://thunderstore.io/c/lethal-company/p/femboytv/LethalPosters/) 1.2.3 (femboytv, plugin `LethalPosters`) with
[CustomPosters](https://thunderstore.io/c/lethal-company/p/seechela/CustomPosters/) 4.0.4 (seechela, plugin `CustomPosters`). Queue 5cv,
the user's words (2026-12-05): "eventually through mod harmonizer we should make sure it and customposters play nice". Not a v81 break:
a clash between the two.

**The problem.** Both read the same poster packs (a `LethalPosters` folder with `posters/` and `tips/`; CustomPosters also takes any
child folder that has them, so one pack feeds both). CustomPosters builds its own posters in the ship and then destroys the game's
poster board, `HangarShip/Plane.001` (`PosterManager.FinalizeRender`). LethalPosters only paints that board: its postfixes on
`StartOfRound.Start` and `RoundManager.GenerateNewLevelClientRpc` call `LethalPosters.Patches.UpdateMaterials`, which does
`GameObject.Find("HangarShip/Plane.001").GetComponent<MeshRenderer>()` with no check. Once the board is gone that throws a
`NullReferenceException` on every landing, on every player's game, and the other mods' `GenerateNewLevelClientRpc` postfixes after it
don't run.

**What this part does** (setting **LethalPosters with CustomPosters - General / Enabled**, on by default; nothing unless both are
installed). A prefix on `LethalPosters.Patches.UpdateMaterials(int)` skips it while the board isn't there (one log line the first time).
CustomPosters' posters show, which is what a player who installed it expects. When CustomPosters has nothing to show it puts the board
back, and LethalPosters paints it as before. Each player's game does its own; nothing is sent.
Files: `src/ModpackHarmonizer/ModFixes/Posters.cs`.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [LethalPosters](https://thunderstore.io/c/lethal-company/p/femboytv/LethalPosters/) | 1.2.3 | `LethalPosters` | Automated two-copy LAN runs, 2026-12-07 ([log](test-logs/2026-12-07-0119-TESTING.md)), with a made-up pack both mods read: off, the ship never landed (LethalPosters' `NullReferenceException` in `GenerateNewLevelClientRpc` stopped the host's `LoadNewLevelWait`); on, it landed with no LethalPosters error on either game and CustomPosters' 6 posters up. Code read: decompiled LethalPosters (`Plugin`, `Patches`) |
| [CustomPosters](https://thunderstore.io/c/lethal-company/p/seechela/CustomPosters/) | 4.0.4 | `CustomPosters` | Its decompiled `PosterService` (pack discovery), `PosterManager` (`CreateCustomPostersAsync`, `FinalizeRender`) and `Constants`. Run in the same games |
<!-- /part: posters -->

## Keybinds
<!-- part: keybinds -->
Her words (queue 5cc + 5cf, 2026-12-05): "create a mod harmonizer patch to automatically fix keybind conflicts, and to try to always
keep the flashlight as F", and for where a moved key goes: "as close to the S key as possible. People usually play with only their
left hand on the keyboard, so you want to rebind to keys they can hit with their left hand, if possible. You'll create a list of what
keys are already used by vanilla lethal company, what keys are used by our core mods, and then try to always keep those the same, and
force new mods after that to respect those and pick new keys."

**The problem.** Mods pick their keys without knowing about each other. In the friends pack (2026-12-05): LethalEmotesAPI's random
emote on F (the flashlight slot), its emote wheel on C (Don't Blink's manual blink and, with this part, night vision), J for
LethalHands, DinguPet and Company R&D, B for the game's build mode and Pegasus' bag, Lategame Upgrades' night vision on Left Alt
(ReservedItemSlotCore's hotbar swap).

**Fixed keys.** These never move:
- The game's own keys, as the player set them: W A S D, Space, Shift, Ctrl, E, Q, G, R, Z, T (push-to-talk), 1, 2 (emotes),
  B, V, X (build mode: build, confirm, store), Tab, /, Enter, Escape, left and right mouse, the scroll wheel. Left out: H
  (`SpeedCheat`, which only acts with Sprint held) and C (`SetFreeCamera`, which does nothing in v81).
- The core mods' keys (setting **Core mods**, Modpack Builder's Core essentials; her answers 2026-12-05), in this order, so the
  earlier one keeps its key when two clash: ReservedItemSlotCore (Left Alt swap hotbars, Right Alt toggle), ReservedFlashlightSlot
  (F), ReservedWalkieSlot (X), Lategame Upgrades (night vision Left Alt, which so moves to C; its Left Shift currency counter
  shares Sprint and is left as it is, her answer). A core mod's key that shares a game key is left as it is.

**What this part does.** At the main menu (and again when a game starts, for mods that bind their key settings late, and whenever
InputUtils reloads a mod's controls), it reads every key: each mod's InputUtils actions (keyboard and mouse bindings) and every key
setting in other mods' configs (`KeyCode`, InputSystem `Key`, a `KeyboardShortcut` without modifiers, or a text setting
named "...Key" holding one letter, like Company R&D's `HeadlampKey = H`; such a key only moves to another letter). Then, in the order it first
saw them (remembered in `BepInEx/config/nine78.modpackharmonizer.keybinds.json`, so a mod added later is the one that moves), each
key that's taken moves to the first free key of: the left hand's keys (` 1-5 Q-T A-G Z-B) by distance from S, then the rest by
distance from S. With the game's and core keys taken that's C, 3, 4, 5, `, then 6, Y, H, N, 7, ...
- It only moves keys still at the mod's default (or at its own earlier pick). A key the player set is never touched, only reported.
- Mouse buttons are never moved (there are too few); their clashes are only reported.
- InputUtils keys move with a binding override (applied every start; InputUtils saves it only if the player saves their controls).
  Config keys are set in the mod's config, so they stay.
- **Mods left alone** (setting): mods whose keys only act in their own screen or with other keys held: Interactive Terminal API
  (cursor keys in its terminal screens), SpectateEnemies (while spectating), Emergency Dice (fly keys meant to be Space/Ctrl),
  Sell Bodies (its GameBoy's keys only act while it's held: Load Cartridge stays on E like a held item's own E; her answer "Keep E",
  0.1.10, after the friends-pack test moved it to 8), QuickQuitToMenu (Ctrl+Shift+Alt+Q).
- The terminal page (`harmonize`, Keybinds) lists what moved and what was left, and why. The log says the same.

| Mod | Version | Plugin | Checked |
|---|---|---|---|
| [ReservedItemSlotCore](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedItemSlotCore/), [ReservedFlashlightSlot](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedFlashlightSlot/), [ReservedWalkieSlot](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedWalkieSlot/) | as in the friends pack, 2026-12-05 | `FlipMods.ReservedItemSlotCore`, `FlipMods.ReservedFlashlightSlot`, `FlipMods.ReservedWalkieSlot` | Core: kept Left Alt, Right Alt, F and X (X shares build mode's store key, left as it is) |
| [Lategame Upgrades](https://thunderstore.io/c/lethal-company/p/malco/Lategame_Upgrades/) | as in the friends pack | `com.malco.lethalcompany.moreshipupgrades` | Core: night vision Left Alt -> C (her answer); currency counter Left Shift left as it is (her answer) |
| [LethalEmotesAPI](https://thunderstore.io/c/lethal-company/p/Gemumoddo/LethalEmotesAPI/) | 1.18.0 | `com.weliveinasociety.CustomEmotesAPI` | Emote wheel C -> 3, random emote F -> 4, join V -> 5; the wheel's mouse buttons reported only |
| [ReservedWeaponSlot](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedWeaponSlot/) | as in the friends pack | `FlipMods.ReservedWeaponSlot` | Toggle T (push-to-talk) -> ` (her answer: not core) |
| [Pegasus in a Jar](https://thunderstore.io/c/lethal-company/p/9_7_8/PegasusInAJar/) | as in the friends pack | `nine78.pegasusinajar` | Bag key B (build mode) -> 6, in its config (her answer); unload U kept |
| [Company R&D](https://thunderstore.io/c/lethal-company/p/9_7_8/CompanyRnD/) | 0.5.5 | `nine78.companyrnd` | Effects key J -> Y (text setting); headlamp H kept |
| [Don't Blink](https://thunderstore.io/c/lethal-company/p/CptDristyler/DontBlinkV81/) | as in the friends pack | `Orion.DontBlink` | Manual blink C -> N, in its config |
| [DinguPet](https://thunderstore.io/c/lethal-company/p/SEXO67/DinguPet/), [LethalHands](https://thunderstore.io/c/lethal-company/p/SlapItNow/LethalHands/) | as in the friends pack | `com.tavin.dingupet`, `SlapitNow.LethalHands` | DinguPet keeps J (seen first); LethalHands' square up J -> 7 |

Also in the runs, not moved: ToggleMute (M, free), QuickQuitToMenu and Interactive Terminal API (left alone), Brutal Company
Minus (no clash).

All in one-player game runs on 2026-12-05 with Blame Finder ([log](test-logs/2026-12-05-MB-MHKeys), with the remembered picks
`nine78.modpackharmonizer.keybinds.json`): no error from this part (the 4 errors were Brutal Company Minus' own "Failed to destroy
network objects"), and each moved key checked in the log and in the mods' configs. Two earlier runs found two bugs, fixed before
this one: config keys weren't read when BepInEx's manager object is destroyed (`HideManagerGameObject = false`;
[log](test-logs/2026-12-05-MB-MHKeys-noconfig)), and text key settings weren't read, so LethalHands moved onto Company R&D's H
([log](test-logs/2026-12-05-MB-MHKeys-nostring)).

Settings **Keybinds - General**: `Enabled`, `Core mods`, `Mods left alone`. Files: `src/ModpackHarmonizer/Keybinds/`.
<!-- /part: keybinds -->

## v81 call fixer
<!-- part: callfix -->
**The problem.** Some older mods call game methods whose parameters v81 changed. C# fills in optional parameters when a mod is
compiled, so an old DLL asks for the old signature, which no longer exists: that code can't run (`MissingMethodException`), and
Harmony can't patch it (it has to copy the broken call first; tried for Voodoo Enemy, 2026-12-04). Her answer: "In Modpack Harmonizer".

**What it does** (setting **v81 call fixer - General / Enabled**; the fix is in `ModpackHarmonizer.Preloader.dll`, BepInEx/patchers,
`CallFixer.cs`, made from our tested VoodooEnemy v81 Patch loader): before mods load, for each mod it knows (`ScarySpringMan.dll`,
`DramaMask.dll`, `AnomalousDucks.dll`, `Gnomes.dll`, `PjonkGoose.dll`, `Snowlance.Rats.dll`, `ReavsStuff.ShibaEnemy.dll`; and, under
the [LethalPlaytime v81 fixes](#lethalplaytime-v81-fixes) setting instead, `Nuclear_Fox.SmilingCritters.dll` and `Nuclear_Fox.LethalPlaytime.dll`) it makes a fixed copy in `BepInEx/cache/ModpackHarmonizer-v81CallFixer/` (once; rebuilt when
the mod, the fixer or the game changes) and points BepInEx's `Assembly.LoadFile`/`LoadFrom` and FixPluginTypesSerialization's list at
it. The mod's own folder is never written to. The changes (Mono.Cecil, each one found by scanning those DLLs against v81's
Assembly-CSharp for references that don't resolve):
- `EnemyAI.PlayerIsTargetable(player, bool, bool)` → v81's 4-parameter version (`checkForMineshaftStartTile = true`)
- `EnemyAI.TargetClosestPlayer(float, bool, float)` → v81's 6-parameter version (`false, false, true`)
- `PlayerControllerB.HasLineOfSightToPosition(Vector3, float, int, float)` → v81's 5-parameter version (`layerMask = -1`)
- `EnemyAI.ChooseFarthestNodeFromPosition(pos, avoidLineOfSight, offset, doAsync, maxAsyncIterations, bool capDistance)` → v81's
  `int capDistance` (-1 = no cap): `false` becomes -1, `true` 1 (0.1.58, LethalPlaytime and SmilingCritters)
- `RoundManager.PlayRandomClip` (5 → 6 parameters) and `DropAllHeldItemsAndSync()` → `DropAllHeldItemsAndSyncNonexact()`, as in our
  VoodooEnemy patch
- `PlayerControllerB.DropAllHeldItemsServerRpc()` (gone in v81; it dropped the player's items on every game) → `DropAllHeldItemsAndSyncNonexact()`,
  which does that (Gnomes: a held gnome's teleport)
- `PlayerControllerB.DropAllHeldItems(bool, bool)` → v81's 9-parameter version (`setInShip = false, setInElevator = false`, the five
  synced positions `Vector3.zero`, v81's defaults) (PjonkGoose: moving a body)
- `EntranceTeleport.exitPoint` (a field v81 removed: the other side's `entrancePoint`, which `FindExitPoint` used to set) → a small
  method added to the copy, `ModpackHarmonizerV81.CallFixes.MH_v81ExitPoint(EntranceTeleport)`: calls `FindExitPoint()` if the exit
  isn't known yet and gives `exitScript.entrancePoint`, or null (PjonkGoose: going through doors, and its list of doors in `Start`)
- DunGen types the mod expects in Assembly-CSharp (`DunGen.CoroutineHelper`) → DunGen.dll, where v81 moved them
- DramaMask: its `[HarmonyPatch(typeof(GrabbableObject), "ActivateItemServerRpc")]` → `"ActivateItemRpc"` (v81's name, same
  parameters), and its `ItemActivatePatch.Postfix` no longer skips every other use on the host (the old server RPC ran twice on the
  host, v81's `SendTo.NotMe` RPC runs once there)
- `Assembly.Location` in the mod → the original DLL's path, so it finds its own files next to it
- The mod's other files and folders (up to 64 MB) are copied beside the fixed copy, because libraries such as DawnLib look for a
  mod's asset bundles next to its loaded DLL (Rats' `Assets/rat_nest`; 2026-12-11)
- `SnowyLib.Vector3Extensions.GetFloorPosition(Vector3, float)` → the installed SnowyLib's longer overload, with its extra parameters'
  own defaults read from SnowyLib (1.30.0, 2026-12-09: `maxDistance = 80`, `mask = 268437761`); only when the two-parameter one is
  gone. Rats 1.4.2 was built against the old one, so a rat couldn't drop what it carried (`MissingMethodException` in
  `RatAI.DropObjectClientRpc`, 248 times in one evening of four-player play, 2026-12-11)
- RPCs from an old NetcodePatcher (`NetworkManager.__rpc_func_table.Add` in an `InitializeRPCS_X` method): v81's Netcode never reads
  that table, it looks in the type's own list, filled by its `__initializeRpcs()` override, which these mods don't have; so every
  RPC of theirs throws `KeyNotFoundException` where it arrives. The type gets that override (the same handlers through `__registerRpc`,
  then the base class's `__initializeRpcs`, so the game's own EnemyAI RPCs still register). Anomalous Ducks' duck (6 RPCs) and
  DramaMask's NetworkHandler (3).
- DramaMask's Clay Surgeon transpiler (`ClaySurgeonAIPatch.DoAIIntervalPatch`) writes a call to `PlayerIsTargetable` found by name with
  three arguments; on v81 that's the 4-parameter method, so the patched method is invalid and Harmony throws. DramaMask patches its
  classes one by one with nothing to catch that, so everything after it was never patched: the Baboon hawk patch and the one that makes
  its NetworkHandler. Then its `PlayerControllerB.Update` postfix threw every frame (49,943 times in 15 minutes) and its
  `DropAllHeldItems` prefix threw inside `KillPlayer`, so a death never finished. The transpiler's list gets a `Ldc_I4_1` before that
  call (v81's default `true`).
- DramaMask's "stop out of bounds" transpilers (on nine player loops: EnemyAI's `CheckLineOfSightForPlayer`,
  `CheckLineOfSightForClosestPlayer`, `GetAllPlayersInLineOfSight`, `GetClosestPlayer`, `TargetClosestPlayer`, and the Bunker Spider,
  Old Bird, Ghost Girl and Butler) each give `ModifyPlayerArrayPatchBase.AddOobCheckToLoopPredicate` a hard-coded "load the loop
  counter" instruction. v81 renumbered those methods' locals: in `CheckLineOfSightForPlayer` local 1 is now a `Vector3`, in
  `CheckLineOfSightForClosestPlayer` local 4 a `bool`, so the patched methods are invalid and Mono throws `InvalidProgramException`
  while DramaMask patches (found in Unity's Player.log on the 2026-12-05 rerun, after the Clay Surgeon fix). Same result as above:
  its patching stops, no NetworkHandler. When DramaMask loads, a prefix on `AddOobCheckToLoopPredicate` (from the preloader) swaps
  that instruction for the one the loop's own condition loads (the nearest labelled instruction before the loop's `blt`).
Every DramaMask transpiler was then run offline on v81's code, with and without these fixes: each result checked for a balanced stack,
and every local the transpilers load checked for the right type (without the loop fix, the two above fail; with it, none).
**Every changed class is checked before the game sees it** (0.1.60).
- Short jumps in a changed method are made long. Cecil writes a jump in the form it has, and a short jump reaches only 127 bytes, so
  one inserted instruction could make it wrap around. LethalPlaytime 1.3.6's `HuggyAI.GetAnyPlayerLooking` and
  `DogdayAI.GetAnyPlayerLooking` had a 127-byte loop jump; the `HasLineOfSightToPosition` fix added one byte, so the jump landed before
  the method's start. Mono crashed the whole game the first time Huggy Wuggy checked for players looking at him (0.1.58 and 0.1.59,
  overnight test, 2026-12-24).
- Each changed method's stack is walked: every jump lands inside the method, every path brings the same stack depth, calls get as
  many values as they take, and `ret` leaves only the return value. A class that fails is put back exactly as it was, and the log
  gets one line.
- The written copy is read back and checked again. A class that fails there is left out and the copy is made again. If it still fails,
  the mod loads as it is. A mod whose old calls are left in throws a `MissingMethodException`, which the game survives; broken code
  doesn't.
- Registered RPC handlers are made as the delegate type `__registerRpc` takes, `NetworkBehaviour.RpcReceiveHandler`. The old
  table's type was `NetworkManager.RpcReceiveHandler`, which has the same shape but is a different type.
- Offline check: `tools/callfixer/check` (it runs the built fixer on a mod's DLL, then the guard's own tests). With 0.1.59's fixer,
  Huggy and Dogday fail; with 0.1.60's, LethalPlaytime, SmilingCritters, Shiba, DramaMask, Anomalous Ducks, Gnomes and PjonkGoose
  pass. ILVerify also finds no stack, signature or missing-method errors in the fixed copies, only the access notes the original mods have too.

A mod version that needs none of these loads as it is. What it did is in the log and the `harmonize` menu.

| Mod | Version | Changes | How it was checked |
|---|---|---|---|
| [Scary Coil Head](https://thunderstore.io/c/lethal-company/p/Goobius/Scary_Coil_Head/) | 1.0.1 | 3 × `PlayerIsTargetable`, 2 × `HasLineOfSightToPosition` | Rewritten copy rescanned: no unresolved game reference; the fixed copies load in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)); the two problems that run found were fixed 2026-12-05 and checked offline, not run again yet |
| [Stealthy Masks (DramaMask)](https://thunderstore.io/c/lethal-company/p/necrowing/DramaMask/) | 2.1.4 | `DunGen.CoroutineHelper`, the `ActivateItemRpc` patch, the host skip, the Clay Surgeon transpiler's call, its loop checks' counters, its NetworkHandler's RPC list | Rewritten copy rescanned and decompiled, its transpilers run offline on v81's code; the fixed copies load in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)); the 2026-12-05 rerun ([log](test-logs/2026-12-05-MHSmall-rerun)) confirmed the Clay Surgeon and RPC fixes load, and found the loop counters (fixed the same day, checked offline, not run again yet) |
| [Anomalous Ducks](https://thunderstore.io/c/lethal-company/p/Sconeys/AnomalousDucks/) | 1.1.5 | 6 × `PlayerIsTargetable`, 6 × `TargetClosestPlayer`, 8 × `HasLineOfSightToPosition`, the duck's RPC list | Rewritten copy rescanned and decompiled; the fixed copies load in the one-player game run 2026-12-04 ([log](test-logs/2026-12-04-night-MHSmall)); the two problems that run found were fixed 2026-12-05 and checked offline, not run again yet |
| [Gnomes](https://thunderstore.io/c/lethal-company/p/Sconeys/Gnomes/) | 2.1.21 | 5 × `PlayerIsTargetable`, 6 × `TargetClosestPlayer`, 7 × `HasLineOfSightToPosition`, `DropAllHeldItemsServerRpc`, the gnome item's RPC list | Automated one-player run on a copy of the friends pack ([log](test-logs/2026-12-06-0118-solo-on-kills), 2026-12-06): the fixed copy loaded, Blame Finder's scan of it found no missing game member, a spawned gnome ran its AI for 15 s (moved 15 m, targeted the player) with no error, and dropped its loot when killed; two-copy LAN run ([log](test-logs/2026-12-06-0118-lan)): the gnome ran on host and guest with no error; the test tool's kill call (owner only) didn't remove it there, so killing it with two players is not checked |
| [PjonkGoose](https://thunderstore.io/c/lethal-company/p/XuXiaolan/PjonkGoose/) | 2.0.1 | 3 × `EntranceTeleport.exitPoint`, 1 × `DropAllHeldItems(bool, bool)` | Same run: the fixed copy loaded with no missing game member, a spawned goose ran 20 s (moved 54 m) with no error, its `GoThroughEntrance` ran without error, the added method gave each of the moon's four doors the other side's position, and it dropped its loot when killed; two-copy LAN run ([log](test-logs/2026-12-06-0118-lan)): goose ran and died on host and guest with no error, the guest got its loot's value; at the end of that round the guest's game no longer listed Christmas Pjonk and the Golden Egg (cause not found) |
| [Shiba Bat Inu](https://thunderstore.io/c/lethal-company/p/ReavsStuff/ShibaBatInu/) | 0.0.7 | 1 × `HasLineOfSightToPosition`, its RPC list (6) | Rewritten copy rescanned offline: no unresolved game reference (0.1.58); not run in the game yet |
| [SmilingCritters](https://thunderstore.io/c/lethal-company/p/Nuclear_Fox/SmilingCritters/) | 2.1.2 | 2 × `TargetClosestPlayer`, 3 × `ChooseFarthestNodeFromPosition`, 1 × `HasLineOfSightToPosition`, its RPC list | Same (0.1.58) |
| [LethalPlaytime](https://thunderstore.io/c/lethal-company/p/Nuclear_Fox/LethalPlaytime/) | 1.3.6 | 6 × `TargetClosestPlayer`, 3 × `ChooseFarthestNodeFromPosition`, 3 × `HasLineOfSightToPosition`, 2 × `PlayerIsTargetable`, 2 × `DropAllHeldItems`, 4 RPC lists | Same (0.1.58) |
<!-- /part: callfix -->

## How it works
### One plugin (and one preloader), thirteen parts
- `HarmonizerPlugin` (`nine78.modpackharmonizer`) is the only BepInEx plugin. It soft-depends on every mod any part supports (so
  they've loaded and patched before it starts), on LethalConfig, and on the three older harmonizers' GUIDs (so it can see them).
  Its only hard dependency is Interactive Terminal API.
- Each part lives in its own namespace (`ModpackHarmonizer.Firing`, `.Kills`, `.Tweaks`) with the older harmonizer's code, changed as
  little as possible. Each has its own `Plugin` class with `Start` (the old `Awake`) and `TurnOff`, its own log source
  (`Modpack Harmonizer/Firing` etc.), its own embedded roster (`Firing.roster.json`, `Kills.roster.json`, `Tweaks.roster.json`)
  and its own Harmony names, all starting with `nine78.modpackharmonizer.<part>`.
- **Safety switch per part** (`Part.cs`): each part starts inside its own try/catch. If it throws, that part's `Safety.Off` is set,
  its coroutine host is destroyed, and every patch whose Harmony owner starts with that part's name is taken out. The other parts
  are untouched. Inside a part, the old safety code still works as before: every patch method has a finalizer guard that logs its
  error and lets the game carry on (a true/false prefix that fails answers "run the original"), and a part whose patches can't all
  be added takes all of its own out again.
- **The startup part's preloader** (`ModpackHarmonizer.Preloader.dll`, in `BepInEx/patchers`) is the only other file. It changes
  no game file; it's there because FastStartup's loop starts before any normal plugin of ours could patch it (see [Startup](#startup)).
- **Older harmonizer installed too:** the part sees its GUID in BepInEx's plugin list, logs a red error (LogError) saying to remove
  it, and stays off: no patches, no settings, no terminal alias. The old mod keeps working. The same goes for our MemeSoundboard v81
  Patch (`nine78.memesoundboard_v81_patch`) and MirrorDecor v81 Patch (`nine78.mirrordecor_v81_patch`): the matching part stays
  off, so nothing is done twice. Modpack Harmonizer soft-depends on both GUIDs, so they load first and are seen.
- Patches that belong to "us" are recognised by the `nine78.modpackharmonizer` prefix, so no part warns about another part's patches
  as if they were an unsupported mod's.

### Rosters: other mods are only found by exact names
Each part's `roster.json` lists the mods it supports, their plugin IDs, and the exact types, methods, fields and settings of theirs it
uses. Nothing guesses a name: a name that's missing in an installed mod turns off only what needs it, with a warning saying the
version isn't the one it was made for. The tools check these names against the real mods (see [Testing](#testing)).

### Firing and team wipes: deciders, connections, splitting
- **Deciders.** Each supported mod that decides what's lost has its patches on a few game methods (see the table below). When the host
  picks a choice, the part takes the other deciders' patches **out** of those methods (with each mod's own Harmony name) and puts
  them back, in their original order (`PatchOrder.cs`), when they're needed again. A choice is turned into "which mod decides, with
  which of its settings" by `Planner.cs`, from the roster.
- **Other mods' settings.** When a choice needs another mod's setting changed, the setting file is backed up first
  (`BepInEx/config/FiringTeamWipePatcher-backups`, plus `original-values.json`), and the value is set through BepInEx. Settings read
  only by a transpiler are applied by adding and removing an empty prefix, which makes HarmonyX rebuild the method and re-run the
  transpilers.
- **Connections** (`Connections.cs`) fix the known clashes listed under [Fixes](#fixes): reordering two mods' transpilers,
  narrowing LethalWashing's check to scrap, and keeping PersistentPurchasesRewritten's unmoved furniture in the ship. Each only
  works with the exact versions it was made for.
- **Splitting** (`Splitting.cs`) lets scrap and gear (and, with KeepFurniture, furniture, suits and upgrades) be chosen one at a time.
- **Health** (`Shared/PatchHealth.cs` + `Shared/MissingCode.cs`) reads each supported mod's patch methods from its DLL and looks for game code that's
  gone. A decider with broken patches is kept off.

### Kill enemies: watching kills, holding bodies, stopping rewards
- `Patches.cs` records who hit each enemy and when it died (prefixes that only record, first in line).
- `VoidFix.cs` moves items that would spawn at Enhanced Monsters' hidden corpse back to where the enemy died.
- `Holds.cs` makes Body Remover, EverythingCanDie and EverythingCanDieAlternative wait for SellBodies' body and DeathAnimations'
  animation before they remove or hide a dead enemy.
- `Rewards.cs` puts a prefix on each installed reward mod's paying method. It answers "run it" unless the host's choice says this kill
  shouldn't pay that mod, and gives one answer per enemy and mod.

### Tweaks: lines, ways, picks and clashes
- **Lines** (`Lines.cs`): one setting per thing two or more installed mods can do. Found at the main menu, when every mod has loaded.
- **Ways** (`Ways.cs`): how each mod is switched for a line: its own setting (written through BepInEx, its file backed up first in
  `BepInEx/config/TweaksHarmonizer-backups`), an InputUtils key, a cached key to refresh, or (NicheTweaks) its patch classes,
  patched or unpatched live with **NicheTweaks' own Harmony instance**. Only one mod does each line.
- **Picks** (`Picks.cs`): mods that can't both run and have no setting for it. Once, when the main menu first opens, the patches of
  the mods not picked are removed (by their Harmony owner, and LobbyControl's MonoMod hooks are disposed). So a pick works after a
  restart.
- **Clashes** (`Clashes.cs`): pairs of installed mods that break each other in a way no setting can fix. They're only reported, as a
  red error in the log.

### Host and guests
The host decides; guests follow while they're in the host's lobby, and get their own choices back when they leave. Each part has
its own named messages, all starting with `ModpackHarmonizer.`:

| Part | Messages | What they carry |
|---|---|---|
| Firing and team wipes | `ModpackHarmonizer.Firing.Hello`, `.Choices`, `.Options`, `.Ask`, `.Answer`, `.Move`, `.Settings`, `.Refused` | Which mod decides each event, the menu as the host sees it, a guest's change request and the host's answer, what's chosen separately, the other mods' settings every game reads, and settings a guest couldn't use |
| Kill enemies | `ModpackHarmonizer.Kills.Hello`, `.Choices` | On or off, and each menu line's choice |
| Tweaks | `ModpackHarmonizer.Tweaks.Hello`, `.HostLines` | The host lines' values and which mod does them (each player's own lines are never sent) |

Settings CSync already sends are never sent again.

### Settings and the first run
One file, `nine78.modpackharmonizer.cfg`. Each part's sections are its old ones with the part's name in front ("Kill enemies -
General"), because LethalConfig treats two settings with the same section and key in one mod as the same one. On the first run
(no file yet), `Migration.cs` reads the older harmonizers' files, writes their values under the new section names, and reloads
the file; each part then picks its values up as it binds its settings. Every copied value is logged (except the PIN); the old
files are only read.

### Terminal
`harmonize` opens `HarmonizeMenu`. A part's menu derives from `PartMenu`: opened from `harmonize`, its pages are drawn in the
`harmonize` app, with an "All parts" line; typed by its old command (`firing`, `tweaks`), it works alone, as before. The suits and kill enemies pages open only from `harmonize`.

### Source files
All in `src/ModpackHarmonizer`. Each part's folder is its own namespace; nothing in one part uses another part's code.

| File | What it does |
|---|---|
| `HarmonizerPlugin.cs` | The only BepInEx plugin: its GUID, soft dependencies, and starting the parts |
| `Part.cs` | The list of parts, and each part's safety switch (start, turn off, take its patches out) |
| `Migration.cs` | Copies the older harmonizers' settings on the first run |
| `Terminal/TerminalMenu.cs` | What every menu draws with (a page of text over a list of lines, pages of 8, "Leave") |
| `Terminal/PartMenu.cs`, `Terminal/HarmonizeMenu.cs` | A part's menu, drawn on its own or under `harmonize`; the `harmonize` page |
| `Shared/Session.cs` | Host or guest, in a lobby or not, and the list of guests |
| `Shared/JsonMessages.cs` | Sending and reading the parts' named messages (one JSON string each) |
| `Shared/PartPatches.cs` | Finds a part's own `[HarmonyPatch]` classes and guards their methods before they're added |
| `Shared/PatchHealth.cs`, `Shared/MissingCode.cs` | Finds other mods' patches that use game code that's gone (one `PatchHealth` per part) |
| `Shared/OtherPlugins.cs` | The plugin a patch method comes from |
| `Shared/LethalConfigSupport.cs` | Shows the settings in LethalConfig, if it's installed |
| **Each part** | `Plugin.cs` (start and turn off), `Settings.cs` (its settings), `Safety.cs` (its guard and Off), `Net.cs` (its messages), `Menu.cs` (its terminal pages), `Roster.cs` + `roster.json` (the mods it supports) |
| `Firing/` | `GamePatches.cs` (its patches on the game), `Deciders.cs`, `PatchOrder.cs`, `Planner.cs`, `Options.cs` (the menu's lines and changes), `OtherMods.cs` (finding other mods' settings) and `OtherMods.Changing.cs` (backing up and changing them), `GuestSettings.cs`, `Connections.cs`, `Splitting.cs`, `Support.cs` (HUD messages and warnings); `SelfTest/` is the game test, Debug builds only |
| `Kills/` | `Plan.cs` (what's installed and needed), `Patches.cs`, `VoidFix.cs`, `Holds.cs`, `Rewards.cs`, `Deaths.cs`, `Support.cs` |
| `Tweaks/` | `GamePatches.cs`, `Lines.cs`, `Ways.cs`, `Picks.cs`, `Clashes.cs` |
| `Saving/`, `Startup/`, `Soundboard/`, `Mirror/`, `Tokucade/`, `Brackens/`, `Dropship/`, `RouteRandom/`, `Quota/`, `Deadline/`, `KillMoney/`, `Clownfish/`, `MoonPage/`, `OffMesh/`, `OutsideHold/`, `CallFix/`, `MoonDropship/`, `JoinHandlers/`, `Leaver/`, `FinesWindow/`, `MoonFilter/` | The small parts: `Plugin.cs`, `Safety.cs` (the fix itself, or what the preloader did), `Menu.cs`; `Startup/Settings.cs`; `Mirror/MirrorCameraTarget.cs` and `Mirror/ResizeFix.cs`; `KillMoney/Rule.cs` (when it pays); `Quota/Carryover.cs` and `Quota/CompanyDeadline.cs` (0.1.20) |
| `ModFixes/` | One small fix per mod: `ModFix.cs` (what each has: setting, safety switch, menu page) and `Scp3199.cs`, `Scp966.cs`, `Observer.cs`, `Scp4666.cs`, `Casino.cs`, `Symbiosis.cs`, `Radiation.cs`, `FireExits.cs`, `Scp4271.cs`, `Seamines.cs`, `TulipPunch.cs`, `ChuteSlot.cs`, `SlotGuard.cs`, `BoomboxBelt.cs`, `Scp498.cs`, `LoudnessCap.cs`, `LoudClips.cs` (its list of loud modded clips) and `VanillaClips.cs` (the game's own clips), `EnemyLootUnique.cs`, `PjonkGooseUtils.cs`, `ChuteBlocked.cs`, `CookieAtlas.cs`, `DecalNoMaterial.cs`, `SnowyEyes.cs`, `LootValues.cs`, `DeadNetworkPrefabs.cs`, `Posters.cs` |
| `Keybinds/` | `Plugin.cs` (its settings), `Safety.cs` (reading every key, the fixed keys, moving and remembering), `Menu.cs` |
| `../ModpackHarmonizer.Preloader/Patcher.cs` | The preloader: `Patcher` (BepInEx's patcher entry, patches no game file) and the startup part's `StartupFix` |
| `../ModpackHarmonizer.Preloader/CallFixer.cs` | The v81 call fixer: `CallFixer` (the cached fixed copies and pointing loads at them) and `CallFixes` (the changes) |

## Every method it patches
From the built Release DLL (its `[HarmonyPatch]` classes, read with a patch inventory tool) and its `Harmony.Patch` calls, which
patch only when the mods named in that row are installed and the part needs it. "Ours" means the patch method is in this DLL.

### Game methods
| Method | Kind | Part | When | Why |
|---|---|---|---|---|
| `MenuManager::Start` | Postfix | Firing | always | Every mod has loaded: puts guest settings back after a crash, and applies the deciders |
| `MenuManager::Start` | Postfix | Tweaks | always | Applies the picks (once), reports clashes, finds the lines and applies them |
| `StartOfRound::Awake` | Postfix | Firing | always | A new lobby: remembers the game's starting moon, resets the menu and warnings |
| `StartOfRound::Start` | Postfix (last) | Firing | always | Host: applies the deciders again (some mods patch as a lobby starts), warns about unsupported mods, watches settings |
| `StartOfRound::Start` | Postfix (last) | Kills | 2+ supported mods | Starts a new day's records; host warns about unsupported mods |
| `PlayerControllerB::ConnectClientToPlayerObject` | Postfix | Firing, Kills, Tweaks, Suits | Firing, Tweaks always; Kills when it has menu lines; Suits with More Suits | Registers each part's messages once this player is in a lobby (Suits: a guest also asks for the host's suit IDs) |
| `MenuManager::Start` | Postfix | Suits | with More Suits | Finds the suit packs once |
| `PlayerControllerB::ConnectClientToPlayerObject` | Postfix (last) | Tweaks | always | Sets key lines again (GeneralImprovements reads its keys as the player connects) |
| `EnemyAI::KillEnemy` | Prefix (first) | Kills | 2+ supported mods | Records where and when an enemy died. Changes nothing |
| `EnemyAI::HitEnemy`, `EnemyAI::HitEnemyOnLocalClient` | Prefix (first) | Kills | 2+ supported mods | Records who hit it. Changes nothing |
| `NetworkObject::Spawn(bool)` | Prefix (first) | Kills | Enhanced Monsters + an item-dropping mod | Moves an item spawning at a hidden corpse to where the enemy died |
| `NetworkObject::Despawn(bool)` | Prefix | Firing | something is chosen separately when fired | Keeps the kind of item (scrap or gear) the host chose to keep from being removed |
| `StartOfRound::ResetShipFurniture` | Prefix (first), Postfix (last), Finalizer | Firing | something is chosen separately when fired | Moves kept items to the floor, removes the kind chosen to be lost, and keeps or loses furniture, suits and upgrades one at a time |
| `GameNetworkManager::ResetSavedGameValues`, `StartOfRound::ResetShipFurniture`, `UnlockableSuit::SwitchSuitClientRpc` | Empty prefix, added then removed | Firing | a setting read in a transpiler is changed | Makes HarmonyX rebuild the method, so other mods' transpilers read the new setting |
| `GrabbableObject::SetScrapValue(int)` | Prefix | Tokucade Scrap | with Tokucade Scrap | A spawned Tokucade item with no scan node gets one just before the game looks for it. Any other item: nothing |
| `ItemDropship::Update` | Prefix (first) | FasterItemDropship | with FasterItemDropship | Fills FasterItemDropship's missing terminal / delivery list from the dropship's own. When both are there: nothing |
| `Terminal::Awake` | Postfix (last, after RouteRandomRedexed) | RouteRandomRedexed | with RouteRandomRedexed | Its two route random pages get `""` if their text is null |
| `EnemyAI::KillEnemy` | Prefix (first, before MoneyForKills), Finalizer | Kill money | with MoneyForKills | Notes `isEnemyDead` and whether the call only despawns (`destroy` and `enemyType.canBeDestroyed`), and takes the note off again. Changes nothing |
| `EnemyAI::KillEnemyOnOwnerClient` | Prefix (first), Finalizer | Kill money | with MoneyForKills | Notes `overrideDestroy` for the calls inside it. Changes nothing |
| `SandWormAI::OnCollideWithEnemy`, `KillLocalPlayer::OnTriggerEnter` | Prefix (first), Finalizer | Kill money | with MoneyForKills | Marks the calls inside them as killed by something (the Earth Leviathan, a kill trigger). Changes nothing |
| `TimeOfDay::SetNewProfitQuota` | Prefix (first), Finalizer | Quota | MoneyForKills + ProgressiveDeadline, Lategame Upgrades or Emergency Dice | Notes `timesFulfilledQuota` on the host (and clears the note). Changes nothing |
| `MenuManager::Start`, `StartOfRound::Start` | Postfix | Keybinds | always | Reads every key and moves clashing ones (see Keybinds) |
| `TimeOfDay::SetNewProfitQuota` | Prefix (first), Postfix (first), Postfix (last), Finalizer | Deadline | Configurable Quota + ProgressiveDeadline | Notes the quota count and Configurable Quota's deadline; keeps the longer deadline, sets the days counter, syncs |
| `StartOfRound::SetTimeAndPlanetToSavedSettings` | Postfix (last) | Deadline | Configurable Quota + ProgressiveDeadline | Start of a run: the longer starting deadline |
| `HUDManager::ApplyPenalty` | Transpiler (last) | Death fines | CustomDeathPenalty + Lategame Upgrades | The fine for each dead player: CustomDeathPenalty's, then Life Insurance on top (the lower of its two ways); Lategame Upgrades' own call there is taken out |
| `HUDManager::ApplyPenalty` | Prefix (first), Postfix (last) | Fines window | with CustomDeathPenalty | Notes the credits; afterwards, if no credits were taken and the quota didn't go up, resets the `displayPenalty` trigger so the window doesn't come up. The fine isn't changed |
| `StartOfRound::ShipHasLeft` | Prefix (first) | Fines window | with CustomDeathPenalty | Notes the quota before CustomDeathPenalty can raise it. Changes nothing |

### The supported mods' patches it switches
It doesn't patch these game methods itself: it takes the deciders' own patches out, puts them back, or changes their order, with each
mod's own Harmony name.

| Game method | Whose patches | What it does |
|---|---|---|
| `RoundManager::DespawnPropsAtEndOfRound` | NoDeathDespawn, KeepScrap, LCNoPropsLost, DontLoseAllScrap, ConfigurableWipe, ScrapLossBalancer, Save Our Loot, SafeSoloScrap, PreventLoosingScrap, Lethal Company Enhancer | Only the mod that decides a team wipe keeps its patches. LCNoPropsLost's and SafeSoloScrap's transpilers are moved before Scrap Insurance's |
| `StartOfRound::ResetShipFurniture`, `GameNetworkManager::ResetUnlockablesListValues`, `ES3::DeleteKey(string, string)` | KeepFurniture (PixL) | Kept or taken out when it decides being fired |
| `StartOfRound::playersFiredGameOver`, `StartOfRound::ResetShip` | PersistentPurchasesRewritten | Kept or taken out |
| `GameNetworkManager::ResetSavedGameValues`, `StartOfRound::ResetShip` | KeepUnlocks | Kept or taken out |
| (any) | Hypick.BetterShotgun, HexiBetterShotgun (on `ShotgunItem`), VeryLateCompany, ScanFix (all their patches), LobbyControl's MonoMod hooks | Tweaks' picks: the mods not picked lose these at the first main menu |
| NicheTweaks' own patch classes | NicheTweaks | Tweaks: patched or unpatched with NicheTweaks' own Harmony instance, one line at a time |

### Other mods' methods
| Method | Kind | Part | Why |
|---|---|---|---|
| DawnLib's `Dawn.DawnCommands:FilterCommand` | Prefix + Postfix | Moon filter | `filter weather` / `filter price` are LethalLevelLoader's filters (no weather; affordable); `none`/`reset` clears them; the "valid tag" answer names them |
| DawnLib's `Dawn.MainGroupAlgorithm:Group` | Transpiler | Moon filter | DawnLib's own moon list (the moons page) without the moons LethalLevelLoader's weather/price filter hides |
| PersistentPurchasesRewritten's patch that saves owned furniture (on `playersFiredGameOver`) | Postfix | Firing | Furniture never moved stays where the game puts it (1.0.0 only) |
| LethalWashing's prefix on `NetworkObject::Despawn` | Postfix | Firing | While Save Our Loot decides a team wipe, it only protects scrap, not gear (1.4.1 only) |
| `SellBodies.Patches.KillEnemyServerRpcPatcher:SpawnScrapBody` | Postfix | Kills | Notes when SellBodies' body is due, so removers wait |
| `EverythingCanDieAlternative.HealthManager:WaitForDeathAnimationAndDespawn`, `EverythingCanDieAlternative.Patches:HandleSpikeKillCleanup` | Postfix | Kills | Holds its despawn until the body and the animation are done |
| `EverythingCanDieAlternative.HealthManager:ProcessHit`, `:ProcessDamageDirectly` | Prefix (first) | Kills | Records the hit (it can kill before the game's own `HitEnemy`) |
| `EverythingCanDieAlternative.HealthManager:ProcessHit` (prefix, first) and `:SendDamageBatch` (transpiler) | Prefix + transpiler | Kills | On a guest, ECDA sent every hit to the host in the guest's own player's name, whatever made it, so a dead spectator's machine could "kill" a monster (QUEUE 5it, 2026-12-11: Hitmarker said a dead player killed an Urchin). The one `stfld HitData.PlayerClientId` now stores the player who really hit (ProcessHit's `playerWhoHit`); with no player hitter, ECDA's guess stays while the guest's player is alive (modded weapons may not pass a player) and becomes 0 (nobody) once it is dead. `Kills/EcdaHitter.cs`. Two-copy LAN test 2026-12-11 (Debug-only `Kills/SelfTest`, `--mh-ecda-test`): the host received 1, 1, 0 for a hit by the guest's player, by nobody while alive, by nobody after death ([logs](test-logs/2026-12-11-ecda-hitter-lan)) |
| `EverythingCanDie.Patches:MoveBody` | Postfix | Kills | Holds hiding the corpse until the animation (and a Blob's body) is done |
| `CleanEnemies.Patches.UpdateListLoop:CheckIfDespawn` (Body Remover) | Prefix | Kills | Skips an enemy until its body and animation are done |
| `Huntdown.Patches.RoundManagerPatch:SpawnMissionReward` | Prefix | Kills | Its reward lands where the last target died |
| SellBodies (`SpawnScrapBody`, `MoveBody`, `DropMaskOnDeath`), Enhanced Monsters (`EnemyAI_Patches:KillEnemy`), Lategame Upgrades (`EnemyAIPatcher:SpawnSample`), GetLootForKills (`KillPatch:PatchKillEnemyOnOwnerClient`), MobDrops (each `Patch…Drop:instantiateDrop`), EnemyLoot (each `…Drop:Patch`), MoneyForKills (`MoneyPatch:KillEnemyPatch`) | Prefix (first) | Kills | Only when the host has menu lines: skips that mod's reward for a kill the host's choice excludes |
| `MoreSuits.MoreSuitsMod+StartOfRoundPatch:StartPatch` (More Suits) | Prefix, Postfix | Suits | Notes the list length before More Suits adds suits; afterwards records its IDs, restores them, applies the host's order and fixes shop pages |
| `ReservedItemSlotCore.SessionManager:OnSaveGameValues` (ReservedItemSlotCore) | Prefix | Saving | Skips it only while the game quits (no `NetworkManager` left), where it threw |
| `FastStartup.TimeSavers.SplashSaver:Start` (FastStartup) | Prefix (from the preloader, as FastStartup's DLL loads) | Startup | Returns false, so FastStartup's background splash-skip task never starts (`BlockSplashSkip`) |
| `MirrorDecor.Plugin:Resize(RenderTexture, int, int)` (MirrorDecor) | Prefix (replaces it) | MirrorDecor | Never releases the mirror's texture while a camera uses it |
| `CreepyBrackens.Patches.BrackenUpdatePatch:UpdatePatch` (CreepyBrackens; an async method, so its state machine's `MoveNext`) | Transpiler | CreepyBrackens | The sound's address, once built, goes through `Brackens.Safety.RealAddress`: unchanged if that file exists, otherwise the sound next to CreepyBrackens.dll |
| Not patched, changed once at start: MemeSoundboard's shop item info `TerminalNode` (via LethalLib's `Items.shopItems`), MirrorDecor's prefab camera (`targetTexture` cleared, `MirrorCameraTarget` added) | Data | MemeSoundboard, MirrorDecor | See those parts |
| `ProgressiveDeadlineMod.Patches.ProfitQuotaPatch:ProgressiveDeadline` (ProgressiveDeadline, its postfix on `SetNewProfitQuota`) | Prefix (first) | Quota | Skipped when no new quota started (MoneyForKills skipped the game's method), so the deadline isn't set back |
| `MysteryDice.Patches.TimeOfDayPatch:OnNewProfitQuota` (Emergency Dice, its postfix on `SetNewProfitQuota`) | Prefix (first) | Quota | Skipped when no new quota started, so "Increased Rate" lasts the quota |
| `MoreShipUpgrades.Patches.RoundComponents.TimeOfDayPatcher:SetNewProfitQuotaPrefix` (Lategame Upgrades, its prefix on `SetNewProfitQuota`) | Prefix (first) | Quota | Skipped when MoneyForKills' `MoneyPatch:ResetQuota` (called, not patched) says it keeps the quota, so the quota's Player Credits come once |
| `LC_MoneyForKills.Patches.MoneyPatch:KillEnemyPatch` (MoneyForKills, its postfix on `EnemyAI.KillEnemy`) | Prefix (first), Postfix | Kill money | Skipped unless the call is a real death, and only once per enemy. After it paid for a real death that despawns (host only), the host sends its credits with `Terminal.SyncGroupCreditsClientRpc` |
| `Surfaced.NemoAI` coroutines `DoIncreaseMovementSpeed`, `DoIncreaseJumpHeight`, `DoIncreaseReach`, `DoMassiveSpeedIncrease`, `DoDecreaseJumpHeight`, `DoSensitivityDecrease`, `DoStopMoving`, `DoFishDeathBoost` (their state machines' `MoveNext`); `NemoAI.OnDisable` | Prefix + Postfix; Prefix (replaces it) | Surfaced clownfish | Records what each effect changed; takes it back when the fish goes |
| `StartOfRound.ReviveDeadPlayers` | Postfix | Surfaced clownfish | Ship leaving or in orbit: takes back any clownfish effect still recorded |
| `Terminal.TextPostProcess` | Postfix (last) | Moon page | On the moons page with Brutal Company Minus' numbers: one explaining line at the top, its `Format:` line out |
| `Unity.Netcode.NetworkConnectionManager.InvokeOnClientConnectedCallback`, `InvokeOnClientDisconnectCallback` (Netcode) | Transpiler | Join and leave handlers | The one `OnClientConnectedCallback` / `OnClientDisconnectCallback` invoke becomes a call that runs each handler on its own, the game's first |
| `StartOfRound.OnPlayerDC` | Prefix + Postfix | Terminal after a leaver | A leaving player's terminal (or other trigger) is freed on every game, as when they step off it; the terminal's light and "in use" go off |
| `ItemDropship.Start` | Postfix | Older moons' dropship | A dropship with no ropes (a moon made before v55) gets a hidden stand-in rope |
| `EnemyAI.DoAIInterval` | Prefix (first) | Enemies off the navmesh | An enemy walking while off the navmesh is warped to the nearest navmesh within 10 m |
| `EnemyAI.SetDestinationToPosition(Vector3, bool)` | Prefix (first) | Enemies off the navmesh | With `checkForPath` and an agent that is missing, off or off the navmesh: answers false without asking the agent |
| `StartOfRound.ShipHasLeft` | Postfix | Enemies off the navmesh | Forgets the round's enemies |
| `RoundManager.SpawnRandomOutsideEnemy` | Prefix (last), Finalizer | Outside spawn hold | Before the hour, dangerous outside monsters are `spawningDisabled` for that call only |
| `LungProp.Start` | Postfix (in place of Lethal Radiation's, which it takes out) | Lethal Radiation | With Lethal Radiation's value override on: the higher of its value and Facility Meltdown's stays (Lethal Radiation's alone without Facility Meltdown's override) |
| `EntranceTeleport.Update` | Postfix (in place of Lethal Radiation's, which it takes out) | Lethal Radiation | Outside entrances: "[Radiation detected!]" while the apparatus is out and no monster is near; otherwise the game's own tip |
| `ExtensionLadderItem.ItemActivate` | Transpiler | Symbiosis (only with Symbiosis installed) | `playerHeldBy.DiscardHeldObject()` skipped when no player holds the ladder (a hoarding bug used it) |
| `EnemyAI.Start` | Postfix | Outside spawn hold | Host, before the hour: a dangerous monster that appears outside (not near a player, not from the scene) is despawned the next frame (decided then, after DawnLib's `Start` hook has set the type's outside mark back) |
| `SCP3199.SCP3199.SCP3199AI.Start` (SCP-3199) | Transpiler | SCP-3199 | Takes out the undefined `"treat"` tag's two lines |
| `HeavyItemSCPs.SCP.SCP427.SCP4271AI.FreezePlayer`, `.KillEnemy`, `.OnDestroy` (HeavyItemSCPs) | Postfix, Postfix, Postfix | SCP-427-1 | Notes who it froze; when it's killed or removed, unfreezes a player whose freeze it cut short |
| `Seamine.OnTriggerEnter` (Surfaced) | Postfix | Surfaced sea mines | Host, with HazardControl's `EnemiesTriggerMines` on: a monster's collider (layer 19) calls the mine's own `TriggerMineOnLocalClientByExiting` |
| `CentipedeAI.LateUpdate`; `EnemyAICollisionDetect.OnTriggerStay`; with LethalHands `LethalHands.LethalHands.PunchThrow` and `EnemyAI.HitEnemyOnLocalClient` | Postfix; Prefix (first); Prefix, Postfix, Finalizer; Prefix (first) | Snare flea hitbox | Moves each flea's hit-only capsules to its spine bones; skips that hitbox's trigger (no grabbing); a punch that didn't hit a flea hits the nearest one in the shovel's sweep |
| `LethalHands.LethalHands.PunchThrow` (LethalHands); `EnemyAI.HitEnemyOnLocalClient` | Prefix, Postfix, Finalizer; Prefix (first) | LethalHands tulip snakes | A punch that didn't hit a Tulip Snake hits the nearest one in the shovel's sweep, with LethalHands' punch force; the prefix on `HitEnemyOnLocalClient` only notes a punched snake |
| `ShipInventoryUpdated.Scripts.ChuteStore.StoreHeldItem` (ShipInventoryUpdated) | Transpiler | ShipInventory chute | Its one `DestroyItemInSlotAndSync(currentItemSlot)` call removes the slot the stored item is really in (50 for the belt) |
| `PlayerControllerB.DestroyItemInSlotAndSync`, `PlayerControllerB.DestroyItemInSlot` | Prefix (first) | Item slot guard | Skips a call for a slot that doesn't exist, with a warning naming the caller |
| `BoomboxController.Vision.VisionManager.FirstEmptyItemSlot` (Boombox Controller) | Prefix | Boombox Controller belt slot | The same answer without reading `ItemSlots[50]` |
| `ShipInventoryUpdated.Scripts.ChuteRetrieve.FixedUpdate` (ShipInventoryUpdated) | Postfix | ShipInventory chute blocked tip | Notes whether the chute is blocked and by what |
| `PlayerControllerB.SetHoverTipAndCurrentInteractTrigger` | Postfix (last) | ShipInventory chute blocked tip | Your own player, nothing else shown, looking at a blocked chute: the tip `[Chute blocked: take out the ...]` |
| `UnityEngine.Rendering.HighDefinition.LightCookieManager.LayoutIfNeeded` (HDRP) | Postfix | Light cookie overflow | When the atlas is full, the farthest lights' cookies are set to none (given back as you move and when the ship leaves) |
| `StartOfRound.ShipHasLeft` | Postfix | Light cookie overflow | Gives every cookie back |
| `UnityEngine.Rendering.HighDefinition.DecalSystem+DecalSet.SetCullResult` (HDRP) | Prefix | Decals with no material | A missing result list (a set with no material) becomes zero results instead of an `ArgumentNullException` |
| `SnowyLib.EnemyAIExtensions.TargetClosestEnemy`, `SnowyLib.EnemyAIExtensions.CheckLineOfSightForClosestEnemy` (SnowyLib) | Transpiler | SnowyLib: enemies with no eyes | Each read of an enemy's `eye` gives its transform when it has no eye |
| `SCP999.SCP999AI.SetFeedTrigger` (SCP-999) | Prefix (first) | SCP-999: items DawnLib doesn't know | A held item with no DawnLib info: the feed prompt off, the original skipped |
| `StunGrenadeItem.ExplodeStunGrenade`, `JLLItemsModule.Components.JThrowableItem.CreateExplosion` (JLL), `UsualScrap.Behaviors.FuelCylinderScript.ExplodeClientRpc` (UsualScrap), `GoldenGuardianScript.Explode`, `GoldmineScript.ExplodeAndSetValues`, `JackInTheGoldScript.ExplodeUponEndingClientRpc` (LCGoldScrapMod), `Biodiversity.Items.DeveloperItems.StrangeDogBehaviour.Explosion` (Biodiversity) | Prefix (first), Postfix (last), Finalizer | Weapons name who fired them | Mark the item's player while it goes off |
| `EnemyAI.HitEnemyOnLocalClient` | Prefix (first) | Weapons name who fired them | A hit with no player, inside a marked item: that player |
| `GrabbableObject.DiscardItem` | Prefix | Weapons name who fired them | Remembers who dropped the item |
| `MonitorLabelsContinued.BulkImport.ToolIconSpawner.SpawnIcon` (Monitor Label Continued) | Prefix (first), Finalizer | Monitor Label tool icons | No icon while there's no map container; its errors are caught |
| `SCP3166.LasagnaBehavior.Start` (SCP-3166) | Postfix | SCP-3166 lasagna value | Host: a lasagna still worth $0 a second later gets a value, sent to guests |
| `Terminal.ParseWord` | Prefix (first) | Moon names at the terminal | A word that is the start of a moon's name by more letters than any keyword matches: that moon's route keyword |
| `Terminal.LoadNewNodeIfAffordable`; `StartOfRound.CancelChangeLevelClientRpc`; `StartOfRound.ChangeLevelClientRpc` | Prefix + Postfix; Postfix; Postfix | Refused routes say why | Notes the route this terminal asked for; a refusal shows why on that terminal; a route that went through clears the note |
| `AutoFlyToCompany.StartMatchLeverPatch.autoFlyToCompany` (AutoFlyToCompany, its prefix on `StartMatchLever.Update`) | Prefix (first) | AutoFlyToCompany during a landing | Skipped while a landing is under way (begun on the host, a moon scene loaded or loading, or the moon being made) |
| `GetLootForKills.Patches.KillPatch.SyncScrapValuesClientRpc` (GetLootForKills) | Postfix | GetLootForKills values for guests | Host: sends the loot values to the guests |
| `LethalLevelLoader.Tools.ContentRestorer.DestroyRestoredAssets` (LethalLevelLoader) | Postfix | LethalLevelLoader restored traps | Gives each prefab it just deleted an empty stand-in with the same hash on the network prefab list |
| `DepositItemsDesk.SellAndDisplayItemProfits`; `DepositItemsDesk.Update` | Prefix; Postfix | Company desk finishes a sale | Host: notes what a sale paid for; finishes a sale still waiting for a player who left, or 10 s after the pay |
| `PlayerControllerB.ConnectClientToPlayerObject`; `GrabbableObject.Start` | Postfix; Postfix | GetLootForKills values for guests | Listens for the host's values; sets a value that came before its item |
| `LethalPlaytime.DoorLockMissDelight.OnTriggerStay` (LethalPlaytime; its own postfix on `DoorLock.OnTriggerStay`) | Prefix | LethalPlaytime v81 fixes | Skips it for a collider with no parent or a door without three parents |
| `LethalPlaytime.MissDelightAI.fastFlickerLights` (LethalPlaytime) | Prefix | LethalPlaytime v81 fixes | At most once a second |
| `ItemSCPs.SCP.SCP498Behavior.Update` (ItemSCPs) | Postfix | SCP-498 mute | Sets `mute` on its alarm source and its entrance portal sources |
| `UnityEngine.AudioSource.Play()`, `.Play(ulong)`, `.PlayDelayed`, `.PlayScheduled` | Prefix (first) | Loudness cap | Notes the source's clip before any sound replacer's prefix swaps it |
| `UnityEngine.AudioSource.Play()`, `.Play(ulong)`, `.PlayDelayed`, `.PlayScheduled` | Prefix (last) | Loudness cap | A clip swapped since the first prefix is a replacement; a sound over its ceiling: the source's volume turned down and kept down (watch list, `LateUpdate`) |
| `UnityEngine.AudioSource.PlayOneShot(AudioClip)`, `.PlayOneShot(AudioClip, float)` | Prefix | Loudness cap | The volume scale lowered to its ceiling; above 1 never for a modded object's unknown clip |
| `UnityEngine.AudioSource.PlayOneShotHelper(AudioSource, AudioClip, float)` (engine call) | Prefix (last) | Loudness cap | A one-shot whose clip a sound replacer (LCSoundTool) swapped there: the volume scale lowered to the replaced game sound's level plus the headroom |
| `EnemyLoot.Patches.ButlerDrop.Patch`, `EyelessDogDrop.Patch`, `ManeaterDrop.Patch`, `SnakeDrop.Patch`, `BrakenDrop.Patch`, `HawkDrop.Patch`, `HoarderBugDrop.Patch`, `MaskedDrop.Patch`, `SnareFleaDrop.Patch`, `SpiderDrop.Patch`, `ThumperDrop.Patch` (EnemyLoot) | Prefix | EnemyLoot with GetLootForKills | Skipped when GetLootForKills gives that enemy its own unique drop |
| `GameNetworkManager.Start` | Prefix | PjonkGoose for guests | Adds PjonkGoose's network helper (`PjonkGooseEnemyUtils`) to `NetworkManager`'s prefab list |
| `LethalPosters.Patches.UpdateMaterials(int)` (LethalPosters) | Prefix | LethalPosters with CustomPosters | Skipped while the game's poster board `HangarShip/Plane.001` isn't there (CustomPosters removed it) |
| `SCP1507.SCP1507Alpha.Scp1507Alpha.StartCrusade`, `.StopMoving()` (SCP-1507) | Prefix, Prefix | SCP-1507 | One order coroutine per Alpha instead of one per flamingo |
| `SCP966.Ai.Scp966.DoAIInterval`, `.SendIfTargetHasLowStamServerRpc`, `.HitEnemy` (SCP-966) | Prefix, Prefix, Transpiler | SCP-966 | No attack without a target |
| `Observers.ObserversAI.PlayAtmosphereClientRpc` (Observer) | Prefix | Observer | Fills a missing sound source |
| `SCP4666.Items.ChildSackPatches.KillPlayerPostfix` (SCP-4666) | Prefix (replaces it) | SCP-4666 | Its `OnPlayerDeath` with SnowyLib 1.28.0's `ChangePlayerSizeRpc` |
| `LethalCasino.Patches.MenuManagerPatch.StartPatch`, `LethalCasino.Custom.Roulette.PlaceBetClientRpc` (Lethal Casino) | Prefix (replaces it), Transpiler | Lethal Casino | v81's `DisplayMenuNotification`; our bet list without `loadingDarkenScreen` |
| `FairerFireExits.Networking.FFENetworkManager.DespawnNetworkHandler` (Fairer Fire Exits) | Prefix | Fairer Fire Exits | Skipped when Netcode's `NetworkManager` is gone (game closing) |
| `Symbiosis.ModBehaviours.Mod_HoarderBug.PostKillEnemy`, `Symbiosis.ModBehaviours.Mod_ExtensionLadder.PreItemActivate` (Symbiosis) | Transpiler | Symbiosis | Their calls to `HoarderBugAI.DropItemAndCallDropRPC` and `DropItem` (private in v81) go through a helper that calls the same method |
| `DramaMask.Patches.Enemies.ModifyPlayerArrayPatchBase.AddOobCheckToLoopPredicate` (Stealthy Masks) | Prefix (from the preloader, when DramaMask loads) | v81 call fixer | Its loop check loads v81's loop counter |
| `System.Reflection.Assembly.LoadFile(string)`, `LoadFrom(string)` | Prefix (first, from the preloader) | v81 call fixer | Loading `ScarySpringMan.dll`, `DramaMask.dll`, `AnomalousDucks.dll`, `Gnomes.dll` or `PjonkGoose.dll` from the plugins folder loads the fixed copy instead |
| `BrutalCompanyMinus.Minus.MonoBehaviours.DDay.DestroyInstance` (Brutal Company Minus) | Prefix | Brutal Company Minus | Despawns only a spawned Warzone object, on the server |
| `BrutalCompanyMinus.Assets.GetItem(string)`, `Assets.GetEnemy(string)`, `BrutalCompanyMinus.Minus.Manager.RemoveSpawn(string)` (Brutal Company Minus) | Prefix | Brutal Company Minus names | Old item and enemy names to the current ones |
| `Rats.Plugin.IsServerOrHost` (Rats) | Transpiler | Rats | Null check on `NetworkManager.Singleton` |
| `RollingGiant.Settings.CustomConfig.SetCurrentAi` (Rolling Giant) | Transpiler | Rolling Giant | Null check on `NetworkManager.Singleton` |
| `MysteryDice.Networker.OnNetworkDespawn` (Emergency Dice Updated) | Prefix (replaces it) | Emergency Dice | Reset before clearing `Instance` |
| `Huntdown.Patches.RoundManagerPatch.SpawnMissionReward` (Huntdown) | Prefix | Huntdown | Finds or drops reward items that weren't found |
| Our own patch methods | Finalizer | Firing, Tweaks | The safety guard: logs an error in our patch and lets the game carry on |

## Settings
Everything is in `BepInEx/config/nine78.modpackharmonizer.cfg`. Each part's settings are the same as in its older harmonizer, in
sections that start with the part's name:

- **Firing and team wipes - General / In charge / Terminal**: turning it on or off, what the terminal chose, and who can make
  changes at the terminal (host only by default, an optional PIN, or only at the start of a run).
- **Kill enemies - General / What happens on a kill**: turning it on or off, and the host's choices. Only made when at least two
  supported kill mods are installed.
- **Tweaks - General / Lines / Picks**: who can change the lobby-wide lines at the terminal, each line's value and which mod does
  it, and the mod picks.
- **Startup - General**, **MemeSoundboard - General**, **MirrorDecor - General**, **Tokucade Scrap - General**, **CreepyBrackens - General**,
  **FasterItemDropship - General**, **RouteRandomRedexed - General**, **Quota - General** (also `Guests get the carried-over quota` and `Leaving the Company ends a met quota on its last day`, both on, 0.1.20, untested; the second renamed in 0.1.21 because BepInEx refused its apostrophe), **Kill money - General**, **Surfaced clownfish - General**, **Moon page - General**, **Enemies off the navmesh - General**, **Older moons dropship - General**, **Join and leave handlers - General**, **Terminal after a leaver - General**, **Fines window - General**, **Moon filter - General**, **SCP-3199 - General**, **SCP-966 - General**, **SCP-1507 flock orders - General**, **Observer - General**, **SCP-4666 - General**, **Lethal Casino - General**, **Symbiosis - General**, **Lethal Radiation - General**, **Fairer Fire Exits - General**, **Brutal Company Minus - General**, **Rats - General**, **Rolling Giant - General**, **Emergency Dice - General**, **Huntdown - General**, **SCP-427-1 - General**, **Surfaced sea mines - General**, **LethalHands tulip snakes - General**, **Snare flea hitbox - General** (also `Thickness`: 1, from 0.5 to 2, works at once), **ShipInventory chute - General**, **Item slot guard - General**, **Boombox Controller belt slot - General**, **SCP-498 mute - General**, **Loudness cap - General** (also `Ceiling (dB)`: 0, from -6 to 0; `Replacement headroom (dB)`: 3, from 0 to 3; `Enemy ceiling (dB)`, `Item ceiling (dB)`, `Ambience ceiling (dB)`, `Music ceiling (dB)`, `UI ceiling (dB)`: 0, from -12 to 0; all work at once), **ShipInventory chute blocked tip - General**, **Light cookie overflow - General**, **Decals with no material - General**, **SnowyLib: enemies with no eyes - General**, **GetLootForKills values for guests - General**, **EnemyLoot with GetLootForKills - General**, **PjonkGoose for guests - General**, **LethalPlaytime v81 fixes - General** (also switches the call fixer for LethalPlaytime and SmilingCritters), **v81 call fixer - General**: `Enabled` (on by default) for each fix; each works
  from the next game start. The startup part's preloader reads its line straight from the file, before any mod loads.
- **Deadline - General**: `Enabled` (on).
- **Keybinds - General**: `Enabled` (on), `Core mods` (plugin GUIDs whose keys never move, in order), `Mods left alone`.
- **Outside spawn hold - General**: `Enabled` (on), and three that count at once: `Hold until hour` (default 11), `Also hold`, `Never hold`.
- **Suits - IDs / Rack**: `MatchHostSuitIds` (each player's own, default on), `Order` (`LoadOrder` or `Name`) and `PackOrder`
  (plugin folder names to hang first), both the host's.

[LethalConfig](https://thunderstore.io/c/lethal-company/p/AinaVT/LethalConfig/) is optional: with it, every setting is in its
in-game menu with its description. Without it, nothing changes.

## Testing
**Help test it with two players:** [how to test](test-logs/HOW-TO-TEST.html) (download it and open it in a browser) gives the mods to install, who does what, and where to send the logs.

**Nobody has played with Modpack Harmonizer by hand,** alone or together. It has been started in the game only in automated
two-copy LAN runs (2026-12-03, below), which checked the suits part, and the Firing part's 17 one-player game tests (2026-12-03,
below, all passed). The older parts' testing below was done on the three older harmonizers, each on its own, before they
were put together.

### 0.1.45 Sigurd Access with ProgressiveDeadline (not run yet: the test to run)
Code only so far: built (Debug and Release, 0 errors, 0 warnings), checked against the decompiled ProgressiveDeadline 2.0.0 and Lategame
Upgrades 3.14.3. Solo, both mods installed, in a test profile: Lategame Upgrades' Sigurd Access price 0 (or buy it) and both of its chances
100. At start the log has "Patched ProgressiveDeadline's buying rate postfix". Each new day: "Buying rate, N day(s) to the deadline:
ProgressiveDeadline X + 0.2 added before it by other mods (Sigurd Access) = Y" (or no line on a day where Lategame Upgrades' postfix ran after
ProgressiveDeadline's; then the rate is still X + 0.2). The Company desk's percentage is ProgressiveDeadline's plus 20. With the part off: the
desk shows ProgressiveDeadline's rate alone on the last day.

### 0.1.44 Soul Devourer outside type (not run yet: the test to run)
Code only so far: built (Debug and Release, 0 errors, 0 warnings), checked against the decompiled Soul Devourer Enemy 1.3.5, its bundle (four
`EnemyType` assets and three prefabs read with UnityPy), LethalLib 1.2.0's `Enemies.spawnableEnemies` and the game's `RoundManager` and
`EnemyAI.SubtractFromPowerLevel`. Solo, with Soul Devourer Enemy: at start the log has "Soul Devourer Enemy's Soul Devourer prefab pointed to
another type (Soul_Devourer); it now uses the registered Soul Devourer type". Spawn an outside Soul Devourer (a moon where it spawns, or a
spawn menu that uses the moon's list) and kill it: no "does not have the same enemyType" error; Extermination Crew's body is "Soul Devourer
body". With the part off: the error comes back at its outside spawns.

### 0.1.43 SolidLib outdoor music (not run yet: the test to run)
Code only so far: built (Debug and Release, 0 errors, 0 warnings), checked against the decompiled SolidLib 1.3.1 (`SoundManager_Patch`,
`API_MoonMusic`; no `IgnoresAccessChecksTo` in its DLL) and the game's `SoundManager.PlayRandomOutsideMusic` and `TimeOfDay.playSoundDelayed`.
Solo, with SolidLib: at start the log has "Replaced SolidLib's SoundManager.PlayRandomOutsideMusic prefix"; land on a few moons and stay
outside through the time-of-day stings. Expect no `FieldAccessException` from `SPlayRandomOutsideMusic_Prefix`, "Outdoor day music asked for"
(or "Played this moon's own SolidLib ... music") when the game asks for music, outdoor music heard, and no "Already playing music; cancelled
starting new music" from then on. With the part off: the old error comes back.

### 0.1.41 Suit change while joining (not run yet: the test to run)
Code only so far: built (Debug and Release, 0 errors, 0 warnings), checked against the decompiled v81 `UnlockableSuit` and `StartOfRound`
(join order: `OnPlayerConnectedClientRpc` asks for the held-objects sync, which ends in `SyncShipUnlockablesServerRpc`) and Suit Saver
1.2.1. With the friends pack and 0.1.41: the host and another player wear non-default suits; two guests join, and someone changes suit
while they join. Expect on the joiners: no "Unhandled RPC exception" in `SwitchSuitClientRpc`, "held" and then "dropped" or "applied"
lines from the part, and everyone's current suits shown. With the part off: the old error comes back. Also the 0.1.40 rehost test (step
2), now that those parts are on.

### 0.1.40 Mirage startup, Lethal Hands and SnowyLib night vision after rehosting (not run yet: the tests to run)
Code only so far: built (Debug and Release, 0 errors, 0 warnings), checked against the decompiled Mirage 1.29.1 (one `StartCoroutine`
call in `OnPreInitScene`'s `MoveNext`), FastStartup 1.1.2, Lethal Hands 23.0.2 and SnowyLib 1.30.0 (both `Instance` checks are plain
reference checks in the IL). The scene change killing Mirage's coroutine wasn't reproduced offline (it needs Unity). Before a pack update:
1. **Mirage:** start the game with FastStartup's launch skip on. Expect "Mirage's startup runs on an object kept across scenes", Mirage's
   "Loaded settings", then "Mirage finished starting before the main menu" (or the warning if it finished later). On a slow PC (or
   with a big pack while bundles load) the same, and a guest joins without "Mirage is missing". With the part off: as before.
2. **Rehost:** host, quit to the main menu, host again (no restart). Expect no `LethalHandsNetworker.OnNetworkSpawn` or
   `NightVision.Init` error, one "forgot it" line from each part, then punch (the hit sound plays for the other player) and use night
   vision (lights come on). A guest who leaves and rejoins: the same for night vision.
3. Each with its part off: the old error comes back.

### 0.1.39 EnemyLoot spoon, Fair AI berserk turrets, Coroner stun grenades, SCP-207, item drop guard (not run yet: the tests to run)
Code only so far: built (Debug and Release, 0 errors), the transpiler targets checked in the decompiled IL (one `StopCoroutine` call in Fair
AI 1.6.2's `BerserkFunction`, one `playerHeldBy` read in Coroner 2.4.2's stun prefix). Before a pack update, with the friends pack and 0.1.39:
1. **EnemyLoot spoon:** hold a shovel (not the spoon) and take damage (fall, a turret, Surfaced's urchin). Expect no `SpoonDamagePatch`
   error, normal damage. Then pick up UsualScrap's rose with another item in hand: the grab finishes. Hold EnemyLoot's spoon, activate
   it, take damage: the damage is still given back.
2. **Fair AI turret:** switch a turret on (No Unfair Traps' hold E) and hit it with a shovel at once, before it has ever fired. Expect it
   to go berserk with no "routine is null" error, and the part's menu page counting one skipped stop.
3. **Coroner:** hold a stun grenade until it goes off (and die from it if it can): expect no "Caught exception in
   StunGrenadeItem.StunExplosion:Prefix", and Coroner's stun grenade cause on the death screen if it killed you. Throw one: only
   Coroner's own "PlayerController was null" warnings.
4. Each with its part off (General / Enabled = false): the old error comes back.
5. **SCP-207 and the drop guard** (two players): pick up an SCP-207 and drop it without drinking: no `SCP207Behavior.DiscardItem`
   error, and the other player sees it on the floor. Pick one up again and leave the lobby while holding it: the host's log has no
   "Error while handling player disconnect!", has "Current players after dc", and the bottle lies where the player was. With
   "SCP-207 dropped undrunk" off and the drop guard on: one "Item drop guard" error naming `SCP207Behavior.DiscardItem`, and the drop
   still reaches the other player.

### 0.1.38 Late join on a modded moon (not run yet: the test to run)
Code only so far: built (Debug and Release, 0 errors) and checked against the decompiled LethalLevelLoader 1.7.13, DawnLib 0.9.27,
LateLanding 1.0.5 and the game's Unity Netcode. Before it goes in a pack update, run this with two clients (host + one joiner, the
friends pack with 0.1.38):
1. Host lands on **112 Aquatis**. While landed, the second player joins. Expect on the host: one `Late join on a modded moon` line
   "asked for the scene ... by its path ... Used the name's scene hash", **no** `couldn't be loaded because it has not been added to
   the build settings`, **no** `same key has already been added`; LateLanding's "Late joiner N approved while landed", then the joiner
   in the ship on Aquatis and able to walk out. On the joiner: no LateLanding "never loaded" give-up.
2. The same on **another LethalLevelLoader moon** (any modded moon that isn't a DawnLib moon) and on **one vanilla moon** (41
   Experimentation: expect no line from this part at all).
3. Joiner leaves and joins again while landed; then a third join back in orbit. Every join gets in, and no error repeats every frame.
4. With the part **off** (General / Enabled = false) on Aquatis, the old errors should come back (shows the test reached the bug).
If the scene-hash line shows but the joiner still can't get in, look for this part's "Letting client N join went wrong" error and
"Client N disconnected after their join went wrong": the safety net worked (no loop), but something else failed; send both logs.

### 0.1.26 Extermination Crew known (2026-12-09, automated run, one player)
Release zip with Extermination Crew 0.1.0, EnemyLoot 0.3.4 (no GetLootForKills), the Core essentials and Blame Finder 0.2.2, on
41 Experimentation with the smoke test's kill steps (`--mb-kill`): Crawler, Hoarding bug, Bunker Spider and Masked killed.
Each dropped one piece of Extermination Crew's tiered scrap; EnemyLoot added its Orange Orb (Crawler) and Spider Egg (Bunker
Spider). The kills part logged no "Not supported" warning; the EnemyLoot part said it had nothing to do. Blame Finder: one
error, LethalLevelLoader's known `globalTimeSpeedMultiplier` line; 0 reparent errors ([logs](test-logs/2026-12-09-0126-kills/)).

### 0.1.25 Swimming part retired (2026-12-09, automated two-copy LAN run)
Release zip with Swimming Lessons 0.2.0, Company R&D 0.8.0, the Core essentials and Blame Finder, on 61 March: menu, LAN join,
land, client death, orbit. 0 host/client differences, 0 reparent errors, nothing from Modpack Harmonizer, Swimming Lessons or
Company R&D in Blame Finder's reports; Swimming Lessons decides who unlocks the lessons on its own
([logs](test-logs/2026-12-09-0125-lan/)).

### 0.1.24 Swimming Lessons and Company R&D (2026-12-08, automated runs, one player)
Debug build of this part's code (the same code as the release). Profile: Swimming Lessons 0.1.0 (Debug, with its game test),
Company R&D 0.6.2, Core essentials (Lategame Upgrades among them), Blame Finder. Swimming Lessons' game test on 61 March in Rainy
weather (`--swimlessons-test --sl-weather=Rainy`): lessons in Lategame Upgrades' menu, rising, floating, sinking, climbing out of
water and a sand pit, a fall into deep water, sinking in the game's quicksand and floating back up
([logs](test-logs/2026-12-08-0124-swimming/)).
- `SwimmingUnlockedBy = SwimmingLessons` (default): Swimming Lessons decides; all 17 checks pass (locked, bought, then everything works).
- `CompanyRnD`: the lessons are hidden in Lategame Upgrades' menu; swimming and sand locked without the Float Vest, unlocked once
  it's researched (set in Company R&D's save by the test); all 12 checks pass.
- `Free`: the lessons are hidden; everyone swims from the start; all 11 checks pass.

### 0.1.23 SnowyLib: enemies with no eyes (2026-12-08, automated runs, one player)
Release build. Profile: a copy of the friends pack (about 300 packages, Core essentials and Blame Finder 0.2.0 among them) plus
ProjectSCP-SCP999 2.4.0 (SnowyLib 1.29.0 was in the pack). The Modpack Builder smoke test with kill steps: main menu, new save, land on
41 Experimentation, list every enemy prefab with no `EnemyAI` on its root or no eye (25 with no eye, none with no `EnemyAI`), kill a
hoarding bug, remove a bunker spider, spawn SCP-999 and watch it 40 s, remove it, then list `RoundManager.SpawnedEnemies`.
- Part off (Harmonizer 0.1.22): 2,243 `NullReferenceException` in `SnowyLib.EnemyAIExtensions.TargetClosestEnemy` from
  `SCP999AI.DoAIInterval`; a Prototax (no eye) had spawned on the moon.
- Part on (0.1.23): 0 errors from SnowyLib or SCP-999; the log named Prototax once ("has no eye; looked at by its body"); two
  Prototax were on the map; SCP-999 moved 409 m in its 40 s.

### 0.1.22 Decals with no material (2026-12-07, automated runs, one player)
Release build. Profile: Liminal Pools 1.0.17 with its dependencies, Core essentials, Blame Finder 0.2.0, Modpack Harmonizer 0.1.22,
LethalLevelLoader set to always pick Liminal Pools on 41 Experimentation (`Manual Level Names List = Experimentation:999999`). Each run:
main menu, new save, then six landings on 41 Experimentation and take-offs (the Modpack Builder smoke test's moon tour). The room with
the empty decals (`1E5B27`) is in some layouts only. A local test plugin (never shipped) logged every 3 s how many active decal
projectors had no material, and on each landing with one it handed the no-material decal set a new, never-used result set (what HDRP
does when its pool has none spare) through the real `DecalSet.SetCullResult`.

| Run | Part | Steps | Landings with the room | `DecalSystem` errors | Forced new result set |
|---|---|---|---|---|---|
| [tour-off](test-logs/2026-12-07-0122-decals/tour-off) | off | 14 OK | 4 of 6 (by errors) | **11,795** (2,899 to 3,001 a landing) | (no test plugin yet) |
| [probe-off](test-logs/2026-12-07-0122-decals/probe-off) | off | 14 OK | 2 | **5,677** | threw `ArgumentNullException`, both times |
| [tour-on](test-logs/2026-12-07-0122-decals/tour-on), [tour-on2](test-logs/2026-12-07-0122-decals/tour-on2) | on | 14 OK each | not known, 2 | 0 | (no test plugin yet) |
| [probe-on-first-build](test-logs/2026-12-07-0122-decals/probe-on-first-build) | on | 14 OK | 4 | 0 | caught, all 4 (part's count 1 to 4) |
| [probe-on-final](test-logs/2026-12-07-0122-decals/probe-on-final) (released build) | on | 14 OK | 3 | 0 | caught, all 3; the log named `.../Inverse(Clone)/1E5B27/Projector` on 41 Experimentation |

Also in [off](test-logs/2026-12-07-0122-decals/off): one landing in Liminal Pools, part off, no errors (that layout had no such room).
The released build only changes the warning's wording (moon name and once per landing; the first build said "orbit" while landing).
Other errors, the same with the part on and off: LethalLevelLoader's "Could not match 'globalTimeSpeedMultiplier' field", and
Netcode's "Serialization has not been generated for type System.Single" at take-off (a few a run). Logs were cut down with
`trim_log.py` (each repeated error kept 3 times, a table of dropped copies at the end). Not checked: two players, the full friends pack.

### 0.1.21 Quota part starts again (2026-12-07, automated smoke run, one player)
Profile: Core essentials, Blame Finder, MoneyForKills 1.4.4 (and Lategame Upgrades from the core set), Modpack Harmonizer 0.1.21
from its release zip. One smoke run (main menu, new save, land on 41 Experimentation, die, ship leaves, alive in orbit): all steps
OK. The log shows `Modpack Harmonizer: Quota 0.1.21 loaded` with all three patches (Lategame Upgrades' SetNewProfitQuotaPrefix,
the carried-over quota for guests, the Company deadline) and no config error; in every 0.1.20 run it logged "The \"Quota\" part
couldn't start" (ArgumentException from BepInEx's CheckInvalidConfigChars). The run's only error is LethalLevelLoader's usual
"Could not match 'globalTimeSpeedMultiplier' field". Not checked: what the part does with MoneyForKills (deprecated, untested by
her say), two players. Logs: [test-logs/2026-12-07-0121-quota-starts/](test-logs/2026-12-07-0121-quota-starts/).

### 0.1.17 part (2026-12-06, automated, one player, the full friends pack)
Release build. Profile: the friends pack after update D12 (277 mods, her settings, Blame Finder 0.2.0). One player on 41 Experimentation.
Saves were put back byte for byte afterwards.

| Run | New save, in the ship | Mirage error in `StartOfRound.Awake` | Entries taken off |
|---|---|---|---|
| [without the part](test-logs/2026-12-06-D12-friends-pack-off) (0.1.16) | **FAIL** (fog, no ship) | yes | (none) |
| [with it](test-logs/2026-12-06-D12-friends-pack-on) (0.1.17) | OK, and every later step | none | 1 (Landmine) |

### 0.1.16 parts (2026-12-06, automated, one player and two copies of the game on one PC)
Debug build of the 0.1.16 code. Profile: ShipInventoryUpdated 2.0.10, GetLootForKills 1.2.5, SCP-939 1.0.4, Blame Finder 0.2.0, the
core essentials and their dependencies (28 mods, settings from the friends pack). A local diagnostic plugin (not published) did the
steps on 41 Experimentation; the host did all of them, the guest (LAN) read the loot value and counted path errors. Saves were
put back byte for byte after each run.

| Run | Path request, agent off | SCP-939, 25 s | Guest's loot value | Chute tip while blocked | Cookie errors per second (10 s) |
|---|---|---|---|---|---|
| [one player](test-logs/2026-12-06-0116-solo3), parts on | false, 0 errors | 0 errors | (no guest) | `[Chute blocked: take out the Soccer ball]`; none through the wall | 15, then 0; 4 nearest kept their cookie |
| [LAN](test-logs/2026-12-06-0116-lan), parts on | false, 0 errors | 0 errors (host and guest) | **$77** (host $77) | same | 15, then 0 |
| [LAN](test-logs/2026-12-06-0116-lan-off), parts off | false, **1 error** | host 0, **guest 31 errors** | **$0** (host $77) | (the script left this part on in this run; see the next row) | **40 to 46 every second**, all 64 kept their cookie |
| [one player](test-logs/2026-12-06-0116-solo-off), parts off | false, 1 error | 0 errors | (no guest) | **no tip at all** (the bug) | 54 to 61 every second |

Other error lines in these runs: none. With the parts on, the only error lines were the 15 cookie-atlas lines of the first second.
Two earlier one-player runs only fixed the diagnostic plugin's aiming and are not kept.

### Alone (2026-12-03, automated smoke run, one player)
The Release build after "nothing on screen but the terminal menu", with only Interactive Terminal API, InputUtils and
LethalConfig: main menu, new save, land on Experimentation, die (a team wipe), take off, alive again in orbit. All four parts
started (Firing, Kills and Tweaks on with nothing to harmonize, Suits off without More Suits) and every setting showed in
LethalConfig; no errors or warnings of its own. The terminal menu wasn't used. [Summary and log](test-logs/2026-12-03-smoke-alone/summary.md).

### Firing part (2026-12-03, automated game tests, one player)
Firing & Team Wipe Patcher's 17 game tests, brought over to this mod (`tools/firing/selftest.sh`; all in a row with
`tools/firing/run_all.sh`), on the Debug build of the current code: **all 17 passed, 1,348 checks**, with the same options as
Firing & Team Wipe Patcher's 0.1.0 release (strict where it was). The test profiles were rebuilt the same way: FTWP-All has 13 of the
firing mods (their downloads checked file by file against the copies read before), Lethal Company Enhancer, ConfigurableWipe and
DontLoseAllScrap only in FTWP-More, and the partner mods (Company R&D 0.5.4, Lategame Upgrades, GeneralImprovements, ScienceBird
Tweaks, Self Sorting Storage, Buttery Fixes). Each test copies the game's whole save folder first and puts back what changed; after
every test all 101 files matched. [Results](test-logs/2026-12-03-firing-selftests/summary.md).

| Test | Profile | Result |
|---|---|---|
| alone | FTWP-Alone (only this mod and Interactive Terminal API) | 18/18 |
| control | FTWP-All, our patches off | 12/12 |
| each | FTWP-All, each mod in charge in turn | 97/97 |
| noinsurance | FTWP-All without Scrap Insurance | 29/29 |
| connect | FTWP-All, before and after buying insurance | 48/48 |
| menu-wipe | FTWP-All | 88/88, strict |
| menu-fired | FTWP-All | 164/164, strict |
| menu-split | FTWP-All | 308/308, strict |
| owned | FTWP-One | 229/229, strict |
| one | FTWP-One (NoDeathDespawn, KeepFurniture) | 69/69, strict |
| two | FTWP-Two (NoDeathDespawn, Lethal Company Enhancer, KeepUnlocks) | 52/52, strict |
| more | FTWP-More | 41/41, strict |
| extras | FTWP-All (Company R&D's and Lategame Upgrades' fired settings) | 64/64, strict |
| guest | FTWP-All, a made-up guest | 37/37, strict |
| terminal | FTWP-All, the real ship terminal | 47/47, strict |
| errors | FTWP-All plus a small pretend mod | 27/27, strict |
| broken | FTWP-All, our startup failing partway | 18/18, strict |

The logs' warnings from this mod were all expected: the Tweaks part's report of a real clash (Buttery Fixes and Lategame Upgrades'
Stronger Beacon on Mineshaft), ConfigurableWipe switched off (it uses game code that's gone), and the bad values and errors the
`guest`, `errors` and `broken` tests cause on purpose. Still one player only: the guest test fakes the guest.

### Suits part (2026-12-03, automated, two copies of the game on one PC)
Lethal Company v81. Mods: Modpack Harmonizer 0.1.0 (Debug build: adds only `Suits/SelfTest`, run with `--mh-suits-test`),
More Suits 1.5.4 (with its own suits), TooManySuits 2.0.4, Interactive Terminal API 1.3.3, InputUtils, and three small suit packs
made for the test: `TestAuthor-PackB` (two free suits and a 50-credit shop suit), `TestAuthor-PackC` (a suit with the same name as
one in PackB, and one more), and, **on the guest only**, `AAA-ClientOnly` (one suit, loaded first, which moves every other suit's
More Suits ID on the guest). The host's settings: `Order = Name`, `PackOrder = TestAuthor-PackC`.
Driven by our LAN test plugin (host hosts, guest joins, they land). Each side then wrote what it saw on the rack.

| Side | Result |
|---|---|
| Host | 5 of 5: More Suits' IDs found (34 to 133), suits on the rack, PackC's suits first, by name within each group, shop page points at its own ID |
| Guest | 4 of 4: IDs found, suits on the rack, "Matched the host's suit IDs: 14 suits, 13 of them moved. 1 only you have: Aardvark", shop page fixed |
| Both | The same suit name at every one of the 13 rack IDs on host and guest |

Logs: [test-logs/2026-12-03-automated-2client-lan-suits/](test-logs/2026-12-03-automated-2client-lan-suits/summary.md). Both sides
logged the game's own main-menu `NullReferenceException` (guest) and a ragdoll "Invalid Destroy" error, which every session that
day showed. Not tested: the suits terminal page, `Order = LoadOrder`, a host with more suits than the guest, a guest without this
mod, More Suits' Max Suits differing, buying a shop suit after a match, and people playing.

| Part | Tested as | What was tested | Not tested |
|---|---|---|---|
| Firing and team wipes | Firing & Team Wipe Patcher 0.1.0 and 0.1.1 | 65 automated game runs on 2026-11-30 and one on 2026-12-01, all with **one player**, on Lethal Company v81. Every row above says what was tested for each mod | More than one player, playing by hand, and the 0.1.2 code (the same code without its test code) in the game. Details: [its Testing section](https://github.com/9-7-8/LC_FiringAndTeamWipePatcher#testing) and [TESTING.md](https://github.com/9-7-8/LC_FiringAndTeamWipePatcher/blob/main/TESTING.md) |
| Kill enemies | Kill Enemies Harmonizer 0.1.0 | Our own automated single-player game runs on 2026-12-02 (v81), for the mods marked **Our game check** | More than one player, playing by hand, the LethalConfig menu, and the mods marked **Code only**. Details: [its README](https://github.com/9-7-8/LC_KillEnemiesHarmonizer#testing) and [TESTING.md](https://github.com/9-7-8/LC_KillEnemiesHarmonizer/blob/master/TESTING.md) |
| Tweaks | Tweaks Harmonizer 0.1.0 | Only checked against each mod's code (v81, the versions above, 2026-12-02) | **It was never run in the game,** with any number of players |

Both older harmonizers that were run also had automated two-client LAN checks (two copies of the game on one PC, driven by a test
plugin). Those are our own checks, not human play.

### Startup, MemeSoundboard and MirrorDecor (2026-12-04, automated smoke runs, one player)
The Modpack Builder smoke test in throwaway test profiles: main menu, new save, land on Experimentation, die, the ship takes off,
alive again in orbit. All steps passed in every run. Logs in [test-logs/2026-12-04-v81-fixes/](test-logs/2026-12-04-v81-fixes/)
(`<run>-LogOutput.log` and `<run>-mb-smoke.txt`; the user folder, Steam IDs and player names are replaced).

| Run | Profile | Modpack Harmonizer | Result |
|---|---|---|---|
| A | A copy of the ~125-mod friends pack, FastStartup back to its default `Duration = 15` | 0.1.1 (no startup part) | FastStartup's error right after its loop started: `Failed to remove splash screen: 15 seconds has passed since startup!` |
| B | The same, our old MemeSoundboard and MirrorDecor v81 Patches removed | 0.1.2, first build (its clock started when mods had loaded) | The MemeSoundboard and MirrorDecor parts logged their fixes; no DawnLib or render texture error. FastStartup's error still came, later: after mod loading, the game loaded LethalLevelLoader's moon bundles for a long while before the launch screen. So the clock was changed to start at the first scene |
| E | Small: MirrorDecor, MoreCompany, SimpleHats, MemeSoundboard, DawnLib, LethalConfig, FastStartup (and their dependencies) | none | Both errors: DawnLib's `NullReferenceException` in `TerminalCommandRegistration.AssignTerminalPriorites`, and `Releasing render texture that is set as Camera.targetTexture!`. No FastStartup error (a small pack loads fast) |
| C | The same small profile | 0.1.2 (before the first-scene clock) | 0 errors, 0 exceptions: "Gave the Soundboard its terminal info page", "Mirror prefab: 1 camera(s) now take the mirror texture only while a mirror is in the ship", "Patched MirrorDecor.Plugin:Resize" |
| D | The ~125-mod copy, with our two old v81 Patches put back | 0.1.2, final | No FastStartup error: "The game's first scene (InitSceneLaunchOptions) has loaded", then FastStartup skipped the launch options. Both old patches did their fix; the MemeSoundboard and MirrorDecor parts stayed off with their "is installed too. Remove it" errors (the designed message), so nothing was done twice; no DawnLib or render texture error. Those two lines were the run's only errors |

Not checked: whether the splash screen visibly ends sooner (nobody watched), `info soundboard` at the terminal, buying the
soundboard or a mirror, and two players.

### Tokucade Scrap, CreepyBrackens, FasterItemDropship and RouteRandomRedexed (2026-12-04, automated smoke runs, one player)
The Modpack Builder smoke test with Blame Finder 0.1.0/0.1.1 in a throwaway profile: Tokucade Scrap 1.7.0 (+ LethalLevelLoader 1.7.13),
CreepyBrackens 1.0.0, FasterItemDropship 1.3.1, RouteRandomRedexed 1.7.0, Interactive Terminal API 1.3.3 and InputUtils. Main menu, new
save, land on Experimentation, then the test steps in [mb-kill.txt](test-logs/2026-12-04-v81-fixes-0.1.3/mb-kill.txt): order a
shovel and time the dropship, spawn a Golden Cheese and a Bnuuy Plush the way the game spawns scrap, put the player inside near a
Bracken and kill it after 12 s, and type `route random` and `route randomfilterweather` at the terminal (parsed as on Enter, page
not loaded). Then die, take off, alive again in orbit: all steps passed in every small run. Logs in
[test-logs/2026-12-04-v81-fixes-0.1.3/](test-logs/2026-12-04-v81-fixes-0.1.3/) (user folder replaced).

| | Before (0.1.2) | After, first build | After (0.1.3) |
|---|---|---|---|
| Errors in the whole run (Blame Finder) | 2 | 2 | **0** |
| Golden Cheese | `Scan node is missing for item!: goldencheese(Clone)`; spawned with no scan node | Same error, twice (one also spawned on its own): the part looked for the mod name `tokucade_scrap`, but the bundle's `ModName` is "Tokucade Scrap" | Spawned with a scan node "Golden Cheese" / "Value: $77", type 2, range 1-20, layer ScanNode, the same as the Bnuuy Plush's own |
| CreepyBrackens | `InvalidOperationException: HTTP/1.1 404 Not Found` when the Bracken came near | No error; "CreepyBrackens asked for ...\ColtG5-CreepyBrackens\creepy-bracken-sound.mp3, which isn't there; it gets ...\J_Mods-CreepyBrackens\creepy-bracken-sound.mp3 instead" | The same |
| RouteRandomRedexed | Blame Finder's BAD DATA: `route random` and `route randomfilterweather` lead to pages with no text | BAD DATA: none. "Gave 2 RouteRandomRedexed terminal page(s) an empty text" | The same; `route random` still picked a moon (56 Vow) |
| FasterItemDropship | No error (it only happens in a big pack); the first order started delivering after 10.0 s (the game alone: 20 s) | The same | The same: 10.0 s, no error; the part had nothing to fill in |

<details><summary>Every run (4)</summary>

| Run | Profile | Modpack Harmonizer | Result |
|---|---|---|---|
| before | the small profile above | 0.1.2 | 2 errors (Golden Cheese, CreepyBrackens 404) and 2 BAD DATA lines (RouteRandomRedexed); dropship 10.0 s |
| after1 | the same | 0.1.3, first build | 2 errors (Golden Cheese: mod name not matched); CreepyBrackens and RouteRandomRedexed fixed |
| full | a copy of the ~125-mod friends pack (as it was on 2026-12-04 afternoon, with FasterItemDropship put back) | 0.1.3, final | **Couldn't host**: `NetworkManager.StartHost` failed at once (`TypeInitializationException` in `Unity.Multiplayer.Tools.NetStats.MetricIdTypeLibrary`, a `FileNotFoundException` while reading some loaded assembly's attributes), then 110,138 `NullReferenceException`s from Dissonance and Netcode every frame. All twelve parts had started and patched without errors; the same parts hosted fine in the small runs. Not looked into further here (the pack had many mods added since it last ran) |
| after2 | the small profile | 0.1.3, final | 0 errors, 0 BAD DATA; every row above |

</details>

Not checked: hearing the Bracken's sound (only that it loads without an error), scanning the cheese with the scanner by hand,
FasterItemDropship's fix where its error really happens (the big pack couldn't host, so its cause there, a missing copy of the
terminal, is read from its code, not seen), routing to the moon `route random` picked, `route randomfilterweather` (the parse found
no page in both versions, so it isn't a change), and two players.

### Quota (2026-12-04, simulation only, not in game)
Lethal Company was in use, so the part hasn't been run in the game. What was checked:
- The four mods' code, decompiled from the versions in the table (above), and the v81 game's `TimeOfDay.SetNewProfitQuota` and
  `StartOfRound.EndOfGame`. HarmonyX 2.9's `HarmonyManipulator` (from BepInEx's `0Harmony.dll`) runs every prefix even after one
  returns false, and every postfix, which is why the three mods still act.
- `tools/quota/sim`: the real HarmonyX 2.9 (BepInEx's own DLLs, on .NET Framework 4.8) patching stand-in classes with the same
  patch shapes (MoneyForKills' prefix and postfix copied from its code; ProgressiveDeadline's, Lategame Upgrades' and Emergency
  Dice's in shape), eight days of selling 100 a day with the quota met on day 2. Without the part: the deadline stays at 2 days
  forever, Player Credits come every day (3,500 by day 8), the dice bonus ends on day 2. With it: the deadline comes on day 3 and
  every second day after (ProgressiveDeadline's 2 days), ProgressiveDeadline runs only for the 3 real new quotas, Player Credits
  come once per quota (1,010), and the dice bonus lasts until day 3. `dotnet run -c Release --project tools/quota/sim` prints
  `ALL CHECKS PASSED`. Two mistakes it caught in the first build: Lategame Upgrades' parameter is named `__instance` in a static
  method, which Harmony fills with null (now read from `TimeOfDay.Instance`), and the inlining noted under [Quota](#quota).
- Builds in Debug and Release with 0 warnings.

### Kill money (2026-12-04, simulation only, not in game)
Lethal Company was in use, so the part hasn't been run in the game. What was checked:
- MoneyForKills 1.4.4's decompiled code, and the v81 game's `EnemyAI.KillEnemy`, `KillEnemyOnOwnerClient`, `KillEnemyServerRpc`,
  `KillEnemyClientRpc`, `CheckTimeOfDayToLeave`/`DaytimeEnemyLeave`, every `KillEnemy` override (none sets `isEnemyDead` before
  the base method; eight call `base.KillEnemy()` without `destroy`), every `KillEnemyOnOwnerClient(overrideDestroy: true)` caller
  (Manticoil, Tulip Snake and both bees leaving; Kidnapper Fox and Snare Flea clean-ups; `SandWormAI.OnCollideWithEnemy`;
  `KillLocalPlayer.OnTriggerEnter`) and `Terminal.SyncGroupCreditsClientRpc`.
- A player's `LogOutput.log` from the friends session: the "Enemy killed" lines and the game's `Kill enemy called ... destroy` line
  before each.
- `tools/killmoney/sim`: compiles the part's real `Safety.cs` and `Rule.cs` against stand-in game classes that copy v81's kill
  path (two games, host and guest, each with its own copy of every enemy and its own terminal; RPCs as calls), with MoneyForKills'
  postfix (Add To Bank) patched by the real HarmonyX 2.9 from BepInEx. 14 cases, each run without the part and then with it.
  Without it, it reproduces the bug: a Manticoil leaving pays the host 10 and the guest nothing; a dead Hoarding Bug hit by
  `KillEnemy()` again and then removed with `KillEnemy(true)` pays the host three times; a Jester pays though it can't die. With it:
  leaving (host- or guest-owned), removals by `KillEnemyOnOwnerClient(true)` / `KillEnemy(true)`, the Jester and repeat calls pay
  nothing; player and landmine kills pay once on both games; the Earth Leviathan, a kill trigger and a `destroyOnDeath` enemy pay
  once and both games end with the same credits. `dotnet run -c Release --project tools/killmoney/sim` prints `ALL CHECKS PASSED`.
- Builds in Debug and Release with 0 warnings.

### 0.1.19 parts (2026-12-07, automated two-copy LAN runs)
LethalPosters with CustomPosters, ShipInventory chute, Item slot guard, Boombox Controller belt slot and SCP-498 mute, each with
the part on and off: [notes and table](test-logs/2026-12-07-0119-TESTING.md). Without the posters part the ship never landed; with
it, it landed with no error. Each other part showed its bug off and none on.

### Boombox Controller belt slot (2026-12-07, test against the real mod)
`tools/boomboxbelt/sim` loads the real Boombox Controller 1.2.7 DLL from the friends pack, the game's own `PlayerControllerB`
and the part's prefix from the built `ModpackHarmonizer.dll`, and patches with the pack's HarmonyX 2.9 (players and items are
made to count as alive for Unity's `==` without the engine). Without the part, an item on the belt slot (slot 50) throws the
`IndexOutOfRangeException` from the play logs; so does the 0.1.13 prefix (its `__instance` parameter is null on a static method)
and the part switched off. With it: belt slot, 4 or 7 slots, full and partly full hotbars, slot -1, no slots and no player all
give Boombox Controller's own answer for normal slots and never throw (1,000 calls in a row too). 18/18 checks pass.
`dotnet build -c Release src/ModpackHarmonizer`, then `dotnet run -c Release --project tools/boomboxbelt/sim` (exit code 0).

### Deadline (2026-12-05, automated smoke runs, one player)
The quota mods together before ([log](test-logs/2026-12-05-MB-MHQuota-nofix)) and with the part ([log](test-logs/2026-12-05-MB-MHQuota)); see
[Deadline](#deadline).

### Keybinds (2026-12-05, automated smoke runs, one player)
Three runs of a test profile with the friends pack's key mods and Blame Finder (see [Keybinds](#keybinds) for each key). The
last ([log](test-logs/2026-12-05-MB-MHKeys)) moved every clashing key and left none clashing; no error from Modpack Harmonizer.

### What was checked for this mod (2026-12-02, without the game)
- It builds with no warnings or errors, in Debug and Release. The Release DLL has no test code (`tools/package_release.py --check`
  decompiles it and looks).
- Firing and team wipes: the planner (`tools/firing/plan_test`), the patch order (`tools/firing/order_test`), its roster against
  the 29 mods' real code (`tools/firing/check_roster.py`), its part of this README (`tools/firing/check_readme.py`), and the scan
  for game code that's gone (`tools/firing/health_test`).
- Kill enemies: every name in its roster against the mods' real DLLs (`tools/kills/health_test`), and its part of this README
  (`tools/kills/check_readme.py`).
- Tweaks: its roster against the mods' decompiled code (`tools/tweaks/check_roster.py`).

### Every check run (2026-12-02, version 0.1.0, Windows, no game)
| Check | Inputs | Result |
|---|---|---|
| `dotnet build -c Debug` and `-c Release` (no incremental build) | 2026.11.27.01 profile, LethalConfig 1.4.6, Interactive Terminal API | 0 warnings, 0 errors, both |
| `tools/firing/plan_test` | the firing roster | ALL PASSED (78) |
| `tools/firing/order_test` | the profile's HarmonyX | ALL PASSED (79) |
| `tools/firing/check_roster.py` | Thunderstore's package list, no config files, the 29 mods' decompiled code and asset bundles | ALL GOOD (106 setting names checked against code) |
| `tools/firing/health_test` | the game's DLLs and the 29 mods | 706 patches in 29 mods scanned; game code that's gone found only in ConfigurableWipe and LethalUtilities, as expected (exit 0) |
| `tools/firing/check_readme.py` | this README, Thunderstore's package list | ALL GOOD (29 mods, 76 linked) |
| `tools/kills/health_test` | the game's DLLs and the 15 kill mods | ALL NAMES FOUND |
| `tools/kills/check_readme.py` | this README | ALL GOOD |
| `tools/tweaks/list_settings.py` + `check_roster.py` | the decompiled tweak mods (`../tweaks-harmonizer/work`, not in this repo) | 42 lines checked, 0 problems |
| `tools/package_release.py --check` | the Release DLL | No test code (298 classes). Given the Debug DLL instead, it refused (SelfTest found), so the check can fail |

### Not tested
- **Anything in the game but the suits part's run above:** what the other parts do once started, the `harmonize` menu, the old commands under it, copying the old settings,
  turning a part off when its older harmonizer is installed (done only for the MemeSoundboard and MirrorDecor v81 Patches, run D),
  turning off a 0.1.3 part in the settings, the 0.1.4 quota part and the 0.1.5 kill money part (simulation only), RouteRandomRedexed's part switching itself off on a version with text (no such version yet),
  and one part going wrong while the others keep working.
- **More than one player,** and playing by hand.
- Everything each part's own tables and notes above mark as not tested.

## What it needs
[Interactive Terminal API](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Interactive_Terminal_API/) (tested with 1.3.3).

Optional: [LethalConfig](https://thunderstore.io/c/lethal-company/p/AinaVT/LethalConfig/) (built against 1.4.6, **not tested in the game yet**).

## We'd love to see it in a video!
**We'd love to see our mods in YouTube videos!** If you use one, please [open an issue on GitHub](https://github.com/9-7-8/LC_ModpackHarmonizer/issues/new)
and leave us a comment with the link, so we can watch it.

## Building
You need the game, plus a mod profile with Interactive Terminal API and LethalConfig. Change the folders in the `.csproj` to match
yours (`LethalConfigDll` can be set on its own), then run `dotnet build -c Release src/ModpackHarmonizer` and `dotnet build -c Release src/ModpackHarmonizer.Preloader` (the startup
part's preloader; it needs only BepInEx's own DLLs). Release builds contain no
test code: the firing part's game test (`Firing/SelfTest/`) is only in Debug builds.

- **`src/ModpackHarmonizer`**: the plugin, its parts, and copying old settings; `Terminal/` has the menus and `Shared/` the plumbing
  every part uses. **`Firing/`, `Kills/` and `Tweaks/`** are the three parts, each with its own `roster.json` (see
  [Source files](#source-files)).
- **`tools/firing`**: `fetch_mods.py` downloads the supported mods into `work/` (gitignored) for `check_roster.py` and
  `health_test`; `plan_test`, `order_test` and `check_readme.py` need nothing else.
- **`tools/kills`**: `health_test` and `check_readme.py`. **`tools/tweaks`**: `list_settings.py` and `check_roster.py`, which read
  the decompiled mods in the Tweaks Harmonizer working folder.
- **`tools/package_release.py`** builds the zip (the plugin in `BepInEx/plugins`, the preloader in `BepInEx/patchers`), and refuses if
  either Release DLL has test code in it, or the two versions differ.

## Licence
GPL-3.0. The source code is [on GitHub](https://github.com/9-7-8/LC_ModpackHarmonizer). It contains nothing from the game or other
mods, and it isn't connected to the game's developer or the makers of the mods listed here.
