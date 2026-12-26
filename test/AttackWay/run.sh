#!/usr/bin/env bash
# run.sh: attacks on the way of a file from a server to the phone, against known.txt. CORE: another checkout with samples/scripts/host/EventBlocks.cs; this one without it. PARTS: way, unity, started.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; tools="$core/tools/scripts"; export NODE_NO_WARNINGS=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1; code=0
[ -f "$core/samples/scripts/host/EventBlocks.cs" ] || { echo "$core is older than this test: CORE names a checkout with samples/scripts/host/EventBlocks.cs" >&2; exit 2; }
[ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/way.XXXX")"; mkdir "$out/server" "$out/generated"
node "$here/make.mjs" "$core" "$out/server"
# The script of the page, as it stands there, and once with the key that the page advises in place of the SHA-256.
awk '/^```csharp LiveEvent.cs/ { on = 1; next } /^```/ { on = 0 } on' "$tools/docs/programmer.md" > "$out/server/LiveEvent.txt"; cp "$core/unity/Components/WasmBehaviour.cs" "$out/server/WasmBehaviour.txt"
sed 's/GetComponent<DemoGame>()/Way.Demo/' "$out/server/LiveEvent.txt" > "$out/generated/LiveEvent.cs"
sed 's/class LiveEvent/class SignedEvent/; s/(name, version, file) => Hash(file) == about.module.sha256/Signature.Of(Way.Key)/' "$out/generated/LiveEvent.cs" > "$out/generated/SignedEvent.cs"; grep -q "Signature.Of" "$out/generated/SignedEvent.cs"
# The stand-in for Unity gives no bytes to a plain download, which the page's script asks for.
python3 - "$core/test/AttackAround/HostStub.cs" "$out/generated/HostStub.cs" <<'P'
import sys
s = open(sys.argv[1]).read(); old = "        internal virtual bool Take(byte[] all)\n        {\n"
assert s.count(old) == 1
open(sys.argv[2], "w").write(s.replace(old, "        public byte[] data;\n        public string text { get { return System.Text.Encoding.UTF8.GetString(data); } }\n\n" + old + "            data = all;\n"))
P
for part in ${PARTS:-way unity started}; do
  echo "== $part"
  if [ $part = started ]; then "$here/started.sh" "$core" "$out" "$here/known.txt" || code=1; continue; fi
  dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" "-p:Part=$part" "-p:Generated=$out/generated" -o "$out/$part" > "$out/$part.txt" || { grep -m 10 error "$out/$part.txt" | sort -u >&2; exit 1; }
  mkdir "$out/run-$part"; (cd "$out/run-$part" && dotnet "$out/$part/$part.dll" "$out/server" "$here/known.txt") || code=1
done
exit $code
