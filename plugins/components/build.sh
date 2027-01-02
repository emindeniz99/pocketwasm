#!/usr/bin/env bash
# build.sh wasi2|wasi3|wasi2http|http3|sockets3 OUT.wasm: makes a plugin with clang, lld and wasm-tools. The interfaces of WASI come from its repository, by revision, into the cache the first time. FLAGS: more for clang.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; which="$1"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"
source="$which"; case "$which" in wasi2http) source=wasi2; FLAGS="-DHTTP2 ${FLAGS:-}" ;; esac
case "$which" in wasi2 | wasi2http) commit=281ba75fafcd50961ef55f9e52747afcc9b71ede ;; wasi3 | http3 | sockets3) commit=bf2d026a9bf38c46fe157436f444ead6c2876e08 ;; *) sed -n 2p "$0"; exit 2 ;; esac
wit="$cache/wasi-wit-$commit"
if [ ! -d "$wit" ]; then
	# Several may do this at once: the first one that is through wins.
	new="$(mktemp -d "$cache/wit.XXXX")"; mkdir "$new/deps"; git init -q "$new/git"
	git -C "$new/git" fetch -q --depth 1 https://github.com/WebAssembly/WASI.git "$commit"; git -C "$new/git" checkout -q FETCH_HEAD
	for one in io cli clocks filesystem random sockets http; do [ ! -d "$new/git/proposals/$one/wit" ] || { mkdir "$new/deps/$one"; cp "$new/git/proposals/$one/wit"/*.wit "$new/deps/$one/"; }; done
	python3 -I -c 'import os, sys; os.rename(*sys.argv[1:])' "$new" "$wit" 2> /dev/null || [ -d "$wit" ]
fi
work="$(mktemp -d "$cache/plugin.XXXX")"
mkdir "$work/wit"; cp -r "$wit/deps" "$work/wit/"
# The file has a world for each plugin, and only one of them, with those that it includes, has its interfaces here.
python3 -I - "$here/services.wit" "$which" "$work/wit/services.wit" <<'P'
import re, sys
text = open(sys.argv[1]).read()
keep = [sys.argv[2]]
for one in keep: keep += re.findall(r"include (\w+);", re.search(r"(?ms)^world %s \{.*?^\}" % one, text)[0])
open(sys.argv[3], "w").write(re.sub(r"(?ms)^world (?!(?:%s) )\w+ \{.*?^\}\n" % "|".join(keep), "", text))
P
clang -I "$here" --target=wasm32 -mbulk-memory -mmultivalue -Os -nostdlib -ffreestanding -Wall -Werror -Wno-unused-function -Wl,--no-entry -Wl,--export-table -Wl,-z,stack-size=8192 -Wl,--strip-all ${FLAGS:-} -o "$work/core.wasm" "$here/$source.c"
# wasm-tools 1.264 makes one function of the two, and the first one says whether both wait.
twice="$(wasm-tools print "$work/core.wasm" | sed -nE 's/^ *\(import "([^"]*)" "(\[async-lower\])?(\[(stream|future)-(read|write)-[^"]*)".*/\1 \3/p' | sort | uniq -d)"
[ -z "$twice" ] || { echo "WRONG: $source.c asks for this once with [async-lower] and once without: $twice" >&2; exit 1; }
wasm-tools component embed --world "$which" "$work/wit" "$work/core.wasm" -o "$work/embedded.wasm"
wasm-tools component new "$work/embedded.wasm" -o "$2"
wasm-tools strip --all "$2" -o "$2"
