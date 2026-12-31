#!/usr/bin/env bash
# tools.sh [long]: what the tests need beside .NET and node, on GitHub's Ubuntu 24.04, which has clang 18 and rustup. long: also strace, Mono and a browser.
set -euo pipefail
long=(); [ "${1:-}" != long ] || long=(strace mono-runtime libmono-cil-dev)
sudo apt-get update -q; sudo apt-get install -y -q --no-install-recommends clang-18 lld-18 llvm-18 ${long[@]+"${long[@]}"}
version=1.264.0; file="$RUNNER_TEMP/wasm-tools.tar.gz"
curl -sSfLo "$file" "https://github.com/bytecodealliance/wasm-tools/releases/download/v$version/wasm-tools-$version-x86_64-linux.tar.gz"
echo "cd8f0476b2cf39b5ea938b1617cfd26b288323049ba623db111b49da718fd4a1  $file" | sha256sum -c --quiet
mkdir "$RUNNER_TEMP/bin"; tar xzf "$file" -C "$RUNNER_TEMP/bin" --strip-components=1
# The runner's clang can be another one.
for one in clang lld ld.lld wasm-ld llvm-size llvm-strip; do ln -s "/usr/bin/$one-18" "$RUNNER_TEMP/bin/$one"; done
echo "$RUNNER_TEMP/bin" >> "$GITHUB_PATH"
rustup toolchain install 1.100.1 --profile minimal --target wasm32-wasip1,wasm32-wasip2,wasm32-wasip3,wasm32-unknown-unknown; rustup default 1.100.1
if [ "${1:-}" = long ]; then npm install --prefix "$RUNNER_TEMP" --no-save --no-package-lock --ignore-scripts playwright@1.66.1; "$RUNNER_TEMP/node_modules/.bin/playwright" install --with-deps --only-shell chromium; echo "NODE_PATH=$RUNNER_TEMP/node_modules" >> "$GITHUB_ENV"; fi
