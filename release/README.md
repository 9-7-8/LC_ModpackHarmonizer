# Modpack Harmonizer

**Big Lethal Company modpack, mods fighting each other?** Modpack Harmonizer makes the mods in a pack work together where
they get in each other's way, and fixes older mods that broke on v81: scrap lost after a team wipe that a mod should have
saved, kill rewards paid twice or dropped under the map, friends in the wrong suits, two mods on one key, error spam and lag.

**It does nothing on its own.** It adds no items, monsters, rewards or rules. Each part only acts when the mods it is for are
installed. If you want what another mod does, you still need that mod.

> **This hasn't been tested with more than one player.** No part has had a planned test by hand. The checks are automated
> runs, and many of the newer fixes were only checked against the other mod's code. Back up your saves
> (`%USERPROFILE%\AppData\LocalLow\ZeekerssRBLX\Lethal Company`) and please
> [report what happens](https://github.com/9-7-8/LC_ModpackHarmonizer/issues/new).

## What you get
Ninety-nine small parts. Install it and play: the defaults are picked for the mods you have.

**Mods that overlap**
- **Team wipes and getting fired.** With several "keep scrap" mods, you choose what happens at the ship terminal (all scrap
  saved, about half, the normal game) and only the mod that does that acts. SelfSortingStorage's Smart Cupboard keeps what
  your choice keeps.
- **Killing enemies.** With Enhanced Monsters, drops from MobDrops, EnemyLoot and Huntdown land where the enemy died. Corpse removers wait for
  SellBodies' body and DeathAnimations' animation. The host picks what a kill gives and which kills pay. EnemyLoot and
  GetLootForKills don't both drop for the same enemy. Explosive items name the player who set them off, so Extermination Crew
  and Hitmarker credit that player.
- **Tweak and fix mods** (GeneralImprovements, NicheTweaks, ButteryFixes, ScienceBird Tweaks, LethalHUD and more). 42 things two
  or more of them can do are set once, and only one mod does each. Pick one shotgun mod, one late-join mod, and whether to use
  ScanFix. Known clashes it can't fix are named in the log.
- **Suits** (More Suits, TooManySuits). Guests match the host's suit IDs by name, so everyone sees the same suits. The host
  chooses the rack's order.
- **Keybinds.** A key two mods share moves to a free key near S. The game's keys, the core mods' keys and keys you set yourself
  stay.
- **Quota, deadline and fines.** Deadline mods agree on one deadline (Configurable Quota, ProgressiveDeadline,
  ExtraDaysToDeadline, Extend Deadline). ProgressiveDeadline keeps Lategame Upgrades' Sigurd Access bonus.
  CustomDeathPenalty's fine works with Lategame Upgrades' Life Insurance, and no "DUE: $0" window shows when nothing is taken.
  MoneyForKills pays only for real deaths, once per enemy, and its kept quota works with the other quota mods.

**The terminal and moons**
- `filter weather` and `filter price` work with DawnLib installed. Moon filter words (FREE, PAID) don't catch longer typed
  words like "freeze". `route gordion` goes to Gordion.
- A route the host's game refuses says why. Brutal Company Minus' numbers on the moons page get a line saying what they mean.
- With a modded interior installed, the same interior doesn't come twice in a row when the moon has another.
- Moons made before the Company Cruiser update (Outpost 31, Crest) get deliveries, with no error every frame.
- AutoFlyToCompany doesn't switch the moon under a landing that is already loading.

**Joining, leaving and hosting again**
- One mod's broken join or leave handler can't stop the others (a joiner with a black screen who can't move).
- A player who leaves while at the terminal doesn't keep it busy for everyone. The Company desk finishes a sale when a player
  leaves right after the pay.
- A player joining a landed ship on a modded moon (LateLanding) gets in, sees the same deadline days as the host, and gets no
  error from Lategame Upgrades' Quantum Disruptor or from a suit change.
- "Loaded into fog with no ship" and "error while joining" from trap copies LethalLevelLoader deletes are fixed.
- Lethal Hands and SnowyLib's night vision keep working after hosting again without a restart. PjonkGoose's network
  helper is registered for guests. Guests see the real value of GetLootForKills' loot.

**Items, slots and the ship**
- ShipInventoryUpdated's chute removes the right slot, says when it is blocked and by what, and doesn't lose items it can't
  find again.
- Every weapon fits ReservedWeaponSlot's weapon slot. Boombox Controller's pick-up tip knows the v81 belt slot. Monitor Label
  Continued's tool icon doesn't break item switching. Quick Drop can't freeze the game.
- A bad slot request, or an item whose drop code throws, doesn't break everyone's game: the item is still grabbed or dropped.
- Tokucade Scrap's Golden Cheese can be scanned. SCP-3166's lasagnas have a value. LethalPosters and CustomPosters work
  together (without the fix the ship never landed).

**Monsters and traps**
- Snare Fleas can be hit wherever their body is drawn. LethalHands' punch reaches Tulip Snakes.
- Monsters set off Surfaced's sea mines when HazardControl makes them set off landmines.
- Fixes for one monster mod each: SCP-3199, SCP-966, SCP-4666, SCP-427-1, SCP-682, SCP-939, SCP-999, SCP-1507, Observer, Soul
  Devourer, men_stalker, Symbiosis, Surfaced's clownfish, Rats, Rolling Giant, LethalPlaytime and SnowyLib monsters.
- Enemies left off the nav mesh are put back on it.
- Optional, off by default: no dangerous monster outside before vanilla's hour.

**Sound, light and start-up**
- No modded sound plays louder than the game's loudest of its kind. It only ever turns sounds down. ItemSCPs' SCP-498 alarm
  clock is silent.
- No more error every frame from a full light-cookie atlas, a decal with no material, or a text with no font.
- FastStartup's splash skip is blocked, because it could freeze the game at start. Mirage starts on a slow game start, and when its helper
  DLLs were loaded early.
- Smaller fixes for Lethal Casino, Lethal Radiation, Fairer Fire Exits, Brutal Company Minus, Emergency Dice, Huntdown,
  MemeSoundboard, MirrorDecor, CreepyBrackens, FasterItemDropship, RouteRandomRedexed, SolidLib, Coroner, Fair AI, EnemyLoot,
  ItemSCPs' SCP-207, SpectateEnemies, NiceChat and ReservedItemSlotCore.

**Older mods on v81.** Scary Coil Head, Stealthy Masks (DramaMask), Anomalous Ducks, Gnomes, PjonkGoose, Rats, Shiba Bat Inu,
LethalPlaytime and SmilingCritters call game code v81 changed. A fixed copy of each is made on your PC and loaded in its
place. You still install the mods themselves; nothing of theirs is in this mod.

<details><summary>Mods with a fix of their own, and who made them</summary>

[Anomalous Ducks](https://thunderstore.io/c/lethal-company/p/Sconeys/AnomalousDucks/) (Sconeys); [Brutal Company Minus](https://thunderstore.io/c/lethal-company/p/DrinkableWater/Brutal_Company_Minus/) (DrinkableWater); [Coroner](https://thunderstore.io/c/lethal-company/p/EliteMasterEric/Coroner/) (EliteMasterEric); [EnemyLoot](https://thunderstore.io/c/lethal-company/p/N4ghtwolf/EnemyLoot/) (N4ghtwolf); [Fair AI](https://thunderstore.io/c/lethal-company/p/TheFluff/FairAI/) (TheFluff); [ItemSCPs](https://thunderstore.io/c/lethal-company/p/ProjectSCP/ItemSCPs/) (ProjectSCP); [Quick Drop](https://thunderstore.io/c/lethal-company/p/Nases/Quick_Drop/) (Nases); [ReservedWeaponSlot](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedWeaponSlot/) (FlipMods); [CreepyBrackens](https://thunderstore.io/c/lethal-company/p/J_Mods/CreepyBrackens/) (J_Mods); [Crest](https://thunderstore.io/c/lethal-company/p/Guodan/Crest/) (Guodan); [Emergency Dice Updated](https://thunderstore.io/c/lethal-company/p/slayer6409/Emergency_Dice_Updated/) (slayer6409); [Fairer Fire Exits](https://thunderstore.io/c/lethal-company/p/MikuOreo/Fairer_Fire_Exits/) (MikuOreo); [Boombox Controller](https://thunderstore.io/c/lethal-company/p/KoderTeh/Boombox_Controller/) (KoderTeh); [FasterItemDropship](https://thunderstore.io/c/lethal-company/p/FlipMods/FasterItemDropship/) (FlipMods); [FastStartup](https://thunderstore.io/c/lethal-company/p/flerouwu/LC_FastStartup/) (flerouwu); [GetLootForKills](https://thunderstore.io/c/lethal-company/p/TheFluff/GetLootForKills/) (TheFluff); [Gnomes](https://thunderstore.io/c/lethal-company/p/Sconeys/Gnomes/) (Sconeys); [HeavyItemSCPs](https://thunderstore.io/c/lethal-company/p/ProjectSCP/HeavyItemSCPs/) (ProjectSCP); [Huntdown](https://thunderstore.io/c/lethal-company/p/doggosuki/Huntdown/) (doggosuki); [Lethal Casino](https://thunderstore.io/c/lethal-company/p/mrgrm7/LethalCasino/) (mrgrm7); [LethalPlaytime](https://thunderstore.io/c/lethal-company/p/Nuclear_Fox/LethalPlaytime/) (Nuclear_Fox); [LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/) (IAmBatby); [LethalLevelLoader](https://thunderstore.io/c/lethal-company/p/IAmBatby/LethalLevelLoader/) with [LateLanding](https://thunderstore.io/c/lethal-company/p/Tweenz/LateLanding/) (and [DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/)) (IAmBatby (Tweenz, TeamXiaolan)); [LethalHands](https://thunderstore.io/c/lethal-company/p/SlapItNow/LethalHands/) (SlapItNow); [Lethal Radiation](https://thunderstore.io/c/lethal-company/p/gamehog44/LethalRadiation/) (gamehog44); [MemeSoundboard](https://thunderstore.io/c/lethal-company/p/Flof/MemeSoundboard/) (Flof); [MirrorDecor](https://thunderstore.io/c/lethal-company/p/quackandcheese/MirrorDecor/) (quackandcheese); [Mystery Button](https://thunderstore.io/c/lethal-company/p/Tubbbe/Mystery_Button/) (Tubbbe); [Observer](https://thunderstore.io/c/lethal-company/p/Reiko88/Observer/) (Reiko88); [Outpost 31](https://thunderstore.io/c/lethal-company/p/LethalMatt/Outpost_31/) (LethalMatt); [PjonkGoose](https://thunderstore.io/c/lethal-company/p/XuXiaolan/PjonkGoose/) (XuXiaolan); [ProgressiveDeadline](https://thunderstore.io/c/lethal-company/p/LethalOrg/ProgressiveDeadline/) with [Lategame Upgrades](https://thunderstore.io/c/lethal-company/p/malco/Lategame_Upgrades/) (LethalOrg, malco); [Rats](https://thunderstore.io/c/lethal-company/p/Snowlance/Rats/) (Snowlance); [ReservedItemSlotCore](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedItemSlotCore/) (FlipMods); [Rolling Giant](https://thunderstore.io/c/lethal-company/p/SoftDiamond/RollingGiant/) (SoftDiamond); [RouteRandomRedexed](https://thunderstore.io/c/lethal-company/p/Index154/RouteRandomRedexed/) (Index154); [Scary Coil Head](https://thunderstore.io/c/lethal-company/p/Goobius/Scary_Coil_Head/) (Goobius); [SCP-3199](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP3199/) (ProjectSCP); [SCP-939](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP939/) (ProjectSCP); [SCP-4666](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP4666/) (ProjectSCP); [SCP-1507](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP1507/) (ProjectSCP); [SCP-682](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP682/) (ProjectSCP); [SCP-966](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP966/) (ProjectSCP); [SCP-999](https://thunderstore.io/c/lethal-company/p/ProjectSCP/SCP999/) with [SnowyLib](https://thunderstore.io/c/lethal-company/p/Snowlance/SnowyLib/) (ProjectSCP, Snowlance); [ShipInventoryUpdated](https://thunderstore.io/c/lethal-company/p/LethalCompanyModding/ShipInventoryUpdated/) (LethalCompanyModding); [Shiba Bat Inu](https://thunderstore.io/c/lethal-company/p/ReavsStuff/ShibaBatInu/) (ReavsStuff); [SmilingCritters](https://thunderstore.io/c/lethal-company/p/Nuclear_Fox/SmilingCritters/) (Nuclear_Fox); [SolidLib](https://thunderstore.io/c/lethal-company/p/SolidStone/SolidLib/) (SolidStone); [Soul Devourer Enemy](https://thunderstore.io/c/lethal-company/p/bcs4313/Soul_Devourer_Enemy/) (bcs4313); [Stealthy Masks (DramaMask)](https://thunderstore.io/c/lethal-company/p/necrowing/DramaMask/) (necrowing); [Surfaced](https://thunderstore.io/c/lethal-company/p/SurfacedTeam/Surfaced/) (SurfacedTeam); [Symbiosis](https://thunderstore.io/c/lethal-company/p/NiceHairs/Symbiosis/) (NiceHairs); [Tokucade Scrap](https://thunderstore.io/c/lethal-company/p/Caigan/Tokucade_Scrap/) (Caigan).

Every mod each part supports, with exact versions and how each was checked, is in [DEVELOPERS.md](https://github.com/9-7-8/LC_ModpackHarmonizer/blob/master/DEVELOPERS.md).

</details>

## What it needs
- Lethal Company v81 and [BepInEx 5](https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/).
- [Interactive Terminal API](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Interactive_Terminal_API/) (tested with 1.3.3).
- Optional: [LethalConfig](https://thunderstore.io/c/lethal-company/p/AinaVT/LethalConfig/), for the settings in game.
- **Everyone in the lobby should have it,** with the same version of it and of their other mods. The host makes the choices and
  guests follow.
- If Firing & Team Wipe Patcher, Kill Enemies Harmonizer, Tweaks Harmonizer or our MemeSoundboard or MirrorDecor v81 Patch is
  still installed, remove it. This mod does what they did, and the matching part stays off until you do. Your settings from the
  three harmonizers are copied the first time it runs.

## Install
Import this zip in your mod manager (r2modman, Gale: "Import local mod"). Newer versions are on
[GitHub Releases](https://github.com/9-7-8/LC_ModpackHarmonizer/releases); it is not on Thunderstore. By hand: unzip it into your profile so that both `BepInEx/plugins/ModpackHarmonizer` and
`BepInEx/patchers/ModpackHarmonizer` are there.

## Settings
- At the ship's terminal, type **`harmonize`**. It lists every part, says why a part is off, and opens the menus for the
  choices. `firing` and `tweaks` open those two menus directly.
- Everything is also in `BepInEx/config/nine78.modpackharmonizer.cfg`, and in LethalConfig if you have it.
- Each part has its own `Enabled` setting (on by default) in a section with the part's name, so any fix can be turned off
  alone. A part that can't start turns only itself off and says why in the log and on its `harmonize` page.
- The few with more to choose:
  - **Outside spawn hold**: `Allow outside monsters before the hour` is "Let my mods decide" by default. Set it to "No" to hold
    dangerous monsters until `Hold until hour` (11).
  - **Loudness cap**: `Ceiling (dB)` (0, down to -6) makes modded sounds quieter still.
  - **Suits**: `MatchHostSuitIds` (on), `Order` (`LoadOrder` or `Name`) and `PackOrder` (packs to hang first).
  - **Firing and team wipes**: who may change things at the terminal (`Access`: host only by default), with an optional PIN.
  - **Startup**: `BlockSplashSkip` (on).

## Known limits
- Not tested by hand with two players. Many of the newer parts are marked "code only": written against the other mod's code and
  not yet run in the game.
- MoneyForKills support (the Quota and Kill money parts) is deprecated: it gets no more fixes or tests.
- [Voodoo Enemy](https://thunderstore.io/c/lethal-company/p/Cantan/VoodooEnemy/) (Cantan) and
  [Vile Vending Machine](https://thunderstore.io/c/lethal-company/p/MeatBallDemon/VileVendingMachine/) (MeatBallDemon) are not
  fixed for v81 here.
- Enhanced Monsters and SellBodies can't be used together: Enhanced Monsters tells BepInEx it is incompatible with SellBodies.
- The fixes are made for the mod versions listed in [DEVELOPERS.md](https://github.com/9-7-8/LC_ModpackHarmonizer/blob/master/DEVELOPERS.md). With another version, a part that doesn't
  find what it expects turns itself off.

## Testing
Automated runs only: one-player game runs, runs with two copies of the game on one PC, simulations, and tests against the
real mods' DLLs. It has not yet had a planned test with a second player by hand. What each part's check was is in
[DEVELOPERS.md](https://github.com/9-7-8/LC_ModpackHarmonizer/blob/master/DEVELOPERS.md#testing).

**We'd love to see our mods in YouTube videos.** If you use one, please
[open an issue](https://github.com/9-7-8/LC_ModpackHarmonizer/issues/new) with the link, so we can watch it.

## Licence
GPL-3.0. The source code is [on GitHub](https://github.com/9-7-8/LC_ModpackHarmonizer). It contains nothing from the game or other
mods, and it isn't connected to the game's developer or the makers of the mods listed here.

Developers: how each part works, every method it patches, building and the test records are in [DEVELOPERS.md](https://github.com/9-7-8/LC_ModpackHarmonizer/blob/master/DEVELOPERS.md).
