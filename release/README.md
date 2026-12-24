# Modpack Harmonizer

**Big modpack, mods fighting each other?** Scrap that should be saved after a team wipe vanishes anyway. Enemy drops fall
under the map. Corpse removers delete the body before SellBodies can spawn it. Your flashlight key turns the light on and
straight off again because two mods both handle it. Modpack Harmonizer makes these mods **work together** instead.

**Install it and play.** There's nothing to set up: it picks sensible settings for the mods you have, and nothing pops up on
screen. If you want more control, type `harmonize` at the ship terminal.

**It does nothing on its own.** It adds no items, rewards or tweaks. It only steps in between the mods you already have.

## Mods it makes work on v81
Each fix only gives the mod back what it was meant to do, and can be turned off on its own (LethalConfig or the settings file).

| Mod | What was broken | What it does now | Checked |
|---|---|---|---|
| [Anomalous Ducks](https://thunderstore.io/c/lethal-company/p/Sconeys/AnomalousDucks/) 1.1.5 | Its gnomes and ducks couldn't run their AI (old game calls), and the duck's network messages threw errors | A fixed copy loads (v81 call fixer) | Loads in one game run; latest fix not run yet |
| [Brutal Company Minus](https://thunderstore.io/c/lethal-company/p/DrinkableWater/Brutal_Company_Minus/) 0.13.22 | "Failed to destroy network objects" at every take-off without a Warzone (not a v81 break) | No error; Warzone works as before | Automated one-player run: 4 errors before, 0 after |
| [Brutal Company Minus](https://thunderstore.io/c/lethal-company/p/DrinkableWater/Brutal_Company_Minus/) 0.13.22 with Emergency Dice Updated and Moonswept | Its Bad Dice, Cleaners and Moving Turrets events (and No turrets) looked for those mods' dice and monsters by old names and got blanks (not a v81 break) | Finds them under their current names | Automated one-player run: all five names found, 0 errors |
| [Boombox Controller](https://thunderstore.io/c/lethal-company/p/KoderTeh/Boombox_Controller/) 1.2.7 | An error every frame while you held the item on your v81 belt slot and looked at an item; its pick-up tip stopped updating | Its slot check knows the belt slot | Tested against the real mod (18 checks); no such errors in any play log since 0.1.14 |
| [CreepyBrackens](https://thunderstore.io/c/lethal-company/p/J_Mods/CreepyBrackens/) 1.0.0 | Its creepy Bracken sound never played ("404 Not Found": it looked in an old folder name) | Plays it from the folder it's installed in | Automated |
| [Crest](https://thunderstore.io/c/lethal-company/p/Guodan/Crest/) 1.1.2 and [Outpost 31](https://thunderstore.io/c/lethal-company/p/LethalMatt/Outpost_31/) 2.0.0 (and any moon made before the Company Cruiser update) | An error every frame on the moon (lag; over 20,000 in one landing) and bought items never delivered there | No error, deliveries arrive (a hidden stand-in for the dropship ropes the moon doesn't have) | Automated one-player game runs on both moons, off and on (thousands of errors and no delivery off; none and delivered on) |
| [Emergency Dice Updated](https://thunderstore.io/c/lethal-company/p/slayer6409/Emergency_Dice_Updated/) 1.14.2 | Leaving a game, its reset of dice effects failed half-way with an error (not a v81 break) | The reset runs fully | Automated one-player run: 1 error before, 0 after |
| [Fairer Fire Exits](https://thunderstore.io/c/lethal-company/p/MikuOreo/Fairer_Fire_Exits/) 2.0.2 | Closing the game while hosting logged an error (not a v81 break) | No error | Automated one-player run: closed while hosting, 0 errors |
| [EnemyLoot](https://thunderstore.io/c/lethal-company/p/N4ghtwolf/EnemyLoot/) 0.3.4 with GetLootForKills | A killed enemy dropped both mods' loot (not a v81 break) | EnemyLoot drops only for enemies without their own GetLootForKills drop | One automated game run |
| [FasterItemDropship](https://thunderstore.io/c/lethal-company/p/FlipMods/FasterItemDropship/) 1.3.1 | In some big packs, an error every frame on a moon and no faster dropship | Gives it the ship's terminal when it has lost it | Code only |
| [FastStartup](https://thunderstore.io/c/lethal-company/p/flerouwu/LC_FastStartup/) 1.1.2 | In a big modpack it gave up skipping the splash screens and logged an error | Waits until the game has really finished loading | Automated, ~125-mod pack |
| [ItemSCPs](https://thunderstore.io/c/lethal-company/p/ProjectSCP/ItemSCPs/) 0.1.5 | SCP-498, the alarm clock, rings louder than any vanilla sound and nothing in its settings silences it (not a v81 break) | Its alarm is silent; still scrap, still snoozable | Automated two-copy LAN runs (2026-12-07), on and off |
| [GetLootForKills](https://thunderstore.io/c/lethal-company/p/TheFluff/GetLootForKills/) 1.2.5 | Guests saw the loot a killed enemy drops as $0 (only the host's game got its value; not a v81 break) | The host sends each loot item's value to the guests | Automated two-copy LAN runs: $77 on, $0 off |
| [Gnomes](https://thunderstore.io/c/lethal-company/p/Sconeys/Gnomes/) 2.1.21 | Its gnomes couldn't run their AI (old game calls) | A fixed copy loads (v81 call fixer) | Gnome spawned and ran in one automated game run |
| [HeavyItemSCPs](https://thunderstore.io/c/lethal-company/p/ProjectSCP/HeavyItemSCPs/) 2.0.0 | Killing SCP-427-1 right after it threw you left you frozen (no moving, looking or using anything) until you were revived (not a v81 break) | Killing it unfreezes you | Automated one-player game runs, off and on (frozen off, unfrozen on) |
| [Huntdown](https://thunderstore.io/c/lethal-company/p/doggosuki/Huntdown/) 1.6.5 | A hunt's reward could be an Emergency Dice die it couldn't find by name: an error, and the reward came late or never (not a v81 break) | Rewards are always items the game has | Automated one-player run: the Sacrificer die found, reward spawned, 0 errors |
| [Lethal Casino](https://thunderstore.io/c/lethal-company/p/mrgrm7/LethalCasino/) 1.1.3 | An error at the main menu, and betting at the roulette threw an error | Both work; **no Casino v81 Patch needed** (fine to keep it too) | Main menu and a roulette bet checked in one-player game runs |
| Lethal Company itself (v81, not a mod) | With many modded lights, "No more space in the 2D Cookie Texture Atlas" every frame and some lights drawn wrong | The farthest lights draw plain light, the nearest keep their pattern; all come back when the ship leaves (the atlas isn't made bigger) | Automated runs: errors stopped within a second on, every second off |
| Lethal Company itself (v81, not a mod) | An interior with a decal that has no material (Liminal Pools has two) made the game throw an error in its decal drawing over and over, and skip part of the frame | That decal simply draws nothing, as it would anyway; works for any interior, moon or item with one | Automated runs with Liminal Pools: thousands of errors off, none on |
| Lethal Company itself (v81, not a mod) | A player who left (or whose game froze) while at the terminal kept it busy for everyone until the lobby was hosted again | Every game frees the terminal when that player leaves | Automated two-copy LAN runs (2026-12-06): on, the other player could use it; off, it stayed busy |
| Lethal Company itself (v81, not a mod) | The Snare Flea's hitbox was a small box round its head, half under the floor, that didn't follow it onto the ceiling or a face: most hits on its body missed | Every flea also gets a hitbox along its whole body that follows it; it only takes hits, so grabbing is unchanged. With LethalHands a punch also reaches one a shovel would | Code only, not run in the game yet |
| Lethal Company itself (v81, not a mod) | A player who left or crashed right after the Company paid for the desk left it stuck: hand out, no pay shown, nothing more could be sold | The host finishes the sale once everyone still there has answered (or after 10 seconds); nothing is paid twice | Code only |
| [LethalPlaytime](https://thunderstore.io/c/lethal-company/p/Nuclear_Fox/LethalPlaytime/) 1.3.6 with [SmilingCritters](https://thunderstore.io/c/lethal-company/p/Nuclear_Fox/SmilingCritters/) 2.1.2 | **Made before v81:** the monsters' AI errors every moment, and grabs, jumpscares, animations, Boxy Boo's music box and Huggy's roar never reach other players; Miss Delight's door check errors on some doors and her light flicker drops frames | Fixed copies load (both still come from Thunderstore; nothing of theirs is in this mod); the door check skips doors it can't use; the flicker runs at most once a second | Checked offline only, not run in the game yet |
| [LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/) 1.7.13 | With some interiors and moons (Tomb, LiminalPools, Liminal House, the FNAF moon) and Mirage, you loaded into fog with no ship, every time (trap copies it deleted stayed on the network list; not a v81 break). A player who had restarted their game could also get "error while joining" | Gives the deleted copies an empty stand-in on that list, the same for everyone | Automated one-player run of a 277-mod pack: no ship without it, every step passed with it |
| [LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/) 1.7.13 with modded interiors | The same interior could come twice (or more) in a row (not a v81 break) | The host leaves the last landing's interior out of the next pick when the moon has another one; everyone still gets the same interior | Checked in code only |
| [LethalHands](https://thunderstore.io/c/lethal-company/p/SlapItNow/LethalHands/) 23.0.2 | Punches almost never reached a Tulip Snake (its hitbox is tiny and on the ground; not a v81 break) | A punch hits a Tulip Snake wherever a shovel swing would | Automated LAN runs (2026-12-06): one punch killed a snake only a shovel reached; off, it missed |
| [Lethal Radiation](https://thunderstore.io/c/lethal-company/p/gamehog44/LethalRadiation/) 1.2.2 | Its text at the entrance hid the game's "[Near activity detected!]" warning, and "[Radiation detected!]" flickered once the apparatus was out (not a v81 break) | The warning shows again; the radiation text is steady. With Facility Meltdown, the higher apparatus value wins | Automated one-player run with Facility Meltdown: steady text at both entrances, warning shows, 0 errors |
| [MemeSoundboard](https://thunderstore.io/c/lethal-company/p/Flof/MemeSoundboard/) 1.1.2 | Empty terminal page; with DawnLib, an error every time the terminal starts | Gives the soundboard its info page | Automated |
| [MirrorDecor](https://thunderstore.io/c/lethal-company/p/quackandcheese/MirrorDecor/) 1.3.3 | "Releasing render texture" error, e.g. with MoreCompany cosmetics | Fixed | Automated |
| [Mystery Button](https://thunderstore.io/c/lethal-company/p/Tubbbe/Mystery_Button/) 1.2.2 (and any mod with a broken join or leave handler) | After the host quit to menu and hosted again, a joining player got a black screen and couldn't move: a button gone from an earlier moon kept a dead join handler that threw, and the game's own handler after it never ran (not a v81 break) | Every handler runs on its own, the game's first; dead ones are taken off and named in the log | Automated two-copy LAN runs (2026-12-06): on, the joiner got their player after the re-host; off, they never did |
| [Observer](https://thunderstore.io/c/lethal-company/p/Reiko88/Observer/) 2.1.0 | The atmosphere sound threw an error and was lost when another chaser played it | Every chaser plays it | Loads in one game run |
| [PjonkGoose](https://thunderstore.io/c/lethal-company/p/XuXiaolan/PjonkGoose/) 2.0.1 | The goose failed at spawn and at doors (a removed game field); guests couldn't create its network helper | A fixed copy loads (v81 call fixer); its network helper is registered | Goose spawned and ran in one automated game run |
| [Quick Drop](https://thunderstore.io/c/lethal-company/p/Nases/Quick_Drop/) 1.0.1 | Pressing drop could freeze the game for good (its next-item search ran for every player and never ended for one on the belt slot with empty slots); it also changed other players' slots on your game only (not a v81 break) | Its switch runs only for you, one pass at most, and is sent to everyone | Code only, not run in the game yet |
| [ReservedWeaponSlot](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedWeaponSlot/) 1.1.5 | Only the weapons on its own list of names went into the weapon slot, so scrap weapons (the Antique Sword) and researched ones (the Arc Rifle) didn't (not a v81 break) | Every weapon in the game (items that hit or shoot, and Company R&D's guns) goes into the weapon slot; two-handed items and grenades stay out | Code only, not run in the game yet |
| [Rats](https://thunderstore.io/c/lethal-company/p/Snowlance/Rats/) 1.4.2 | Rats couldn't drop what they carried after SnowyLib 1.30.0 changed a method | A fixed copy loads (v81 call fixer) | One automated run with SnowyLib 1.30.0: no errors from Rats |
| [Rats](https://thunderstore.io/c/lethal-company/p/Snowlance/Rats/) 1.4.2 | Errors when closing the game (not a v81 break) | No error | Automated one-player run: 2 errors before, 0 after |
| [ReservedItemSlotCore](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedItemSlotCore/) 2.0.55 | Error when you quit from a lobby (reported to its author) | Fixed | Automated |
| [Rolling Giant](https://thunderstore.io/c/lethal-company/p/SoftDiamond/RollingGiant/) 2.6.3 | "Error while disconnecting" when closing the game (not a v81 break) | No error | Automated one-player run: 1 error before, 0 after |
| [RouteRandomRedexed](https://thunderstore.io/c/lethal-company/p/Index154/RouteRandomRedexed/) 1.7.0 | Its `route random` pages have no text, which mods that read every terminal page can crash on | Gives them an empty text; you see no change, and it steps aside once the mod fixes it | Automated |
| [Scary Coil Head](https://thunderstore.io/c/lethal-company/p/Goobius/Scary_Coil_Head/) 1.0.1 | Its coil head couldn't run its "moves while watched" code | A fixed copy loads (v81 call fixer) | Loads in one game run; latest fix not run yet |
| [SCP-3199](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP3199/) 1.0.3 | Its monster never started (an undefined tag) | It starts | Loads in one game run |
| [SCP-939](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP939/) 1.0.4 | Hundreds of "CalculatePolygonPath can only be called on an active agent" errors on every player's game (not a v81 break) | A path request it can't make gets "no path" at once, without the error | Automated runs: 0 errors on, an error off |
| [SCP-4666](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP4666/) 1.2.0 | **Every player death threw an error** (with SnowyLib 1.28.0) | Fixed | Loads in one game run |
| [SCP-1507](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP1507/) 1.1.5 | When an Alpha told a big flock to charge or stop, every flamingo got the order once per flamingo on the map: thousands of network messages, over a hundred in one frame (not a v81 break) | Each flamingo gets it once, at the same moment. Flocks stay as big | Code only, not run in the game yet |
| [SCP-682](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP682/) 1.0.6 | SCP-682 kept getting stuck: the mod makes it 2.3 times bigger inside and 4 times outside, which made its nav mesh avoidance radius that big too, so doors and other monsters held it back in halls it fits through, and nothing noticed when it stood still (not a v81 break) | Its avoidance radius stays normal-sized; standing still with somewhere to go, it gets a new path, then small steps along it | Checked in code only |
| [SCP-939](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP939/) 1.0.4 | After walking to a noise it stood in a corner for good: it only moved on within 0.1 m of a random point near the noise that is often inside a wall (not a v81 break) | It moves on once it has got as near as it can | Checked in code only |
| [SCP-966](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP966/) 1.1.7 | Hit by another monster, it froze with an error every moment | Goes back to roaming | Loads in one game run |
| [SCP-999](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP999/) 2.4.0 with SnowyLib 1.29.0 | Once a monster with no eyes was on the map (the Ghost Girl, a worm, Locust Bees, Biodiversity's Prototax...), SCP-999 threw an error every moment and stopped thinking | It looks at that monster's body instead | Automated runs in a copy of a big pack: 2,243 errors off, none on |
| [ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) 2.0.10 | The chute removed the slot you had selected, not always the one the stored item was in (belt slot, extra slots); a friend's game crashed right after the host stored a belt item | The chute removes the slot the stored item is really in | Automated two-copy LAN runs (2026-12-07), on and off |
| [ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) 2.0.10 | With anything in its tray, the chute took nothing and showed no prompt at all, so it looked broken (not a v81 break) | It says "[Chute blocked: take out the ...]" naming what's in the way | Automated runs, one player and two-copy LAN |
| [ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) 2.0.10 | An item could be lost coming out of the chute ("no item could have been found for it") when its stored code no longer matched (a late-registered mod item, a body; not a v81 break) | The item is found by every way its code could have been made, and comes out | Code only |
| [NiceChat](https://thunderstore.io/c/lethal-company/p/taffyko/NiceChat/) 1.2.7 | Its chat scroll made the game redraw another mod's text with no font, and that threw an error from NiceChat (not a v81 break) | That text gets the game's default font; no error | Code only |
| [men_stalker](https://thunderstore.io/c/lethal-company/p/YaBoiDucki/men_stalker/) 3.1.2 | An error each time it started stalking a crouching or walking player (not a v81 break) | No error; it stalks the same way | Code only |
| [Shiba Bat Inu](https://thunderstore.io/c/lethal-company/p/ReavsStuff/ShibaBatInu/) 0.0.7 | Its sight check can't run on v81 and its network messages (its bat hits among them) never arrive | A fixed copy loads (v81 call fixer) | Checked offline only, not run in the game yet |
| [SpectateEnemies](https://thunderstore.io/c/lethal-company/p/AllToasters/SpectateEnemies/) 2.9.1 | An error when the spectate camera wasn't there for a frame (not a v81 break) | The zoom is skipped that frame | Code only |
| [Stealthy Masks (DramaMask)](https://thunderstore.io/c/lethal-company/p/necrowing/DramaMask/) 2.1.4 | Its mask hook and stealth meter broke; **an error every moment, and a death never finished** | A fixed copy loads (v81 call fixer) | Loads in one game run; latest fix not run yet |
| [Surfaced](https://thunderstore.io/c/lethal-company/p/SurfacedTeam/Surfaced/) 1.7.1 | **Clownfish speed/jump boosts could stay for good** | Taken back when the fish goes or the round ends | One-player automated game run (2026-12-05) |
| [Surfaced](https://thunderstore.io/c/lethal-company/p/SurfacedTeam/Surfaced/) 1.7.1 with [HazardControl](https://thunderstore.io/c/lethal-company/p/Sehelitar/HazardControl/) | Monsters walked over sea mines, while HazardControl makes landmines go off for them (not a v81 break) | Monsters set sea mines off too, while HazardControl's setting is on | Automated one-player game runs, off and on (no blast off, blast on) |
| [Symbiosis](https://thunderstore.io/c/lethal-company/p/NiceHairs/Symbiosis/) 1.0.8 | A hoarding bug that died holding an item kept it (nobody could take it), with an error each time; FairAI's turrets and mines make that common. Bugs using an extension ladder threw an error too | Dead bugs drop what they carried; ladders work as Symbiosis means | Automated one-player run with FairAI: drops, ladder and a turret kill, 0 errors |
| [Tokucade Scrap](https://thunderstore.io/c/lethal-company/p/Caigan/Tokucade_Scrap/) 1.7.0 | **Golden Cheese can't be scanned**, and an error each time one spawns | It gets a scan node like the other Tokucade toys: name and value | Automated |

Not tested by hand or with two players yet. If you used our MemeSoundboard v81 Patch or MirrorDecor v81 Patch, **remove them**:
this does the same.

## What it fixes
**Team wipes and getting fired** (scrap, gear, furniture, suits and upgrades you keep or lose)
- Several "keep scrap" mods installed? Choose **what happens** at the ship terminal ("all scrap is saved", "about half", "the
  normal game"), and only the mod that does that acts. The others stop conflicting.
- Fixes known clashes: LCNoPropsLost and SafeSoloScrap saving nothing next to Scrap Insurance, LethalWashing protecting gear
  Save Our Loot should lose, and PersistentPurchasesRewritten putting furniture outside the ship after being fired.
- Choose scrap and gear separately when fired (with KeepFurniture).

**Killing enemies** (drops, sellable bodies, corpse removers, death animations)
- MobDrops, EnemyLoot and Huntdown rewards no longer fall under the map with Enhanced Monsters.
- Body Remover and EverythingCanDie(Alternative) wait for SellBodies' body and DeathAnimations' animation.
- Too many rewards for one kill? The host picks what a kill gives, and whether kills by traps or other enemies pay.
- **Your grenade kill counted as "a trap"?** Easter eggs, Company R&D's Frag Grenade, JLL throwables, UsualScrap's fuel
  cylinder and Gold Scrap's bombs exploded without saying who set them off. Now their hits name that player, so Extermination
  Crew and Hitmarker credit you.

**Tweak and fix mods** (GeneralImprovements, NicheTweaks, ButteryFixes, ScienceBird Tweaks, LethalHUD and more)
- 42 things two or more of them can do, like hotkeys, inventory order, the dropship limit and the terminal `scan`. Set each **once**,
  and only one mod does it, so nothing happens twice.
- Pick one shotgun mod, one late-join mod, and whether to use ScanFix, when they can't run together.
- Warns in the log about pairs of mods that break each other.

**Suit packs** (More Suits, TooManySuits)
- **Friends in the wrong suits?** When players' suit packs or load order differ, More Suits gives the same suit different IDs, so
  you see each other in the wrong suits. Guests now line their suits up with the host's, by name.
- **Choose the rack's order:** as loaded or A to Z, with your favourite packs hung first. Shop suits stay buyable.
- Warns about two packs with a suit of the same name.

**Quitting the game** (ReservedItemSlotCore)
- No more error when you quit from a lobby with the reserved item slots installed.

**Starting the game** (FastStartup)
- **Big modpack, splash screens not skipped?** FastStartup now waits until the game has really finished loading, instead of
  giving up after 15 seconds while your mods are still loading.

**Quota and deadline** (MoneyForKills with ProgressiveDeadline, Lategame Upgrades or Emergency Dice)
- **"1 day left to meet quota" every single day?** MoneyForKills keeps your quota until the deadline, but ProgressiveDeadline set
  a new deadline every day you'd already met it, so the deadline never came. Now it waits for the real new quota.
- Lategame Upgrades gives the quota's Player Credits once per quota (not again every day), and Emergency Dice's "Increased Rate"
  lasts the whole quota, as it says.
- **Guests' "quota so far" lower than the host's?** MoneyForKills carries a met quota's extra into the next one, but only on the
  host's game. Since 0.1.20 the host sends its number to everyone when a new quota starts.
- **Stuck at the Company on the last day, sent back again and again?** With the quota met and less than a day left, leaving the
  Company now ends the deadline so the new quota starts, and a Company day never adds time (since 0.1.20).
- **Quota part off in 0.1.20?** A setting name BepInEx refuses stopped the whole part from starting; fixed in 0.1.21.
- **MoneyForKills support is deprecated:** the 0.1.20 additions were built but never tested in a game, and there will be no more
  fixes, releases or tests for it.

**Deadline mods together** (Configurable Quota, ProgressiveDeadline, ExtraDaysToDeadline, Extend Deadline)
- **Deadline jumping around, or "3 days left" with 4 left?** Only one deadline counts now: ExtraDaysToDeadline steps aside for
  the other deadline mods, and with Configurable Quota and ProgressiveDeadline the longer deadline wins.
- Two ways to buy extra days? Only ExtraDaysToDeadline's `buyday` stays (the cheaper one).

**Money for kills** (MoneyForKills)
- **Getting paid every evening for Manticoils you never touched?** MoneyForKills paid a bounty whenever the game removed an
  enemy, so daytime birds, Tulip Snakes and bees flying away at dusk paid more than real kills. Now only a **real death** pays,
  whatever killed it (you, a trap, a landmine, another monster), and each enemy pays **once**.
- Bounties for enemies the game removes on the host only (eaten by the Earth Leviathan, for example) now reach everyone's
  credits, not just the host's.

**Death fines** (CustomDeathPenalty with Lategame Upgrades)
- **Bought Life Insurance and still paid the full fine?** With CustomDeathPenalty loaded first, Life Insurance did nothing. Now
  CustomDeathPenalty's fine counts until you buy Life Insurance, and then Life Insurance always cuts it, whichever way saves you more.
- **Turned CustomDeathPenalty's fines off and still get a "DUE: $0" window after every death?** It's skipped now when nothing is
  taken (no credits, no quota raise). Whenever anything is taken, it shows as before.

**Moon filter** (LethalLevelLoader with DawnLib)
- **`filter weather` not working?** DawnLib's own `filter` command took the word and looked for a tag called weather. Now
  `filter weather` lists only the moons with no weather, and `filter price` only the moons you can afford, as LethalLevelLoader meant;
  `filter none` shows them all again.

**Interiors** (LethalLevelLoader with modded interiors)
- **The same interior twice in a row?** With a modded interior installed, the next landing never gets the last one's interior
  while the moon has another it can have (the others keep their own odds). A moon with only one interior still gets it.

**Monsters and traps** (Surfaced with HazardControl; LethalHands)
- **Monsters strolling over sea mines?** With HazardControl, landmines go off when a monster walks onto them, but Surfaced's
  sea mines didn't. Now they do too, whenever HazardControl's setting for landmines is on.
- **Can't punch a Tulip Snake?** LethalHands' punch reached it only right at your feet. Now a punch hits it wherever a shovel
  swing would, with LethalHands' own punch.
- **Snare Flea shrugging off your hits?** Its hitbox was a small box round its head, half under the floor, that stayed put while
  it hung on the ceiling or wrapped a head. Now it can be hit wherever its body is drawn, with a shovel, a punch or a gun.

**Smart Cupboard on a team wipe** (SelfSortingStorage)
- **Lost everything in the Smart Cupboard when the whole crew died, though your pack keeps scrap?** The cupboard forgot its
  stored scrap on every team wipe, whatever KeepScrap or a similar mod kept. Now it keeps the stored items your team wipe and
  firing choice keep, and only forgets the ones that are really lost.

**Ship chute and the belt slot** (ShipInventoryUpdated, Boombox Controller)
- **Game crashed when someone used the ship chute?** The chute removed the slot you had selected, not always the slot the stored
  item was in. Now it removes the right one, and a mod asking to remove an item from a slot that doesn't exist is skipped instead
  of breaking every player's game.
- **Someone's pick-up stayed on the floor on your screen, with an error?** Your game's copy of their inventory was full or
  shorter than theirs (out of step). Now the item goes into a slot your game has, and the log says why they were out of step.
- **Typed an item's name at the terminal and got the moons list?** LethalLevelLoader's moon filter words (FREE, PAID, ROCKY...) caught
  longer words that start with them ("freeze"). Now a longer word finds its own item; FREE and FILTER FREE still filter.
- **Errors while holding an item on your belt?** Boombox Controller's pick-up tip didn't know the v81 belt slot. Now it does.
- **Chute stopped taking items, with no prompt?** Something is sitting in its tray (the check area is bigger than the tray
  looks). Now the chute tells you: `[Chute blocked: take out the Soccer ball]`. Take it out and it works again.

**Posters** (LethalPosters with CustomPosters)
- **Ship stuck and never landing, with both poster mods?** CustomPosters puts up its own posters and removes the game's poster
  board; LethalPosters then failed every time a moon loaded, and on the host that stopped the landing. Now LethalPosters leaves
  the board alone while CustomPosters' posters are up.

**Loot and lights** (GetLootForKills; any moon)
- **Your friend sees $0 on monster loot?** GetLootForKills set the value of what a killed monster drops only on the host's
  game. Now every player sees the real value, on the scanner and in the ship.
- **Log full of "No more space in the 2D Cookie Texture Atlas"?** Moons with lots of lamps overflow the game's light-pattern
  space. Now the lamps farthest from you shine plain and the nearest keep their pattern; no error spam, no extra video memory.
- **Log full of `ArgumentNullException` in `DecalSystem` on some interiors?** A decal that comes with no material (Liminal Pools
  has two) made the game's decal drawing fail, again and again. Now such a decal just draws nothing; the log names it once.
- **SCP-999 frozen, log full of `NullReferenceException` in SnowyLib's `TargetClosestEnemy`?** SnowyLib looked for every
  monster's eyes, and many have none. Now a monster with no eyes is looked at by its body.
- **Log full of `NullReferenceException` in `SCP999AI.SetFeedTrigger`?** SCP-999 checked every frame whether the item in your
  hands was candy, and items made while the game runs (monster bodies, cosmetics as scrap, Company R&D gear) made it fail. Now
  such an item just isn't candy.
- **Loaded into fog with no ship?** Some interiors bring their own copies of the landmine, turret and spike trap; LethalLevelLoader
  deleted them but left them listed, and Mirage then failed as the save loaded. Now each deleted copy gets an empty stand-in on the list.
- **"Error while joining" for a friend who restarted their game?** Those deleted copies also changed the list the game compares when
  someone joins, but only after a game had been in a lobby once. Now the list is the same for everyone, restarted or not.
- **The Company desk stuck after a sale?** If a player left or crashed right after the Company paid, the desk waited for their game
  for ever: hand out, no pay shown, nothing more to sell. Now the host finishes the sale; nothing is paid twice.
- **SCP-939 filling the log with path errors?** Now a path it can't ask for gets "no path" quietly, as the game would answer anyway.

**Too loud** (any mod)
- **An alarm clock that never stops?** SCP-498 (ItemSCPs) rings two minutes after every snooze and gets louder for five minutes.
  Now it's silent; you can still sell it and snooze it.
- **Modded sounds louder than anything in the game?** Some mods' sounds are mastered far louder than vanilla's loudest. Now no
  modded sound plays louder than the game's loudest sound, even one a mod keeps turning up. It only ever turns sounds down;
  the game's own sounds, voice chat and the boombox are left alone. Want them quieter still? Lower `Ceiling (dB)` (down to -6).

**Keybinds** (every mod's keys)
- **Two mods on the same key?** Pressing F toggled your flashlight AND played a random emote; C opened the emote wheel AND
  blinked. Now a clashing key moves to a free key your left hand can reach, as close to S as possible (C, 3, 4, 5, ...).
- The game's keys and the core mods' keys never move: the flashlight stays on **F**, the walkie on X, hotbar swap on Left Alt.
  Keys you set yourself are never touched. The `harmonize` terminal page lists what moved.

**Small v81 fixes** (MemeSoundboard, MirrorDecor, Tokucade Scrap, CreepyBrackens, FasterItemDropship, RouteRandomRedexed)
- No more terminal error with MemeSoundboard and DawnLib, and no more "Releasing render texture" error with MirrorDecor.
- **Golden Cheese not showing up on your scanner?** Tokucade Scrap's cheese can be scanned now, with its value, like the rest.
- **CreepyBrackens silent?** Its creepy sound plays again: it was looking for itself in a folder that no longer exists.
- **FasterItemDropship spamming errors on every moon?** It gets back the terminal it lost, so the dropship is faster again.
- RouteRandomRedexed's `route random` pages no longer have empty text that other terminal mods can trip over.

## How to use it
At the ship terminal, type **`harmonize`**. The host makes the choices; guests follow. If you used our older Firing & Team Wipe
Patcher, Kill Enemies Harmonizer or Tweaks Harmonizer, **remove them**: your settings are copied over the first time.

Needs [Interactive Terminal API](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Interactive_Terminal_API/).
[LethalConfig](https://thunderstore.io/c/lethal-company/p/AinaVT/LethalConfig/) is optional.

**The full list of supported mods, exact versions, and how each was checked** is on [GitHub](https://github.com/9-7-8/LC_ModpackHarmonizer).

## Testing
**This hasn't been tested with more than one player** (only our automated two-copy runs on one PC, which checked the suits part and, in 0.1.12, the join and leave, terminal and
Tulip Snake fixes). It's the code of
our three older harmonizers put together, plus the new suits part and the small fixes above (each checked in our automated one-player runs). Two of them passed our own automated single-player game checks; the tweaks part was only
checked against the mods' code. Back up your saves, make sure everyone has the same mods, and please
[report what happens](https://github.com/9-7-8/LC_ModpackHarmonizer/issues/new).

The 0.1.4 quota fix and the 0.1.5 money-for-kills fix have only been checked in a simulation, not in the game yet.

<details><summary>Test runs for 0.1.26 (automated, one player)</summary>

| Run | Result |
|---|---|
| Extermination Crew 0.1.0 + EnemyLoot 0.3.4, no GetLootForKills, on Experimentation: four monsters killed | Each dropped Extermination Crew's scrap; EnemyLoot's own loot dropped too (Orange Orb, Spider Egg); no "Not supported" warning, no errors from our mods |

</details>

<details><summary>Test runs for 0.1.25 (automated, two game copies)</summary>

| Run | Result |
|---|---|
| Swimming Lessons 0.2.0 + Company R&D 0.8.0, LAN on March: join, land, client death, orbit | 0 differences between host and client, no errors from our mods |

</details>

<details><summary>Test runs for 0.1.27 (automated, one player)</summary>

| Run | Result |
|---|---|
| Copy of a ~350-mod pack (KeepScrap, SelfSortingStorage, ShipInventoryUpdated), team wipe on Experimentation, part not there | Floor scrap kept, ShipInventory kept, Smart Cupboard 1 stored scrap -> 0 |
| Same, part on | Floor scrap kept, ShipInventory kept, Smart Cupboard 1 -> 1 |

</details>

<details><summary>Test runs for 0.1.23 (automated, one player)</summary>

| Run | Result |
|---|---|
| Copy of a ~300-mod pack + SCP-999, SCP-999 spawned for 40 s, part off | 2,243 SnowyLib errors (an eye-less Prototax was on the map) |
| Same, part on | 0 SnowyLib or SCP-999 errors, two Prototax on the map |
| Swimming Lessons + Company R&D, each of the three SwimmingUnlockedBy choices, March in the rain | Every check passed: default = lessons sold; Company R&D = locked until the Float Vest is researched; Free = everyone swims |

</details>

<details><summary>Test runs for 0.1.22 (automated, one player)</summary>

| Run | Result |
|---|---|
| Liminal Pools forced, six landings, part off (two runs) | 11,795 and 5,677 decal errors; a forced empty result set threw every time |
| Same, part on (four runs) | 0 decal errors; every forced empty result set was caught; the log named the empty decals |

</details>

<details><summary>Test run for 0.1.21 (automated, one player)</summary>

| Run | Result |
|---|---|
| Smoke run with MoneyForKills: menu, new save, land, die, take off | All steps OK; the Quota part started (in 0.1.20 it never did); no config errors |

</details>

<details><summary>Test runs for 0.1.19 (automated, two copies of the game over LAN)</summary>

| Part | On | Off |
|---|---|---|
| LethalPosters with CustomPosters | Landed, no errors, CustomPosters' posters up | The ship never landed |
| ShipInventory chute | Stored items removed from their real slot (normal, belt; host and guest) | With the selected slot and held item disagreeing, another item was destroyed |
| Item slot guard | A bad slot request skipped, no error on either game | `IndexOutOfRangeException` |
| Boombox Controller belt slot | 0 errors holding a belt item | 60 errors in 60 frames |
| SCP-498 mute | Ringing but muted on both games | Ringing, not muted |

Full details: [the 0.1.19 test notes](https://github.com/9-7-8/LC_ModpackHarmonizer/blob/master/test-logs/2026-12-07-0119-TESTING.md).

</details>

<details><summary>Test runs for the 0.1.3 fixes (automated, one player)</summary>

| Run | Mods | Result |
|---|---|---|
| before (0.1.2) | Tokucade Scrap, CreepyBrackens, FasterItemDropship, RouteRandomRedexed | Golden Cheese error, CreepyBrackens 404, two empty route random pages flagged |
| after, first build | the same | CreepyBrackens and RouteRandomRedexed fixed; the cheese wasn't matched yet |
| full pack copy (0.1.3) | ~125 mods | Couldn't host a lobby in that pack copy (cause not found; the same parts hosted fine in the small runs); not counted |
| after (0.1.3) | the same four | **0 errors**; the cheese has its scan node; route random still picks a moon; dropship arrives in 10 s |

Full details: [Testing on GitHub](https://github.com/9-7-8/LC_ModpackHarmonizer#testing).

</details>

GPL-3.0.
