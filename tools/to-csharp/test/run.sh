#!/usr/bin/env bash
# run.sh {net|il2cpp} {spec 2.0|spec 3.0|spec own|random SEED COUNT [PARTS]|objects SEED COUNT [PARTS]|limits}: a test program of the core, where every module that it loads runs as C# that to-csharp wrote.
# objects: random modules with garbage collection. TICKS: defines, such as "WASM_NO_GC".
# net: with .NET. il2cpp: as Unity's il2cpp makes it, for Linux; bench/README.md of the project says what that needs. ARCH=arm64: with qemu.
# SLICES=1: calls that stop after some steps and go on.
# HALF=SEED: only about half of the functions, others for each SEED, so that both kinds call each other.
# The program is the core's own, unchanged. Only the constructor of Module gets one more line, which looks for the C# of the module.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mine="$(dirname "$here")"; project="$(cd "$mine/../.." && pwd)"
how=$1 test=$2; shift 2
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; work="$(mktemp -d "$cache/to-csharp.XXXX")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
ticks="${TICKS:+$TICKS;}WASM_COMPILED"
(flock 9; dotnet build "$mine" -c Release -v q -nologo -clp:NoSummary > "$work/tool.txt" || { grep -m 5 error "$work/tool.txt"; exit 1; }) 9> "$cache/to-csharp.lock"
cp -r "$mine/bin/Release/net10.0" "$work/tool"

write() { dotnet "$work/tool/to-csharp.dll" "$@"; }
case $test in
  spec) python3 "$project/test/Spec/prepare.py" "$1"; modules="$cache/tests-$1"; program=("$project/test/Spec/Program.cs" "$project/test/Slices.cs" "$project/test/Safety/Build.cs"); arguments=("$modules" -known "$project/test/Spec/known.txt") ;;
  random|objects) modules="$work/modules"; mkdir "$modules"; program=("$project/test/Random/Program.cs" "$project/test/Slices.cs"); arguments=("$work/random.txt")
    make=make.js; [ $test = random ] || make=objects.js; node --experimental-wasm-exnref "$project/test/Random/$make" "$1" "$2" "${3:-}" > "$work/random.txt"
    python3 - "$work/random.txt" "$modules" <<'PY'
import base64, sys
n = 0
for line in open(sys.argv[1]):
    p = line.rstrip("\n").split("\t")
    for one in p[2:] if p[0] in "MG" else []:
        n += 1
        open("%s/%06d.wasm" % (sys.argv[2], n), "wb").write(base64.b64decode(one))
PY
    ;;
  limits) program=("$here/Limits/Program.cs"); arguments=("$work/limits.wasm" "$("$project/bench/modules.sh")/plain.wasm" "$work/keeps.wasm" "$work/grows.wasm" "$work/late.wasm")
    # $wide: 300 variables from the memory, the call, and then all of them again.
    python3 - "$here/Limits/limits.wat" > "$work/limits.wat" <<'PY'
import sys
n = 300
body = "(local%s) (if (i32.eqz (local.get 0)) (then (return (i32.const 0)))) " % (" i32" * n)
body += "".join("(local.set %d (i32.load offset=%d (i32.const 0)))" % (i + 1, i * 4) for i in range(n))
body += "(i32.store (i32.const 4) (i32.const 0)) (call $wide (i32.sub (local.get 0) (i32.const 1)))"
body += "".join("(i32.add (local.get %d))" % (i + 1) for i in range(n)) + "(i32.add (i32.const 1))"
print(open(sys.argv[1]).read().replace("LOCALS", body))
PY
    wasm-tools parse "$work/limits.wat" -o "$work/limits.wasm"; for f in keeps grows late; do wasm-tools parse "$here/Limits/$f.wat" -o "$work/$f.wasm"; done ;;
esac
bash "$mine/core.sh" "$work/src"
if [ "$test" = limits ]; then
  write "$work/limits.wasm" "$work/src/Whole.cs" -class Whole; write "${arguments[1]}" "$work/src/Plain.cs" -class Plain; write "$work/keeps.wasm" "$work/src/Keeps.cs" -class Keeps; write "$work/late.wasm" "$work/src/Late.cs" -class Late
  write "$work/limits.wasm" "$work/src/Second.cs" -class Second -only "$(seq -s, 0 2 90)"; write "$work/limits.wasm" "$work/src/Other.cs" -class Other -only "$(seq -s, 1 2 90)"
else
python3 - "$work/src/Module.cs" <<'PY'
import sys
text, mark = open(sys.argv[1]).read(), "\t\t\t\tif (check) new Validator(this).Check();\n#endif\n"
assert text.count(mark) == 1
open(sys.argv[1], "w").write(text.replace(mark, mark + "\t\t\t\tAttached.To(this);\n"))
PY
write -many "$modules" "$work/src/made" "${HALF:-0}"
fi
if [ "$how" = net ]; then
  mkdir "$work/app"; cp "${program[@]}" "$work/app/"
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
  printf '%s\n' "-define:$ticks" "${program[@]}" > "$dll/files.rsp"
  app="$(il2cpp "to-csharp-$test" "$dll" "@$dll/files.rsp" Experimental)"; echo "$app"
  code=0; run "$app" "${arguments[@]}" || code=$?
fi
[ $code -ne 0 ] || rm -rf "$work"; [ $code -eq 0 ] || echo "$work"
exit $code
