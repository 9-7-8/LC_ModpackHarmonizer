# Smoke run, Modpack Harmonizer alone (2026-12-03)

The Release build of the current code (after "nothing on screen but the terminal menu"), with only Interactive Terminal API (and
InputUtils) and LethalConfig, in a throwaway test profile. The Modpack Builder smoke test: main menu, new save, land on
Experimentation, die (a team wipe), the ship takes off, alive again in orbit. All steps OK.

- All four parts started: Firing on, Kills on (none of its mods installed, does nothing), Tweaks on (0 overlaps), Suits off (no More Suits).
- Every setting registered with LethalConfig.
- No errors or warnings from Modpack Harmonizer. The log's only error is the game's own (`IngamePlayerSettings.waitToLoadSettings`
  at the main menu); the warnings are the game's own too.
- Not checked: the terminal menu, any partner mod, two players.
