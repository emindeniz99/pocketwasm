#!/usr/bin/env bash
# build.sh [PROGRAM...]: builds a program with the core, patch.py and browser.jslib for a browser, and prints its folder. Without a name Trial.cs; else files of C#, or @LIST. WEB, OPT: bench/common.sh. What it needs: bench/README.md.
# EVERY=1: every module goes to the browser. MORE: a folder with C# that goes into the core.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/web.sh" >&2
export WEB="${WEB:-js}" CHECKS=off KEEP=1 OPT="${OPT:--O3}" LINK="--js-library $here/browser.jslib -DJSLIB=$(sha256sum "$here/browser.jslib" | cut -c1-12)"
work="$(mktemp -d "$BENCH/build/browser.XXXX")"; cp -r "$project/src/WasmCore" "$work/src"; python3 "$here/patch.py" "$work/src" ${EVERY:+every}; [ -z "${MORE:-}" ] || cp "$MORE"/*.cs "$work/src/"
dll="$work/dll"; mkdir "$dll"; csc "$dll" -target:library "-define:WASM_COMPILED${TICKS:+;$TICKS}" "-out:$dll/WasmCore.dll" $(sources "$work/src") >&2
[ $# -gt 0 ] || set -- "$here/Trial.cs"
{ echo "-define:BROWSER${TICKS:+;$TICKS}"; printf '%s\n' "$@"; } > "$dll/files.rsp"; il2cpp browser "$dll" "@$dll/files.rsp" Experimental
