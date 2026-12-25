# Changelog

## 0.1.63
- Code clean-up; no change in behaviour.

## 0.1.62

2026-12-24. Checked offline only (builds, the plan and order tests; not run in the game yet).

- **A little faster to load in a big pack.** The Saving part and the Suits part still found one method each the slow way, which
  lists every type of every installed mod (up to seconds each in a large pack without a fast-lookup patcher). Both now ask for
  the one type by name, like every other part since 0.1.47. Nothing else changes.
- The loudness cap's two per-sound tables no longer grow without limit in a very long session (they start over past 20,000 sounds).

## 0.1.61

2026-12-24, released as a pre-release. Checked offline only (builds; checked against the decompiled Mirage 1.29.1; not run in the game yet).

- **Mirage libraries** (new part). Mirage loads six helper DLLs (FSharp.Core and others) when the game starts, and if one of them had
  already been loaded another way, Mirage gave up on its whole startup: it did nothing that session and guests were told it was missing
  (seen in the D36 test as an `FSharp.Core.dll` error at the main menu). Now a library that's already loaded is used as it is, a failed one
  is logged and the others still load, and Mirage starts.

## 0.1.60

2026-12-24, released as a pre-release. Checked offline only (the fixer was run on the mods' own DLLs and the result checked; not run in the game yet).

- **LethalPlaytime crash fixed** (v81 call fixer). With 0.1.58 and 0.1.59 the whole game crashed (a Mono crash) the first time Huggy Wuggy checked whether anyone was looking at him. One of the call fixes added a byte to that check, and a short jump in it could no longer reach its target, so the jump landed outside the method. Dogday had the same check. Now every jump in a changed method is made long, and fixed copies made by the older fixer are rebuilt.
- **The call fixer checks its own work.** Every class it changes is checked before the game loads it (jumps, stack, calls), and checked again after the copy is written. A class that fails is left as it was, and the log says so in one line. Broken code from a fix can no longer crash the game; at worst that one monster's old calls stay as they were.
- The network messages it registers the v81 way now use the handler type v81 expects.

## 0.1.59

2026-12-24, released as a pre-release. Checked offline only (builds; not run in the game yet).

- **Grab slot guard** (new part). When another player picked something up and your game's copy of their inventory was full or had fewer slots than theirs (their slots out of step between games), the game threw `IndexOutOfRangeException` in `SwitchToItemSlot` and on your game the item stayed where it was. Now the item goes into a slot your game has (their selected slot, else the first empty one), and the log says why the slots were out of step: every slot as your game sees it, the hotbar size, whether ReservedItemSlotCore knows that player, and the caller.
- **Moon filter words** (new part). LethalLevelLoader adds a FILTER word for each moon tag (FREE, PAID, VALLEY, ROCKY and more), and the terminal cut a longer typed word down to one of them, so an item or command starting with such a word ("freeze...") opened the moons filter. Now a filter word only matches what you typed or its start; a longer word finds its own keyword (the longest match), or nothing. FREE, FRE and FILTER FREE still filter. (Company R&D 0.20.10 already fixed its Freeze Ray; this covers every other mod.)
- **Texts with no font** (new part). A mod's 3D text with no font threw an error each time the game redrew it, whatever asked for the redraw (NiceChat's chat scroll was one). Now such a text gets the game's default font, and the log names it: its path, scene, the mod components on it, and its text. NiceChat's part uses the same naming.

## 0.1.58

2026-12-24, released as a pre-release. Checked offline only (not run in the game yet).

- **LethalPlaytime v81 fixes** (new part). LethalPlaytime 1.3.6 and SmilingCritters 2.1.2 (Nuclear_Fox, deprecated in 2024) load as v81-fixed copies: their monsters' old game calls are swapped for v81's, and their network messages are registered the v81 way, so grabs, jumpscares, animations, Boxy Boo's music box and Huggy's roar reach the other players. Miss Delight's door check no longer errors on doors it can't use, and her light flicker runs at most once a second. Both mods still come from Thunderstore; nothing of theirs is in this mod. Don't also install PlaytimeAndCrittersFix or Lethargique_Creatures. On by default: `LethalPlaytime v81 fixes - General / Enabled`.
- **v81 call fixer: Shiba Bat Inu** 0.0.7. Its sight check and its six network messages (its bat hits among them) work on v81. Also new in the call fixer: `ChooseFarthestNodeFromPosition`'s old `bool` last parameter.

## 0.1.57

2026-12-23, released as a pre-release. Checked in code only (not run in the game yet).

- **ShipInventory lost items** (new part). ShipInventoryUpdated keeps each stored item as a code made from its name (and its mod, for LethalLib items). When the code made when the item came out wasn't the one it went in with (a mod's item registered late, or an item that isn't in the game's item list), the item was lost with "Tried to spawn ..., but no item could have been found for it" (a body at the Company on 2026-12-23). Now such an item is found by working its code out every way ShipInventoryUpdated could have, and it comes out of the chute. On by default: `ShipInventory lost items - General / Enabled`.
- **NiceChat and texts with no font** (new part). When NiceChat scrolled its chat while you were dead, another mod's 3D text with no font made the game throw an error from NiceChat (20 times in one night). That text now gets the game's default font (named in the log) and the error stops.
- **Men stalker roaming** (new part). The Men stalker no longer throws an error each time it starts stalking a crouching or walking player.
- **SpectateEnemies zoom with no camera** (new part). SpectateEnemies skips its zoom for a frame when the spectate camera isn't there, instead of an error.

## 0.1.56

2026-12-23, released as a pre-release. Checked in code only (not run in the game yet).

- **No interior twice in a row** (new part). With at least one modded interior installed (LethalLevelLoader), the host now leaves the last landing's interior out of the next pick whenever the moon has another interior it can have, so the pick is made from the others with their own weights. A moon whose only interior is the last one still gets it, and the Company building (no interior) is skipped. The last interior is kept in the save file, so it holds after a reload, and each save file has its own. The change is made where the host picks, before LethalLevelLoader sends the list to everyone, so every player still gets the same interior. The log says so once each time it picks again. Does nothing without modded interiors. On by default: `No interior twice in a row - General / Enabled`.

## 0.1.55

2026-12-23, released as a pre-release. Checked in code only (not run in the game yet).

- **SCP-939 stuck spots** (new part). After walking to a noise, SCP-939 only moved on once it was within 0.1 m of a random point near the noise, which is often inside a wall or a corner, so it stood there for good. It now moves on (as it does on arriving: back to roaming, its fog if ready) once it is within 1 m of the spot or has stood at the end of its path for 3 s, and its stopping distance is 0.4 m instead of 0, so it also notices arriving elsewhere. Its size was not the problem (radius 0.3, the game's normal agent). Hearing, chasing and attacks are unchanged.

## 0.1.54

2026-12-23, released as a pre-release. Checked in code only (not run in the game yet).

- **SCP-682 pathfinding** (new part). SCP-682 (ProjectSCP) makes itself 2.3 times bigger inside and 4 times outside, and Unity makes its nav mesh agent's avoidance radius that much bigger too (0.6 m becomes 1.4 m and 2.4 m) on a nav mesh baked for human-sized monsters, so closed doors and other monsters in halls held it back and it stayed stuck: its own code never notices standing still. Its avoidance radius now stays 0.6 m at any size (`AgentRadius`), and when it stands still for 3 s with somewhere to go (`StuckSeconds`), it gets a new path, then up to three small steps (1.5 m, on the nav mesh only) along its path, then a 10 s wait. Never while it's on the ship, jumping, dragging a player, "dead" or roaring. Its size, model, attacks and door bashing are unchanged. Extermination Crew 0.4.42's stuck-monster nudge leaves SCP-682 to this part.

## 0.1.53

2026-12-23, released as a pre-release. Checked in code only (not run in the game yet).

- **Every weapon fits the weapon slot.** ReservedWeaponSlot only put the weapons on its own list of names into the weapon slot (the shovel, the signs, the kitchen knife, the shotgun, the zap gun and a few more), so scrap weapons such as UsualScrap's Antique Sword, Crowbar or Fire Axe and Company R&D's Arc Rifle, Turret SMG, Shrink Ray, Freeze Ray and Breaching Hammer went into the normal slots. Now, when a game starts, the host finds every weapon in the game by what it does (shovel, knife and gun scripts and their copies, items marked as weapons, mod items whose code hits things, and Company R&D's battery guns) and adds it to the weapon slot; guests get the host's list, as before. Two-handed items stay out (the slot mod would put them in different slots on different games), and so do grenades and other throwables (one-use: they would push your melee weapon out of the slot) and anything already in another reserved slot. The weapons it added are written to the log once and shown on its menu page. New part, on by default: `Every weapon fits the weapon slot - General / Enabled`, and `Leave out` for names it should never add.

## 0.1.52

2026-12-23, released as a pre-release. Checked in code only (not run in the game yet).

- **Quick Drop froze the game when you pressed drop.** Quick Drop 1.0.1 ran its "switch to your next item" for every player in the game, not only you. For a player whose selected slot was the belt (or a slot your game doesn't have) and who had nothing in their slots, its search went round forever, so your game stopped for good the moment you pressed drop (seen twice on one game in a play night, with the watchdog showing it). It also changed other players' selected slots on your game only, which put held items out of step between games. Now its switch only runs for you, stops after one pass over your slots, and is sent to the other players. New part, on by default: `Quick Drop freeze - General / Enabled`.

## 0.1.51

2026-12-23, released as a pre-release. Checked in code only (not run in the game yet).

- **Snare Flea hitbox.** Its only hitbox was a small box round its head that reached half a metre under the floor, while the rest of its body (about 1.7 m) had none, and the box didn't follow the flea onto the ceiling or a player's head. Now every Snare Flea also gets a hitbox along its whole body (six capsules on its spine bones, moved with them every frame), so shovels, punches and guns hit it where it's drawn: on the floor, the ceiling and a face. It only takes hits: the flea grabs players exactly as before. With LethalHands, a punch also reaches a flea a shovel swing would (one riding a friend's head, behind the friend). New part, on by default: `Snare flea hitbox - General / Enabled` (and `Thickness`, 1).

## 0.1.50

2026-12-23, released as a pre-release. Checked in code only (not run in the game yet).

- **SCP-1507 flocks: orders sent once.** When an Alpha told its flock to charge or to stop, the mod started one copy of the order for every flamingo on the map, so each flamingo got it that many times, each time with two network messages to every player (two Alphas of 31: about 3,800 messages per order, 124 in one frame, plus 63 searches of the whole scene in one frame). Now one copy runs: each flamingo gets the same order at the same moment, once. Flock size and spawning are unchanged (spawning was already one flamingo at a time, about one every 5 seconds per Alpha). New part, on by default: `SCP-1507 flock orders - General / Enabled`.

## 0.1.49

2026-12-19, released as a pre-release.

- **Deadline days for a late joiner, corrected.** 0.1.48's number could still come out one day short, because the time left and the clock the host sends are a little apart (16 seconds in the test). It now takes the nearest whole day. Tested with two copies of the game: host and guest both show 3 days.

## 0.1.48

2026-12-19, not released yet. Checked in code only (not run in the game yet).

- **Deadline days for a late joiner (LateLanding):** a player who joined a landed ship saw one day less on the deadline than the host until the ship was back in orbit. The game worked the days out from the time left right now; while landed they are now worked out from the time left at the start of the day, as the host's were. New part, on by default.
- **Quantum Disruptor on a joining player (Lategame Upgrades):** its reset threw an error on a player joining a landed ship (the upgrade wasn't there yet on their game). It only ever works on the host, so on anyone else it's skipped. New part, on by default.

## 0.1.47

2026-12-19, not released yet.

- Loads faster in big packs. Looking up other mods' types no longer searches every type of every loaded mod each time. The log says how long setting up took, and names the slowest parts.
- **Fixes that did nothing because of load order.** The SCP-3166 lasagna value fix, and in some packs the two SnowyLib fixes, said their mod "isn't installed" when it was only loaded later. Modpack Harmonizer now loads after SCP-3166, SnowyLib, AutoFlyToCompany, Monitor Label Continued and Suit Saver, and warns in the log if this ever happens with another mod.
- **Joining while landed on a LethalLevelLoader moon, the guest's side.** The guest's game was asked for the moon before LethalLevelLoader had loaded the moon's file, so it never got in. It now loads the file first (60 seconds at most), then goes on joining.

## 0.1.46

2026-12-19, not released yet. Checked in code only (not run in the game yet).

- **Start freezes: FastStartup's splash skip is blocked.** Its background task calls Unity's SplashScreen.Stop() in a loop while the game is still drawing the splash and loading; dumps of frozen starts all show the main thread stuck in the splash loop waiting on loading. On a small test profile 9 of 40 starts froze with the old loop fix and 1 of 40 with FastStartup alone. The preloader now skips FastStartup's SplashSaver.Start: the splash screens show for a few seconds and nothing races the loading. New setting `Startup - General / BlockSplashSkip` (on). The rest of FastStartup is unchanged.

## 0.1.45

2026-12-19, not released yet. Checked in code only (not run in the game yet).

- **Sigurd Access with ProgressiveDeadline.** ProgressiveDeadline sets the Company's buying rate outright each day, which wiped out Lategame Upgrades' Sigurd Access bonus, so the bought upgrade did nothing (or only on some days, by load order). ProgressiveDeadline's rate still applies, with Sigurd Access's bonus added on top. Needs both mods. New setting: `Sigurd Access with ProgressiveDeadline - General / Enabled` (on).

## 0.1.44

2026-12-19, not released yet. Checked in code only (not run in the game yet).

- **Soul Devourer outside type.** Soul Devourer Enemy 1.3.5's outside monster pointed to a second, unregistered copy of its type, so the game logged "prefab does not have the same enemyType set as enemy-to-spawn" at every outside spawn, and Extermination Crew's full-clear reward counted a killed outside Soul Devourer as 1 point instead of its tier's. Its prefab now uses the type the mod registered. New setting: `Soul Devourer outside type - General / Enabled` (on).

## 0.1.43

2026-12-19, not released yet. Checked in code only (not run in the game yet).

- **SolidLib outdoor music.** SolidLib 1.3.1's outdoor-music code reads a sound timer the game keeps private in v81, so it threw a `FieldAccessException` every time the game asked for outdoor music: no music played, and every later time-of-day sting that lobby was cancelled. Its code is replaced with the same thing done safely: moons with SolidLib music play their own tracks, every other moon the game's. New setting: `SolidLib outdoor music - General / Enabled` (on).

## 0.1.42

2026-12-19, not released yet. Checked in code only (not run in the game yet).

- **Startup part retired (start freezes).** Two starts on 2026-12-18 stopped for good after mods had loaded, before the first scene. The Startup part kept FastStartup's splash loop (on its own background thread, calling the game's splash-screen stop) running through exactly that window. It's taken out: FastStartup runs unchanged, so in a big pack it gives up skipping the splash screens at once (its "Failed to remove splash screen" line comes back) and the splash shows for a few seconds. The old `Startup - General / Enabled` setting is ignored, whatever it says.

## 0.1.41

2026-12-18, not released yet. Checked in code only (not run in the game yet).

- **Suit change while joining.** When someone changed suit while a player was joining, the joining player's game threw an error ("Unhandled RPC exception" in the game's suit change; with Suit Saver, Suit Saver's code too), because its own player wasn't set up yet, and that change was lost. The change is now kept and applied once the player is set up, unless the host's join sync (which sets everyone's suits) came after it.
- **Fixed 0.1.40:** its two rehost parts (Lethal Hands, SnowyLib night vision) were written but not switched on (missing from the parts list); they are now.

## 0.1.40

2026-12-18, not released yet. Three new parts, on by default, checked in code only (not run in the game yet).

- **Mirage startup.** Mirage 1.29 runs its startup on the launch-options screen. When a slow game moves on before that's done (FastStartup skipping the launch options while the game is still loading, or clicking Online quickly), Mirage never finished starting: joining a lobby then said Mirage was missing, and its settings and voices didn't load. Its startup now runs on an object kept across scenes. The log says whether it finished before the main menu.
- **Lethal Hands after rehosting.** Hosting again without restarting the game, Lethal Hands 23.0.2 threw an error as its network helper started and kept using the old, destroyed one. The old one is now forgotten first.
- **SnowyLib night vision after rehosting.** Hosting or joining again without restarting the game, SnowyLib 1.30.0's night vision threw an error and had no lights. The old one is now forgotten first, so a new one is made.

## 0.1.39

2026-12-18, not released yet. Five new parts, on by default, checked in code only (not run in the game yet).

- **EnemyLoot spoon with other items.** EnemyLoot 0.3.4's spoon check threw an error whenever a player holding anything else was hurt, and that error also stopped whatever hurt them (Surfaced's urchin, Fair AI's turrets, UsualScrap's rose in the middle of picking it up). It now only runs while the player holds EnemyLoot's spoon.
- **Fair AI berserk turrets.** Fair AI 1.6.2 threw "routine is null" when a turret that hadn't fired yet went berserk. It now skips stopping a sound fade that isn't running, as the game's own turret code does.
- **Coroner stun grenades.** Coroner 2.4.2 threw an error at every stun grenade explosion and never recorded a stun grenade death. It now gets the grenade's holder from the game's explosion call.
- **SCP-207 dropped undrunk.** ItemSCPs 0.1.5's SCP-207 threw an error when dropped before anyone drank from it: the drop never reached the other players, and when a player left holding one the host's handling of their leaving stopped halfway. The bottle's drop now resets the player dropping it.
- **Item drop guard.** When any mod's item throws an error as it is dropped, the error is still logged, but the game's drop now finishes, so everyone sees the item dropped and a player leaving with it is handled fully.

## 0.1.38

2026-12-18, not released yet. One new part, on by default, checked in code only (not run in the game yet).

- **Late join on a modded moon.** A player who joined while the ship was landed on a LethalLevelLoader moon (with LateLanding) made the host throw "Scene ... couldn't be loaded because it has not been added to the build settings", then "An item with the same key has already been added" every frame: that player never got in, and the error repeated every frame until the host hosted again. The moon's scene is now found by its name, as when the ship landed; and a join that still goes wrong is dropped once and that player disconnected (they can join again), so the error doesn't repeat every frame until the host hosts again.

## 0.1.37

2026-12-13, GitHub pre-release. One new part, on by default, checked in code only (not run in the game yet).

- **Scrap gone before its value is sent.** When a mod spawns scrap that is removed again before its value reaches everyone (Heavy Item SCPs' SCP-323 copies), the game logged "Failed to get networkobject reference for scrap" for each. Items that are already gone are now left out of that value sync; the rest goes through as before. Each one is noted once in the debug log.

## 0.1.36

2026-12-13, GitHub pre-release. One changed part, on by default, checked in code only (not run in the game yet).

- **Kill enemies: traps pay nothing.** With Extermination Crew 0.4.20 or later installed, mobs it counts as traps (they can't move at all: the Vile Vending Machine, Spark Tower, Tour Bus, Cadaver Growths, and any listed in its Counting/Traps setting) give nothing when killed: no SellBodies body, no Hunter sample, no EnemyLoot or GetLootForKills drop, no MobDrops scrap, no MoneyForKills credits. Monsters pay as before. Without Extermination Crew nothing changes. The log names each skipped payment ("it's a trap").

## 0.1.35

2026-12-12, GitHub pre-release. One changed part and one new part, both on by default, checked in code only (not run in the game yet). From the pack's play night:

- **"Error while joining" after a restart (LethalLevelLoader restored traps).** One guest kept getting "error while joining" (host log: `[Netcode] NetworkConfig mismatch`). The trap copies LethalLevelLoader deletes (Tomb, LiminalPools, Liminal House, the FNAF moon) are on the network prefab list Netcode compares when a player joins at a game's first start, but drop out of it at every later start once that game has been in a lobby. So a guest who had just restarted their game couldn't join a host who had hosted before in the same game, and the other way round. This part used to take the deleted copies off the list; now it gives each one an empty stand-in with the same hash, so the list is the same for every game, restarted or not, and Mirage still finds no deleted object (no "fog, no ship"). Every player needs 0.1.35.
- **Company desk finishes a sale.** When a player left or crashed right after the Company paid for what was on the desk, the desk waited for ever for their game to answer: the hand stayed out, the pay never showed and nothing more could be sold (the game counts the answers only when one arrives). Now the host finishes such a sale as soon as everyone still there has answered, or 10 seconds after the pay: the items paid for are taken and the pay shows. Nothing is paid twice; the pay was already added when the Company bought them.

## 0.1.34

2026-12-12, GitHub pre-release. Three new parts, all on by default, checked in code only (not run in the game yet). From the pack's deadline day ("It won't let me route to gordion", "or any other moon"):

- **Moon names at the terminal.** `route gordion` was read as Gorgonzola: the game's word for Gordion is `company`, so `gordion` matched the first three letters of `gorgonzola` instead (TerminalConflictFix: `Parsed "gorgonzola" with 3 letters`). Now a word that is the start of a moon's own name by more letters than any terminal word matches means that moon, so `gordion` and `company` both route to Gordion. Exact terminal words and everything else are read as before.
- **Refused routes say why.** When the host's game refuses a route (the ship already landing, the moon still being made, the credits gone), the terminal said "Routing autopilot" and nothing happened. Now the player who asked sees "The route to <moon> was refused: <why>. No credits were spent." On the deadline day AutoFlyToCompany starts the landing at the Company by itself, so the reason then names it.
- **AutoFlyToCompany during a landing.** AutoFlyToCompany switches the moon to the Company on each player's game when no days are left, and it also did that while a landing on another moon was already loading. The crew then landed on that moon (Outpost 31) while the game believed it was the Company: no sell desk, LethalLevelLoader's "Critical Failure! Scene 'Outpost31_scene' has no selection entry for ExtendedLevel Gordion!", Buttery Fixes' "Landed on unknown moon". Now it waits while a landing is under way; in orbit it sends the ship to the Company as before.

## 0.1.33

2026-12-12, GitHub pre-release. A change to one part, checked in code only (not run in the game yet):

- **Loudness cap: interior intro music.** The music an interior plays the first time a player goes in now counts as taking the place of the game's own interior stingers: at most 3 dB louder than the loudest of those (Stinger_EnterMineshaft, -21.79 dBFS). The pool rooms (LiminalPools 1.0.17) play IntroStinger2, 26 s at -14.26 dBFS, about 7.5 dB louder than the game's own; it is now turned down to about -18.8. The game plays an interior's intro music only once per player (it remembers it in the player's general save), so players who already heard it won't hear it again anyway.

## 0.1.32

2026-12-12, GitHub pre-release. One new part, on by default, checked in code only (not run in the game yet):

- **SCP-3166 lasagna value.** SCP-3166 1.1.1 spawns its lasagnas without a value, so they were worth $0 at the Company. On the host, a lasagna still at $0 a second after it appears now gets a value like a lasagna found on the moon, sent to every player.

## 0.1.31

2026-12-12, GitHub pre-release. One new part, on by default, checked in code only (not run in the game yet):

- **Monitor Label tool icons.** Monitor Label Continued 3.2.1's icon for held tools threw a `NullReferenceException` in `ToolIconSpawner.SpawnIcon` whenever there was no map to put it on (in orbit, for one). The error broke the game's own item switching, grabbing, storing in the ship, and dropping a leaving player's items, which could leave a shovel half-dropped. Now the icon waits until there is a map, and any error from it is caught so the game's code finishes. Its `showIconOnTools` setting is left as it is.

## 0.1.30

2026-12-12, GitHub pre-release. Two new parts, both on by default, checked in code only (not run in the game yet):

- **SCP-999: items DawnLib doesn't know.** SCP-999 threw a `NullReferenceException` in `SetFeedTrigger` every frame while a player held an item made at run time (Extermination Crew's monster bodies, Cosmetics As Scrap, Company R&D's weapons and tools), because DawnLib has no info for such items. Now such an item simply isn't candy.
- **Weapons name who fired them.** Explosive items (the Easter egg, Company R&D's Frag Grenade, JLL throwables, UsualScrap's fuel cylinder, Gold Scrap's Golden Guardian, Goldmine and Jack-in-the-Gold, Biodiversity's strange dog) hurt monsters with no player named, so Extermination Crew counted their kills as a trap's and Hitmarker named nobody. Now the hit names the player who held, threw or last carried the item (only a living player). Does nothing unless Extermination Crew, Hitmarker or EverythingCanDieAlternative is installed.

## 0.1.29

2026-12-12, GitHub pre-release. **Loudness cap leaves all our own mods alone again.** Its list of our mods (whose sounds it never lowers) was missing the 13 made since it was written, among them Extermination Crew, Monster Framework and Company Armor, so their sounds could be capped. Found by reading the code (no game run).

## 0.1.28

2026-12-12, GitHub pre-release. **Outside spawn hold is now off unless you ask for it.** Its on/off setting is replaced by **Allow outside monsters before the hour**: "Let my mods decide" (the default: the Harmonizer does nothing, so mods like Extermination Crew can bring monsters outside early) or "No" (the hold as before: dangerous outside monsters wait until the hour). The old `Enabled` setting is no longer read.

## 0.1.27

2026-12-12, GitHub pre-release. New part **Smart Cupboard keeps what's kept**: SelfSortingStorage's Smart Cupboard forgot all its
stored scrap when the whole crew died (and everything when fired), even when KeepScrap or another mod kept that scrap. Now it keeps
exactly the stored items that were kept, and forgets the ones that were lost. Setting: Smart Cupboard keeps what's kept - General /
Enabled (on).

v81 call fixer: **Rats** 1.4.2 now works with SnowyLib 1.30.0 (rats can drop what they carry again); a fixed mod's asset folders are copied beside its fixed copy, so DawnLib finds them.

Kill enemies: with EverythingCanDieAlternative, a hit on a guest's machine is now credited to the player who made it, or to nobody if no player did and that guest is dead (before, a dead player could be named as a monster's killer).

## 0.1.26

2026-12-09, GitHub pre-release. The kills part knows **Extermination Crew** (our mod: every killed monster drops vanilla scrap by
how dangerous it is): no more "Not supported" warning for it. Its drops aren't unique items, so the part "EnemyLoot with
GetLootForKills" leaves EnemyLoot's drops alone next to it, as before without GetLootForKills.

## 0.1.25

2026-12-09, GitHub pre-release. **Removed the Swimming Lessons and Company R&D part** (added in 0.1.24). Swimming Lessons 0.2.0 has
its own setting for each lesson (Store, Free or CompanyRnD, with its own research project), so the part isn't needed. Its
`SwimmingUnlockedBy` setting does nothing now: set `SwimmingLessonsUnlockedBy` and `SandLessonsUnlockedBy` in Swimming Lessons instead.

## 0.1.24

2026-12-08, GitHub pre-release. New part **Swimming Lessons and Company R&D** (only with both installed): choose who unlocks
swimming and floating out of quicksand, with the setting `SwimmingUnlockedBy`: Swimming Lessons' lessons (the default), Company
R&D's Float Vest research, or free for everyone. The Float Vest's slower sinking and air loss works in all three. The host's choice
counts for everyone.

## 0.1.23

2026-12-08, GitHub pre-release. New part **SnowyLib: enemies with no eyes** (on by default): SnowyLib's "find the closest enemy"
searches (used by SCP-999 from ProjectSCP) read every enemy's eyes, but many enemies have none (the game's Ghost Girl, Earth
Leviathan, Cadaver Growths and Locust Bees, Biodiversity's Prototax and others: 25 types in a big pack). Once one was on the map, the
search threw a `NullReferenceException` on every AI interval (thousands of times a round) and SCP-999 stopped thinking. Now an enemy
with no eyes is looked at by its body. Enemies with eyes are untouched.

## 0.1.22

2026-12-07, GitHub pre-release. New part **Decals with no material** (on by default): a decal projector with no material (the
Liminal Pools interior has two, in one of its rooms) made HDRP throw `ArgumentNullException` in `DecalSystem` (`DecalSet.SetCullResult`)
and stop that frame's drawing part-way, from about 50 times a landing in a big pack to thousands in a small one. Now such a decal
draws nothing, as it would anyway, and the log names it once per landing. It isn't tied to Liminal Pools: any interior, moon or item
with such a decal is covered. Checked in automated one-player runs with Liminal Pools forced: thousands of errors with the part off,
none with it on.

## 0.1.21

2026-12-07, GitHub pre-release. Fixes 0.1.20's Quota part, which never started: one of its setting names
(`Leaving the Company ends a met quota's last day`) has an apostrophe, which BepInEx refuses in setting names, so the whole part
stopped with an error at game start and stayed off. The setting is now `Leaving the Company ends a met quota on its last day`
(same meaning, on by default). Checked in a solo game run that the part now starts with no config errors; what it does with
MoneyForKills is still untested (MoneyForKills support is deprecated). No other part had a setting name BepInEx refuses
(new check: `tools/check_config_names.py`, also run by the release packager).

## 0.1.20

2026-12-07, GitHub pre-release. **Untested:** built only (it compiles with no warnings); not run in a game and not played by
people. These are the last changes for MoneyForKills: its support (the Quota and Kill money parts) is deprecated, with no more
releases or tests.

- **Quota**: guests get MoneyForKills' carried-over quota. MoneyForKills writes a met quota's extra back into "quota so far" on the
  host only, while the game sets every guest's to 0, so the host's number stayed higher. Now the host sends it to every guest when
  a new quota starts (setting `Guests get the carried-over quota`, on by default)
- **Quota**: the last day no longer loops at the Company. Leaving the Company added time instead of using it up (the day's clock
  never starts there), so with MoneyForKills holding a met quota the deadline never came and AutoFlyToCompany kept sending the ship
  back. Now leaving the Company never adds time, and with the quota met and less than a day left it ends the deadline, so the new
  quota starts (setting `Leaving the Company ends a met quota's last day`, on by default; renamed in 0.1.21)
- The Quota part now also loads with MoneyForKills alone (before, it needed ProgressiveDeadline, Lategame Upgrades or Emergency Dice)

## 0.1.19

2026-12-07, GitHub pre-release. Automated game runs only (two copies of the game over LAN); not played by people yet.

- New small part **LethalPosters with CustomPosters** (on by default; both installed): CustomPosters removes the game's poster
  board, and LethalPosters then threw an error every time a moon loaded, which on the host stopped the landing (the ship never
  landed). LethalPosters now skips painting while the board is gone
- **ShipInventory chute**, **Item slot guard** and **SCP-498 mute** checked in two-copy LAN runs, on and off
- **Boombox Controller belt slot**: a test against the real mod (`tools/boomboxbelt/sim`, 18 checks) and the same LAN runs
  (0 errors on, 60 in 60 frames off). No code change: 0.1.14 already fixed it, and no play log since has the error

## 0.1.18

2026-12-06, GitHub pre-release. Automated game runs only (one player, and two copies of the game over LAN); not played by people yet.

- **Loudness cap** levels sounds against the game's own: a sound a sound-replacer mod (LCSoundTool, CustomSounds) swapped in is at
  most 3 dB louder than the game sound it replaces (setting `Replacement headroom (dB)`), and a new modded sound is no louder than the
  game's loudest sound of its kind: enemy, item, ambience (looping), music (40 s or more), UI (flat, non-3D), each with its own
  setting. Built-in levels for the game's 1,308 clips and 769 loud modded clips. Still only ever turns down; the game's own sounds,
  voice chat, the boombox and our mods' sounds are left alone
- New small part **EnemyLoot with GetLootForKills** (on by default): EnemyLoot drops its loot only for enemies that have no unique
  drop of their own in GetLootForKills' table, so a killed enemy no longer drops both
- **v81 call fixer** also fixes **Gnomes** 2.1.21 (its gnomes' AI used old game calls) and **PjonkGoose** 2.0.1 (a removed door
  field at spawn and at doors, an old drop call)
- New small part **PjonkGoose for guests** (on by default): registers PjonkGoose's network helper, which the mod never did, so a
  guest no longer gets "Failed to create object locally" when joining and receives what the goose sends through it

## 0.1.17

2026-12-06, GitHub pre-release. Automated game runs only (one player, and two copies of the game over LAN); not played by people yet.

- New small part **LethalLevelLoader restored traps** (on by default; LethalLevelLoader 1.7.13): interiors and moons that bring
  their own copies of the game's landmine, turret and spike trap (Tomb, LiminalPools, Liminal House, the FNAF moon) left those
  copies on the network prefab list after LethalLevelLoader deleted them, and Mirage then failed when a save loaded: you loaded
  into fog with no ship. Now the deleted copies are taken off the list right after LethalLevelLoader deletes them

## 0.1.16

2026-12-06, GitHub pre-release. Automated game runs only (one player, and two copies of the game over LAN); not played by people yet.

- New small part **GetLootForKills values for guests** (on by default; GetLootForKills 1.2.5): guests saw the loot a killed
  enemy drops as $0 (scan, "collected" box, the round's total), because its "send to everyone" call never left the host's game.
  Now the host sends each loot item's value to the guests
- New small part **ShipInventory chute blocked tip** (on by default; ShipInventoryUpdated 2.0.10): while anything sits in the
  chute's tray, the chute takes nothing and showed no prompt at all. Now looking at it shows
  "[Chute blocked: take out the ...]" with the name of what's in the way. The chute itself is unchanged
- New part **Light cookie overflow** (on by default): when the game's light-cookie atlas is full ("No more space in the 2D Cookie
  Texture Atlas" every frame), the lights farthest from you draw plain light and the nearest keep their pattern, so it fits again
  within a few frames; every cookie comes back when the ship leaves. The atlas is not made bigger
- **Enemies off the navmesh**: an enemy that asks for a path while it's off the navmesh or its walking is turned off gets "no
  path" straight away (the game's own answer), without the "CalculatePolygonPath can only be called on an active agent" error
  (SCP-939 1.0.4 asks on every player's game)

## 0.1.15

2026-12-06, GitHub pre-release. Untested by us: the user tests it live in the friends pack.

- New small part **SCP-498 mute** (on by default; ItemSCPs 0.1.5): SCP-498, the alarm clock, makes no sound. It is still scrap,
  can still be snoozed, and its other effects are unchanged. ItemSCPs has no setting to silence it
- New part **Loudness cap** (on by default): a modded sound is never louder than the game's loudest sound (clip level plus the
  source's volume; levels from a built-in list of the friends pack's loud clips, or measured from the clip when the game can read
  it). A volume a mod keeps raising (SCP-498's five-minute ramp) is held at that level too. Only ever turns down; the game's own
  sounds, voice chat, the boombox and our own mods' sounds are left alone. Setting `Ceiling (dB)` (0 to -6) for quieter still

## 0.1.14

2026-12-06, GitHub pre-release. Untested by us: the user tests it live in the friends pack.

- **Boombox Controller belt slot** part: in 0.1.13 it said it was patched but did nothing, so the error went on every frame.
  Boombox Controller's `FirstEmptyItemSlot` is a static method whose player parameter is named `__instance`; a Harmony prefix
  parameter with that name gets the object the method runs on, which for a static method is null, so the part saw no player
  and let the old check run. It now takes the player by position and always gives the answer itself, never reading past the
  end of the slots (any number of slots, any selected slot, the belt slot 50 included)

## 0.1.13

2026-12-06, GitHub pre-release. Untested by us: the user tests it live in the friends pack.

- New small part **ShipInventory chute** (on by default; ShipInventoryUpdated 2.0.10): the chute removed the slot you had
  selected, trusting it held the stored item; with the v81 belt slot (slot 50) and mods that add or change slots, they can
  differ. It now removes the slot the stored item is really in, and removes nothing (with a warning) if it's in none
- New part **Item slot guard** (on by default): a mod asking the game to remove an item from a slot that doesn't exist
  (`DestroyItemInSlot` / `DestroyItemInSlotAndSync`) is skipped with a warning naming the mod, instead of an error on every
  player's game. The game's own code never asks for such a slot
- New small part **Boombox Controller belt slot** (on by default; Boombox Controller 1.2.7): its pick-up tip used a pre-v81 slot
  check that threw an error every frame while you held the item on your belt slot and looked at an item. Its check now knows the
  belt slot

## 0.1.12

2026-12-06, GitHub pre-release.

- **Older moons' dropship** part: its settings section had an apostrophe, which BepInEx refuses, so the part could never
  start. Section names now leave such characters out: the setting is **Older moons dropship - General / Enabled**. Solo game
  runs (2026-12-05): no errors on Outpost 31 and Crest (10,830 and 9,559 without the part) and an order is delivered. The
  Fines window, Moon filter, SCP-427-1 and Surfaced sea mines parts also behaved as described in those runs (test-logs/2026-12-05-B-TESTING.md)
- **SCP-427-1** part: HeavyItemSCPs is now a soft dependency, so it always loads before the Harmonizer and the part
  always finds it (before, in some load orders the part could start before HeavyItemSCPs and stay off). No change otherwise
- New small part **LethalHands tulip snakes** (on by default; LethalHands 23.0.2): a punch reaches less far and lower than a
  shovel and stops at the first thing it hits, so it only reached a Tulip Snake (a tiny hitbox on the ground) right at your feet.
  A punch that didn't hit one now also hits the nearest Tulip Snake a shovel swing would reach, with LethalHands' own punch.
  Checked in automated two-copy LAN runs (off and on, 2026-12-06)
- New small part **Surfaced sea mines** (on by default; Surfaced 1.7.1 with HazardControl 1.0.1): HazardControl makes the game's
  landmines go off when a monster walks onto them, but Surfaced's sea mines have their own trigger code and only went off for
  players. A monster now sets a sea mine off the same way (host only, through the mine's own explosion call), whenever
  HazardControl's `EnemiesTriggerMines` is on. Checked in automated one-player game runs (off and on)
- New part **Moon filter** (on by default; LethalLevelLoader with DawnLib): DawnLib's `filter` command (moons by tag) took the
  word from LethalLevelLoader, so `filter weather` looked for a tag called weather. DawnLib's filter now also takes `weather` (only
  moons with no weather) and `price` (only moons you can afford) with LethalLevelLoader's rules, on DawnLib's moons page;
  `filter none` / `filter reset` clears them. Checked in automated one-player game runs (off and on)
- New part **Fines window** (on by default; with CustomDeathPenalty): with its fines (and quota raise) set to 0, the game still
  showed the end-of-day penalty window after every death, saying "DUE: $0". It's skipped now when the day's penalty took nothing
  (no credits, no quota raise); whenever anything is taken it shows as before. Credits and quota are worked out exactly as before.
  Checked in automated one-player game runs (fines 0 and 10%, off and on)
- New small part **SCP-427-1** (on by default; HeavyItemSCPs 2.0.0): when SCP-427-1 throws a player it freezes them for 2 seconds,
  and killing it inside those 2 seconds cancelled the unfreeze, so the player couldn't move, look or use anything until revived.
  Killing or removing it now unfreezes that player (only a freeze it cut short). Checked in automated one-player game runs (off and on)
- New part **Terminal after a leaver** (on by default; a v81 game bug, no mod needed): a player who left (or whose game froze and
  dropped out) while at the terminal kept it busy for everyone until the lobby was hosted again, because the game never frees a
  leaver's terminal. Every game now frees it (and its light) when that player leaves, as when someone steps off it; the same for any
  other seat or trigger the leaver was locked into. Checked in automated two-copy LAN runs (off and on, 2026-12-06)
- New part **Join and leave handlers** (on by default, any mod): Netcode calls every mod's join (and leave) handler as one chain,
  so the first that throws skips the rest, the game's own included. With Mystery Button 1.2.2, a button gone before anyone joined kept a
  dead join handler; after the host re-hosted, joiners got a black screen and no body. Each handler now runs on its own, the game's
  first; a handler whose object was destroyed is taken off (one error line naming its mod), other errors are still logged with the
  mod's name. Checked in automated two-copy LAN runs with Mystery Button (off and on, 2026-12-06)
- New part **Older moons' dropship** (on by default, any moon): moons made before the Company Cruiser update (Outpost 31, Crest)
  have an item dropship without the ropes v81's dropship code reads every frame, so they threw a `NullReferenceException` every
  frame (lag; over 20,000 in one landing) and items bought there were never delivered. Their dropship gets a hidden stand-in rope.
  Checked in automated one-player game runs on Outpost 31 and Crest (off and on)

## 0.1.11

- New small parts, one per mod, each on by default (found in the friends-pack test, 2026-12-05; none is a v81 break):
  **Brutal Company Minus** (no "Failed to destroy network objects" at take-off without a Warzone), **Rats** and **Rolling Giant**
  (no errors when the game is closed), **Emergency Dice** (its reset of dice effects runs fully when leaving a game, no error),
  **Huntdown** (rewards are always items the game has: Emergency Dice's dice are found under their own names). Checked in an
  automated one-player game run only
- New small part **Brutal Company Minus names**: its Bad Dice, Cleaners and Moving Turrets events (and its No turrets event) find
  Emergency Dice Updated's dice and Moonswept's Cleaning Drone and Moving Turret under their current names, instead of blank items
  and enemies ("GetItem(...) failed"). On by default. Checked in an automated one-player game run only
- Loads after Brutal Company Minus, Rats, Rolling Giant and Emergency Dice when they're installed (soft dependencies), so those
  parts find them

## 0.1.10

- **Keybinds:** Sell Bodies' keys are left alone (its GameBoy's Load Cartridge stays on E: it only acts while the GameBoy is held, like a
  held item's own E). Before, the part moved it off E, since E is the game's interact key (found in the friends-pack test, 2026-12-05)

## 0.1.9

- New **Deadline** part, for deadline mods together (her answers): ExtraDaysToDeadline steps aside when Configurable Quota or
  ProgressiveDeadline is installed (its own check meant to, but never did); with Configurable Quota and ProgressiveDeadline both,
  the longer deadline wins, at the start of a run and at each new quota, and the days counter matches the time left; with Extend
  Deadline and ExtraDaysToDeadline both, Extend Deadline's `extend deadline` is off and ExtraDaysToDeadline's `buyday` stays
  (cheaper, better known). One setting, on by default. Checked in an automated one-player game run only

## 0.1.8

- New **Keybinds** part: when two mods (or a mod and the game) use the same key, the newer mod's key moves to a free key near S
  that the left hand can reach (C, 3, 4, 5, `, then the nearest others). The game's keys and the core mods' keys never move:
  ReservedItemSlotCore (Left Alt, Right Alt), ReservedFlashlightSlot (F), ReservedWalkieSlot (X), Lategame Upgrades (its night
  vision moves from Left Alt to C; its Left Shift counter stays). Keys the player set are never touched; mouse buttons are only
  reported. It reads InputUtils keys and key settings in other mods' configs, and remembers its picks, so a mod added later is the
  one that moves. Settings: `Enabled`, `Core mods`, `Mods left alone`. Checked in automated one-player game runs only

## 0.1.7

- New small fixes, one part each: **Symbiosis** (on v81 a hoarding bug that died holding an item kept it, with an error; common with FairAI's turrets and mines; a bug using an extension ladder threw errors too), **Lethal Radiation** (its entrance text hid the game's "[Near activity detected!]" warning, and the radiation text showed at only some entrances or flickered; checked alongside Facility Meltdown), **Fairer Fire Exits** (an error when the game was closed while hosting)
- **Lethal Radiation with Facility Meltdown:** when both set the apparatus' value (Lethal Radiation's override is off by default), the higher value wins; before, Lethal Radiation's always did
- Each has an on/off setting (on by default) and does nothing without its mod. Automated one-player game runs only

## 0.1.6

- New **Surfaced clownfish** part: a clownfish's effects (speed, jump, reach, input locks, its death boost) are taken back exactly when the fish is destroyed or the round ends, instead of staying for good
- New **Moon page** part (fixed 2026-12-05: it turned itself off when Brutal Company Minus bound its settings late): with Brutal Company Minus' terminal text on, one line at the top of the moons page says what its `(xA, xB)` numbers mean (her ask)
- New **Enemies off the navmesh** part: any enemy on any moon that ends up off the walkable area while walking is put back on the nearest walkable spot (within 10 m), instead of standing still and logging "Agent not on nav mesh" (her choice: all enemies, all moons)
- New **Outside spawn hold** part: dangerous outside monsters from any mod (they go after players and hurt them) can't arrive before the hour vanilla's own outside monsters first can (11:00; none in an eclipse, as in vanilla). Inside monsters are never touched. On by default; settings for the hour and two override lists (her words: "by default they don't / cant't spawn in until the vanilla time")
- New small fixes, one part each: **SCP-3199** (its AI never started), **SCP-966** (froze with an error when another monster hit it), **Observer** (atmosphere sound error), **SCP-4666** (every death threw an error with SnowyLib 1.28.0), **Lethal Casino** (main menu and roulette on v81; lethal_coder's Casino v81 Patch is no longer needed, and still fine with it)
- New **v81 call fixer** (in the preloader): Scary Coil Head, Stealthy Masks (DramaMask) and Anomalous Ducks load as a fixed copy with the game calls v81 changed swapped for v81's; their own files aren't touched. It also registers old-style network messages (RPCs) the way v81 reads them (Anomalous Ducks, DramaMask), and fixes DramaMask's Clay Surgeon patch, whose failure stopped the rest of DramaMask from loading (an error every frame, deaths that never finished)
- New **Death fines** part: with CustomDeathPenalty and Lategame Upgrades, CustomDeathPenalty's fine counts until Life Insurance is bought, then Life Insurance is applied on top of it, whichever way charges less. Before, Life Insurance did nothing when CustomDeathPenalty loaded first. Checked in a simulation and one automated one-player game run
- **Outside spawn hold**: the Giant Sapsucker and the Hoarding bug (where a moon lists it outside) are held too; Red Locust Bees, Spore Lizard and Tulip Snake still aren't
- Each new part has an on/off setting (on by default) and does nothing without its mod. Each was checked in automated one-player game runs (test-logs/2026-12-04-night-MHSmall and the 2026-12-05 runs; see Testing in the README), no two-player test yet

## 0.1.5

- New **Kill money** part, for MoneyForKills, which paid its bounty for every enemy the game removed, not only for kills:
  - Daytime enemies leaving at dusk (Manticoils, Tulip Snakes, bees) no longer pay; neither do enemies the game or another mod removes, nor enemies that can't die
  - A real death still pays, whatever caused it (players, traps, landmines, other monsters, the Earth Leviathan, falling into a kill pit), and each enemy pays only once
  - When the host's game pays for one of the few deaths only the host sees (an enemy eaten by the Earth Leviathan, for example), the host sends its credits to everyone, so all players have the same amount
- It acts only when MoneyForKills is installed, and has an on/off setting (on by default; everyone should have the same). Checked in a simulation only, not in the game yet

## 0.1.4

- New **Quota** part, for MoneyForKills (which keeps the quota until the deadline instead of starting a new one as soon as it's met):
  - ProgressiveDeadline no longer sets a new deadline every day the quota is already met, so the deadline comes again (it showed "1 day left to meet quota" day after day)
  - Lategame Upgrades gives the quota's Player Credits (and its item progression upgrade) once per quota, not again every such day
  - Emergency Dice's "Increased Rate" lasts the whole quota instead of ending the first day the quota is met
- It acts only when MoneyForKills and at least one of those mods are installed, and has an on/off setting (on by default). Checked in a simulation only, not in the game yet

## 0.1.3

- New **Tokucade Scrap** part: its Golden Cheese gets a scan node like the other Tokucade items, so it can be scanned and the game no longer logs "Scan node is missing for item!: goldencheese(Clone)" when one spawns
- New **CreepyBrackens** part: its creepy Bracken sound is loaded from the folder the mod is installed in (it looked in an old folder name, so it never played and logged "HTTP/1.1 404 Not Found")
- New **FasterItemDropship** part: when FasterItemDropship has no copy of the ship's terminal, it gets the one the dropship uses, instead of throwing an error every frame on a moon
- New **RouteRandomRedexed** part: its `route random` and `route randomfilterweather` pages get an empty text instead of none, so mods that read every terminal page can't throw on them. Players don't see any change; it turns itself off once RouteRandomRedexed fills them in itself
- Each new part has an on/off setting (on by default) and does nothing when its mod isn't installed

## 0.1.2

- New **startup** part: FastStartup no longer gives up skipping the splash screens in a big modpack ("Failed to remove splash screen: 15 seconds has passed since startup!"). It counted its 15 seconds from when the game started, so they had often run out before it even loaded; now they count from when the game has finished loading (its first scene; or 2 minutes after the mods have loaded, if that never comes). Its own settings aren't changed. This part comes with a small preloader file (BepInEx/patchers) that changes no game file
- New **MemeSoundboard** part (was our MemeSoundboard v81 Patch): the soundboard gets the terminal info page MemeSoundboard 1.1.2 left empty, which made DawnLib throw an error when the terminal starts
- New **MirrorDecor** part (was our MirrorDecor v81 Patch): MirrorDecor 1.3.3 no longer logs "Releasing render texture that is set as Camera.targetTexture!"
- If MemeSoundboard v81 Patch or MirrorDecor v81 Patch is still installed, that part stays off and the old patch keeps working; remove the old patch
- Each new part has an on/off setting (on by default) and does nothing when its mod isn't installed

## 0.1.1

- New **saving** part: quitting the game from a lobby no longer logs an error from ReservedItemSlotCore (its save hook ran after the game's network manager was gone; it's now skipped only then). No settings
- Nothing shows on screen any more: the terminal menu is the only part you see. Warnings (unsupported mods, settings a guest couldn't use, a part that turned off) go to the log and to the part's page in the `harmonize` menu. The kill enemies page now lists its warnings too
- The suits page opens only from `harmonize` (no `suits` command, so it can't take a word another mod uses)

## 0.1.0

First version: Firing & Team Wipe Patcher 0.1.2, Kill Enemies Harmonizer 0.1.0 and Tweaks Harmonizer 0.1.0 as one mod, plus a new suits part. **Nobody has played it yet:** it has only had automated two-copy runs on one PC (which checked the suits part). Please read the warning in the README first. GitHub only, not on Thunderstore.

- Three parts, each the code of one older harmonizer, with its own safety switch: if one part goes wrong, only that part turns off
- One terminal command, `harmonize`, with a page for each part. The old commands `firing` and `tweaks` still work
- The first time it runs, it copies your settings from the older harmonizers' settings files (they're kept as they were)
- If an older harmonizer is still installed, the matching part stays off and logs an error saying to remove the old mod
- **New: Suits part** (More Suits, TooManySuits): guests take the host's suit IDs by name, so everyone sees the same suits even with different suit packs or load order; the host can sort the rack (as loaded or by name, chosen packs first); shop suits stay buyable; two packs with a suit of the same name are reported
