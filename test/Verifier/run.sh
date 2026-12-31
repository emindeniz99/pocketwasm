#!/usr/bin/env bash
# run.sh: a finished program of 3 MB in Rust and C (OpenSSL) that nobody made for this core: aprv.wasm, which verifies purchases of Apple's stores. Its project has the calls and a program that asks V8 the same; each answer has to be the same, byte for byte.
# Needs node 22 and git.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"
commit=579cd06a4db98c49738c870d7f8043b57f59a258; from="$cache/verifier-${commit:0:8}"
if [ ! -d "$from" ]; then
  new="$(mktemp -d "$cache/verifier.XXXX")"; git init -q "$new"
  git -C "$new" fetch -q --depth 1 https://github.com/emindeniz99/apple-purchase-receipt-verifier $commit; git -C "$new" checkout -q FETCH_HEAD; mv -T "$new" "$from" 2> /dev/null || [ -d "$from" ] # Two of these can run at a time.
fi
module="$from/go/internal/wasm/aprv.wasm"; (cd "$from/go/internal/wasm" && sha256sum -c --quiet aprv.wasm.sha256)
out="$(mktemp -d "$cache/verify.XXXX")"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
node "$from/tools/differential/cases-calls.mjs" "$from/fixtures/cases.json" > "$out/calls.jsonl" 2> "$out/calls.txt"
said="$(dotnet "$out/program/verifier.dll" "$module" "$out/calls.jsonl" "$out/ours.jsonl")"
node "$from/tools/wasm-trap-host.mjs" calls "$module" "$out/calls.jsonl" --reference "$out/ours.jsonl" > "$out/v8.jsonl" 2> "$out/compared.txt" || { echo "WRONG, not what V8 says:"; tail -5 "$out/compared.txt"; exit 1; }
# A list of calls that shrank, or a module that refuses everything, would be the same in both.
[ "$(wc -l < "$out/ours.jsonl")" -ge 764 ] && [[ "$said" =~ ,\ ([0-9]+)\ purchases ]] && [ "${BASH_REMATCH[1]}" -ge 100 ] || { echo "WRONG, too few calls: $said"; exit 1; }
rm -r "$out/program" "$out/calls.jsonl"
echo "$said. The same as V8, byte for byte"
