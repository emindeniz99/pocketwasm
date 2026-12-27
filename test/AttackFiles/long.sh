#!/usr/bin/env bash
# long.sh minutes|hours [SEED]: random programs beside a dictionary (Model.cs) and SQLite (Bank.cs), new ones each time. minutes: 3 minutes, for each repair and for test/check.sh. hours: 4 hours, for the night. TIME: another number of seconds. SEED: where it begins; without it the time chooses, and it is printed.
# A failure prints its seed and the command that plays only that one. The first one of each kind is enough: the others go on. Ends with 1 when one was wrong.
# LOG=FILE: each piece of half a minute puts its result into FILE when it is done. The same call goes on behind the last one, with its seconds counted, also after the machine stopped. KINDS="khar restarts": only these.
set -euo pipefail
case "${1:-}" in minutes) time="${TIME:-180}" ;; hours) time="${TIME:-14400}" ;; *) sed -n '2,4s/^# //p' "$0"; exit 2 ;; esac
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; seed="${2:-$(($(date +%s) % 1000000 * 1000))}"; [[ "$seed" =~ ^[0-9]+$ ]] || { echo "SEED is a number" >&2; exit 2; }
out="$(ONLY=build "$here/run.sh")"; app=(dotnet "$out/program/files.dll" "$core/plugins/files/files.wasm"); p="$out/programs"; until=$(($(date +%s) + time)); declare -A wrong all; bad=0
log="${LOG:-$out/log.txt}"; [ -s "$log" ] || { mkdir -p "$(dirname "$log")"; echo "seed $seed $(sha256sum < "$core/plugins/files/files.wasm" | cut -c1-16)" > "$log"; }
[ "$(cut -d' ' -f3 <<< "$(head -1 "$log")")" = "$(sha256sum < "$core/plugins/files/files.wasm" | cut -c1-16)" ] || { echo "$log is of another files.wasm" >&2; exit 2; }
seed="$(head -1 "$log" | cut -d' ' -f2)"; spent="$(awk '/^piece/ { t += $6 } END { print t + 0 }' "$log")"; until=$((until - spent))
echo "from seed $seed, for $time seconds, $spent of them done"
kinds=(khar khelr khlaro kheort khafelrt khafelstor flor khat ft s n); [ -f "$p/bank.wasm" ] && kinds+=(bank restarts) || echo "NOT TRIED: SQLite, which needs wasi-sdk"
[ -z "${KINDS:-}" ] || read -ra kinds <<< "$KINDS"
for one in "${kinds[@]}"; do wrong[$one]=$(awk -v k="$one" '/^piece/ && $2 == k { w += $5 } END { print w + 0 }' "$log"); all[$one]=$(awk -v k="$one" '/^piece/ && $2 == k { n += $4 } END { print n + 0 }' "$log"); [ "${wrong[$one]}" = 0 ] || bad=1; done
# Each kind in its turn, some seconds of it, on four threads. Short parts, so that all kinds have been there when the time ends.
rounds=100; [ "$1" = minutes ] || rounds=1000
for ((at = seed; $(date +%s) < until; at += rounds)); do
  for one in "${kinds[@]}"; do
    [ "$(date +%s)" -lt "$until" ] || break
    ! grep -q "^piece $one $at " "$log" || continue; began=$(date +%s)
    case $one in
      bank|restarts) n=$((rounds / 4)); said="$("${app[@]}" bank "$p/bank.wasm" "$p/wasi.wasm" "$at" $n $([ $one = bank ] || echo restarts))"; w="$(awk '/ends, [0-9]+ wrong/ { n += $4 } END { print n + 0 }' <<< "$said")"; ends=4 ;;
      *) n=$rounds; said="$("${app[@]}" fuzz $one "$at" $n)"; w="$(sed -nE 's/^.* rounds, ([0-9]+) wrong.*/\1/p' <<< "$said" | tail -1)"; ends=1 ;;
    esac
    # No number is no answer: the program itself ended.
    [ -n "$w" ] && grep -q " wrong" <<< "$said" || { echo "WRONG $one $at: no end: $(tail -3 <<< "$said")"; exit 1; }
    echo "piece $one $at $((n * ends)) $w $(($(date +%s) - began))" >> "$log"; [ "$w" = 0 ] || printf '%s\n' "$said" | cut -c1-600 >> "$log"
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
