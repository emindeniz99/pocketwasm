#!/usr/bin/env bash
# run.sh: the sample on .NET. Needs the SDK of .NET 10, node, go, and cargo with the target wasm32-unknown-unknown. WITH_PYTHON=1 builds Python too, some minutes. The Kotlin plugin needs Java, and is left out without it. game.wit, game.d.ts, game.d.lua, the two .kt and the two .pyi are made from Game.cs here; UPDATE=1 writes them anew.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$here/../.."; cache="$HOME/.cache/csharp-wasm-core-tests"; mkdir -p "$cache"; out="$(mktemp -d "$cache/one-game.XXXX")"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
mkdir "$out/files"; dotnet "$out/program/one-game.dll" files "$out/files"
for one in game.wit game.kt guest.kt game.d.ts game.d.lua game.pyi __builtins__.pyi; do [ -z "${UPDATE:-}" ] || cp "$out/files/$one" "$here/"; diff "$here/$one" "$out/files/$one" || { echo "$one is older than Game.cs: UPDATE=1 $0"; exit 1; }; done
"$project/plugins/guests/build.sh" quickjs "$("$project/bench/modules.sh")/quickjs.wasm" "$out/quickjs.wasm" >&2; "$project/plugins/guests/build.sh" lua "$out/lua.wasm" >&2
CARGO_TARGET_DIR="$cache/one-game-rust" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$here/plugin/Cargo.toml"
cp "$cache/one-game-rust/wasm32-unknown-unknown/release/shop.wasm" "$out/rust.wasm"
. "$project/plugins/guests/tools.sh"
"$WIT_BINDGEN" cpp "$here/game.wit" -w guest --out-dir "$out/cpp" > "$out/cpp.txt" 2>&1
"$WASI/bin/clang++" --target=wasm32-wasip1 -mexec-model=reactor -std=c++23 -Os -s -fno-exceptions -I "$out/cpp" "$here/plugin/shop.cpp" "$out/cpp/guest.cpp" "$out/cpp/guest_component_type.o" -o "$out/cpp.wasm"
# The library of wit-bindgen for Go takes memory from the runtime, which the linker allows with checklinkname.
"$WIT_BINDGEN" go "$here/game.wit" -w guest --out-dir "$out/go" > "$out/go.txt" 2>&1; cp "$here/plugin/shop.go" "$out/go/"
GOFLAGS=-mod=mod GOOS=wasip1 GOARCH=wasm go -C "$out/go" build -buildmode=c-shared "-ldflags=-s -checklinkname=0" -o "$out/go.wasm" . 2> "$out/go.txt" || { cat "$out/go.txt"; exit 1; }
# Go leaves out which structs it was made with, and the game could not say when they change.
"$WASM_TOOLS" component embed "$here/game.wit" "$out/go.wasm" -o "$out/go.wasm"
dotnet "$out/program/one-game.dll" "$here" "$out"/{quickjs,lua,rust,cpp,go}.wasm | tee "$out/said.txt"
[ -z "${UPDATE:-}" ] || cp "$out/said.txt" "$here/expected.txt"
diff "$here/expected.txt" "$out/said.txt"
# Kotlin and Python say the same lines.
if "$project/plugins/guests/kotlin.sh" "$out/kotlin.wasm" "$here"/{game,guest,plugin/shop}.kt; then dotnet "$out/program/one-game.dll" "$here" "$out/kotlin.wasm" | tee "$out/kotlin.txt"; diff <(sed -n '/^rust/,/^[a-z]/{/^[a-z]/!p}' "$out/said.txt") <(tail -n +2 "$out/kotlin.txt"); else [ $? = 3 ]; fi
"$project/test/Guests/python.sh" "$out"; [ ! -f "$out/python.wasm" ] || { dotnet "$out/program/one-game.dll" "$here" "$out/python.wasm" | tee "$out/python.txt"; diff <(sed -n '/^shop.lua/,/^[a-z]/{/^[a-z]/!p}' "$out/said.txt") <(tail -n +2 "$out/python.txt"); }
