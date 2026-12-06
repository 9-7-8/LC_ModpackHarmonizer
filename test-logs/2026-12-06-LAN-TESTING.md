# 2026-12-06: two-copy LAN runs of three unreleased parts

Automated runs: two copies of the game on one PC over LAN (host and client), not played by people. Debug build of master
(a381294). Every run had Blame Finder 0.2.0. Profile: Mystery Button 1.2.2, LethalHands 23.0.2, Buyable Shotgun (+ shells),
TerminalApi, Interactive Terminal API, Lategame Upgrades, Emergency Dice, DawnLib, LethalLib, TerminalConflictFix, the core
essentials and their dependencies (34 mods, taken from the friends pack). A local diagnostic plugin (not published) did the steps:

- **Host:** hosts, lands on Experimentation, spawns a Tulip Snake and finds a spot where LethalHands' own punch sweep misses it but a
  shovel's sweep reaches it (yaw 0, camera pitch 50, 0.6 m away), then calls LethalHands' `PunchThrow` once. Spawns a Mystery Button
  (not with `--mhc-nobutton`), leaves the moon (the button despawns), quits to the menu and hosts again. Lists the join handlers at
  each step.
- **Client:** joins the second lobby, checks it got a player and can move, opens the terminal and types `shotgun` and `buy shotgun`.
  The launcher then closes the client's game (by its process ID) while it is at the terminal: the leaver.
- **Host:** waits for the disconnect, reads the terminal's state and tries to use it, then types `help`.

| Folder | Parts | Tulip Snake after one punch | Client joins after the re-host | Terminal after the leaver |
|---|---|---|---|---|
| [LAN-on-button](2026-12-06-LAN-on-button) | on | **DEAD** ("The punch missed the Tulip Snake LethalHands' own reach couldn't get to; it hits it as a shovel would.") | **YES**: the dead Mystery Button handler was taken off at the re-host (one error line naming it); the client got player #1 and moved 0.40 m | **free**: "Player #1 left while using the terminal; freed it on this game"; trigger busy False, light off; the host opened it and `help` showed |
| [LAN-off-button](2026-12-06-LAN-off-button) | off | ALIVE | **NO**: handlers after the re-host were `MysteryButtonAI [DESTROYED]` then the game's; the dead one threw first, so `Client connected callback in gamenetworkmanager` never ran (0 times). The client connected at the network level but never got a player and gave up after 4 min | not reached (no client player) |
| [LAN-off-nobutton](2026-12-06-LAN-off-nobutton) | off | ALIVE | YES (no button, so no dead handler) | **BUSY**: trigger busy True, placeable in use True, light on; the host could not open it |

So each part fixed the problem it is for, and with the parts off the problem showed (the live-play bugs of 2026-12-05).

**Shotgun at the terminal as a client (queue 5de):** in the two runs where the client got a player (on-button, off-nobutton) it typed `shotgun` and `buy shotgun` and the terminal
answered in 0.01 s ("You could not afford these items! Your balance is $60. Total cost of these items is $700."). No freeze, with or
without the parts. The freeze in live play did not happen in this smaller profile; it needs the client's log from the full friends
pack.

Other error lines in these runs (none is a Harmonizer fault):
- LethalHands 23.0.2: `NullReferenceException` in `LethalHandsNetworker.OnNetworkSpawn` on the host once after it quit to the menu and
  hosted again (all three runs). Punching still worked in the first lobby; not checked in the second.
- Mystery Button 1.2.2: in on-button, the one error line from this part naming its dead handler (Blame Finder counts it for Mystery
  Button). In off-button, two `NullReferenceException`s on the host that Blame Finder blames on Mystery Button.
- Client: one Unity "Trying to add Caret ... graphic rebuild loop" line when the terminal opened (no mod in the stack).
