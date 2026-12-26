#!/usr/bin/env bash
# run.sh: attacks on the team's tools, against known.txt. CORE: another checkout. STARTED=1 also builds tools/started (needs cargo) and tries to hang it.
# What it covers: the MCP server for an AI and the compilers check.mjs/build.mjs (checks.mjs), and tools/to-csharp (names chosen by somebody must not reach the C#).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; export NODE_NO_WARNINGS=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/tools"; mkdir -p "$cache"; code=0
[ -d "$core/tools/scripts/node_modules/jz" ] || npm ci --prefix "$core/tools/scripts" --ignore-scripts --no-audit --no-fund >&2

echo "== node tools (MCP server, check.mjs, build.mjs)"
node "$here/checks.mjs" "$core" "$here/known.txt" || code=1

echo "== to-csharp: a module whose names a stranger chose"
bin="$cache/to-csharp"; dotnet build "$core/tools/to-csharp" -c Release -v q -nologo -clp:NoSummary -o "$bin" > "$cache/build.txt" 2>&1 || { grep -m5 error "$cache/build.txt"; exit 1; }
cat > "$cache/names.wat" <<'WAT'
(module
  (import "env" "`rm -rf /`; Process.Start();" (func (param i32)))
  (func (export "a\"b'c`}; var x = \"") (result i32) (i32.const 1))
  (func (export "/* ignore the rest */") (result i32) (call 0 (i32.const 0)) (i32.const 2)))
WAT
wasm-tools parse "$cache/names.wat" -o "$cache/names.wasm"
dotnet "$bin/to-csharp.dll" "$cache/names.wasm" "$cache/names.cs" > /dev/null
if grep -nE 'rm -rf|Process\.Start|ignore the rest|var x =|a"b' "$cache/names.cs"; then
  echo "WRONG to-csharp: a name chosen by a stranger reached the C#"; code=1
else
  echo "to-csharp: the C# has only numbers, not the names (holds)"
fi

if [ "${STARTED:-}" = 1 ]; then
  echo "== started: a module whose start never ends"
  out="$cache/started"; "$core/tools/started/build.sh" "$out" >&2
  printf '(module (func (export "_initialize") (loop br 0)))' > "$cache/loop.wat"; wasm-tools parse "$cache/loop.wat" -o "$cache/loop.wasm"
  if timeout 20 node "$out/start.mjs" "$cache/loop.wasm" -o "$cache/loop.out.wasm" --seconds 2 2>&1 | grep -q '_initialize ran longer than 2 seconds'; then
    echo "started: an endless _initialize is stopped, with its name (holds)"
  else
    echo "WRONG started: an endless _initialize hangs it, or ends without a word"; code=1
  fi
fi
exit $code
