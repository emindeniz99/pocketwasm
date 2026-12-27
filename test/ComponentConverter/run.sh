#!/usr/bin/env bash
# run.sh [il2cpp|size|FILE...]: plugins/components/join on this engine. Components become modules in slices, are kept and found again; damaged ones end in a reason. Then the official tests that need no async, what C# sees, a shop beside the same game with the loader, a program in Go and one in C, and the programs for WASI 0.2 of test/ComponentPrograms.
# il2cpp: the same as programs that Unity's il2cpp makes, for x64. size: also what each way adds to a game for ARM64. FILES: only these, for the time they take. FILL=1: only makes the files, and prints their folder. Needs cargo with the target wasm32-wasip2, clang with lld, wasm-tools and Node. What cannot be built is NOT TRIED.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "$here/../.." && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache/converter"; out="$(mktemp -d "$cache/converter/run.XXXX")"; code=0; what="${1:-}"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
"$core/plugins/components/join/build.sh" "$out/join.wasm"; "$core/plugins/components/build.sh" wasi2 "$out/wasi2.wasm"; mkdir "$out/kept" "$out/values" "$out/files" "$out/shop"
none="WASM_NO_VALIDATOR WASM_NO_SIMD WASM_NO_RELAXED_SIMD WASM_NO_EXCEPTIONS WASM_NO_TAIL_CALLS WASM_NO_FUNCTION_REFERENCES WASM_NO_GC WASM_NO_WASI WASM_NO_LOADER WASM_NO_JOIN WASM_NO_PIECES WASM_NO_MEMORIES WASM_NO_TRACES"
joined="$core/plugins/components/host/ConvertedComponent.cs"; converter="$core/plugins/components/host/ComponentConverter.cs"
if [ "$what" = il2cpp ] || [ "$what" = size ]; then . "$core/bench/common.sh"; "$bench/unity.sh" >&2; export OPT=-O3; fi
build() { # NAME TICKS SOURCE...: a program, and in "$out/NAME" the command that runs it
  local name="$1" ticks="$2"; shift 2
  if [ "$what" = il2cpp ]; then
    local dll; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "${ticks// /;}"; { echo "-define:NONE;${ticks// /;}"; printf '%s\n' "$@"; } > "$dll/main.rsp"
    echo "exec \"$(il2cpp "converter-$name" "$dll" "@$dll/main.rsp" Experimental)/app\" \"\$@\"" > "$out/$name"
  else
    mkdir "$out/$name-build"; local all="$core/src/WasmCore/*.cs"; [[ " $ticks " != *" WASM_COMPONENTS "* ]] || all="$all;$core/src/WasmCore.Components/*.cs"; for one in "$@"; do all="$all;$one"; done
    cat > "$out/$name-build/$name.csproj" <<P
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><InvariantGlobalization>true</InvariantGlobalization><DefineConstants>\$(DefineConstants);${ticks// /;}</DefineConstants></PropertyGroup>
<ItemGroup><Compile Include="$all" /></ItemGroup></Project>
P
    dotnet build "$out/$name-build" -c Release -v q -nologo -clp:NoSummary -o "$out/$name-build/bin" > "$out/$name.log" || { grep -m 8 error "$out/$name.log" | sort -u; return 1; }
    echo "exec dotnet \"$out/$name-build/bin/$name.dll\" \"\$@\"" > "$out/$name"
  fi
}
# ---- the files
for one in values bad two memories lone lends hogs things uses texts edges odd returns errors; do wasm-tools parse "$here/$one.wat" -o "$out/values/$one.wasm"; done
python3 - "$here/refuse.txt" "$out/values" <<'P'
import sys
with open(sys.argv[2] + "/refuse.txt", "w") as names:
    for part in open(sys.argv[1]).read().split("\n;;; ")[1:]:
        head, text = part.split("\n", 1); name, says = head.split(": ")
        open(f"{sys.argv[2]}/{name}.wat", "w").write(text); names.write(f"{name}\t{says}\n")
P
# Three that wasm-tools does not write: a function with the name that ends a resource, types that are 101 deep, and one that has another one twice, 90 times over.
python3 - "$out/values" <<'P'
import sys
def leb(n): return bytes([n]) if n < 128 else bytes([n & 127 | 128]) + leb(n >> 7)
def text(s): return leb(len(s)) + s.encode()
def type_(n): return bytes([n]) if n < 64 else bytes([n & 127 | 128, n >> 7]) # with a sign
def section(id, *items): body = leb(len(items)) + b"".join(items); return bytes([id]) + leb(len(body)) + body
start = b"\0asm\x0d\0\1\0"
module = b"\0asm\1\0\0\0" + section(1, b"\x60\0\0") + section(3, b"\0") + section(5, b"\0\1") + section(7, text("f") + b"\0\0", text("m") + b"\2\0") + section(10, b"\2\0\x0b")
def write(name, says, *parts):
    open(f"{sys.argv[1]}/{name}.wasm", "wb").write(start + b"".join(parts)); open(f"{sys.argv[1]}/refuse.txt", "a").write(f"{name}\t{says}\n")
write("ends", "cannot have the name", section(7, b"\x40\1" + text("x") + b"\x79\1\0"), section(10, b"\0" + text("[resource-drop]thing") + b"\1\0"))
write("deep", "too deep", section(7, b"\x70\x7d", *[b"\x70" + type_(i) for i in range(101)]))
# twice: variants, so the size stays small. It is no error, only slow when each is looked at each time.
types = [b"\x71\2" + text("a") + b"\1\x7d\0" + text("b") + b"\1\x7d\0"] + [b"\x71\2" + text("a") + b"\1" + type_(i) + b"\0" + text("b") + b"\1" + type_(i) + b"\0" for i in range(90)]
open(sys.argv[1] + "/twice.wasm", "wb").write(start + bytes([1]) + leb(len(module)) + module + section(2, b"\0\0\0") + section(6, b"\0\2\1\0" + text("m"))
    + section(7, *types, b"\x40\1" + text("x") + type_(90) + b"\1\0") + section(10, b"\0" + text("say") + b"\1" + leb(91)) + section(8, b"\1\0\0\1\3\0"))
P
for f in "$out"/values/*.wat; do wasm-tools parse "$f" -o "${f%.wat}.wasm"; done
cargo build -q --release --locked --target wasm32-wasip2 --target-dir "$cache/converter/rust" --manifest-path "$here/shop/Cargo.toml"; cp "$cache/converter/rust/wasm32-wasip2/release/shop.wasm" "$out/shop-component.wasm"; shop="$out/shop-component.wasm"
tinygo="$cache/languages/tools/tinygo/tinygo/bin/tinygo"; sdk="$(ls -d "$cache"/languages/tools/wasi-sdk/*/bin/clang 2> /dev/null | tail -1 || true)"; others=""
if [ -x "$tinygo" ] && command -v go > /dev/null && "$tinygo" build -target=wasip2 -opt=2 -no-debug -o "$out/go.wasm" "$here/hello.go"; then others="$others go"; else echo "NOT TRIED go: needs go, and TinyGo, which test/Languages/run.sh brings" >&2; fi
if [ -n "$sdk" ] && "$sdk" --target=wasm32-wasip2 -Os -o "$out/c.wasm" "$here/hello.c"; then others="$others c"; else echo "NOT TRIED c: needs the WASI SDK, which test/Languages/run.sh brings" >&2; fi
[ -z "${FILL:-}" ] || { echo "$out"; exit 0; }

build converter WASM_NO_ASYNC "$here/Program.cs" "$here/Values.cs" "$here/Programs.cs" "$joined" "$converter"
converter() { bash "$out/converter" "$@"; }
if [ -n "$what" ] && [ "$what" != il2cpp ] && [ "$what" != size ]; then converter files "$out/join.wasm" "$out/wasi2.wasm" "$out/kept" 0 "$@"; exit; fi

# ---- what C# sees
converter values "$out/join.wasm" "$out/values" || code=1

# ---- the official tests of the Component Model. Left out: async. Wrong ones taken: rules about names, versions and visible types.
build official "WASM_CONVERTED WASM_PROPOSALS WASM_NO_ASYNC" "$core/test/Components/Program.cs" "$joined" "$converter"
for slices in "" 7; do
  CONVERTER="$out/join.wasm" SLICES=$slices bash "$out/official" "$(python3 "$core/test/Components/prepare.py")" > "$out/official.txt" || code=1; tail -3 "$out/official.txt" | cut -c1-300
  grep -qE ": 894 passed, .* 0 failed, .* 686 left out, 296 wrong ones taken" "$out/official.txt" || { echo "WRONG official tests: not 894, 686 and 296"; code=1; }
done

# ---- a shop, with the loader and without it, on the smallest build of the core that each one needs
join="$core/plugins/components/join/join.mjs"; node "$join" "$out/join.wasm" "$shop" "$out/wasi2.wasm" "$out/shop.wasm"; wasm-tools validate --features=wasm2 "$out/shop.wasm"
wasm-tools compose "$shop" -d "$out/wasi2.wasm" -o "$out/both.wasm" > "$out/compose.txt" 2>&1
build joined "$none WASM_NO_ASYNC" "$here/Game.cs" "$joined"; build loader "$none WASM_COMPONENTS WASM_NO_ASYNC" "$here/Game.cs"
for one in joined:shop loader:both; do name="${one%:*}"; bash "$out/$name" "$out/${one#*:}.wasm" "$out/shop" 3000 > "$out/$name.txt" 2> "$out/$name.time" || { code=1; cat "$out/$name.txt" "$out/$name.time"; }; echo "$name: $(tr '\n' ' ' < "$out/$name.time")"; done
diff "$out/loader.txt" "$out/joined.txt" && echo "shop: the module and the component give the same" || code=1

# ---- programs of other compilers, and those of the test suite
damaged=("$out/values/values.wasm" "$out/values/memories.wasm" "$shop")
hello() { mkdir "$out/files/$1"; converter program "$out/join.wasm" "$out/wasi2.wasm" "$out/$1.wasm" "$out/files/$1" > "$out/$1.txt" 2>&1 || true
  if [ "$(cat "$out/$1.txt")" = "$1 says hello world: written and read" ]; then echo "$1: right"; damaged+=("$out/$1.wasm"); else echo "WRONG $1: $(head -c 300 "$out/$1.txt")"; code=1; fi; }
for one in $others; do hello $one; done
converter programs "$out/join.wasm" "$out/wasi2.wasm" "$(python3 "$core/test/ComponentPrograms/prepare.py")" "$out/files" "$core/test/ComponentPrograms/known.txt" || code=1
# wasi:config, wasi:keyvalue and wasi:logging.
build more "WASM_CONVERTED WASM_NO_ASYNC" "$core/test/WasiMore/Program.cs" "$joined" "$converter" "$core"/plugins/components/host/Wasi{Config,KeyValue,Logging}.cs
CONVERTER="$out/join.wasm" bash "$out/more" $(FILL=1 "$core/test/WasiMore/run.sh" | tail -1) || code=1

# ---- slices, kept files and damaged ones
converter files "$out/join.wasm" "$out/wasi2.wasm" "$out/kept" 300 "${damaged[@]}" || code=1

if [ "$what" = size ]; then
  "$bench/arm64.sh"; export ARCH=arm64 OPT=-Os
  size() { # NAME TICKS SOURCE...: program and metadata of the whole game, each zipped
    local dll name="$1" ticks="$2"; shift 2; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "${ticks// /;}"; { echo "-define:${ticks// /;}"; printf '%s\n' "$@"; } > "$dll/main.rsp"
    size_of "$(il2cpp converter "$dll" "@$dll/main.rsp" Experimental)" | awk -v n="$name" '{ print n ": " $3 + $4 " bytes" }'; }
  size "the game with a module that it cannot call" "$none BARE" "$here/Game.cs"; size "with ConvertedComponent.cs" "$none WASM_NO_ASYNC" "$here/Game.cs" "$joined"; size "and with async" "$none" "$here/Game.cs" "$joined" "$core/plugins/components/host/ComponentTasks.cs"; size "with the loader for components" "$none WASM_COMPONENTS WASM_NO_ASYNC" "$here/Game.cs"
fi
exit $code
