# Smoke run with all our own mods (2026-12-03)

Every mod of ours that isn't a fork, in one throwaway test profile (MB-OurMods), with only their dependencies and LethalConfig:
Company R&D 0.5.5, Suit Tailor 0.3.1, LazyMoons 0.1.0, Crew Expendable 0.1.4, Pegasus in a Jar 0.1.2, Collider Fix 0.1.2,
Ship Painter 0.1.0 (release packages) and Modpack Harmonizer 0.1.0 (Release build of the current code). Dependencies:
LethalLib 1.2.0, LethalLevelLoader 1.7.13, Interactive Terminal API 1.3.3, InputUtils 0.7.14.

The Modpack Builder smoke test: main menu, new save, land on Experimentation, die (a team wipe), the ship takes off, alive again
in orbit. All steps OK, both runs.

- Every mod loaded and started.
- Run 1: Modpack Harmonizer's Firing part warned "Not supported: LethalLevelLoader". LethalLevelLoader 1.7.13 patches
  `GameNetworkManager.ResetSavedGameValues` (a postfix that clears its own save data, and a transpiler that saves each moon's mold
  under the moon's name instead of its number). Neither can change what's lost when fired, so it was added to the mods we've read.
- Run 2 (with that change, the log here): no warnings or errors from any of our mods. The only error is the game's own
  (`IngamePlayerSettings.waitToLoadSettings` at the main menu). Suit Tailor's suit gives the same Netcode warning
  ("NetworkVariable is written to...") the game's own Orange suit gives.
- Not checked: any mod's features beyond starting up, the terminal menu, two players.
