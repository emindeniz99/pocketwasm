#!/usr/bin/env bash
# build.sh: makes the modules of the samples from their sources: Orbit/Resources/orbit.wasm with clang and lld, Offer/Resources/offer.wasm with JZ 1.0.3 (MIT, npm).
# CHECK=1 writes nothing and fails when a module in the repository is not what comes out. Another clang can make another module of the same source: these are from clang 18.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$(mktemp -d)"; trap 'rm -rf "$out"' EXIT; jz="${JZ:-$HOME/.cache/csharp-wasm-core-tests/jz-1.0.3}"
clang -x c --target=wasm32 -Oz -ffreestanding -fno-builtin -nostdlib -Wall -Werror -Wl,--no-entry -Wl,--strip-all -Wl,-z,stack-size=4096 "$here/Orbit/orbit.c.txt" -o "$out/orbit.wasm"
if [ ! -f "$jz/node_modules/jz/index.js" ]; then
  mkdir -p "$jz"; echo '{"private":true,"type":"module","dependencies":{"jz":"1.0.3"}}' > "$jz/package.json"; cp "$here/jz.lock.json" "$jz/package-lock.json"
  (cd "$jz" && npm ci --ignore-scripts --no-audit --no-fund > /dev/null)
fi
cat > "$jz/build.mjs" <<'M'
import { compile } from "jz";
import fs from "node:fs";
// alloc: numbers go in and out, so the game needs none of JZ's functions for its memory.
fs.writeFileSync(process.argv[3], compile(fs.readFileSync(process.argv[2], "utf8"), { optimize: { level: "size", simd: false, tailCall: false, exceptions: false, alloc: false } }));
M
node "$jz/build.mjs" "$here/Offer/offer.js.txt" "$out/offer.wasm"
code=0
for one in Orbit/Resources/orbit.wasm Offer/Resources/offer.wasm; do
  if [ -z "${CHECK:-}" ]; then cp "$out/${one##*/}" "$here/$one"; wc -c "$here/$one"
  elif ! cmp -s "$out/${one##*/}" "$here/$one"; then echo "$one is not what its source gives here"; code=1; fi
done
exit $code
