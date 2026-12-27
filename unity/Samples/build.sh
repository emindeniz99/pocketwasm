#!/usr/bin/env bash
# build.sh: makes the modules of the samples from their sources: Orbit/Resources/orbit.wasm and Wasi/Resources/greeting.wasm with clang and lld, Wasi/Resources/wasi.wasm from ../../plugins/wasi, Offer/Resources/offer.wasm with JZ 1.0.3 (MIT, npm), and
# Event/Resources/event.wasm from ../../samples/scripts with ../../tools/scripts.
# CHECK=1 writes nothing and fails when a module in the repository is not what comes out. Another clang can make another module of the same source: these are from clang 18.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$(mktemp -d)"; trap 'rm -rf "$out"' EXIT; project="$here/../.."
scripts="${SCRIPTS:-$HOME/.cache/csharp-wasm-core-tests/scripts}"
clang -x c --target=wasm32 -Oz -ffreestanding -fno-builtin -nostdlib -Wall -Werror -Wl,--no-entry -Wl,--strip-all -Wl,-z,stack-size=4096 "$here/Orbit/orbit.c.txt" -o "$out/orbit.wasm"
clang -x c --target=wasm32 -Oz -ffreestanding -fno-builtin -nostdlib -Wall -Werror -Wl,--no-entry -Wl,--strip-all -Wl,-z,stack-size=1024 "$here/Wasi/greeting.c.txt" -o "$out/greeting.wasm"
"$project/plugins/wasi/build.sh" "$out/wasi.wasm"
mkdir -p "$scripts"; cp "$project"/tools/scripts/{*.mjs,*.d.ts,lower.wasm,package.json,package-lock.json} "$scripts/"
[ -f "$scripts/node_modules/jz/index.js" ] || (cd "$scripts" && npm ci --ignore-scripts --no-audit --no-fund > /dev/null)
cat > "$scripts/offer.mjs" <<'M'
import { compile } from "jz";
import fs from "node:fs";
// alloc: numbers go in and out, so the game needs none of JZ's functions for its memory.
fs.writeFileSync(process.argv[3], compile(fs.readFileSync(process.argv[2], "utf8"), { optimize: { level: "size", simd: false, tailCall: false, exceptions: false, alloc: false } }));
M
node "$scripts/offer.mjs" "$here/Offer/offer.js.txt" "$out/offer.wasm"
node --no-warnings "$scripts/build.mjs" "$project/samples/scripts/offer.ts" --game "$project/samples/scripts/game.d.ts" -o "$out/event.wasm" > /dev/null
code=0
for one in Orbit/Resources/orbit.wasm Wasi/Resources/greeting.wasm Wasi/Resources/wasi.wasm Offer/Resources/offer.wasm Event/Resources/event.wasm; do
  if [ -z "${CHECK:-}" ]; then cp "$out/${one##*/}" "$here/$one"; wc -c "$here/$one"
  elif ! cmp -s "$out/${one##*/}" "$here/$one"; then echo "$one is not what its source gives here"; code=1; fi
done
exit $code
