#!/usr/bin/env bash
# run.sh: plugins that the kits of Extism made in Rust, Go and JavaScript (programs/), on the core with plugins/extism. FILL=1: only builds them and prints the arguments of the program.
# Needs rustc with the target wasm32-unknown-unknown and cargo, and go. Downloads the kernel, Extism's compiler for JavaScript and Binaryen into ~/.cache/csharp-wasm-core-tests/languages, and crates and modules where cargo and go keep them.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; C="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}/languages"; K="$C/work/extism"; mkdir -p "$C/dl" "$K/plugins"
get() { [ -s "$C/dl/$1" ] || curl -sSfL --retry 4 -o "$C/dl/$1" "$2"; echo "$3  $C/dl/$1" | sha256sum -c --quiet; }
from=https://raw.githubusercontent.com/extism/extism/v1.42.0
get extism-kernel.wasm $from/runtime/src/extism-runtime.wasm d1389b31abecf23eec65b4430d86f99f736aeb05c40948dbbe2f88cb17815803
get extism-http.wasm $from/wasm/http.wasm c0de88f88c4a94497e5368708ec3cae9bbe4b17d297d11ab651bc98bf854ae88
get extism-js.gz https://github.com/extism/js-pdk/releases/download/v1.7.0/extism-js-x86_64-linux-v1.7.0.gz 63b72da2f5e88655522dc21477de549f238a2f40546a69ce4e0fce7e78654035
get binaryen-binaryen-version_134.a-x86_64-linux.tar.gz https://github.com/WebAssembly/binaryen/releases/download/version_134.a/binaryen-version_134.a-x86_64-linux.tar.gz 1d36402f83ccef82f7d53ed5cc4a1f55b73b4e9e141e469397cdcdc33d46f6dd
binaryen="$C/tools/binaryen/binaryen-version_134.a/bin"; [ -x "$binaryen/wasm-merge" ] || { mkdir -p "$C/tools/binaryen"; tar -xf "$C/dl/binaryen-binaryen-version_134.a-x86_64-linux.tar.gz" -C "$C/tools/binaryen"; }
[ -x "$K/extism-js" ] || { gzip -dc "$C/dl/extism-js.gz" > "$K/extism-js.new"; chmod +x "$K/extism-js.new"; mv "$K/extism-js.new" "$K/extism-js"; }
rust() { cp -r "$here/programs/rust" "$K/"; (cd "$K/rust"; cargo build -q --release --locked --target wasm32-unknown-unknown); cp "$K/rust/target/wasm32-unknown-unknown/release/scores.wasm" "$K/plugins/rust.wasm"; }
golang() { (cd "$here/programs/go"; GOOS=wasip1 GOARCH=wasm go build -buildmode=c-shared -ldflags "-s -w" -o "$K/plugins/go.wasm" .); }
js() { (cd "$here/programs/js"; PATH="$binaryen:$PATH" "$K/extism-js" scores.js -i scores.d.ts -o "$K/plugins/js.wasm"); }
rust > "$K/rust.txt" 2>&1 & a=$!; golang > "$K/go.txt" 2>&1 & b=$!; js > "$K/js.txt" 2>&1 & c=$!
wait $a || { cat "$K/rust.txt"; exit 1; }; wait $b || { cat "$K/go.txt"; exit 1; }; wait $c || { cat "$K/js.txt"; exit 1; }
arguments=("$C/dl/extism-kernel.wasm" "$C/dl/extism-http.wasm" "$K/plugins/rust.wasm" "$K/plugins/go.wasm" "$K/plugins/js.wasm")
[ -z "${FILL:-}" ] || { echo "${arguments[*]}"; exit 0; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$K/bin" > "$K/build.txt" || { grep -m 10 error "$K/build.txt" | sort -u; exit 1; }
dotnet "$K/bin/extism.dll" "${arguments[@]}"
