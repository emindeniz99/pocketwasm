#!/usr/bin/env bash
# grown.sh OLD.wit NEW.wit: whether plugins made for the file of a game that players have run on the next one too. It may have more functions and types; a field more in a record is an error, for a plugin counts its bytes. Both files as the generator writes them. The check is that of wasm-tools.
set -euo pipefail
. "$(cd "$(dirname "$0")" && pwd)/tools.sh"
out="$(mktemp -d)"; trap 'find "$out" -delete' EXIT; mkdir "$out/deps"
name="$(sed -nE 's/^package (guest:[^;@]+);$/\1/p' "$1")"; [ -n "$name" ] && grep -q "^package $name;$" "$2" || { echo "these are not two files of one class" >&2; exit 2; }
at="$name/${name#guest:}"; at="${at//%/}"
sed "s/^package .*;$/package $name@1.0.0;/" "$1" > "$out/deps/old.wit"; sed "s/^package .*;$/package $name@1.1.0;/" "$2" > "$out/deps/new.wit"
echo "package my:check; world old { import $at@1.0.0; } world new { import $at@1.1.0; }" > "$out/check.wit"
"$WASM_TOOLS" component semver-check "$out" --prev old --new new
