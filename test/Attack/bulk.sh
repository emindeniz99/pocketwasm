#!/usr/bin/env bash
# bulk.sh smith COUNT SEED [plain] | programs LIST: modules of wasm-smith, or a list of programs as compare.sh takes it, as C# of tools/to-csharp, against V8. CORE, HALF, HOW: see tocsharp.sh.
set -euo pipefail
. "$(dirname "$0")/common.sh"; out="$(mktemp -d "$work/bulk.XXXX")"; mkdir "$out/modules"; ulimit -s 65536 || true
case $1 in
  smith)
    export CARGO_TARGET_DIR="$work/smith-target"; cargo build -q --release --manifest-path "$here/smith/Cargo.toml"
    "$CARGO_TARGET_DIR/release/smith" "$3" "$2" ${4:-} > "$out/smith.txt"; node --experimental-wasm-exnref --stack-size=3900 "$here/smith.mjs" "$out/smith.txt" > "$out/smith.v8"
    python3 -I -c 'import base64, sys
for i, line in enumerate(open(sys.argv[1])): open(f"{sys.argv[2]}/{i:06}.wasm", "wb").write(base64.b64decode(line.split("\t")[0]))' "$out/smith.txt" "$out/modules" ;;
  programs) cut -f1 "$2" | sort -u | while read -r f; do cp "$f" "$out/modules/"; done ;;
esac
app="$("$here/tocsharp.sh" "$out/modules")"; if [ "${HOW:-net}" = net ]; then run=(dotnet "$app/attack.dll"); else run=("$app/app"); fi
code=0
if [ "$1" = smith ]; then "${run[@]}" smith "$out/smith.v8" | cut -c1-900 || code=1; "${run[@]}" more "$out/smith.txt" | cut -c1-900 || code=1
elif [ "${HOW:-net}" = net ]; then BIN="$app" "$here/compare.sh" "$2" || code=1; else APP="$app" "$here/compare.sh" "$2" || code=1; fi
echo "$out"; exit $code
