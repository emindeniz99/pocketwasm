#!/usr/bin/env bash
# run.sh CASE [tiny] ARGUMENTS: the programs about the collector for translated modules (LoweredHeap.cs, Lowered.cs). CASE is a folder here: tail fuel full hostile livelock slow spy values compiled.
# Each .wat of the folder becomes NAME.wasm and, where tools/lower takes it, NAME-lowered.wasm; the program runs beside them. "tiny" builds the core as python3 unity/parts.py tiny says.
# Needs the SDK of .NET 10, wasm-tools and cargo (tools/lower is built into the temporary folder the first time).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../../../.."; tmp="${TMPDIR:-/tmp}/second-review-out"; name="$1"; shift
ticks=; if [ "${1:-}" = tiny ]; then ticks='WASM_NO_SIMD%3BWASM_NO_RELAXED_SIMD%3BWASM_NO_EXCEPTIONS%3BWASM_NO_TAIL_CALLS%3BWASM_NO_FUNCTION_REFERENCES%3BWASM_NO_GC%3BWASM_NO_MEMORIES%3BWASM_NO_WASI%3BWASM_NO_SNAPSHOTS%3BWASM_NO_SAVED_START%3BWASM_NO_JOIN'; shift; fi
out="$tmp/lowered-$name${ticks:+-tiny}"; mkdir -p "$out"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
lower="${LOWER:-$tmp/lower-tool/release/lower}"
[ -x "$lower" ] || cargo build -q --release --manifest-path "$core/tools/lower/Cargo.toml" --target-dir "$tmp/lower-tool"
build() { dotnet build "$1" -c Release -v q -nologo -clp:NoSummary -o "$2" ${3:+-p:Ticks="$3"} > "$2.log" 2>&1 || { grep -m 10 error "$2.log" >&2; exit 1; }; }
for f in "$here/$name"/*.wat; do b="$out/$(basename "${f%.wat}")"; wasm-tools parse "$f" -o "$b.wasm"; "$lower" "$b.wasm" "$b-lowered.wasm" > /dev/null 2>&1 || true; done
if [ "$name" = compiled ]; then
  # The translated module as C# of tools/to-csharp, then a program that runs it interpreted and as that C#.
  build "$here/compiled/tool/tool.csproj" "$tmp/lowered-to-csharp"
  dotnet "$tmp/lowered-to-csharp/to-csharp.dll" "$out/c-lowered.wasm" "$here/compiled/app/Made.cs" -class Made
  build "$here/compiled/app/app.csproj" "$out/bin"
  cd "$out"; dotnet bin/app.dll c.wasm; dotnet bin/app.dll c-lowered.wasm; dotnet bin/app.dll c-lowered.wasm fast
else
  build "$here/$name/r2.csproj" "$out/bin" "$ticks"; cd "$out"; dotnet bin/r2.dll "$@"
fi
