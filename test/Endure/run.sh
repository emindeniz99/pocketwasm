#!/usr/bin/env bash
# run.sh [il2cpp|shared]: three hours of play, compressed: does the memory come back? A store for each event, and the event host, have to stay flat. ALL=1: 180 minutes and eight events in each, not 60 and four. il2cpp: as Unity's il2cpp makes it. shared: one store for all events, which grows by design (known.txt). CORE: another checkout.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; export NODE_NO_WARNINGS=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
cache="${TESTS:-$HOME/.cache/pocketwasm-tests}/endure"; mkdir -p "$cache"; code=0
wasm-tools parse "$here/churn.wat" -o "$cache/churn.wasm"
[ -d "$core/tools/scripts/node_modules/jz" ] || pnpm --dir "$core/tools/scripts" install --frozen-lockfile >&2
node "$core/tools/scripts/build.mjs" "$here/event.ts" --game "$core/samples/scripts/game.d.ts" -o "$cache/ev.wasm" > "$cache/ev.txt" 2>&1 || { cat "$cache/ev.txt" >&2; exit 1; }
min=60; per=4; [ -z "${ALL:-}" ] || { min=180; per=8; }
if [ "${1:-}" = il2cpp ]; then
  . "$core/bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "WASM_SIGNATURES"
  app="$(il2cpp endure "$dll" "$here/Memory.cs" Experimental)/app"
  echo "== il2cpp discard (must stay flat)"; EVENT="$cache/ev.wasm" "$app" "$cache/il-discard" "$cache/churn.wasm" "$min" "$per" discard | sed -n '1p;$p' || code=1
  echo "== il2cpp shared (grows by design)"; EVENT="$cache/ev.wasm" "$app" "$cache/il-shared" "$cache/churn.wasm" "$min" "$per" shared | sed -n '1p;$p' || true
  exit $code
fi
dotnet build "$here" -c Release -v q -nologo -clp:ErrorsOnly\;NoSummary "-p:Core=$core" -o "$cache/bin" > "$cache/build.txt" 2>&1 || { grep -m5 error "$cache/build.txt"; exit 1; }
modes="discard events"; [ "${1:-}" != shared ] || modes=shared
for mode in $modes; do echo "== $mode"; EVENT="$cache/ev.wasm" dotnet "$cache/bin/endure.dll" "$cache/$mode" "$cache/churn.wasm" "$min" "$per" "$mode" | sed -n '1p;$p' || code=1; done
exit $code
