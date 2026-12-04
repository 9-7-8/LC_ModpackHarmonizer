# Changelog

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
