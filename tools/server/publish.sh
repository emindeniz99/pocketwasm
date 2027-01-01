#!/usr/bin/env bash
# publish.sh [try]: builds the engine, looks whether it is the one of engine.sum, plays all cases in .NET and in the Worker on this computer, and publishes the Worker of samples/server/worker at Cloudflare. try: all but the last step, and nobody needs a token for that.
# Needs CLOUDFLARE_API_TOKEN and CLOUDFLARE_ACCOUNT_ID: docs/publish-server.md says which. Behind it, test/test.mjs OUT --worker ADDRESS plays the same cases there.
set -euo pipefail
case "${1:-}" in "" | try) ;; *) sed -n '2,3s/^# //p' "$0"; exit 2 ;; esac
[ "${1:-}" = try ] || : "${CLOUDFLARE_API_TOKEN:?publish.sh needs it: docs/publish-server.md}" "${CLOUDFLARE_ACCOUNT_ID:?publish.sh needs it: docs/publish-server.md}"
here="$(cd "$(dirname "$0")" && pwd)"; worker="$here/../../samples/server/worker"; out="${OUT:-$here/bin/server}"; mkdir -p "$out"
# The token is for the last step alone, and no other program sees it.
token="${CLOUDFLARE_API_TOKEN:-}"; unset CLOUDFLARE_API_TOKEN; export WRANGLER_SEND_METRICS=false WRANGLER_HIDE_BANNER=true NODE_NO_WARNINGS=1
CHECK=1 "$here/build.sh" "$out"
pnpm --dir "$here/../scripts" install --frozen-lockfile > /dev/null; pnpm --dir "$worker" install --frozen-lockfile > /dev/null
# With the limits of wrangler.jsonc, and with those of the paid plan.
for steps in "$(sed -nE 's/^ *"STEPS": ([0-9]+),?$/\1/p' "$worker/wrangler.jsonc")" 20000000; do node "$here/test/test.mjs" "$out" --steps "$steps"; done
if [ "${1:-}" = try ]; then pnpm --dir "$worker" exec wrangler deploy --dry-run; echo "nothing is published"; exit; fi
CLOUDFLARE_API_TOKEN="$token" pnpm --dir "$worker" exec wrangler deploy
echo "now: node tools/server/test/test.mjs $out --worker https://THE-ADDRESS-ABOVE"
