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
| [FastStartup](https://thunderstore.io/c/lethal-company/p/flerouwu/LC_FastStartup/) 1.1.2 | In a big modpack it gave up skipping the splash screens and logged an error | Waits until the game has really finished loading | Automated, ~125-mod pack |
| [MemeSoundboard](https://thunderstore.io/c/lethal-company/p/Flof/MemeSoundboard/) 1.1.2 | Empty terminal page; with DawnLib, an error every time the terminal starts | Gives the soundboard its info page | Automated |
| [MirrorDecor](https://thunderstore.io/c/lethal-company/p/quackandcheese/MirrorDecor/) 1.3.3 | "Releasing render texture" error, e.g. with MoreCompany cosmetics | Fixed | Automated |
| [ReservedItemSlotCore](https://thunderstore.io/c/lethal-company/p/FlipMods/ReservedItemSlotCore/) 2.0.55 | Error when you quit from a lobby (reported to its author) | Fixed | Automated |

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

**Small v81 fixes** (MemeSoundboard, MirrorDecor)
- No more terminal error with MemeSoundboard and DawnLib, and no more "Releasing render texture" error with MirrorDecor.

## How to use it
At the ship terminal, type **`harmonize`**. The host makes the choices; guests follow. If you used our older Firing & Team Wipe
Patcher, Kill Enemies Harmonizer or Tweaks Harmonizer, **remove them**: your settings are copied over the first time.

Needs [Interactive Terminal API](https://thunderstore.io/c/lethal-company/p/WhiteSpike/Interactive_Terminal_API/).
[LethalConfig](https://thunderstore.io/c/lethal-company/p/AinaVT/LethalConfig/) is optional.

**The full list of supported mods, exact versions, and how each was checked** is on [GitHub](https://github.com/9-7-8/LC_ModpackHarmonizer).

## Testing
**This hasn't been tested with more than one player** (only our automated two-copy runs on one PC, which checked the suits part). It's the code of
our three older harmonizers put together, plus the new suits part and the small fixes above (each checked in our automated one-player runs). Two of them passed our own automated single-player game checks; the tweaks part was only
checked against the mods' code. Back up your saves, make sure everyone has the same mods, and please
[report what happens](https://github.com/9-7-8/LC_ModpackHarmonizer/issues/new).

GPL-3.0.
