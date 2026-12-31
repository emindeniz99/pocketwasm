#!/usr/bin/env bash
# compiled.sh NAME FILE.wasm SCRIPT [SHARE]: an engine of plugins/guests as C# of tools/to-csharp: the functions in which SHARE percent of the steps ran, 99, in the games of SCRIPT. Prints what run.sh prints, and what the C# adds to a game for ARM64 with -Os.
# PROFILE=FILE: by this profile, such as plugins/guests/engines/quickjs.profile, and not by one of the games alone.
# BRIDGE=1, after bench/guests.sh: bench/programs/Guests.cs, what a call costs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"; "$bench/unity.sh"; name="$1"; script="$(realpath "$3")"; tool="$project/tools/to-csharp"; work="$(mktemp -d "$BENCH/engines-compiled.XXXX")"; cp "$2" "$work/engine.wasm"
mkdir "$work/profile" "$work/src" "$work/dll" "$work/plain"; cp "$project"/src/PocketWasm/*.cs "$here/Engines.cs" "$work/profile/"
echo '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><DefineConstants>$(DefineConstants);WASM_PROFILE</DefineConstants></PropertyGroup></Project>' > "$work/profile/profile.csproj"
dotnet build "$work/profile" -c Release -v q -nologo -clp:NoSummary -o "$work/profile/out" > "$work/log" || { grep -m 5 error "$work/log"; exit 1; }
if [ -n "${PROFILE:-}" ]; then cp "$PROFILE" "$work/engine.wasm.profile"; else dotnet "$work/profile/out/profile.dll" "$name" "$work/engine.wasm" "$script" > /dev/null; fi
dotnet build "$tool" -c Release -v q -nologo -clp:NoSummary > "$work/log" || { grep -m 5 error "$work/log"; exit 1; }
cp "$project"/src/PocketWasm/*.cs "$work/src/"; dotnet "$tool/bin/Release/net10.0/to-csharp.dll" "$work/engine.wasm" "$work/src/Made.cs" -class Made -profile "$work/engine.wasm.profile" -share "${4:-99}"
# shellcheck disable=SC2046 # one argument per file
made() { csc "$1" -target:library "-define:$2" "-out:$1/PocketWasm.dll" $(sources "$3") $([[ "$2" != *WASM_GUESTS* ]] || sources "$project/src/PocketWasm.Guests" | grep -v /Generator/) > "$work/log" || { head -5 "$work/log"; exit 1; }; }
if [ -n "${BRIDGE:-}" ]; then
  cp "$bench/programs/Guests.cs" "$work/"; python3 "$project/tools/find_code.py" "$work/Guests.cs" "var module = new Module(File.ReadAllBytes(file));" "var module = new Module(File.ReadAllBytes(file)); Made.Attach(module);"
  made "$work/dll" "WASM_COMPILED;WASM_GUESTS" "$work/src"; { echo "-define:WASM_COMPILED"; generator; echo "$work/Guests.cs"; } > "$work/main.rsp"; app="$(il2cpp "engines-bridge-$name" "$work/dll" "@$work/main.rsp" Experimental)"
  cd "$(dirname "$app/app")"; taskset -c "$(($(nproc) - 1))" "$app/app" "$BENCH/build/guests/plugin.wasm" "$BENCH/build/guests/quickjs.wasm" "$work/engine.wasm" "$("$bench/modules.sh")/quickjs.wasm" "$BENCH/build/guests/typed.wasm" lua; exit
fi
made "$work/dll" WASM_COMPILED "$work/src"; echo "-define:WASM_COMPILED" > "$work/main.rsp"; echo "$here/Engines.cs" >> "$work/main.rsp"
app="$(OPT=-O3 il2cpp "engines-compiled-$name" "$work/dll" "@$work/main.rsp" Minimal)"; for _ in $(seq "${TIMES:-3}"); do if [ -n "${WEB:-}" ]; then node "$bench/web.mjs" "$app" --files "$work/engine.wasm" --files "$script" -- "$name" "$work/engine.wasm" "$script"; else taskset -c "$(($(nproc) - 1))" "$app/app" "$name" "$work/engine.wasm" "$script"; fi; done
[ -z "${WEB:-}" ] || exit 0
"$bench/arm64.sh"; echo "public static class Made { public static bool Attach(PocketWasm.Module m) { return false; } }" > "$work/plain/Made.cs"; cp "$project"/src/PocketWasm/*.cs "$work/plain/"; mkdir "$work/plain-dll"; made "$work/plain-dll" WASM_COMPILED "$work/plain"
size() { size_of "$(ARCH=arm64 OPT=-Os il2cpp "$1" "$2" "@$work/main.rsp" Minimal)"; }
paste -d' ' <(size "engines-compiled-$name" "$work/dll") <(size engines-plain "$work/plain-dll") | awk '{ printf "  the C# adds %d KB for ARM64 with -Os, %d KB zipped\n", ($1 - $5 + $2 - $6) / 1024, ($3 - $7 + $4 - $8) / 1024 }'
