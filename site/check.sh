#!/usr/bin/env bash
# check.sh: whether the website can be made out of the Markdown that is here: each guide in the list, each link and anchor, each number of the front page. Ten seconds, without a browser, the engine or Unity. In a browser, with the game: test.mjs.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$(mktemp -d "${TMPDIR:-/tmp}/site.XXXX")"; trap 'rm -rf "$out"' EXIT
node "$here/sync.mjs" --check
[ -d "$here/node_modules/astro" ] || ! command -v pnpm > /dev/null || pnpm --dir "$here" install --frozen-lockfile > "$out/install" 2>&1 || { cat "$out/install"; exit 1; }
if [ ! -d "$here/node_modules/astro" ]; then echo "NOT TRIED the finished pages: pnpm --dir site install --frozen-lockfile"; exit 0; fi
node "$here/build.mjs" -o "$out/site" --only
node "$here/links.mjs" "$out/site" --only
