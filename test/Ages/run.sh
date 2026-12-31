#!/usr/bin/env bash
# run.sh: one plugin for an old app and a new one: Rust, C, C++, Go, Kotlin and a component of the first ask before they call what the old app lacks, and one that never asks does not start there. Game.cs is the game at both ages. With all parts, and with those of a new project of Unity, for which plugins/languages/alone and tools/lower change the files. UPDATE=1 writes game.wit and game.kt anew.
# FILL=1: only makes the plugins, and prints their folder: full and tiny. Needs go, node, cargo with the target wasm32-unknown-unknown, and Java for Kotlin, which is LEFT OUT without it.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/ages.XXXX")"
. "$core/plugins/guests/tools.sh"
build() { dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"$2\"" -o "$out/$1" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }; }
if [ -z "${FILL:-}" ]; then
  build new NEWER; mkdir "$out/files"; dotnet "$out/new/ages.dll" files "$out/files"
  for one in game.wit game.kt; do [ -z "${UPDATE:-}" ] || cp "$out/files/$one" "$here/"; diff "$here/$one" "$out/files/$one" || { echo "WRONG $one is older than Game.cs: UPDATE=1 $0"; exit 1; }; done
fi
full="$out/full"; tiny="$out/tiny"; mkdir "$full" "$tiny"
CARGO_TARGET_DIR="$cache/ages-rust" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$here/rust/Cargo.toml" >&2; cp "$cache/ages-rust/wasm32-unknown-unknown/release/guest.wasm" "$full/rust.wasm"
"$WIT_BINDGEN" c "$here/game.wit" -w guest --out-dir "$out/c" > "$out/c.txt" 2>&1 || { cat "$out/c.txt"; exit 1; }
c() { "$WASI/bin/clang" --target=wasm32-wasip1 -mexec-model=reactor -Os -s -I "$out/c" "$here/plugin.c" "$out/c/guest.c" "$out/c/guest_component_type.o" -o "$full/$1.wasm" "${@:2}"; }; c c; c never-asks -DNEVER
"$WIT_BINDGEN" cpp "$here/game.wit" -w guest --out-dir "$out/cpp" > "$out/cpp.txt" 2>&1 || { cat "$out/cpp.txt"; exit 1; }
"$WASI/bin/clang++" --target=wasm32-wasip1 -mexec-model=reactor -std=c++23 -Os -s -fno-exceptions -I "$out/cpp" "$here/plugin.cpp" "$out/cpp/guest.cpp" "$out/cpp/guest_component_type.o" -o "$full/cpp.wasm"
"$WIT_BINDGEN" go "$here/game.wit" -w guest --out-dir "$out/go" > "$out/go.txt" 2>&1 || { cat "$out/go.txt"; exit 1; }; cp "$here/plugin.go" "$out/go/"
GOFLAGS=-mod=mod GOOS=wasip1 GOARCH=wasm go -C "$out/go" build -buildmode=c-shared "-ldflags=-s -checklinkname=0" -o "$out/go.wasm" . 2> "$out/go.txt" || { cat "$out/go.txt"; exit 1; }
"$WASM_TOOLS" component embed "$here/game.wit" "$out/go.wasm" -o "$full/go.wasm"
cp "$here/../Guests/expected/guest.kt" "$out/"; if "$core/plugins/guests/kotlin.sh" "$full/kotlin.wasm" "$here/game.kt" "$out/guest.kt" "$here/plugin.kt"; then :; else [ $? = 3 ]; fi
# The same as a component, which join.wasm makes a plain module of again. A component gives only what its world says.
sed 's/^    import game;$/&\n    export play: func();\n    export careless: func();/' "$here/game.wit" > "$out/world.wit"; "$WASM_TOOLS" strip --delete component-type "$full/rust.wasm" -o "$out/bare.wasm"
"$WASM_TOOLS" component embed "$out/world.wit" -w guest "$out/bare.wasm" -o "$out/with.wasm"; "$WASM_TOOLS" component new "$out/with.wasm" -o "$out/rust.component"
node "$core/plugins/components/join/join.mjs" --known "$core/plugins/components/made/join.wasm" "$out/rust.component" "$full/component.wasm" > "$out/said.txt" || { cat "$out/said.txt"; exit 1; }
# Asking is what lets a function be missing. So a plugin says it of those that it asks for and of no others: what the compiler leaves out is not in the file.
node - "$full"/*.wasm <<'J'
const fs = require('fs'), asks = 'HAS-boss HAS-dice HAS-gift HAS-offers-with-pictures HAS-sell [static]hero.HAS-fly'
let wrong = 0
for (const file of process.argv.slice(2)) {
  const has = WebAssembly.Module.imports(new WebAssembly.Module(fs.readFileSync(file))).map(x => x.name).filter(x => x.includes('HAS-')).sort().join(' ')
  if (has !== (file.includes('never-asks') ? '' : asks)) { wrong = 1; console.log(`WRONG ${file} asks for: ${has}`) }
}
process.exit(wrong)
J
"$core/plugins/languages/alone/build.sh" "$out/alone" >&2; "$core/tools/lower/build.sh" "$out/lower" >&2
for one in "$full"/*.wasm; do cp "$one" "$out/one.wasm"; { ! grep -q wasi_snapshot_preview1 "$one" || node "$out/alone/alone.mjs" "$one" "$out/one.wasm"; } > "$out/said.txt" && node "$out/lower/lower.mjs" "$out/one.wasm" "$tiny/$(basename "$one")" > "$out/said.txt" || { cat "$out/said.txt"; exit 1; }; done
[ -z "${FILL:-}" ] || { echo "$out"; exit; }
ticks="$(python3 "$core/unity/parts.py" tiny)"; build old ""; build old-tiny "$ticks"; build new-tiny "$ticks;NEWER"; code=0
for one in old new; do dotnet "$out/$one/ages.dll" "$full"/*.wasm || code=1; echo "as a new project of Unity has it:"; dotnet "$out/$one-tiny/ages.dll" "$tiny"/*.wasm || code=1; done; exit $code
