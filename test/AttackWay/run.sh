#!/usr/bin/env bash
# run.sh: attacks on the way of a file from a server to the phone, against known.txt. CORE: another checkout with samples/scripts/host/EventBlocks.cs; this one without it. PARTS: way, unity, started.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; tools="$core/tools/scripts"; export NODE_NO_WARNINGS=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1; code=0
[ -f "$core/samples/scripts/host/EventBlocks.cs" ] || { echo "$core is older than this test: CORE names a checkout with samples/scripts/host/EventBlocks.cs" >&2; exit 2; }
[ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/way.XXXX")"; mkdir "$out/server" "$out/generated"; export FILES_WASM="$core/plugins/files/files.wasm"
node "$here/make.mjs" "$core" "$out/server"
# The script of the page, as it stands there.
awk '/^```csharp LiveEvent.cs/ { on = 1; next } /^```/ { on = 0 } on' "$tools/docs/programmer.md" | sed 's/GetComponent<DemoGame>()/Way.Demo/' > "$out/generated/LiveEvent.cs"
cp "$core/test/AttackAround/HostStub.cs" "$out/generated/HostStub.cs"
for part in ${PARTS:-way unity started}; do
  echo "== $part"
  if [ $part = started ]; then "$here/started.sh" "$core" "$out" "$here/known.txt" || code=1; continue; fi
  dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" "-p:Part=$part" "-p:Generated=$out/generated" -o "$out/$part" > "$out/$part.txt" || { grep -m 10 error "$out/$part.txt" | sort -u >&2; exit 1; }
  mkdir "$out/run-$part"; (cd "$out/run-$part" && dotnet "$out/$part/$part.dll" "$out/server" "$here/known.txt") || code=1
done
exit $code
