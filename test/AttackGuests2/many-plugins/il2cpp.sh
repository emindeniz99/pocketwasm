#!/usr/bin/env bash
# il2cpp.sh ARGUMENTS OF Program.cs: this program as Unity's il2cpp makes it for Linux, with High stripping. What it needs and where it writes: ../../../bench/README.md. Nothing of it may be published.
# STACK: KB of the stack of each thread. IL2CPP for Linux does not look at the size that new Thread gets.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh" >&2; export OPT="${OPT:--O3}"
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "WASM_GUESTS;WASM_SIGNATURES;WASM_LOWERED"
{ echo "-define:MONO;WASM_GUESTS;WASM_LOWERED"; generator; ls "$here"/*.cs; echo "$here/../../AttackAround/Tests.cs"; echo "$here/../../AttackAround/Cost.cs"; } > "$dll/partners.rsp"
app="$(il2cpp partners "$dll" "@$dll/partners.rsp" Experimental)"; run "$app" "$@"
