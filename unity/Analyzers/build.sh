#!/usr/bin/env bash
# build.sh: makes PocketWasm.Guests.Generator.dll from ../../src/PocketWasm.Guests/Generator, and made.txt, which says of which sources and with which SDK. So who installs the package needs no .NET: ../stage.mjs takes this DLL, and refuses it when the sources are others.
# CHECK=1 writes nothing and fails when the DLL in the repository is not what comes out. Another SDK of .NET can make another DLL of the same sources: then only the sources are compared, and on GitHub, where CI is set and mise.lock says which SDK, that is a failure.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; from="$here/../../src/PocketWasm.Guests/Generator"; dll=PocketWasm.Guests.Generator.dll
# Built from a copy, for other builds of it that run now. PathMap: the same bytes in each folder.
built="$(mktemp -d)"; trap 'rm -rf "$built"' EXIT; mkdir "$built/in"; cp "$from"/*.cs "$from"/*.csproj "$built/in/"
(cd "$built/in" && dotnet build -c Release -nologo -v q -clp:NoSummary -p:DebugType=none -p:ContinuousIntegrationBuild=true "-p:PathMap=$built/in=/generator" -o "$built/bin") > "$built/log" || { cat "$built/log"; exit 1; }
sdk="$(cd "$built/in" && dotnet --version)"
sources="$(cd "$built/in" && node -e 'const f = require("fs"), h = require("crypto").createHash("sha256"); for (const one of f.readdirSync(".").filter(one => /\.(cs|csproj)$/.test(one)).sort()) h.update(one + "\n").update(f.readFileSync(one)); console.log(h.digest("hex"))')"
printf 'sources %s\nsdk %s\n' "$sources" "$sdk" > "$built/made.txt"
if [ -z "${CHECK:-}" ]; then cp "$built/bin/$dll" "$built/made.txt" "$here/"; wc -c "$here/$dll"; exit; fi
grep -qx "sources $sources" "$here/made.txt" || { echo "the source generator has changed since its DLL was made: unity/Analyzers/build.sh"; exit 1; }
grep -qx "sdk $sdk" "$here/made.txt" || { echo "NOT COMPARED: the DLL of the generator is made with $(grep sdk "$here/made.txt"), and this is $sdk"; [ -z "${CI:-}" ]; exit; }
cmp "$built/bin/$dll" "$here/$dll" || { echo "$dll is not what its sources give here"; exit 1; }
