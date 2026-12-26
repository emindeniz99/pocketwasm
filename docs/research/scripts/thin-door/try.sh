#!/usr/bin/env bash
# try.sh: the tests of test/Wasi over the thin door. CUT="SEED CHANGES": Cut.cs in their place.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$(cd "$here/../../../.." && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; work="$(mktemp -d "$cache/thin.XXXX")"
clang --target=wasm32 -Os -nostdlib -ffreestanding -mbulk-memory -Wall -Wno-logical-op-parentheses -Wno-bitwise-op-parentheses -Wl,--no-entry -Wl,-z,stack-size=8192 -Wl,--strip-all -o "$work/files.wasm" "$here/files.c"
mkdir "$work/src"; cp "$project"/src/WasmCore/*.cs "$project/test/Safety/Build.cs" "$work/src/"; cp "$project/test/Wasi/Program.cs" "$work/src/Tests.cs"
rm "$work/src/Files.cs"; cp "$here/Services.cs" "$here/Cut.cs" "$work/src/"
sed -i 's/ervices\.AddTo(/ervices.AddAll(/; s/ }\.AddTo(new Imports/ }.AddAll(new Imports/' "$work/src/Tests.cs"
python3 - "$work" <<'P'
import re, sys
p = sys.argv[1] + "/src/Tests.cs"; t = open(p).read()
t, n = re.subn(r"(static int Main\(string\[\] \w+\)\s*\{)", r'\1 Services.Shipped = new Module(File.ReadAllBytes("%s/files.wasm"));' % sys.argv[1], t); assert n == 1
# Each part by itself: some open the files on the disk, which this shape has not.
t, n = re.subn(r"\n        (Paths|Files|Ends|Fails|Damaged|Torn|Full|Limited|Room|Costs|Preview1|Streams|Linking)\((plugin)?\);", r'\n        { int had = tests, bad = wrong; try { \1(\2); } catch (Exception e) { Console.WriteLine("ENDED \1: " + e.GetType().Name + " " + e.Message + e.StackTrace.Substring(0, 160)); wrong++; } Console.WriteLine("part \1: " + (tests - had) + " tests, " + (wrong - bad) + " wrong"); }', t); assert n == 13
t = t.replace("sealed class App", "public sealed class App").replace("static class Program", "static partial class Program")
t = t.replace("var plugin = new Module(File", 'if (a.Length == 3 && a[0] == "cut") return Cut.Run(New(), int.Parse(a[1]), int.Parse(a[2])); var plugin = new Module(File').replace("folder = a[2];", 'folder = a[0] == "cut" ? Path.GetTempPath() + "/thin" + Guid.NewGuid().ToString("N") : a[2]; Directory.CreateDirectory(folder);')
open(p, "w").write(t)
P
cat > "$work/thin.csproj" <<'P'
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization><DefineConstants>$(DefineConstants);THIN_TEST</DefineConstants><NoWarn>CS1591;CS1573</NoWarn></PropertyGroup></Project>
P
dotnet build "$work" -c Release -v q -nologo -clp:NoSummary -o "$work/out" > "$work/build.txt" || { grep -m 10 error "$work/build.txt" | sort -u | cut -c1-250; exit 1; }
if [ -n "${CUT:-}" ]; then dotnet "$work/out/thin.dll" cut $CUT; exit; fi
read -ra arguments <<< "$(FILL=1 "$project/test/Wasi/run.sh")"; echo "$work" >&2
"$project/test/Wasi/small.sh" dotnet "$work/out/thin.dll" "${arguments[@]}"
