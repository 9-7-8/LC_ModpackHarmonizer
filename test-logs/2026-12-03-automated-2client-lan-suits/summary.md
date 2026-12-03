# Modpack Harmonizer: automated two-client LAN check, 2026-12-03

**This is an automated check, not human play.** Two copies of Lethal Company ran on one PC, connected over LAN
(127.0.0.1), each driven by the Modpack Builder smoke-test plugin (`tools/smoketest` in LC_ModpackBuilder; test profiles only,
never part of a release). It catches basic multiplayer errors before a real two-player session; it doesn't replace one.

## Setup
- Game: Lethal Company v81 (the game's internal version number: 81), BepInEx 5.4.23.5, LAN mode, no Steam
- Two profile copies (host and client), so each has its own config and log. Mods in the profile:
- 9_7_8-Modpack_Harmonizer 0.1.0
- Rune580-LethalCompany_InputUtils 0.7.14
- Verity-TooManySuits 2.0.4
- WhiteSpike-Interactive_Terminal_API 1.3.3
- x753-More_Suits 1.5.4
- Plus `ModpackBuilderSmokeTest` (the driver, test profiles only).

## What was checked
- Host: hosts a LAN lobby, waits for the client, lands, moves to the nearest scrap item, picks it up, carries it to the ship, drops it, pulls the lever.
- Client: joins 127.0.0.1:7777, follows along, dies on the moon (spectates), is alive again in orbit, leaves.
- Both record the same facts at the same moments (moon, map seed, players, scrap count and value on the moon, scrap in the ship,
  items, enemies, credits, mod objects where counted) and every error and exception their game logged.

## Result: PASS
- Host: DONE, 0 exceptions, 1 errors
- Client: DONE, 1 exceptions, 1 errors
- Host and client facts that differ: 0

### Host steps
```
14.1 s  OK   reached the main menu (LAN mode)
   14.1 s  OK   Steam is off (LAN mode)
   33.4 s  OK   hosting a LAN lobby on 127.0.0.1, in the ship
   61.7 s  OK   the client joined (players connected: 2)
  110.3 s  OK   landed on 41 Experimentation (interior built: True)
  150.3 s  OK   found a scrap item to collect: Metal sheet
  155.3 s  OK   picked up Metal sheet
  162.4 s  OK   dropped Metal sheet in the ship (in ship: True)
  222.2 s  OK   pulled the lever: ship took off, back in orbit
  237.2 s  OK   both players alive in orbit (host's view)
  239.2 s  OK   the client left
```

### Client steps
```
15.1 s  OK   reached the main menu (LAN mode)
   15.1 s  OK   Steam is off (LAN mode)
   35.1 s  OK   joined the host at 127.0.0.1:7777 (attempts: 1)
   35.1 s  OK   in the ship as player #1
   85.5 s  OK   saw the ship land on 41 Experimentation
  143.6 s  OK   client died on the moon
  148.6 s  OK   host still alive while the client spectates
  197.0 s  OK   ship took off, back in orbit
  212.0 s  OK   client alive again in orbit
```

### Host vs client
```
info      before_leaving.credits: host 60 | client 60
info      before_leaving.enemies: host 1 | client 1
SAME      before_leaving.item_names: host Apparatus x1, Body x1, clipboard x1, Clown horn x1, Flask x1, Key x4, Large axle x2, Metal sheet x4, Sticky note x1, V-type engine x2 | client Apparatus x1, Body x1, clipboard x1, Clown horn x1, Flask x1, Key x4, Large axle x2, Metal sheet x4, Sticky note x1, V-type engine x2
SAME      before_leaving.items_total: host 18 | client 18
SAME      before_leaving.moon: host 41 Experimentation | client 41 Experimentation
SAME      before_leaving.players: host 2 | client 2
SAME      before_leaving.scrap_in_ship: host 1 | client 1
SAME      before_leaving.scrap_on_moon: host 11 | client 11
SAME      before_leaving.scrap_on_moon_value: host 430 | client 430
SAME      before_leaving.seed: host 68869818 | client 68869818
info      client_dead.spectating: host - | client host
info      collect.held_by_host: host True | client -
info      collect.in_ship: host True | client -
info      collect.item: host Metal sheet | client -
info      collect.scrap_in_ship_seen_by_client: host - | client Metal sheet
info      collect.value: host 19 | client -
info      game_version: host 81 | client 81
info      landed.credits: host 60 | client 60
info      landed.enemies: host 1 | client 1
SAME      landed.item_names: host Apparatus x1, clipboard x1, Clown horn x1, Flask x1, Key x4, Large axle x2, Metal sheet x4, Sticky note x1, V-type engine x2 | client Apparatus x1, clipboard x1, Clown horn x1, Flask x1, Key x4, Large axle x2, Metal sheet x4, Sticky note x1, V-type engine x2
SAME      landed.items_total: host 17 | client 17
SAME      landed.moon: host 41 Experimentation | client 41 Experimentation
SAME      landed.players: host 2 | client 2
SAME      landed.scrap_in_ship: host 0 | client 0
SAME      landed.scrap_on_moon: host 11 | client 11
SAME      landed.scrap_on_moon_value: host 444 | client 444
SAME      landed.seed: host 68869818 | client 68869818
info      orbit.unspawned_nested_network_objects: host  | client -
info      orbit_end.credits: host 60 | client 60
info      orbit_end.enemies: host 0 | client 0
SAME      orbit_end.item_names: host clipboard x1, Metal sheet x1, Sticky note x1 | client clipboard x1, Metal sheet x1, Sticky note x1
SAME      orbit_end.items_total: host 3 | client 3
SAME      orbit_end.moon: host 41 Experimentation | client 41 Experimentation
SAME      orbit_end.players: host 2 | client 2
SAME      orbit_end.scrap_in_ship: host 1 | client 1
SAME      orbit_end.scrap_on_moon: host 0 | client 0
SAME      orbit_end.scrap_on_moon_value: host 0 | client 0
SAME      orbit_end.seed: host 68869818 | client 68869818
info      orbit_start.credits: host 60 | client 60
info      orbit_start.enemies: host 0 | client 0
SAME      orbit_start.item_names: host clipboard x1, Sticky note x1 | client clipboard x1, Sticky note x1
SAME      orbit_start.items_total: host 2 | client 2
SAME      orbit_start.moon: host 41 Experimentation | client 41 Experimentation
SAME      orbit_start.players: host 2 | client 2
SAME      orbit_start.scrap_in_ship: host 0 | client 0
SAME      orbit_start.scrap_on_moon: host 0 | client 0
SAME      orbit_start.scrap_on_moon_value: host 0 | client 0
SAME      orbit_start.seed: host 92981998 | client 92981998
```

## Exceptions and errors
Host:
- 1x Error (first during 'ship leaving'): `[Netcode-Server Sender=1] [Invalid Destroy][RagdollGrabbableObject(Clone)][NetworkObjectId:108] Destroy a spawned NetworkObject on a non-host client is not valid. Call Destroy or Despawn on the server`

Client:
- 1x Exception (first during 'main menu'): `NullReferenceException: Object reference not set to an instance of an object`
- 1x Error (first during 'ship leaving'): `[Netcode] [Invalid Destroy][RagdollGrabbableObject(Clone)][NetworkObjectId:108] Destroy a spawned NetworkObject on a non-host client is not valid. Call Destroy or Despawn on the server/host instead.`
## Notes
Suits part self-test (`--mh-suits-test`, Debug build). Host: 5 of 5. Guest (with an extra suit pack only it has, loaded first): 4 of 4, and the host's IDs were matched (14 suits, 13 moved, 1 extra left off). Both sides list the same suit name at every rack ID. Files: `host-suits.txt`, `client-suits.txt`. The guest-only pack is `AAA-ClientOnly` (one suit), added to the guest's copy only.

## Files
- `host-LogOutput.log`, `client-LogOutput.log`: BepInEx logs. `host-mb-smoke.txt`, `client-mb-smoke.txt`: the driver's steps, facts and errors.
- Logs are scrubbed: the user folder is `%USERPROFILE%`, players are "Host" and "Client".

