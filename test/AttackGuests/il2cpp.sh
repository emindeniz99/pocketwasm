#!/usr/bin/env bash
# il2cpp.sh FOLDER [plug|js|lua|python [KB]]: run/ as a program that Unity's il2cpp makes for Linux, with High stripping. FOLDER: the modules that run.sh made. What it needs and where it writes: ../../bench/README.md. Nothing of it may be published.
# OPT: -O3 (without it), or -O0, a debug build. STACK: KB of the stack; with KB C# and scripts call each other without end on it.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "WASM_GUESTS;WASM_SIGNATURES"
{ echo "-define:MONO;WASM_GUESTS"; generator; ls "$here"/run/*.cs; echo "$here/../AttackAround/Tests.cs" "$here/../AttackAround/Cost.cs"; } > "$dll/attack.rsp"
app="$(il2cpp attack-guests "$dll" "@$dll/attack.rsp" Experimental)"; modules="$(cd "$1" && pwd)"; shift
ulimit -s "${STACK:-8192}"; run "$app" "$modules" "$here/known.txt" "$@"
