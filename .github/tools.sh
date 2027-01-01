#!/usr/bin/env bash
# tools.sh [long | browser]: what the tests need beside the tools of mise.toml, on GitHub's Ubuntu 24.04. long: also strace, Mono and a browser. browser: that alone.
set -euo pipefail
# GitHub's computer has Chrome, and with it all that the browser of Playwright needs of Ubuntu. To install those packages again took 18 seconds, and once three minutes.
browser() { npm install --prefix "$RUNNER_TEMP" --no-save --no-package-lock --ignore-scripts playwright@1.66.1; "$RUNNER_TEMP/node_modules/.bin/playwright" install --only-shell chromium; echo "NODE_PATH=$RUNNER_TEMP/node_modules" >> "$GITHUB_ENV"; }
[ "${1:-}" != browser ] || { browser; exit; }
long=(); [ "${1:-}" != long ] || long=(strace mono-runtime libmono-cil-dev)
sudo apt-get update -q; sudo apt-get install -y -q --no-install-recommends clang-18 lld-18 llvm-18 ${long[@]+"${long[@]}"}
mkdir "$RUNNER_TEMP/bin"
# The runner's clang can be another one.
for one in clang lld ld.lld wasm-ld llvm-size llvm-strip; do ln -s "/usr/bin/$one-18" "$RUNNER_TEMP/bin/$one"; done
echo "$RUNNER_TEMP/bin" >> "$GITHUB_PATH"
[ "${1:-}" != long ] || browser
