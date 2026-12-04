#!/bin/sh
# Runs every Firing game test in a row, with the options the 0.1.0 release of Firing & Team Wipe Patcher used (strict where it
# was strict), and stops at the first one whose saves don't match (selftest.sh exit 5) or whose game wouldn't close.
# Summary: results/run-all-<time>.txt. Usage: sh tools/firing/run_all.sh [first test to start from]
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SUM="$REPO/results/run-all-$(date +%Y-%m-%d--%H-%M-%S).txt"; mkdir -p "$REPO/results"
LIST="control: each: noinsurance: connect: menu-wipe:strict menu-fired:strict menu-split:strict owned:strict one:strict two:strict more:strict extras:strict guest:strict terminal:strict errors:strict broken:strict"
started=0; [ -z "$1" ] && started=1
for t in $LIST; do
  name="${t%%:*}"; opt="${t#*:}"
  [ "$started" = 0 ] && [ "$name" = "$1" ] && started=1
  [ "$started" = 0 ] && continue
  echo "== $name $opt ($(date +%H:%M))" | tee -a "$SUM"
  sh "$HERE/selftest.sh" "$name" $opt > "$REPO/results/last-run.txt" 2>&1; code=$?
  grep -E "^(ALL PASSED|[0-9]+ FAILED|FAILED|No results|all .* match)" "$REPO/results/last-run.txt" | head -3 | tee -a "$SUM"
  grep -E "^(FAIL|fail) " "$REPO/results/last-run.txt" | head -10 | tee -a "$SUM"
  echo "exit $code" | tee -a "$SUM"
  case "$code" in 5) echo "STOPPED: the saves don't match" | tee -a "$SUM"; exit 5;; esac
  if tasklist //FI "IMAGENAME eq Lethal Company.exe" //NH | grep -qi "lethal company"; then echo "STOPPED: the game is still open" | tee -a "$SUM"; exit 1; fi
  sleep 10
done
echo "DONE" | tee -a "$SUM"
