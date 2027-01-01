#!/usr/bin/env bash
# run.sh: StandardSignature.cs with files that sign.mjs signs. WASMSIGN2: the program of `cargo install wasmsign2-cli --version 0.3.1`; with it also files that it signs, and it has to take ours.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/signatures.XXXX")"; root="$here/../.."; sign="$root/plugins/signatures/sign.mjs"
"$root/plugins/wasi/build.sh" "$out/plain.wasm"
for one in one two; do node "$root/tools/sign.mjs" new-key "$out/$one.pem" > /dev/null; node "$sign" public "$out/$one.pem" "$out/$one.public"; done
node "$sign" "$out/one.pem" scores 3 "$out/plain.wasm" "$out/ours.wasm"; files=("$out/ours.wasm")
# A module that says itself what it is called, and one that is signed for the second time.
node "$here/shop.mjs" "$out/one.pem" "$out/plain.wasm" "$out"; node "$sign" "$out/one.pem" scores 3 "$out/shop.wasm" "$out/renamed.wasm"
node "$sign" "$out/one.pem" shop 99 "$out/plain.wasm" "$out/first.wasm"; node "$sign" "$out/one.pem" scores 3 "$out/first.wasm" "$out/again.wasm"; files+=("$out/renamed.wasm" "$out/again.wasm")
cmp "$out/ours.wasm" "$out/renamed.wasm" && cmp "$out/ours.wasm" "$out/again.wasm" || { echo "WRONG: an old name or signature stays in the file"; exit 1; }
if [ -n "${WASMSIGN2:-}" ]; then
  "$WASMSIGN2" verify -i "$out/ours.wasm" -K "$out/one.public"
  # The secret key as that tool wants it: 129, the seed, the public half. Two more forms: with cutting points and another signer first, and with a second kind of signature.
  node -e 'const k = require("crypto").createPrivateKey(require("fs").readFileSync(process.argv[1])).export({ format: "jwk" }); require("fs").writeFileSync(process.argv[2], Buffer.concat([Buffer.from([129]), Buffer.from(k.d, "base64url"), Buffer.from(k.x, "base64url")]), { mode: 0o600 })' "$out/one.pem" "$out/one.secret"
  node "$sign" about scores 3 "$out/plain.wasm" "$out/about.wasm"; "$WASMSIGN2" keygen -K "$out/slh.public" -k "$out/slh.secret" > /dev/null
  "$WASMSIGN2" sign -i "$out/about.wasm" -o "$out/theirs.wasm" -k "$out/one.secret" -K "$out/one.public" > /dev/null
  "$WASMSIGN2" split -i "$out/about.wasm" -o "$out/split.wasm" -s '^about$' > /dev/null; "$WASMSIGN2" sign -i "$out/split.wasm" -o "$out/split-signed.wasm" -k "$out/one.secret" -K "$out/one.public" > /dev/null
  "$WASMSIGN2" sign -i "$out/about.wasm" -o "$out/slh.wasm" -k "$out/slh.secret" -K "$out/slh.public" > /dev/null; "$WASMSIGN2" sign -i "$out/slh.wasm" -o "$out/both.wasm" -k "$out/one.secret" -K "$out/one.public" > /dev/null
  files+=("$out/theirs.wasm" "$out/split-signed.wasm" "$out/both.wasm")
else echo "without wasmsign2: only files of sign.mjs"; fi
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/program/signatures.dll" "$out/one.public" "$out/two.public" "$out/two.wasm" "$out/many.wasm" "${files[@]}"
