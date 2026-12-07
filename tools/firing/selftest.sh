#!/bin/sh
# Runs the Firing part's game test (ported from Firing & Team Wipe Patcher on 2026-12-03): starts Lethal Company through Steam with a test profile, waits for the mod to write its results and
# quit, then prints them. Make the profile with make_test_profile.py first.
# Usage: sh tools/firing/selftest.sh alone|control|each|noinsurance|connect|menu-wipe|menu-fired|menu-split|guest|extras|terminal|errors|broken|more|one|two|owned [strict] [defaults]
#   alone: only this mod and what it needs. It has to match the normal game
#   control: every mod, with our patches off. It shows what they do by themselves
#   each: every mod, with each one put in charge in turn
#   connect: every mod, with only LCNoPropsLost and Safe Solo Scrap put in charge, before and after insurance is bought
#   menu-wipe and menu-fired: every mod, picking each choice for that event as someone at the terminal would
#   menu-split: every mod, with scrap and gear chosen separately when fired
#   guest: what a guest does with the host's settings, without a second player
#   extras: Company R&D's and Lategame Upgrades' settings for being fired
#   terminal: the real ship terminal, who can make changes, and the PIN
#   errors: a mod we don't know, and an error in our own code (build tools/bad_mod first)
#   broken: our own startup fails partway through
#   more: FTWP-More, with Lethal Company Enhancer, ConfigurableWipe and DontLoseAllScrap too
#   one, two: FTWP-One and FTWP-Two, with only a few mods
#   owned: FTWP-One, losing furniture, suits and ship upgrades separately
#   noinsurance: without Scrap Insurance, with only LCNoPropsLost and Safe Solo Scrap put in charge
#   strict: only use what's marked as tested in the roster, as in normal play
#   defaults: don't start with the settings in test_configs
# It never runs while the game is open, or with less than 5.5 GB of memory free. The whole save folder is copied first
# (save_guard.py). Once the game has closed, the player's own files are put back if they changed.
case "$1" in alone|control|each|noinsurance|connect|menu-wipe|menu-fired|menu-split|guest|extras|terminal|errors|broken|more|one|two|owned) ;; *) echo "Use alone, control, each, noinsurance, connect, menu-wipe, menu-fired, menu-split, guest, extras, terminal, errors, broken, more, one, two or owned."; exit 2;; esac
DEFAULTS=0; STRICT=0
for o in "$2" "$3"; do case "$o" in "") ;; strict) STRICT=1;; defaults) DEFAULTS=1;; *) echo "The only options are strict and defaults."; exit 2;; esac; done
PROFILE="FTWP-All"; [ "$1" = "alone" ] && PROFILE="FTWP-Alone"; [ "$1" = "noinsurance" ] && PROFILE="FTWP-NoInsurance"; [ "$1" = "more" ] && PROFILE="FTWP-More"; { [ "$1" = "one" ] || [ "$1" = "owned" ]; } && PROFILE="FTWP-One"; [ "$1" = "two" ] && PROFILE="FTWP-Two"
REPO="$(cd "$(dirname "$0")/../.." && pwd)"
TOOLS="$REPO/tools/firing"
BASE="$(cygpath -u "$APPDATA")/Thunderstore Mod Manager/DataFolder/LethalCompany/profiles/$PROFILE"
RESULTS="$BASE/BepInEx/FiringTeamWipe-selftest.txt"
STEAM="/c/Program Files (x86)/Steam/steam.exe"
# the game test is only in Debug builds (release builds have no test code)
DLL="$REPO/src/ModpackHarmonizer/bin/Debug/netstandard2.1/ModpackHarmonizer.dll"
OUT="$REPO/results/$(date +%Y-%m-%d--%H-%M-%S)-$1"
# tasklist's first line is blank when the game IS open, so search all of it
running() { tasklist //FI "IMAGENAME eq Lethal Company.exe" //NH | grep -qi "lethal company"; }

if running; then echo "Lethal Company is already open: not starting."; exit 2; fi
[ -d "$BASE/BepInEx/core" ] || { echo "No profile called $PROFILE."; exit 2; }
dotnet build -c Debug "$(cygpath -w "$REPO/src/ModpackHarmonizer")" -v q -nologo || { echo "The Debug build failed: not starting."; exit 2; }
[ -f "$DLL" ] || { echo "No Debug build."; exit 2; }
FREE=$(powershell -NoProfile -Command "[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1024)" | tr -d '\r')
echo "Memory free: $FREE MB"
[ "$FREE" -ge 5500 ] || { echo "Not enough memory free: not starting."; exit 3; }

mkdir -p "$OUT" "$BASE/BepInEx/plugins/ModpackHarmonizer" || exit 2
python -I "$TOOLS/save_guard.py" selftest > "$OUT/save-guard-selftest.txt" || { echo "The save guard's own tests failed: not starting."; exit 4; }
python -I "$TOOLS/save_guard.py" before "$(cygpath -w "$OUT/saves-before")" || { echo "Couldn't copy the saves: not starting."; exit 4; }
cp "$DLL" "$BASE/BepInEx/plugins/ModpackHarmonizer/" && cmp -s "$DLL" "$BASE/BepInEx/plugins/ModpackHarmonizer/ModpackHarmonizer.dll" || exit 2
[ "$1" = "alone" ] && export MB_NO_CORE=1   # alone = only this mod and what it needs, on purpose
# Blame Finder in every mod test, "alone" too (her rule, 2026-12-05); it only reads the log. Skipped with MB_NO_BLAME=1
BLAME="$REPO/../blame-finder/tools/add-to-profile.sh"
if [ -f "$BLAME" ]; then sh "$BLAME" "$BASE"; else echo "WARNING: $BLAME not found, so this run is without Blame Finder"; fi
rm -f "$BASE/BepInEx/BlameFinder-report.txt"
# Core essentials in every mod test (her rule, 2026-12-05): adds whatever the profile is missing; MB_NO_CORE=1 skips (bare control runs only)
CORE="$REPO/../modpack-builder/tools/smoketest/core.py"
if [ -f "$CORE" ]; then python -I "$CORE" ensure "$PROFILE" || { echo "Core essentials missing: not starting."; exit 2; }; else echo "WARNING: $CORE not found, so the Core essentials were not checked"; fi
rm -f "$RESULTS" "$BASE/BepInEx/LogOutput.log"
rm -rf "$BASE/BepInEx/plugins/FTWPBadMod"
if [ "$1" = "errors" ]; then
  BAD="$TOOLS/bad_mod/bin/Release/netstandard2.1/FTWPBadMod.dll"
  [ -f "$BAD" ] && mkdir "$BASE/BepInEx/plugins/FTWPBadMod" && cp "$BAD" "$BASE/BepInEx/plugins/FTWPBadMod/" || { echo "Build tools/firing/bad_mod first."; exit 2; }
fi
# every run starts with default settings, as if the profile were new. Only ever in a test profile
case "$PROFILE" in FTWP-*) ;; *) echo "$PROFILE isn't a test profile."; exit 2;; esac
rm -rf "$BASE/BepInEx/config" && mkdir "$BASE/BepInEx/config" || exit 2
# these let mods that break each other finish loading (the reasons are in each file). A run without them needs "defaults"
if [ "$DEFAULTS" = "0" ] && [ -d "$BASE/BepInEx/plugins/ScienceBird-ScienceBird_Tweaks" ]; then
  cp "$TOOLS"/test_configs/*.cfg "$BASE/BepInEx/config/" || exit 2
fi

FLAGS="--ftwp-selftest"; [ "$1" = "control" ] && FLAGS="$FLAGS --ftwp-control"; [ "$1" = "alone" ] && FLAGS="$FLAGS --ftwp-alone"; [ "$1" = "noinsurance" ] && FLAGS="$FLAGS --ftwp-transpilers"; [ "$1" = "connect" ] && FLAGS="$FLAGS --ftwp-connect"
case "$1" in menu-*|guest|extras|terminal|errors|broken|more|one|two|owned) FLAGS="$FLAGS --ftwp-$1";; esac
[ "$STRICT" = "1" ] && FLAGS="$FLAGS --ftwp-strict"
echo "Starting Lethal Company ($PROFILE, $1)..."
# from outside this folder: Steam can stay open, and Windows can't rename the folder it was started from
cd / || exit 2
"$STEAM" -applaunch 1966720 --doorstop-enabled true --doorstop-target-assembly "$(cygpath -w "$BASE/BepInEx/core/BepInEx.Preloader.dll")" $FLAGS >/dev/null 2>&1 </dev/null &

i=0; while [ $i -lt 90 ] && ! running; do sleep 2; i=$((i+1)); done
if ! running; then
  echo "The game didn't start. It could still open late, so the saves haven't been put back. Check that it's closed, then run:"
  echo "  python -I tools/firing/save_guard.py after \"$OUT/saves-before\""
  exit 1
fi
# the mod stops itself after 25 minutes, so give it up to 30 before saying it's stuck
i=0; while [ $i -lt 900 ] && running; do sleep 2; i=$((i+1)); done
cp "$BASE/BepInEx/LogOutput.log" "$OUT/" 2>/dev/null
cp "$(cygpath -u "$LOCALAPPDATA")/../LocalLow/ZeekerssRBLX/Lethal Company/Player.log" "$OUT/" 2>/dev/null   # has Unity's own errors
cp "$RESULTS" "$OUT/" 2>/dev/null
cp "$BASE/BepInEx/BlameFinder-report.txt" "$OUT/" 2>/dev/null   # read it with the log
if running; then
  # never close it by name: it might not be the test's game
  echo "FAILED: the game is still open, so the saves haven't been put back. Once it's closed, run:"
  echo "  python -I tools/firing/save_guard.py after \"$OUT/saves-before\""
  exit 1
fi
sleep 3
python -I "$TOOLS/save_guard.py" after "$(cygpath -w "$OUT/saves-before")" | tee "$OUT/saves-after.txt"
grep -q "^all .* match the snapshot" "$OUT/saves-after.txt" || { echo "FAILED: the saves don't match. Don't run anything else until that's fixed."; exit 5; }
[ -f "$RESULTS" ] || { echo "No results. See $OUT/LogOutput.log"; exit 1; }
cat "$RESULTS"
head -1 "$RESULTS" | grep -q "^ALL PASSED"
