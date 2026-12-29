#!/usr/bin/env bash
# run.sh [large]: the open door of unity/Samples with a small game, on .NET: its C#, scripts in JavaScript and Lua, and a plugin in Rust. First the small one, then the large one with the same tests, the same scripts and the very same plugin, and its own. With "large" that one alone.
# FILL=1: only fills the folder that the program reads, and prints it. Needs cargo with the target wasm32-unknown-unknown.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/open-door.XXXX")"
build() { # FOLDER DOOR
  dotnet build "$here/open-door.csproj" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" "-p:Door=$2" -o "$out/$1" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; return 1; }
  ! grep -m 5 "OpenDoor\(More\)\?\.cs(.*warning" "$out/build.txt" >&2 || return 1; }
build program ""
mkdir "$out/files" "$out/rust"; dotnet "$out/program/Assembly-CSharp.dll" files "$out/files"
cp "$here"/rust/* "$out/files/door.wit" "$out/rust/"
SAMPLE="$core/unity/Samples/OpenDoor" CARGO_TARGET_DIR="$cache/open-door-rust" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$out/rust/Cargo.toml" >&2
cp "$cache/open-door-rust/wasm32-unknown-unknown/release/later.wasm" "$core"/plugins/guests/engines/{quickjs,lua}.wasm "$core"/unity/Samples/OpenDoor/*.txt "$core"/unity/Samples/OpenDoorLarge/more*.txt "$here/known.txt" "$out/files/"; cp "$core/unity/Samples/OpenDoorLarge/later.js.txt" "$out/files/large.js.txt"
[ -z "${FILL:-}" ] || { echo "$out/files"; exit 0; }
code=0
[ "${1:-}" = large ] || { echo -n "small: "; dotnet "$out/program/Assembly-CSharp.dll" ${SPEED:+speed} "$out/files" || code=1; }
build large DOOR_LARGE; echo -n "large: "; dotnet "$out/large/Assembly-CSharp.dll" ${SPEED:+speed} "$out/files" || code=1
exit $code
