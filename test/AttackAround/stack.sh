#!/usr/bin/env bash
# stack.sh net|mono|x64|arm64|web [-O3|-Os|-O0]: what each way that calls itself, or goes from C# into a module and back, takes of the thread's own stack: at most, and for one turn. x64 and arm64: as Unity's il2cpp makes it, -O0 for a debug build, arm64 with qemu; bench/README.md says what that needs.
# web: only builds the program for a browser, with WEB=js or wasm, and prints the folders of the program and of the modules; web-stack.mjs beside this file asks it.
# HOLD=KB: goes along each way as deep as the limits allow on a thread with so much stack, each in a process of its own, and says which ones end the process. NESTING and NATIVE: other values for Limits.Nesting and Limits.NativeStack. WAYS: a part of the names.
# Without qemu it takes a minute after the first build. The size that new Thread gets does nothing in IL2CPP for Linux, so ulimit -s says it.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/around"; mkdir -p "$cache"; how=${1:-net}; export OPT="${2:--O3}" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
work="$(mktemp -d "$cache/stack.XXXX")"; mkdir "$work/modules"; ticks="WASM_SIGNATURES;WASM_COMPILED"
for f in frames deep; do python3 "$here/scripts/$f.py" > "$work/$f.wat"; done
for f in "$here"/modules/stack/*.wat "$work"/{frames,deep}.wat; do wasm-tools parse "$f" -o "$work/modules/$(basename "$f" .wat).wasm"; done
cp "$("$core/bench/modules.sh")/quickjs.wasm" "$work/modules/"
[ -d "$core/tools/scripts/node_modules/jz" ] || npm ci --prefix "$core/tools/scripts" --ignore-scripts --no-audit --no-fund >&2
NODE_NO_WARNINGS=1 node "$core/tools/scripts/build.mjs" "$here/modules/values.ts" -o "$work/modules/values.wasm" >&2
dotnet build "$core/tools/to-csharp" -c Release -v q -nologo -clp:NoSummary -o "$work/tool" >&2
# The last function stays with the interpreter.
dotnet "$work/tool/to-csharp.dll" "$work/modules/frames.wasm" "$work/Frames.cs" -class Frames -only 1-14 >&2
sources=("$core"/src/WasmCore/*.cs "$work/Frames.cs" "$core"/tools/scripts/csharp/*.cs "$core"/plugins/languages/{Emscripten,Calls}.cs)
case $how in
  net) mkdir "$work/app"; { echo "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><AllowUnsafeBlocks>true</AllowUnsafeBlocks><TieredCompilation>false</TieredCompilation><EnableDefaultCompileItems>false</EnableDefaultCompileItems><InvariantGlobalization>true</InvariantGlobalization><DefineConstants>\$(DefineConstants);$ticks</DefineConstants></PropertyGroup><ItemGroup>"
      for f in "${sources[@]}" "$here/StackPart.cs"; do echo "<Compile Include=\"$f\" />"; done; echo "</ItemGroup></Project>"; } > "$work/app/app.csproj"
    dotnet build "$work/app" -c Release -v q -nologo -clp:NoSummary -o "$work/bin" > "$work/log.txt" || { grep -m 5 error "$work/log.txt"; exit 1; }; run=(dotnet "$work/bin/app.dll") ;;
  mono) library=/usr/lib/mono/4.5; sdk="$(dirname "$(realpath "$(command -v dotnet)")")"; csc="$(find "$sdk"/sdk -path '*/Roslyn/bincore/csc.dll' | sort -V | tail -1)"
    dotnet "$csc" -nologo -noconfig -nostdlib -unsafe -optimize+ -langversion:9.0 -warn:0 "-define:MONO;$ticks" -r:$library/mscorlib.dll -r:$library/System.dll -r:$library/System.Core.dll "-out:$work/app.exe" "${sources[@]}" "$here/StackPart.cs"; run=(mono "$work/app.exe") ;;
  web) export WEB="${WEB:-js}" KEEP=1; . "$core/bench/common.sh"; "$bench/unity.sh" >&2; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; csc "$dll" -target:library "-define:$ticks" "-out:$dll/WasmCore.dll" "${sources[@]}"
    printf '%s\n' -unsafe "-define:WEB;$ticks" "$here/StackPart.cs" > "$dll/files.rsp"; il2cpp stack "$dll" "@$dll/files.rsp" Experimental; echo "$work/modules"; exit ;;
  x64 | arm64) export ARCH=$how KEEP=1; . "$core/bench/common.sh"; "$bench/unity.sh" >&2; [ $how = x64 ] || "$bench/arm64.sh" >&2
    dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; csc "$dll" -target:library "-define:$ticks" "-out:$dll/WasmCore.dll" "${sources[@]}"
    printf '%s\n' -unsafe "-define:$ticks" "$here/StackPart.cs" > "$dll/files.rsp"; app="$(il2cpp stack "$dll" "@$dll/files.rsp" Experimental)"; echo "$app" >&2; run=("$app/app")
    [ $how = x64 ] || run=("$BENCH/arm64/usr/bin/qemu-aarch64" -L "$BENCH/arm64/usr/aarch64-linux-gnu" "$app/app") ;;
esac
if [ -z "${HOLD:-}" ]; then ulimit -s 65536; "${run[@]}" measure "${WAYS:-}" "$work/modules"; exit; fi
ulimit -s "$HOLD"; code=0
while read -r way; do
  [[ "$way" = *"${WAYS:-}"* ]] || continue
  said="$("${run[@]}" hold "${NESTING:-250}" "${NATIVE:-524288}" "$way" "$work/modules" 2> /dev/null)" && echo "holds on $HOLD KB: $way: ${said#HELD }" || { code=1; echo "ENDS THE PROCESS on $HOLD KB: $way"; }
done < <("${run[@]}" names x)
exit $code
