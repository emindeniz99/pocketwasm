#!/usr/bin/env bash
# run.sh [il2cpp|size]: joins components with the plugin for WASI 0.2 and runs them as ordinary modules on the smallest build of the core: a shop beside the same game with the loader for components, every type in both directions, a program in Go and one in C, and the programs for WASI 0.2 of test/ComponentPrograms. A minute.
# il2cpp: also the shop and all types as programs that Unity's il2cpp makes, for x64. size: also what each way adds to a game for ARM64, with bench/. Needs cargo with the targets wasm32-wasip1 and wasm32-wasip2, Node 22, clang with lld and wasm-tools. What cannot be built is NOT TRIED.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "$here/../../.." && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; out="$cache/join"; mkdir -p "$out"; code=0
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
cargo build -q --release --locked --target-dir "$out/tool" --manifest-path "$here/../Cargo.toml"; "$here/../build.sh" "$out/node"
"$core/plugins/components/build.sh" wasi2 "$out/wasi2.wasm"
for one in shop types; do cargo build -q --release --locked --target wasm32-wasip2 --target-dir "$out/programs-rust" --manifest-path "$here/$one/Cargo.toml"; cp "$out/programs-rust/wasm32-wasip2/release/$one.wasm" "$out/$one-component.wasm"; done
join() { "$out/tool/release/join-component" "$@"; }
join -cs "$out/Shop.cs" "$out/shop-component.wasm" "$out/wasi2.wasm" "$out/shop.wasm" > /dev/null; join -cs "$out/Types.cs" "$out/types-component.wasm" "$out/wasi2.wasm" "$out/types.wasm" > /dev/null
for one in Bad Two; do wasm-tools parse "$here/${one,}.wat" -o "$out/${one,}-component.wasm"; join -cs "$out/$one.cs" "$out/${one,}-component.wasm" "$out/${one,}.wasm" > /dev/null; done
# What it refuses, it refuses with a word that says why.
refused="$(mktemp -d "$out/refuse.XXXX")"; python3 - "$here/refuse.txt" "$refused" <<'P'
import sys
for part in open(sys.argv[1]).read().split("\n;;; ")[1:]:
    head, text = part.split("\n", 1); name, says = head.split(": ")
    open(f"{sys.argv[2]}/{name}.wat", "w").write(text); open(f"{sys.argv[2]}/{name}.says", "w").write(says)
P
for f in "$refused"/*.wat; do
  name="$(basename "$f" .wat)"; wasm-tools parse "$f" -o "$refused/$name.wasm"
  if join -cs "$refused/$name.cs" "$refused/$name.wasm" "$refused/out.wasm" > "$refused/log.txt" 2>&1; then echo "WRONG $name is not refused"; code=1; elif ! grep -q "^join-component: .*$(cat "$refused/$name.says")" "$refused/log.txt"; then echo "WRONG $name: $(head -c 300 "$refused/log.txt")"; code=1; fi
done; [ ! -e "$refused/out.wasm" ] || { echo "WRONG a refusal leaves a file"; code=1; }; echo "refused: $(ls "$refused"/*.wat | wc -l) components"
# The tool as WebAssembly in Node writes the same bytes.
(cd "$out" && node --no-warnings node/join.mjs -cs node/Shop.cs shop-component.wasm wasi2.wasm node/shop.wasm > /dev/null); cmp "$out/shop.wasm" "$out/node/shop.wasm"; cmp "$out/Shop.cs" "$out/node/Shop.cs"; echo "the tool in Node makes the same"
wasm-tools validate --features=wasm2 "$out/shop.wasm"; wasm-tools validate --features=wasm2 "$out/types.wasm"
none="WASM_NO_VALIDATOR WASM_NO_SIMD WASM_NO_RELAXED_SIMD WASM_NO_EXCEPTIONS WASM_NO_TAIL_CALLS WASM_NO_FUNCTION_REFERENCES WASM_NO_GC WASM_NO_WASI WASM_NO_LOADER WASM_NO_JOIN WASM_NO_PIECES WASM_NO_MEMORIES WASM_NO_TRACES"
least="$none WASM_NO_PAUSE"; loader="$none WASM_COMPONENTS WASM_NO_ASYNC"
build() { # NAME TICKS SOURCES
  mkdir -p "$out/$1-build"
  cat > "$out/$1-build/$1.csproj" <<P
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><InvariantGlobalization>true</InvariantGlobalization><NoWarn>\$(NoWarn);0649</NoWarn><DefineConstants>\$(DefineConstants);${2// /;}</DefineConstants></PropertyGroup>
<ItemGroup><Compile Include="$core/src/WasmCore/*.cs;$core/src/WasmCore.Components/*.cs;$3" /></ItemGroup></Project>
P
  dotnet build "$out/$1-build" -c Release -v q -nologo -clp:NoSummary -o "$out/$1-build/bin" > "$out/$1.log" || { grep -m 8 error "$out/$1.log" | sort -u; return 1; }
}
game() { # NAME TICKS FILE
  build "$1" "$2" "$here/Game.cs;$out/Shop.cs"; mkdir -p "$out/$1-files"
  dotnet "$out/$1-build/bin/$1.dll" "$out/$3" "$out/$1-files" 3000 > "$out/$1.txt" 2> "$out/$1.time" || { cat "$out/$1.txt" "$out/$1.time"; return 1; }
  echo "$1: $(tr '\n' ' ' < "$out/$1.time")"
}
# The game with the loader composes nothing itself.
wasm-tools compose "$out/shop-component.wasm" -d "$out/wasi2.wasm" -o "$out/both.wasm" > "$out/compose.txt" 2>&1
game joined "$least" shop.wasm; game loader "$loader" both.wasm; diff "$out/loader.txt" "$out/joined.txt"; echo "shop: the module and the component give the same"
mkdir -p "$out/types-files"; build types "$least" "$here/Types.cs;$out/Types.cs;$out/Bad.cs;$out/Two.cs"; dotnet "$out/types-build/bin/types.dll" "$out/types.wasm" "$out/bad.wasm" "$out/two.wasm" "$out/types-files" || code=1
# Programs of other compilers and the test suite. Each is joined with the plugin.
work="$(mktemp -d "$out/run.XXXX")"; mkdir "$work/list" "$work/joined" "$work/files"; tests="$(python3 "$core/test/ComponentPrograms/prepare.py")"
one() { { join "$1" "$out/wasi2.wasm" "$work/joined/$2" && wasm-tools validate --features=wasm2 "$work/joined/$2"; } > "$work/log.txt" 2>&1 || { echo "WRONG $2 cannot be joined: $(tail -1 "$work/log.txt")"; code=1; }; }
for p in $(cut -f1 "$tests/list.txt" | grep -E '^1-|^rust-hello-2'); do one "$tests/$p" "$p"; done
build programs "$least" "$here/Programs.cs"
dotnet "$out/programs-build/bin/programs.dll" "$tests" "$work/joined" "$work/files" "$core/test/ComponentPrograms/known.txt" || code=1
hello() { # NAME FILE: prints two words and a file that it writes and reads again
  one "$2" "$1.wasm"; mkdir -p "$work/files/$1"; dotnet "$out/programs-build/bin/programs.dll" "$work/joined/$1.wasm" "$work/files/$1" > "$work/$1.txt" 2>&1 || true
  if [ "$(cat "$work/$1.txt")" = "$1 says hello world: written and read" ]; then echo "$1: right"; else echo "WRONG $1: $(head -c 300 "$work/$1.txt")"; code=1; fi
}
tinygo="$cache/languages/tools/tinygo/tinygo/bin/tinygo"; sdk="$(ls -d "$cache"/languages/tools/wasi-sdk/*/bin/clang 2> /dev/null | tail -1 || true)"
if [ -x "$tinygo" ] && command -v go > /dev/null && "$tinygo" build -target=wasip2 -opt=2 -no-debug -o "$work/go.wasm" "$here/hello.go"; then hello go "$work/go.wasm"; else echo "NOT TRIED go: needs go, and TinyGo, which test/Languages/run.sh brings"; fi
if [ -n "$sdk" ] && "$sdk" --target=wasm32-wasip2 -Os -o "$work/c.wasm" "$here/hello.c"; then hello c "$work/c.wasm"; else echo "NOT TRIED c: needs the WASI SDK, which test/Languages/run.sh brings"; fi
if [ "${1:-}" = il2cpp ]; then
  . "$core/bench/common.sh"; "$bench/unity.sh"; export OPT=-O3; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "${least// /;}"
  printf '%s\n' "$here/Game.cs" "$out/Shop.cs" > "$dll/shop.rsp"; printf '%s\n' "$here/Types.cs" "$out/Types.cs" "$out/Bad.cs" "$out/Two.cs" > "$dll/types.rsp"; mkdir -p "$out/il2cpp-files"
  app="$(il2cpp join-shop "$dll" "@$dll/shop.rsp" Experimental)"; run "$app" "$out/shop.wasm" "$out/il2cpp-files" 3000 > "$out/il2cpp.txt" 2> "$out/il2cpp.time" || code=1; diff "$out/joined.txt" "$out/il2cpp.txt" && echo "shop with il2cpp: the same. $(tr '\n' ' ' < "$out/il2cpp.time")" || code=1
  app="$(il2cpp join-types "$dll" "@$dll/types.rsp" Experimental)"; echo "with il2cpp: $(run "$app" "$out/types.wasm" "$out/bad.wasm" "$out/two.wasm" "$out/types-files")" || code=1
fi
[ "${1:-}" = size ] || exit $code
. "$core/bench/common.sh"; "$bench/unity.sh"; "$bench/arm64.sh"; export ARCH=arm64 OPT=-Os
size() { # NAME TICKS [FILE]: program and metadata of the whole game, each zipped
  local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "${2// /;}"; { echo "-define:${2// /;}"; echo "$here/Game.cs"; if [ -n "${3:-}" ]; then echo "$3"; fi; } > "$dll/main.rsp"
  size_of "$(il2cpp join "$dll" "@$dll/main.rsp" Experimental)" | awk -v n="$1" '{ print n ": " $3 + $4 " bytes" }'
}
size "the game with a module that it cannot call" "$least BARE"; size "joined, with the C# of the tool" "$least" "$out/Shop.cs"; size "with the loader for components" "$loader"
