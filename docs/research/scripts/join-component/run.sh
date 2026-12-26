#!/usr/bin/env bash
# run.sh [size]: a trial. Joins a component and the plugin for WASI 0.2 into one ordinary module, runs a game with it on the smallest build of the core, and the same game with the loader for components. Both have to print the same.
# size: also what each way adds to a game for ARM64, with bench/. Needs cargo with the target wasm32-wasip2, clang with lld, wasm-tools and wasm-opt (npm binaryen) when it is there.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "$here/../../../.." && pwd)"; out="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/join"; mkdir -p "$out"
cargo build -q --release --target wasm32-wasip2 --target-dir "$out/shop" --manifest-path "$here/shop/Cargo.toml"; cp "$out/shop/wasm32-wasip2/release/shop.wasm" "$out/shop.wasm"
cargo build -q --release --target-dir "$out/tool" --manifest-path "$here/Cargo.toml"
"$core/plugins/components/build.sh" wasi2 "$out/wasi2.wasm"
wasm-tools compose "$out/shop.wasm" -d "$out/wasi2.wasm" -o "$out/both.wasm" > "$out/compose.txt" 2>&1 || { cat "$out/compose.txt"; exit 1; }
clang --target=wasm32 -mbulk-memory -Os -nostdlib -ffreestanding -Wall -Werror -Wl,--no-entry -Wl,-z,stack-size=64 -Wl,--strip-all -o "$out/runtime.wasm" "$here/runtime.c"
"$out/tool/release/join-component" "$out/both.wasm" "$out/runtime.wasm" "$out/joined.wasm"; wasm-tools validate --features=wasm2 "$out/joined.wasm"
for one in both joined; do echo "$one.wasm: $(wc -c < "$out/$one.wasm") bytes, zipped $(gzip -9c "$out/$one.wasm" | wc -c)"; done
none="WASM_NO_VALIDATOR WASM_NO_SIMD WASM_NO_RELAXED_SIMD WASM_NO_EXCEPTIONS WASM_NO_TAIL_CALLS WASM_NO_FUNCTION_REFERENCES WASM_NO_GC WASM_NO_WASI WASM_NO_LOADER WASM_NO_JOIN WASM_NO_PIECES WASM_NO_MEMORIES WASM_NO_TRACES"
least="$none WASM_NO_PAUSE"; loader="$none WASM_COMPONENTS WASM_NO_ASYNC"
main=Game.cs
build() { # NAME TICKS
  mkdir -p "$out/$1" "$out/$1-files"
  cat > "$out/$1/game.csproj" <<P
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><TieredPGO>false</TieredPGO><InvariantGlobalization>true</InvariantGlobalization><DefineConstants>\$(DefineConstants);${2// /;}</DefineConstants></PropertyGroup>
<ItemGroup><Compile Include="$core/src/WasmCore/*.cs;$core/src/WasmCore.Components/*.cs;$here/$main" /></ItemGroup></Project>
P
  dotnet build "$out/$1" -c Release -v q -nologo -clp:NoSummary -o "$out/$1/bin" > "$out/$1.log" || { grep -m 5 error "$out/$1.log"; return 1; }
}
game() { # NAME TICKS FILE
  build "$1" "$2"
  dotnet "$out/$1/bin/game.dll" "$out/$3" "$out/$1-files" 3000 > "$out/$1.txt" 2> "$out/$1.time" || { cat "$out/$1.txt" "$out/$1.time"; return 1; }
  echo "$1: $(tr '\n' ' ' < "$out/$1.time")"
}
game joined "$least" joined.wasm; game loader "$loader" both.wasm
cat "$out/joined.txt"; diff "$out/loader.txt" "$out/joined.txt" && echo "both games print the same"
# The programs for WASI 0.2 of the test suite, each joined with the plugin.
tests="$(python3 "$core/test/ComponentPrograms/prepare.py")"; mkdir -p "$out/many"; work="$(mktemp -d "$out/run.XXXX")"
for one in $(cut -f1 "$tests/list.txt" | grep -E '^1-|^rust-hello-2'); do
  wasm-tools compose "$tests/$one" -d "$out/wasi2.wasm" -o "$work/both.wasm" > "$work/log.txt" 2>&1 && "$out/tool/release/join-component" "$work/both.wasm" "$out/runtime.wasm" "$out/many/$one" > "$work/log.txt" 2>&1 && wasm-tools validate --features=wasm2 "$out/many/$one" || { echo "NOT JOINED $one"; tail -2 "$work/log.txt"; }
done
main=Programs.cs; build programs "$least"; dotnet "$out/programs/bin/game.dll" "$tests" "$out/many" "$work" "$core/test/ComponentPrograms/known.txt"
[ "${1:-}" = size ] || exit 0
. "$core/bench/common.sh"; "$bench/unity.sh"; "$bench/arm64.sh"; export ARCH=arm64 OPT=-Os
size() { # NAME TICKS: program and metadata of the whole game, each zipped
  local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "${2// /;}"; { echo "-define:${2// /;}"; echo "$here/Game.cs"; } > "$dll/main.rsp"
  size_of "$(il2cpp join "$dll" "@$dll/main.rsp" Experimental)" | awk -v n="$1" '{ print n ": " $3 + $4 " bytes" }'
}
size "the game with a module and no glue" "$least BARE"; size "joined, with the glue" "$least"; size "with the loader for components" "$loader"
