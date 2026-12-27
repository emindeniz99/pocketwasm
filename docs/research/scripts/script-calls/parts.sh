#!/usr/bin/env bash
# parts.sh [more]: where the bytes go that scripts add to a game, for ARM64 with -Os, Minimal, and the symbols of Tiny with WASI, which QuickJS needs. Two minutes. more: the largest functions of each part. PROJECT: this core from another checkout. Nothing that it builds may be published.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "${PROJECT:-$here/../../../..}/bench/common.sh"; "$bench/unity.sh" >&2; "$bench/arm64.sh" >&2; export ARCH=arm64 OPT=-Os KEEP=1
ticks="$(python3 "$project/unity/parts.py" tiny | sed 's/WASM_NO_WASI;//')"; made=()
for way in ALONE HOST; do
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; symbols="$ticks"; [ $way = ALONE ] || symbols+=";WASM_GUESTS;WASM_NO_GUEST_PLUGINS"; library "$dll" "$symbols"
  { echo "-define:$way;$symbols"; [ $way = ALONE ] || generator; echo "$here/Ten.cs"; } > "$dll/main.rsp"; made+=("$(il2cpp "parts-$way" "$dll" "@$dll/main.rsp" Minimal)")
done
python3 -I "$here/split.py" "${made[@]}" "$@"
