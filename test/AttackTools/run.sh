#!/usr/bin/env bash
# run.sh: attacks on the team's tools, against known.txt. CORE: another checkout. STARTED=1 also builds tools/started (needs cargo) and tries to hang it.
# Covers: the MCP server for an AI and the compilers check.mjs/build.mjs (checks.mjs); the preview sandbox of the panel in Chromium (sandbox.mjs); to-csharp on 1,000 modules whose names a stranger chose.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; export NODE_NO_WARNINGS=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/tools"; mkdir -p "$cache"; code=0
log="$cache/log.txt"; : > "$log"
say() { tee -a "$log"; }
[ -d "$core/tools/scripts/node_modules/jz" ] || npm ci --prefix "$core/tools/scripts" --ignore-scripts --no-audit --no-fund >&2

echo "== node tools (MCP server, check.mjs, build.mjs)"
node "$here/checks.mjs" "$core" "$here/known.txt" | say || code=1

echo "== the preview sandbox of the panel, in Chromium"
if (cd "$core/tools/scripts" && node -e "require.resolve('playwright')") 2>/dev/null; then
  node "$here/sandbox.mjs" "$core" "$here/known.txt" | say || code=1
else
  echo "  no playwright: skipped"
fi

echo "== to-csharp: 1,000 modules whose names a stranger chose"
bin="$cache/to-csharp"; dotnet build "$core/tools/to-csharp" -c Release -v q -nologo -clp:NoSummary -o "$bin" > "$cache/build.txt" 2>&1 || { grep -m5 error "$cache/build.txt"; exit 1; }
mods="$cache/mods"; rm -rf "$mods" "$cache/cs" "$cache/clean"; python3 "$here/tocsharp-gen.py" "$mods" 1000 1 > /dev/null
# -many writes the C# of every module in one go; a clean folder gives the tokens the template has by itself.
mkdir -p "$cache/plain"; printf '(module (import "m" "n" (func (param i32))) (func (export "go") (result i32) (call 0 (i32.const 0)) (i32.const 1)))' > "$cache/plain/clean.wat"
wasm-tools parse "$cache/plain/clean.wat" -o "$cache/plain/clean.wasm"; rm "$cache/plain/clean.wat"
dotnet "$bin/to-csharp.dll" -many "$mods" "$cache/cs" > "$cache/cs.txt"; dotnet "$bin/to-csharp.dll" -many "$cache/plain" "$cache/clean" > /dev/null
wrote="$(ls "$cache"/cs/*.cs 2>/dev/null | wc -l || true)"
inject=0
for tok in 'Process.Start' 'rm -rf /' 'class Evil' 'namespace N{' 'System.Diagnostics' '#error pwned' '.Replace(' 'using System;' 'typeof('; do
  if grep -rqF "$tok" "$cache/clean"; then continue; fi
  n="$(grep -rlF "$tok" "$cache/cs" 2>/dev/null | wc -l || true)"
  [ "$n" -gt 0 ] && { echo "WRONG to-csharp: the token <$tok> reached $n files that the clean output lacks"; inject=$((inject + 1)); }
done
if [ "$inject" = 0 ]; then echo "to-csharp: $wrote modules to C# ($(cat "$cache/cs.txt")); no stranger's name reached any output (holds)"; else code=1; fi

# Every fault named in known.txt has to have shown up as "known" in some part.
while IFS= read -r line; do
  case "$line" in ''|'#'*) continue;; esac
  name="${line%% | *}"
  grep -qF "known $name:" "$log" || { echo "NOT TRIED $name: known.txt names it, and no part reported it"; code=1; }
done < "$here/known.txt"

if [ "${STARTED:-}" = 1 ]; then
  echo "== started: a module whose start never ends"
  out="$cache/started"; "$core/tools/started/build.sh" "$out" >&2
  printf '(module (func (export "_initialize") (loop br 0)))' > "$cache/loop.wat"; wasm-tools parse "$cache/loop.wat" -o "$cache/loop.wasm"
  # It ends itself with a signal, and pipefail would take that for a fault.
  timeout 20 node "$out/start.mjs" "$cache/loop.wasm" -o "$cache/loop.out.wasm" --seconds 2 > "$cache/loop.txt" 2>&1 && ended=0 || ended=$?
  if [ "$ended" = 137 ] && grep -q '_initialize ran longer than 2 seconds' "$cache/loop.txt"; then
    echo "started: an endless _initialize is stopped, with its name (holds)"
  else
    echo "WRONG started: an endless _initialize hangs it, or ends without a word"; code=1
  fi
fi
exit $code
