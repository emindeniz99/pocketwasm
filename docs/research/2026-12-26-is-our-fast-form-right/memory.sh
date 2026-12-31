#!/usr/bin/env bash
# memory.sh NAME=FOLDER...: how many bytes the translated code of all functions of a module takes, as the store counts it, on .NET. FOLDER: a checkout of this project.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; modules="$("$here/modules.sh")"
[ $# -gt 0 ] || set -- "now=$project"; work="$(mktemp -d "$BENCH/build/memory.XXXX")"
for one in "$@"; do
  at="$work/${one%%=*}"; mkdir -p "$at"
  cat > "$at/app.csproj" <<X
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup><ItemGroup><ProjectReference Include="$(cd "${one#*=}" && pwd)/src/PocketWasm/PocketWasm.csproj" /></ItemGroup></Project>
X
  cat > "$at/Program.cs" <<'C'
using System; using System.IO; using PocketWasm;
foreach (string name in new[] { "quickjs-alone", "lua", "offer", "daily", "wheel", "questions", "hunt" })
{
    var i = new Instance(new Module(File.ReadAllBytes(args[0] + "/" + name + ".wasm")), new Imports { MissingFunctionsTrap = true });
    long before = i.Store.BytesUsed; while (!i.Prepare(1000)) { }
    Console.WriteLine(args[1] + " | " + name + " | " + (i.Store.BytesUsed - before) / 1024 + " KB");
}
C
  dotnet run -c Release --project "$at" -- "$modules" "${one%%=*}"
done
