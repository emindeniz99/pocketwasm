#!/usr/bin/env bash
# run.sh: attacks on the signed order of an event, against known.txt, half a minute. CORE: another checkout.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; tools="$core/tools/scripts"; export NODE_NO_WARNINGS=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
[ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/order.XXXX")"; mkdir "$out/server" "$out/generated" "$out/run"; export FILES_WASM="$core/plugins/files/files.wasm"
node "$here/make.mjs" "$core" "$out/server"
# The script of the page, as it stands there.
awk '/^```csharp LiveEvent.cs/ { on = 1; next } /^```/ { on = 0 } on' "$tools/docs/programmer.md" | sed 's/GetComponent<DemoGame>()/Orders.Demo/' > "$out/generated/LiveEvent.cs"
cp "$core/test/AttackAround/HostStub.cs" "$out/generated/HostStub.cs"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" "-p:Generated=$out/generated" -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
cd "$out/run"; dotnet "$out/bin/orders.dll" "$out/server" "$here/known.txt"
