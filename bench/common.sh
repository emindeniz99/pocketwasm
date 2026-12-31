# shellcheck shell=bash
# common.sh, for the other scripts of this folder.
# BENCH: where downloads and builds go, outside the repository. Nothing in it may be published: it holds Unity's code.
# A build has a folder named after what it is made of, so nothing is built twice and nothing deleted.
bench="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; project="$(dirname "$bench")"
export BENCH="${BENCH:-$HOME/.cache/pocketwasm-bench}"; mkdir -p "$BENCH/build" "$BENCH/nuget"; BENCH="$(cd "$BENCH" && pwd)"
UNITY="${UNITY:-$BENCH/unity}"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
command -v sha256sum > /dev/null || sha256sum() { shasum -a 256 "$@"; }  # macOS
for tool in dotnet clang ld.lld ninja llvm-strip llvm-size curl python3; do command -v $tool > /dev/null || { echo "$tool is missing (the SDK of .NET 10; Ubuntu: apt-get install clang lld ninja-build llvm)" >&2; exit 2; }; done

package() { # NuGet name, version, sha256: prints its folder
  local to="$BENCH/nuget/$1.$2" file="$BENCH/nuget/$1.$2.zip"
  [ -f "$file" ] || curl -sSfo "$file" "https://api.nuget.org/v3-flatcontainer/$1/$2/$1.$2.nupkg"
  echo "$3  $file" | sha256sum -c --quiet >&2 || return 1
  [ -d "$to" ] || python3 -I -c 'import sys, zipfile; zipfile.ZipFile(sys.argv[1]).extractall(sys.argv[2])' "$file" "$to"
  echo "$to"
}

csc() { # Unity's compiler as a project of Unity 6 calls it. A folder with DLLs, then the arguments
  local dlls="$1"; shift
  # shellcheck disable=SC2046 # one argument per reference
  local for="UNITY_STANDALONE;UNITY_STANDALONE_LINUX"; [ -z "${WEB:-}" ] || for="UNITY_WEBGL"
  dotnet "$UNITY/DotNetSdkRoslyn/csc.dll" -nologo -noconfig -nostdlib -langversion:9.0 -optimize+ -deterministic -warn:0 \
    "-define:UNITY_5_3_OR_NEWER;UNITY_2021_3_OR_NEWER;UNITY_2022_1_OR_NEWER;UNITY_6000_0_OR_NEWER;$for;ENABLE_IL2CPP;NETSTANDARD;NETSTANDARD2_1" \
    "-r:$UNITY/NetStandard/ref/2.1.0/netstandard.dll" $(find "$UNITY/NetStandard/compat/2.1.0/shims" "$dlls" -name '*.dll' | sed 's/^/-r:/') "$@"
}

unity() { # a program of Unity, its arguments. UnityLinker crashes now and then (SIGSEGV), and not with the same call again: so once more after a crash
  local name="$1" code=0; shift
  "$UNITY/il2cpp/build/deploy/$name" "$@" || code=$?
  [ $code -gt 128 ] || return $code
  echo "$name crashed ($code), once more" >&2; "$UNITY/il2cpp/build/deploy/$name" "$@"
}

sources() { find "$1" -name '*.cs' -not -path '*/obj/*' -not -path '*/bin/*' | LC_ALL=C sort; }

# generator: builds the generator for [Guest] and prints the argument of the compiler for it.
generator() {
  local out="$BENCH/build/generator-$(cat "$project"/src/PocketWasm.Guests/Generator/*.cs* | sha256sum | cut -c1-12)"
  [ -f "$out/PocketWasm.Guests.Generator.dll" ] || dotnet build "$project/src/PocketWasm.Guests/Generator" -c Release -v q -nologo -clp:NoSummary -o "$out" >&2
  echo "-analyzer:$out/PocketWasm.Guests.Generator.dll"
}

# library FOLDER DEFINES: src/PocketWasm with Unity's compiler into FOLDER/PocketWasm.dll, and src/PocketWasm.Components with it when WASM_COMPONENTS is there, src/PocketWasm.Guests when WASM_GUESTS is. DEFINES: the ticks, such as "WASM_NO_VALIDATOR;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD".
library() {
  # shellcheck disable=SC2046 # one argument per file
  mkdir -p "$1"; csc "$1" -target:library "-define:${2:-NONE}" "-out:$1/PocketWasm.dll" $(sources "$project/src/PocketWasm") $([[ "${2:-}" != *WASM_COMPONENTS* ]] || sources "$project/src/PocketWasm.Components") $([[ "${2:-}" != *WASM_GUESTS* ]] || sources "$project/src/PocketWasm.Guests" | grep -v /Generator/)
}

# il2cpp NAME DLLS MAIN LEVEL [link.xml]: a program of a C# file and a folder of DLLs, by Unity's linker and il2cpp. Prints the folder: app and Data. ARCH: x64 (without it) or arm64, which needs arm64.sh.
# LEVEL: the linker's name of the stripping level, Minimal (IL2CPP's default) to Experimental (High). OPT: -O3 (without it) or Android's -Os.
# The program gets Checks.cs of the core, as a game that copied files of plugins has it, unless MAIN names one.
# FLAGS, LINK: more for clang and for the linker, see build.py.
# CONVERT: more for il2cpp itself, such as --generics-option=EnableFullSharing.
# WEB: js or wasm, a program for a browser instead, app.js and app.wasm, with what web.sh brings; where exceptions go is the difference. bench/web.mjs runs it.
# CHECKS=off: without il2cpp's switches for null and for the bounds of arrays, as Unity builds for WebGL when a game leaves "Enable Exceptions" as it is. Then only code that asks for the checks has them: src/PocketWasm/Checks.cs.
il2cpp() {
  local dlls="$2" main="$3" level="$4" xml="${5:-}" dll args hash out checks=(--emit-null-checks --enable-array-bounds-check)
  [ "${CHECKS:-on}" = on ] || checks=()
  local linker=(--platform=Linux --architecture=x64) converter=(--platform=Linux --architecture="${ARCH:-x64}")
  [ -z "${WEB:-}" ] || { linker=(--platform=WebGL --architecture=EmscriptenJavaScript); converter=("${linker[@]}"); }
  hash="$({ cat "$dlls"/*.dll "$project/src/PocketWasm/Checks.cs" "${main#@}" $xml "$bench/build.py"; [ "${main#@}" = "$main" ] || grep "^/" "${main#@}" | xargs cat; echo "$level ${OPT:-} ${ARCH:-x64}${FLAGS:+ $FLAGS}${LINK:+ $LINK}${CONVERT:+ $CONVERT}${HEAP:+ $(sha256sum < "$HEAP")}"; [ ${#checks[@]} -gt 0 ] || echo off; [ -z "${WEB:-}" ] || { echo "$WEB ${STACK:-} ${LINK:-}"; cat "$bench/web.py"; }; } | sha256sum | cut -c1-12)"
  out="$BENCH/build/$1-$hash"; echo "$out"
  if [ ! -f "$out/made" ]; then
    mkdir -p "$out/in"
    local own=("$project/src/PocketWasm/Checks.cs"); ! grep -qs '/Checks\.cs$' "${main#@}" || own=()
    csc "$dlls" -target:exe "-out:$out/in/app.exe" "$main" "${own[@]}" > "$out/log" || { head -5 "$out/log" >&2; return 1; }
    args=(--out="$out/linked" --search-directory="$out/in" --include-directory="$out/in" --dotnetruntime=il2cpp --dotnetprofile=unityaot-linux --use-editor-options
      --rule-set="$level" "${linker[@]}" --include-link-xml="$out/app.xml" --include-unity-root-assembly="$out/in/app.exe")
    echo '<linker><assembly fullname="app" preserve="all"/></linker>' > "$out/app.xml"
    [ -z "$xml" ] || args+=(--include-link-xml="$xml")
    for dll in "$dlls"/*.dll; do [ ! -f "$dll" ] || args+=(--include-unity-root-assembly="$out/in/$(basename "$dll")"); done
    cp "$UNITY"/MonoBleedingEdge/lib/mono/unityaot-linux/*.dll "$UNITY"/MonoBleedingEdge/lib/mono/unityaot-linux/Facades/*.dll "$out/in/"
    find "$dlls" -name '*.dll' -exec cp {} "$out/in/" \;
    for dll in "$out"/in/*; do args+=(--allowed-assembly="$dll"); done
    unity UnityLinker "${args[@]}" > "$out/log" 2>&1 || { tail -20 "$out/log" >&2; return 1; }
    unity il2cpp --convert-to-cpp --directory="$out/linked" --generatedcppdir="$out/cpp" --data-folder="$out/Data" \
      --dotnetprofile=unityaot-linux "${converter[@]}" "${checks[@]}" ${CONVERT:-} > "$out/log" 2>&1 || { tail -20 "$out/log" >&2; return 1; }
    [ ${#checks[@]} -gt 0 ] || python3 -I "$bench/unchecked.py" "$out/cpp" >&2 || return 1
  fi
  [ ! -f "$out/made" ] || return 0
  if [ -n "${WEB:-}" ]; then
    python3 "$bench/web.py" "$BENCH/6000.0" "$out/cpp" "$out" "$BENCH/build/libil2cpp-web-$WEB${OPT:-}" $([ "$WEB" != wasm ] || echo new) > "$out/log" 2>&1 || { grep -m 5 -A 3 'error:' "$out/log" >&2 || tail -5 "$out/log" >&2; return 1; }
  else python3 "$bench/build.py" "$UNITY/il2cpp" "$out/cpp" "$out" "$BENCH/build/libil2cpp-${ARCH:-x64}${OPT:-}${FLAGS:+-$(sha256sum <<< "$FLAGS${HEAP:+ $(cat "$HEAP")}" | cut -c1-8)}" "${ARCH:-x64}" "$BENCH/arm64" > "$out/log" 2>&1 || { grep -m 5 -A 3 'error:' "$out/log" >&2 || tail -5 "$out/log" >&2; return 1; }; fi
  touch "$out/made"
  # 60 of 75 MB, and a size table makes dozens of builds. KEEP=1 leaves them, to read the C++.
  [ -n "${KEEP:-}" ] || rm -r "${out:?}/in" "${out:?}/cpp" "${out:?}/obj" "${out:?}/linked"
}

# run FOLDER ARGUMENTS: runs the program of a folder, with qemu when it is for ARM64.
run() {
  # BEFORE: a script that runs it. STACK: KB for the stack of each thread. IL2CPP for Linux does not look at the size that new Thread gets.
  local app="$1/app" how=(${BEFORE:-}); shift
  [ "${ARCH:-x64}" = x64 ] || how+=("$BENCH/arm64/usr/bin/qemu-aarch64" -L "$BENCH/arm64/usr/aarch64-linux-gnu")
  ([ -z "${STACK:-}" ] || ulimit -s "$STACK"; cd "$(dirname "$app")" && "${how[@]}" "$app" "$@")
}

size_of() { # the folder of il2cpp: machine code, metadata, and the compressed bytes of program and metadata, in one line. With WEB others, see there
  local out="$1"
  if [ -n "${WEB:-}" ]; then # the bytes of .wasm, .js and metadata, then each with gzip 9, then each with Brotli 11
    node -e 'const z = require("zlib"), all = process.argv.slice(1).map(x => require("fs").readFileSync(x)); console.log(...all.map(x => x.length), ...all.map(x => z.gzipSync(x, { level: 9 }).length), ...all.map(x => z.brotliCompressSync(x).length))' "$out/app.wasm" "$out/app.js" "$(find "$out/Data" -name global-metadata.dat)"; return; fi
  llvm-strip --strip-unneeded -o "$out/stripped" "$out/app"
  python3 -I -c '
import os, sys, zlib
program, metadata, code = sys.argv[1:]
print(code, os.path.getsize(metadata), *(len(zlib.compress(open(f, "rb").read(), 9)) for f in (program, metadata)))' \
    "$out/stripped" "$(find "$out/Data" -name global-metadata.dat)" "$(llvm-size -A "$out/stripped" | awk '$1 == ".text" || $1 == "il2cpp" { t += $2 } END { print t }')"
}
