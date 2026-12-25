#!/usr/bin/env bash
# signatures.sh [SEED] [COUNT]: the check of signatures against vectors of others and against OpenSSL. APP: see compare.sh.
set -euo pipefail
. "$(dirname "$0")/common.sh"; folder="$work/signatures"; mkdir -p "$folder"
fetch https://raw.githubusercontent.com/C2SP/CCTV/main/ed25519/ed25519vectors.json signatures/ed25519vectors.json b38e84caf3e7e89170ff520292dbeae421b0a794c27408ce5ce973018fe3d7f9
fetch https://raw.githubusercontent.com/novifinancial/ed25519-speccheck/main/cases.json signatures/cases.json 08e47a36d9aead288664930505584f353fff113ab854f2800db1e4f5b3540450
fetch https://ed25519.cr.yp.to/python/sign.input signatures/sign.input 8db1fea94f4e78958aac6e839b483cdd79096d1fe478285f15164f9e58361baf
node "$here/signatures.mjs" "$folder" "${1:-1}" "${2:-300}"
if [ -n "${APP:-}" ]; then "$APP/app" signatures "$folder/signatures.txt" "$here/known.txt"; else dotnet "${BIN:-$cache/bin/attack}/attack.dll" signatures "$folder/signatures.txt" "$here/known.txt"; fi
