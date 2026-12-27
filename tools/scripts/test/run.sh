#!/usr/bin/env bash
# run.sh: the tests of tools/scripts. Needs node 22.13 and the SDK of .NET 10. IL2CPP=1: the values also as a program that Unity's il2cpp makes (bench/README.md says what that needs).
# scriptc is tried when scriptc/node_modules is there, and zig in the PATH. JS_ENGINE: the sources of our JavaScript engine in C#, which is not public yet.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; scripts="$here/.."; samples="$scripts/../../samples/scripts"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/scripts"; mkdir -p "$cache"
export NODE_NO_WARNINGS=1; out="$(mktemp -d "$cache/test.XXXX")"; code=0
[ -d "$scripts/node_modules/jz" ] || npm ci --prefix "$scripts" --ignore-scripts --no-audit --no-fund >&2
files=("$out/values.wasm" "$out/evil.wasm" "$out/waits.wasm")
node "$scripts/build.mjs" "$here/values/values.ts" -o "$out/values.wasm" & one=$!
node "$here/evil.mjs" "$out/evil.wasm" & two=$!
node "$scripts/build.mjs" "$here/values/waits.ts" -o "$out/waits.wasm" & three=$!
if [ -d "$scripts/scriptc/node_modules/scriptc" ] && command -v zig > /dev/null; then
  files+=("$out/scriptc.wasm"); node "$scripts/scriptc/build.mjs" "$here/values/values.ts" -o "$out/scriptc.wasm" || code=1
else echo "NOT TRIED: scriptc (npm ci --prefix tools/scripts/scriptc --ignore-scripts, and zig)"; fi
wait $one $two $three
node "$here/rules.mjs" || code=1
if rustc --print target-libdir --target wasm32-unknown-unknown > /dev/null 2>&1 && command -v cargo > /dev/null; then CHECK=1 "$scripts/lower.sh" || code=1; else echo "NOT TRIED: whether lower.wasm is that of ../lower (cargo with wasm32-unknown-unknown)"; fi
node "$here/build.mjs" || code=1
node "$here/lines.mjs" || code=1
dotnet build "$here/values" -c Release -v q -nologo -clp:NoSummary -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/program/values.dll" "${files[@]}" || code=1
if [ -n "${IL2CPP:-}" ]; then
  . "$scripts/../../bench/common.sh"; "$bench/unity.sh" >&2; ticks="NONE"
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"
  { echo "-define:$ticks"; sources "$scripts/csharp"; echo "$here/values/Program.cs"; } | while read -r l; do case "$l" in /*) realpath "$l" ;; *) echo "$l" ;; esac; done > "$dll/values.rsp"
  OPT=-O3; export OPT; app="$(il2cpp test-scripts "$dll" "@$dll/values.rsp" Experimental)"; echo "il2cpp:"; run "$app" "${files[@]}" || code=1
fi
node "$scripts/check.mjs" "$samples/offer.ts" || code=1
node "$scripts/check.mjs" "$samples/gift.ts" || code=1
for t in "$samples"/templates/*.ts; do node "$scripts/check.mjs" "$t" || code=1; done
# Who gets an event: each template is one file for an author, so each has the same lines.
[ "$(for t in "$samples"/templates/*.ts; do sed -n '/^\/\/ ---- Who gets the event/,$p' "$t" | sha256sum; done | sort | uniq -c | awk '{ print $1 }')" = "$(ls "$samples"/templates/*.ts | wc -l)" ] || { echo "WRONG the templates do not ask in the same way who gets an event"; code=1; }
node "$scripts/mcp/test.mjs" || code=1
# The examples of the pages, as somebody copies them.
mkdir "$out/examples"; node "$scripts/../../test/AttackAround/scripts/examples.mjs" "$scripts/../../test/AttackAround/known.txt" "$scripts/../.." "$out/examples" || code=1
"$samples/host/run.sh" || code=1
"$scripts/../../test/AttackBlocks/run.sh" || code=1
if [ -d "$scripts/panel/node_modules/esbuild" ] && (cd "$scripts/panel" && node -e "require.resolve('playwright')" 2> /dev/null); then node "$scripts/panel/build.mjs" -o "$out/panel" && node "$scripts/panel/test.mjs" "$out/panel" || code=1
else echo "NOT TRIED: the panel (npm ci --prefix tools/scripts/panel --ignore-scripts, and Playwright in the NODE_PATH)"; fi
exit $code
