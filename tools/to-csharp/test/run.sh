#!/usr/bin/env bash
# run.sh {net|il2cpp} {spec 2.0|spec 3.0|spec own|random SEED COUNT [PARTS]}: a test program of the core, where every module that it loads runs as C# that to-csharp wrote.
# net: with .NET. il2cpp: as Unity's il2cpp makes it, for Linux; bench/README.md of the project says what that needs. ARCH=arm64: with qemu.
# The program is the core's own, unchanged. Only the constructor of Module gets one more line, which looks for the C# of the module.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mine="$(dirname "$here")"; project="$(cd "$mine/../.." && pwd)"
how=$1 test=$2; shift 2
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; work="$(mktemp -d "$cache/to-csharp.XXXX")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
ticks="WASM_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS"
(flock 9; bash "$mine/core.sh" "$mine/obj/core"; dotnet build "$mine" -c Release -v q -nologo -clp:NoSummary > "$work/tool.txt" || { grep -m 5 error "$work/tool.txt"; exit 1; }) 9> "$cache/to-csharp.lock"
cp -r "$mine/bin/Release/net10.0" "$work/tool"

case $test in
  spec) python3 "$project/test/Spec/prepare.py" "$1"; modules="$cache/tests-$1"; program="$project/test/Spec/Program.cs"; arguments=("$modules" -known "$project/test/Spec/known.txt") ;;
  random) modules="$work/modules"; mkdir "$modules"; program="$project/test/Random/Program.cs"; arguments=("$work/random.txt")
    node --experimental-wasm-exnref "$project/test/Random/make.js" "$1" "$2" "${3:-}" > "$work/random.txt"
    python3 - "$work/random.txt" "$modules" <<'PY'
import base64, sys
n = 0
for line in open(sys.argv[1]):
    p = line.rstrip("\n").split("\t")
    for one in p[2:] if p[0] == "M" else []:
        n += 1
        open("%s/%06d.wasm" % (sys.argv[2], n), "wb").write(base64.b64decode(one))
PY
    ;;
esac
bash "$mine/core.sh" "$work/src"
python3 - "$work/src/Module.cs" <<'PY'
import sys
text, mark = open(sys.argv[1]).read(), "\t\t\t\tif (check) new Validator(this).Check();\n#endif\n"
assert text.count(mark) == 1
open(sys.argv[1], "w").write(text.replace(mark, mark + "\t\t\t\tAttached.To(this);\n"))
PY
dotnet "$work/tool/to-csharp.dll" -many "$modules" "$work/src/made"
if [ "$how" = net ]; then
  mkdir "$work/app"; cp "$program" "$work/app/"
  cat > "$work/app/app.csproj" <<X
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization>
<DefineConstants>\$(DefineConstants);$ticks</DefineConstants><DebugType>none</DebugType></PropertyGroup><ItemGroup><Compile Include="../src/**/*.cs" /></ItemGroup></Project>
X
  dotnet build "$work/app" -c Release -v q -nologo -clp:NoSummary -o "$work/out" > "$work/build.txt" || { grep -m 10 error "$work/build.txt" | sort -u; exit 1; }
  code=0; dotnet "$work/out/app.dll" "${arguments[@]}" || code=$?
else
  . "$project/bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
  csc "$dll" -target:library "-define:$ticks" "-out:$dll/WasmCore.dll" $(sources "$work/src") > "$work/build.txt" || { head -5 "$work/build.txt"; exit 1; }
  printf '%s\n' "-define:$ticks" "$program" > "$dll/files.rsp"
  app="$(il2cpp "to-csharp-$test" "$dll" "@$dll/files.rsp" Experimental)"; echo "$app"
  code=0; run "$app" "${arguments[@]}" || code=$?
fi
[ $code -ne 0 ] || rm -rf "$work"; [ $code -eq 0 ] || echo "$work"
exit $code
