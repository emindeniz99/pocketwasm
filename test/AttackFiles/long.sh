#!/usr/bin/env bash
# long.sh minutes|hours [SEED]: random programs beside a dictionary (Model.cs) and SQLite (Bank.cs), new ones each time. minutes: 3 minutes, for each repair and for test/check.sh. hours: 4 hours, for the night. TIME: another number of seconds. SEED: where it begins; without it the time chooses, and it is printed.
# A failure prints its seed and the command that plays only that one. The first one of each kind is enough: the others go on. Ends with 1 when one was wrong. Faults that known.txt names are in it: before the repairs "khar", "kheor" and "restarts" go wrong now and then.
set -euo pipefail
case "${1:-}" in minutes) time="${TIME:-180}" ;; hours) time="${TIME:-14400}" ;; *) sed -n '2,3s/^# //p' "$0"; exit 2 ;; esac
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; seed="${2:-$(($(date +%s) % 1000000 * 1000))}"; [[ "$seed" =~ ^[0-9]+$ ]] || { echo "SEED is a number" >&2; exit 2; }
out="$(ONLY=build "$here/run.sh")"; app=(dotnet "$out/program/files.dll" "$core/plugins/files/files.wasm"); p="$out/programs"; until=$(($(date +%s) + time)); declare -A wrong all; bad=0
echo "from seed $seed, for $time seconds"
kinds=(khat khar kheor ft s n); [ -f "$p/bank.wasm" ] && kinds+=(bank restarts) || echo "NOT TRIED: SQLite, which needs wasi-sdk"
for one in "${kinds[@]}"; do wrong[$one]=0; all[$one]=0; done
# Each kind in its turn, some seconds of it, on four threads. Short parts, so that all kinds have been there when the time ends.
rounds=100; [ "$1" = minutes ] || rounds=1000
for ((at = seed; $(date +%s) < until; at += rounds)); do
  for one in "${kinds[@]}"; do
    [ "$(date +%s)" -lt "$until" ] || break
    case $one in
      bank|restarts) n=$((rounds / 4)); said="$("${app[@]}" bank "$p/bank.wasm" "$p/wasi.wasm" "$at" $n $([ $one = bank ] || echo restarts))"; w="$(awk '/ends, [0-9]+ wrong/ { n += $4 } END { print n + 0 }' <<< "$said")"; ends=4 ;;
      *) n=$rounds; said="$("${app[@]}" fuzz $one "$at" $n)"; w="$(sed -nE 's/^.* rounds, ([0-9]+) wrong.*/\1/p' <<< "$said" | tail -1)"; ends=1 ;;
    esac
    # No number is no answer: the program itself ended.
    [ -n "$w" ] && grep -q " wrong" <<< "$said" || { echo "WRONG $one $at: no end: $(tail -3 <<< "$said")"; exit 1; }
    all[$one]=$((all[$one] + n * ends))
    if [ "$w" != 0 ]; then
      bad=1
      if [ "${wrong[$one]}" = 0 ]; then
        first="$(grep -oE 'seed [0-9]+' <<< "$said" | head -1 | cut -d' ' -f2)"
        echo "WRONG $one, seed $first:"; grep -m1 "seed $first" <<< "$said" | cut -c1-400 | sed 's/^/     /'
        case $one in bank) echo "     BANK=\"$first 1\" test/AttackFiles/run.sh" ;; restarts) echo "     BANK=\"$first 1 restarts\" test/AttackFiles/run.sh" ;; *) echo "     FUZZ=\"$one $first 1\" test/AttackFiles/run.sh" ;; esac
      fi
      wrong[$one]=$((wrong[$one] + w))
    fi
  done
done
for one in "${kinds[@]}"; do echo "$one: ${all[$one]} rounds, ${wrong[$one]} wrong"; done
exit $bad
