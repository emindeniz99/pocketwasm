#!/usr/bin/env bash
# il2cpp.sh FOLDER [plug|js|lua|python|crowd|chaos]: run/ as a program that Unity's il2cpp makes for Linux, with High stripping and no link.xml. FOLDER: the modules that run.sh made. What it needs and where it writes: ../../bench/README.md. Nothing of it may be published.
# bench/common.sh keeps the whole assembly of the program. So the game and the tests are a DLL of their own here, and the linker takes from it what nobody names, as it does with Assembly-CSharp at High.
# OPT: -O3 (without it), or -O0, a debug build. CHECKS=off: without il2cpp's checks, as Unity builds for WebGL. STACK: KB of the stack.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; game="$(mktemp -d "$BENCH/build/game.XXXX")"; library "$dll" "WASM_GUESTS;WASM_SIGNATURES"
echo '[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("app")]' > "$game/friend.cs"
# shellcheck disable=SC2046 # one argument per file
csc "$dll" -target:library "-define:MONO;WASM_GUESTS" "$(generator)" "-out:$game/game.dll" "$game/friend.cs" "$here/../AttackAround/Tests.cs" "$here/../AttackAround/Cost.cs" $(find "$here/run" -maxdepth 1 -name '*.cs' ! -name Program.cs)
cp "$game/game.dll" "$dll/"
app="$(il2cpp attack-guests2 "$dll" "$here/run/Program.cs" Experimental)"; modules="$(cd "$1" && pwd)"; shift
ulimit -s "${STACK:-8192}"; run "$app" "$modules" "$here/known.txt" "$@"
