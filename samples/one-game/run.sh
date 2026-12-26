#!/usr/bin/env bash
# run.sh: the sample on .NET. Needs the SDK of .NET 10, node, and cargo with the target wasm32-unknown-unknown. game.wit, game.d.ts and game.d.lua are made from Game.cs here; UPDATE=1 writes them anew.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; project="$here/../.."; cache="$HOME/.cache/csharp-wasm-core-tests"; mkdir -p "$cache"; out="$(mktemp -d "$cache/one-game.XXXX")"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
mkdir "$out/files"; dotnet "$out/program/one-game.dll" files "$out/files"
for one in game.wit game.d.ts game.d.lua; do [ -z "${UPDATE:-}" ] || cp "$out/files/$one" "$here/"; diff "$here/$one" "$out/files/$one" || { echo "$one is older than Game.cs: UPDATE=1 $0"; exit 1; }; done
"$project/plugins/guests/build.sh" quickjs "$("$project/bench/modules.sh")/quickjs.wasm" "$out/quickjs.wasm" >&2; "$project/plugins/guests/build.sh" lua "$out/lua.wasm" >&2
CARGO_TARGET_DIR="$cache/one-game-rust" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$here/plugin/Cargo.toml"
dotnet "$out/program/one-game.dll" "$out/quickjs.wasm" "$out/lua.wasm" "$cache/one-game-rust/wasm32-unknown-unknown/release/shop.wasm" "$here" | tee "$out/said.txt"
diff "$here/expected.txt" "$out/said.txt"
