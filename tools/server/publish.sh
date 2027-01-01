#!/usr/bin/env bash
# publish.sh [try]: builds the engine, looks whether it is the one of engine.sum, plays all cases in .NET and in the Worker on this computer, and publishes the Worker of samples/server/worker at Cloudflare. try: all but the last step, and nobody needs a token for that.
# It asks for the token of Cloudflare when all is built and played, so no program of the build has it in its surroundings. Those programs run as you, and one that means harm could still change what runs last: the workflow server.yml has another computer for that. CLOUDFLARE_ACCOUNT_ID: docs/publish-server.md says which. Behind it, test/test.mjs OUT --worker ADDRESS plays the same cases there.
set -euo pipefail
case "${1:-}" in "" | try) ;; *) sed -n '2,3s/^# //p' "$0"; exit 2 ;; esac
if [ "${1:-}" != try ]; then
  : "${CLOUDFLARE_ACCOUNT_ID:?publish.sh needs it: docs/publish-server.md}"
  # unset would take it from this shell alone: each program of the same user can read with what another one was started.
  [ -z "${CLOUDFLARE_API_TOKEN:-}" ] || { echo "take CLOUDFLARE_API_TOKEN out of the command: publish.sh asks for the token when all is built"; exit 2; }
fi
here="$(cd "$(dirname "$0")" && pwd)"; worker="$here/../../samples/server/worker"; out="${OUT:-$here/bin/server}"; mkdir -p "$out"
export WRANGLER_SEND_METRICS=false WRANGLER_HIDE_BANNER=true NODE_NO_WARNINGS=1
CHECK=1 "$here/build.sh" "$out"
pnpm --dir "$here/../scripts" install --frozen-lockfile > /dev/null; pnpm --dir "$worker" install --frozen-lockfile > /dev/null
# With the limits of wrangler.jsonc, and with those of the paid plan.
for steps in "$(sed -nE 's/^ *"STEPS": ([0-9]+),?$/\1/p' "$worker/wrangler.jsonc")" 20000000; do node "$here/test/test.mjs" "$out" --steps "$steps"; done
if [ "${1:-}" = try ]; then pnpm --dir "$worker" exec wrangler deploy --dry-run; echo "nothing is published"; exit; fi
read -rsp "The token of Cloudflare: " token; echo
# With a new secret each time: samples/server/worker/README.md says what it is for.
secret="$(mktemp)"; trap 'rm -f "$secret"' EXIT; printf '{"SECRET":"%s"}' "$(od -An -N8 -tx1 /dev/urandom | tr -d ' \n')" > "$secret"
CLOUDFLARE_API_TOKEN="$token" pnpm --dir "$worker" exec wrangler deploy --secrets-file "$secret"
echo "now: node tools/server/test/test.mjs $out --worker https://THE-ADDRESS-ABOVE"
