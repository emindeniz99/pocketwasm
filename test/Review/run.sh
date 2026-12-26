#!/usr/bin/env bash
# run.sh [NAME...]: the tests of the review of 2026-12-26, all of them or those whose name begins with NAME. Ends with 1 when a test fails that known.txt does not name, or when a known fault is gone.
# Needs the SDK of .NET 10 and wasm-tools, which makes the modules from their text. TICKS and CORE: see build.sh.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
command -v wasm-tools > /dev/null || PATH="$PATH:$HOME/.cache/tools/cargo/bin"
bin="$("$here/build.sh")"
dotnet "$bin/review.dll" "$here/known.txt" "$@"
