#!/usr/bin/env bash
# stage.sh OUT [ZIP]: the Unity package in the folder OUT, which is written anew: the sources of the core, the component, the importer, the page of settings, the samples, and a .meta file for everything.
# OUT can be MyGame/Packages/com.emindeniz99.csharp-wasm-core: Unity finds it there by itself. With ZIP also as a zip with that one folder in it, for the folder Packages of a project. Needs Python 3.
set -euo pipefail
case "${1:-}" in ''|-*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
here="$(cd "$(dirname "$0")" && pwd)"; project="$(dirname "$here")"; out="$1"; name=com.emindeniz99.csharp-wasm-core
if [ -e "$out" ] && ! grep -qs "\"$name\"" "$out/package.json"; then echo "$out is there and is not this package" >&2; exit 1; fi
rm -rf "$out"; mkdir -p "$out/Runtime" "$out/Tools~"; out="$(cd "$out" && pwd)"
cp "$here/package.json" "$here/README.md" "$here/THIRD-PARTY-NOTICES.md" "$out/"; cp "$project/LICENSE" "$out/"
cp "$project"/src/WasmCore/*.cs "$here/WasmCore.asmdef" "$out/Runtime/"
cp -R "$here/Components" "$here/Editor" "$out/"; cp "$project/tools/sign.mjs" "$out/Tools~/"
# The symbols of the core switch a part on. A Unity project has all parts unless it leaves them out, so each file that asks for WASM_SIMD begins with "on, without WASM_NO_SIMD".
# The parts are those of the page. Saved states have no symbol in the core: they are the whole of two files.
for part in $(sed -n 's/.*Symbol = "WASM_NO_\([A-Z_]*\)".*/\1/p' "$here/Editor/WasmSettings.cs"); do
  { grep -rlE --include='*.cs' "#(if|elif) .*\bWASM_$part\b" "$out/Runtime" "$out/Components" "$out/Editor" || true; } | while IFS= read -r file; do
    { printf '#if !WASM_NO_%s\n#define WASM_%s\n#endif\n' "$part" "$part"; cat "$file"; } > "$out/part"; mv "$out/part" "$file"
  done
done
for file in Snapshot SavedStart; do { echo '#if !WASM_NO_SNAPSHOTS'; cat "$out/Runtime/$file.cs"; echo '#endif'; } > "$out/part"; mv "$out/part" "$out/Runtime/$file.cs"; done
cp -R "$here/Samples" "$out/Samples~"; rm "$out/Samples~/build.sh"
# The event of the scripts' own sample, with the C# that goes with it. The names end in .txt so that no package for TypeScript takes them.
mkdir "$out/Samples~/Event/Script"; cp "$project/tools/scripts/csharp/Script.cs" "$project/tools/scripts/csharp/JzScript.cs" "$out/Samples~/Event/Script/"
for file in offer.ts game.d.ts; do cp "$project/samples/scripts/$file" "$out/Samples~/Event/$file.txt"; done
cp "$project/samples/wasi/WasiPlugin.cs" "$out/Samples~/Wasi/"; cp "$project/samples/wasi/wasi.c" "$out/Samples~/Wasi/wasi.c.txt"
# What C# has to know of QuickJS.
cp "$project/samples/two-engines/QuickJs.cs" "$project/samples/two-engines/IScripts.cs" "$out/Samples~/JavaScript/"
python3 -I "$here/meta.py" "$out" "$name" "${2:-}"
echo "$out: $(find "$out" -name '*.cs' | wc -l | tr -d ' ') source files"
