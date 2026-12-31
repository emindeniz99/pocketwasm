#!/usr/bin/env bash
# run.sh: typescript.wasm in Node and on PocketWasm, against expected.txt, and with QuickJS behind it. WRITE=1 writes expected.txt anew. Needs node and the SDK of .NET 10. ../build.sh CHECK=1 looks whether the file fits its source.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$(mktemp -d)"; trap 'rm -rf "$out"' EXIT; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
node "$here/test.mjs" "$here/../typescript.wasm" > "$out/node.txt" || { grep WRONG "$out/node.txt"; exit 1; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=${TICKS:-}" "-p:BaseIntermediateOutputPath=$out/obj/" -o "$out/test" > "$out/log" || { grep error "$out/log" | sort -u; exit 1; }
dotnet "$out/test/test.dll" "$here/.." > "$out/engine.txt"
[ -z "${WRITE:-}" ] || cp "$out/engine.txt" "$here/expected.txt"
diff "$here/expected.txt" "$out/engine.txt"
diff "$out/node.txt" <(head -n "$(wc -l < "$out/node.txt")" "$out/engine.txt")
# Each line that stays is as long as before, so each place is right.
node -e 'const f = require("fs"), a = f.readFileSync(process.argv[1], "utf8").split("\n"), b = f.readFileSync(process.argv[2], "utf8").split("\n"); a.slice(0, -1).forEach((line, i) => { if (line.length !== b[i].length) { console.log("WRONG line " + (i + 1) + " has another length"); process.exitCode = 1 } })' "$here/good.ts" "$out/node.txt"
echo "typescript: $(wc -l < "$out/engine.txt") lines, the same in Node and on PocketWasm"
