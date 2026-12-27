#!/usr/bin/env bash
# run.sh [DAYS]: so many player days in simulated worlds, 100000 without a number, on all cores. Prints each promise that broke, with the command that plays it again, and ends with 1 then.
# run.sh play SEED/PLAYER|FILE: one phone again, with its diary. run.sh smaller SEED/PLAYER [FILE]: takes out what the fault does not need, and writes what is left into FILE.
# SEED: the first world, 1 without it. CORE: another checkout.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; tools="$core/tools/scripts"; export NODE_NO_WARNINGS=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
[ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/world.XXXX")"; mkdir "$out/events"
node "$here/modules.mjs" "$core" "$out/events"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
world() { dotnet "$out/bin/world.dll" "$out/events" "$@"; }
case "${1:-}" in
  play) world play "$2"; exit ;;
  smaller) small="${3:-$out/smaller.json}"; code=0; world smaller "$2" "$small" || code=$?; echo "again: test/World/run.sh play $small"; exit $code ;;
esac
first="${SEED:-1}"; cores="$(getconf _NPROCESSORS_ONLN)"; each=$(((${1:-100000} + 900 * cores - 1) / (900 * cores)))
# The same seed gives the same world, to the last line of a diary.
world play "$first/3" > "$out/one.txt" || true; world play "$first/3" > "$out/two.txt" || true
cmp "$out/one.txt" "$out/two.txt" || { echo "WRONG: the seed $first gave two worlds"; exit 1; }
code=0; all=()
for ((i = 0; i < cores; i++)); do world run $((first + i * each)) "$each" > "$out/said$i.txt" 2>&1 & all+=($!); done
for one in "${all[@]}"; do wait "$one" || code=1; done
# Of each promise the first three phones: a fault that many meet says the same many times.
grep -h '^WRONG' "$out"/said*.txt | awk '{ at = $2; $1 = $2 = ""; rule = $0; sub(/:.*/, "", rule); if (++n[rule] <= 3) printf "WRONG:%s\n  again: test/World/run.sh play %s, and with \"smaller\" in place of \"play\" as short as it gets\n", substr($0, 2), at } END { for (rule in n) if (n[rule] > 3) printf "%d phones in all:%s\n", n[rule], substr(rule, 2) }' || true
grep -hv '^worlds\|^WRONG' "$out"/said*.txt || true
awk '/^worlds/ { for (i = 1; i < NF; i += 2) sum[$i] += $(i + 1); if ($NF > most) most = $NF } END { printf "%d player days in %d worlds: %d starts, %d steps, %d gifts, %d sales; %d times killed, %d without power, %d damaged files; %d phones with a broken promise, %d seconds\n", sum["days"], sum["worlds"], sum["starts"], sum["steps"], sum["gifts"], sum["sales"], sum["kills"], sum["power"], sum["damages"], sum["wrong"], most }' "$out"/said*.txt
exit $code
