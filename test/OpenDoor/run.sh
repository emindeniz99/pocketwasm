#!/usr/bin/env bash
# run.sh: the door of unity/Samples/OpenDoor with a small game, on .NET: its C#, scripts in JavaScript and Lua, and a plugin in Rust.
# FILL=1: only fills the folder that the program reads, and prints it. Needs cargo with the target wasm32-unknown-unknown.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/open-door.XXXX")"
dotnet build "$here/open-door.csproj" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
! grep -m 5 "OpenDoor.cs.*warning" "$out/build.txt" >&2 || exit 1
mkdir "$out/files" "$out/rust"; dotnet "$out/program/Assembly-CSharp.dll" files "$out/files"
cp "$here"/rust/* "$out/files/door.wit" "$out/rust/"
SAMPLE="$core/unity/Samples/OpenDoor" CARGO_TARGET_DIR="$cache/open-door-rust" cargo build --quiet --release --target wasm32-unknown-unknown --manifest-path "$out/rust/Cargo.toml" >&2
cp "$cache/open-door-rust/wasm32-unknown-unknown/release/later.wasm" "$core"/plugins/guests/engines/{quickjs,lua}.wasm "$core"/unity/Samples/OpenDoor/*.txt "$here/known.txt" "$out/files/"
[ -z "${FILL:-}" ] || { echo "$out/files"; exit 0; }
dotnet "$out/program/Assembly-CSharp.dll" ${SPEED:+speed} "$out/files"
