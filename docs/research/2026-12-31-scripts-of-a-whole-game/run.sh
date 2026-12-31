#!/usr/bin/env bash
# run.sh OUT: what scripts of a whole game cost, in steps of the engine, and what a file of tools/started saves. Needs .NET 10, Node 22, pnpm, and cargo with the target wasm32-unknown-unknown. Two minutes.
# The scripts are five files of the compilers jz and watr, which tools/scripts brings from npm. BEFORE=FILE: another quickjs.wasm, whose Map stands in front of ours.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../../.."; mkdir -p "$1"; out="$(cd "$1" && pwd)"; engines="$core/plugins/guests/engines"; npm="$core/tools/scripts/node_modules"
[ -d "$npm/jz" ] || pnpm --dir "$core/tools/scripts" install --frozen-lockfile >&2
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
"$core/tools/started/build.sh" "$out/tool"; mkdir -p "$out/scripts"
node "$here/scripts.mjs" "$out/scripts" "$npm"/.pnpm/watr@*/node_modules/watr/src/compile.js "$npm"/jz/src/optimize/licm.js "$npm"/jz/src/compile/{emit/dispatch,plan/inline,index}.js
program() { dotnet "$out/program/whole-game.dll" "$@"; }
program beginning "$out/game.start"
node "$out/tool/start.mjs" "$engines/quickjs.wasm" -o "$out/scripts.wasm" --with "$out/tool/scripts.mjs" -- "$out/game.start" "$out"/scripts/*.js
node -e 'const z = require("zlib"), fs = require("fs"); const n = b => (z.brotliCompressSync(b, { params: { [z.constants.BROTLI_PARAM_LGWIN]: 24 } }).length / 1000).toFixed(0); const [a, b, ...c] = process.argv.slice(1).map(f => fs.readFileSync(f)), t = Buffer.concat(c); console.log(`KB, and with Brotli: the engine ${(a.length / 1000).toFixed(0)}, ${n(a)}; the scripts ${(t.length / 1000).toFixed(0)}, ${n(t)}; the started file ${(b.length / 1000).toFixed(0)}, ${n(b)}`)' "$engines/quickjs.wasm" "$out/scripts.wasm" "$out"/scripts/*.js
for part in calls window; do echo; echo "-- $part"; program $part "$engines/quickjs.wasm"; done
echo; echo "-- scripts"; program scripts "$engines/quickjs.wasm" "$engines/lua.wasm" "$out/scripts.wasm" "$out"/scripts/*.js
echo; echo "-- tables"; program tables "$engines/quickjs.wasm" "$engines/lua.wasm"
echo; echo "-- maps"; program maps ${BEFORE:+"$BEFORE"} "$engines/quickjs.wasm"
