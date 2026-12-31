#!/usr/bin/env bash
# run.sh: what it costs to know that a file is lua.wasm or quickjs.wasm: a sum of 64 bits alone, with all bytes in front of its code, with SHA-512 as the core has it, and with SHA-256 of .NET. KB for ARM64 with -Os and the stripping level Minimal, zipped; times for x64 with -O3. Needs what bench/size.sh needs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"; "$bench/unity.sh" >&2; "$bench/arm64.sh" >&2
work="$(mktemp -d)"; trap 'rm -r "$work"' EXIT; engines="$project/plugins/guests/engines"; mkdir "$work/dll"; csc "$work/dll" -target:library "-out:$work/dll/PocketWasm.dll" "$bench/programs/Empty.cs"
for one in quickjs lua; do python3 -I - "$engines" "$one" > "$work/$one.cs" <<'P'
import sys
def head(name):
    b = open(sys.argv[1] + "/" + name + ".wasm", "rb").read(); at = 8
    while b[at] != 10:
        at += 1; size = shift = 0
        while True:
            x = b[at]; at += 1; size |= (x & 127) << shift; shift += 7
            if x < 128: break
        at += size
    return "".join("\\u%04x" % x for x in b[:at])
print('static class Heads { public static string Of() { return %s; } }' % ('"%s"' % head(sys.argv[2])))
P
done
{ echo "namespace PocketWasm {"; sed -n '/^    sealed class Sha512/,/^    }/p' "$project/src/PocketWasm/Signature.cs"; echo "static class Ints { public static int Min(int x, int y) { return x < y ? x : y; } } }"; } > "$work/Sha512.cs"
sed -i '1i using System;' "$work/Sha512.cs"
for way in NONE quickjs lua OWN NET; do
  { echo "-define:$way"; echo "$here/Which.cs"; [ ! -f "$work/$way.cs" ] || { echo "-define:HEAD"; echo "$work/$way.cs"; }; [ $way != OWN ] || echo "$work/Sha512.cs"; } > "$work/$way.rsp"
  read -r _ _ code meta <<< "$(ARCH=arm64 OPT=-Os size_of "$(ARCH=arm64 OPT=-Os il2cpp which "$work/dll" "@$work/$way.rsp" Minimal)")"; all=$((code + meta)); [ $way != NONE ] || none=$all
  echo "$way: $((all - none)) bytes more"; app="$(OPT=-O3 il2cpp which "$work/dll" "@$work/$way.rsp" Minimal)"; for one in quickjs lua; do [ -f "$work/$way.cs" ] && [ $one != $way ] || run "$app" "$engines/$one.wasm"; done
done
