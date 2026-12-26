#!/usr/bin/env bash
# build.sh wasi2|wasi3 OUT.wasm: makes a plugin with clang, lld and wasm-tools. The interfaces of WASI come from its repository, by revision, into the cache the first time. FLAGS: more for clang.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; which="$1"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"
case "$which" in wasi2) commit=281ba75fafcd50961ef55f9e52747afcc9b71ede folder=wit ;; wasi3) commit=bf2d026a9bf38c46fe157436f444ead6c2876e08 folder=wit ;; *) sed -n 2p "$0"; exit 2 ;; esac
wit="$cache/$which-wit-$commit"
if [ ! -f "$wit/complete" ]; then
	mkdir -p "$wit/deps"; [ -d "$wit/git" ] || git init -q "$wit/git"
	git -C "$wit/git" fetch -q --depth 1 https://github.com/WebAssembly/WASI.git "$commit"; git -C "$wit/git" checkout -q FETCH_HEAD
	for one in io cli clocks filesystem random sockets; do [ ! -d "$wit/git/proposals/$one/$folder" ] || { mkdir -p "$wit/deps/$one"; cp "$wit/git/proposals/$one/$folder"/*.wit "$wit/deps/$one/"; }; done
	touch "$wit/complete"
fi
work="$(mktemp -d "$cache/plugin.XXXX")"
mkdir "$work/wit"; cp -r "$wit/deps" "$work/wit/"
# The file has a world for each plugin, and only one of them has its interfaces here.
python3 -I - "$here/services.wit" "$which" "$work/wit/services.wit" <<'P'
import re, sys
text = open(sys.argv[1]).read()
open(sys.argv[3], "w").write(re.sub(r"(?ms)^world (?!%s )\w+ \{.*?^\}\n" % sys.argv[2], "", text))
P
clang -I "$here" --target=wasm32 -mbulk-memory -mmultivalue -Os -nostdlib -ffreestanding -Wall -Werror -Wno-unused-function -Wl,--no-entry -Wl,--export-table -Wl,-z,stack-size=8192 -Wl,--strip-all ${FLAGS:-} -o "$work/core.wasm" "$here/$which.c"
wasm-tools component embed --world "$which" "$work/wit" "$work/core.wasm" -o "$work/embedded.wasm"
wasm-tools component new "$work/embedded.wasm" -o "$2"
wasm-tools strip --all "$2" -o "$2"
