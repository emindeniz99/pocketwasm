#!/usr/bin/env bash
# fast.sh [PART...]: the part "guests" of check.sh, or others, with quickjs-fast.wasm where the tests take quickjs.wasm. In a copy of the repository, for the scripts of the tests know one name.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache/fast" "$cache/languages"
copy="$(mktemp -d "$cache/fast-copy.XXXX")"; trap 'rm -rf "$copy"' EXIT
(cd "$root" && git ls-files -z | tar --null -T - -cf -) | tar -xf - -C "$copy"
# Some tests ask git for the files.
git -C "$copy" init -q; git -C "$copy" add -A
cp "$copy"/plugins/guests/engines/quickjs{-fast,}.wasm
sed -i 's/^case "${1:-}" in$/[ "${1:-}" != quickjs ] || set -- quickjs-fast "${@:2}"\n&/' "$copy/plugins/guests/build.sh"; "$copy/plugins/guests/build.sh" quickjs "$copy/try.wasm" >&2; cmp "$copy/try.wasm" "$copy/plugins/guests/engines/quickjs.wasm"; rm "$copy/try.wasm"
# What the tests keep from one run to the next, such as the engines, must not be taken for the other engine. The downloads can.
ln -sfn "$(cd "$cache/languages" && pwd -P)" "$cache/fast/languages"
TESTS="$cache/fast" "$copy/test/check.sh" "${@:-guests}"
