#!/usr/bin/env bash
# modules.sh: the modules and texts that Work.cs reads, in one folder, which it prints. Needs what ../../../bench/README.md says, and npm.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"
to="$BENCH/fast-form"; mkdir -p "$to"; modules="$("$bench/modules.sh")"
cp "$modules/plain.wasm" "$modules/quickjs-alone.wasm" "$modules/lua.wasm" "$bench/programs/games.js" "$to/"
tools="$project/tools/scripts"; export NODE_NO_WARNINGS=1; [ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
for event in offer daily wheel questions hunt; do
  [ "$to/$event.wasm" -nt "$project/samples/scripts/templates/$event.ts" ] || node "$tools/build.mjs" "$project/samples/scripts/templates/$event.ts" -o "$to/$event.wasm" > /dev/null
  # The settings that the panel begins with.
  python3 -I -c 'import json, sys; print(json.dumps({k: v["default"] for k, v in json.load(open(sys.argv[1], encoding="utf-8"))["properties"].items()}, ensure_ascii=False), end="")' "$project/samples/scripts/templates/$event.schema.json" > "$to/$event.json"
done
echo "$to"
