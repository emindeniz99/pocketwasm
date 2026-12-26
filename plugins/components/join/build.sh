#!/usr/bin/env bash
# build.sh OUT.wasm: makes the converter with clang and lld. FLAGS: more for clang.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; work="$(mktemp -d "$cache/join-build.XXXX")"
c() { clang --target=wasm32 -mbulk-memory -nostdlib -ffreestanding -Wall -Wextra -Werror -Wno-unused-function -Wno-parentheses -Wno-sign-compare -Wno-missing-field-initializers -Wno-unused-parameter -Wl,--no-entry -Wl,--strip-all "$@"; }
c -Os -Wl,-z,stack-size=32768 -Wl,--growable-table -o "$work/runtime.wasm" "$here/runtime.c"
{ echo "static const u8 runtimeBytes[] = {"; od -An -v -tu1 "$work/runtime.wasm" | sed 's/  */,/g; s/^,//; s/$/,/'; echo "};"; } > "$work/runtime.wasm.h"
c -Oz -I "$work" -Wl,-z,stack-size=262144 ${FLAGS:-} -o "$1" "$here/join.c"
