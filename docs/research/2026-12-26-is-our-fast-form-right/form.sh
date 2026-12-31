#!/usr/bin/env bash
# form.sh [ONLY]: what the register code is made of: how many instructions an operation of WebAssembly becomes, what their numbers are, how often functions are called. For the core of 655f0dd9, before it had cells. It counts on .NET in a copy, so it needs no quiet machine and says nothing about time.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; modules="$("$here/modules.sh")"
copy="$(mktemp -d "$BENCH/build/form.XXXX")"; git -C "$project" archive 655f0dd9e src | tar -x -C "$copy"; mkdir "$copy/app"
cp "$bench/programs/Work.cs" "$here/form/Program.cs" "$project"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs "$copy/app/"; cp "$here/form/Form.cs" "$copy/src/PocketWasm/"
put() { python3 "$project/tools/find_code.py" "$copy/src/PocketWasm/$1" "$2" "$3"; }
put Compiler.cs "switch (op) { case Op.Unreachable: Emit(" "Form.Read(cn, op); switch (op) { case Op.Unreachable: Emit("
put Compiler.cs "f.Code = made;" "f.Code = made; Form.Made(f, made);"
put Interpreter.cs "ref Ins i = ref c[pc++];" "ref Ins i = ref c[pc++]; Form.Ran(c, f, pc - 1);"
put Interpreter.cs "c = f.Code; if (fp + f.Frame > s.Length)" "c = f.Code; Form.Called(f); if (fp + f.Frame > s.Length)"
cat > "$copy/app/app.csproj" <<'X'
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><InvariantGlobalization>true</InvariantGlobalization></PropertyGroup><ItemGroup><ProjectReference Include="../src/PocketWasm/PocketWasm.csproj" /></ItemGroup></Project>
X
dotnet build "$copy/app" -c Release -v q -nologo -clp:NoSummary -o "$copy/out" > "$copy/log" || { grep -m 5 error "$copy/log"; exit 1; }
dotnet "$copy/out/app.dll" "$modules" ${1:+"$1"}
