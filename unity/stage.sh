#!/usr/bin/env bash
# stage.sh OUT [ZIP]: the Unity package in the folder OUT, which is written anew: the sources of the core, the source generator for [Guest], the component, the importer, the page of settings, the samples, and a .meta file for everything.
# OUT can be MyGame/Packages/com.emindeniz99.csharp-wasm-core: Unity finds it there by itself. With ZIP also as a zip with that one folder in it, for the folder Packages of a project. Needs .NET 10 and Python 3.
set -euo pipefail
case "${1:-}" in ''|-*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
here="$(cd "$(dirname "$0")" && pwd)"; project="$(dirname "$here")"; out="$1"; name=com.emindeniz99.csharp-wasm-core
if [ -e "$out" ] && ! grep -qs "\"$name\"" "$out/package.json"; then echo "$out is there and is not this package" >&2; exit 1; fi
rm -rf "$out"; mkdir -p "$out/Runtime" "$out/Tools~"; out="$(cd "$out" && pwd)"
cp "$here/package.json" "$here/README.md" "$here/first-plugin.md" "$here/server.md" "$here/settings.md" "$here/THIRD-PARTY-NOTICES.md" "$out/"; cp "$project/LICENSE" "$out/"
cp "$project"/src/WasmCore/*.cs "$here/WasmCore.asmdef" "$out/Runtime/"
# Each assembly asks il2cpp for the checks of arrays by itself, so Checks.cs is in each.
# Nothing of these files is in a game without the symbol WASM_COMPONENTS.
mkdir "$out/Runtime/Components"; cp "$project"/src/WasmCore.Components/*.cs "$out/Runtime/Components/"
# The same with WASM_GUESTS. Unity runs the generator for this assembly and each one that refers to it. Built from a copy, for other builds of it that run now.
mkdir "$out/Runtime/Guests" "$out/Runtime/Analyzers"; cp "$project"/src/WasmCore.Guests/*.cs "$out/Runtime/Guests/"
built="$(mktemp -d)"; trap 'rm -rf "$built"' EXIT; cp "$project"/src/WasmCore.Guests/Generator/*.cs* "$built/"
dotnet build "$built" -c Release -p:DebugType=none -nologo -v q -clp:NoSummary -o "$built/bin" > "$built/log" || { cat "$built/log"; exit 1; }
cp "$built/bin/WasmCore.Guests.Generator.dll" "$out/Runtime/Analyzers/"
# Unity gives it to a game for a browser, and that takes of it only what C# calls: nothing without the symbol WASM_BROWSER.
mkdir "$out/Runtime/Browser"; cp "$here/Browser/WasmBrowser.jslib" "$out/Runtime/Browser/"
cp -R "$here/Components" "$here/Editor" "$out/"; cp "$project/src/WasmCore/Checks.cs" "$out/Components/"; cp "$project/tools/sign.mjs" "$out/Tools~/"
cp -R "$here/Samples" "$out/Samples~"; rm "$out/Samples~/build.sh"
# The event of the scripts' own sample, with the C# that goes with it. The names end in .txt so that no package for TypeScript takes them.
mkdir "$out/Samples~/Event/Script"; cp "$project/tools/scripts/csharp/Script.cs" "$project/tools/scripts/csharp/JzScript.cs" "$project/src/WasmCore/Checks.cs" "$out/Samples~/Event/Script/"
for file in offer.ts game.d.ts; do cp "$project/samples/scripts/$file" "$out/Samples~/Event/$file.txt"; done
cp "$project/plugins/wasi/wasi.c" "$out/Samples~/Wasi/wasi.c.txt"
# What C# has to know of QuickJS.
cp "$project/tools/scripts/csharp/Utf8.cs" "$project/samples/two-engines/QuickJs.cs" "$project/samples/two-engines/IScripts.cs" "$project/src/WasmCore/Checks.cs" "$out/Samples~/JavaScript/"
python3 -I "$here/meta.py" "$out" "$name" "${2:-}"
echo "$out: $(find "$out" -name '*.cs' | wc -l | tr -d ' ') source files"
