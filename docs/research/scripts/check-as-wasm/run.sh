#!/usr/bin/env bash
# run.sh FOLDER: the check of a signature in C# (Signature.cs) and as a WebAssembly file on the core, IL2CPP for x64. FOLDER has monocypher.c, .h and monocypher-ed25519.c, .h of Monocypher 4.0.2, which is not in the repository. OPT: of the C#.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../../../bench/common.sh"; "$bench/unity.sh"; export OPT="${OPT:--O3}"; from="$(realpath "$1")"
out="$(mktemp -d "$BENCH/build/dll.XXXX")"; mkdir "$out/lib"; library "$out/lib" WASM_SIGNATURES; echo "$here/Check.cs" > "$out/main.rsp"; app="$(il2cpp check "$out/lib" "@$out/main.rsp" Minimal)"
node -e '
const c = require("crypto"), fs = require("fs"), out = process.argv[1], { publicKey, privateKey } = c.generateKeyPairSync("ed25519");
fs.writeFileSync(out + "/key", publicKey.export({ format: "der", type: "spki" }).subarray(-32));
for (const n of [100, 100000, 1000000]) { const d = c.randomBytes(n); fs.writeFileSync(out + "/data" + n, d); fs.writeFileSync(out + "/sign" + n, c.sign(null, d, privateKey)); }' "$out"
for how in "-Oz" "-O2" "-Oz -DCURVE_ONLY" "-O2 -DCURVE_ONLY"; do
  clang --target=wasm32 $how -mbulk-memory -nostdlib -Wl,--no-entry -Wl,--strip-all -Wl,--gc-sections "-I$from" "$here/monocypher.c" "$from/monocypher.c" "$from/monocypher-ed25519.c" -o "$out/check.wasm"
  echo "clang $how: $(stat -c %s "$out/check.wasm") bytes, $(gzip -9c "$out/check.wasm" | wc -c) with gzip"; echo "| | C#, ms | WebAssembly, ms |"; echo "|---|---:|---:|"
  for n in 100 100000 1000000; do run "$app" "$out/key" "$out/sign$n" "$out/data$n" "$out/check.wasm" $([[ "$how" != *ONLY ]] || echo hash); done
done
