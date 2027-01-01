# Publish the server of the page

For the maintainer. [The demo page](publish-page.md) can run a script a second time on a server and show both results beside each other. The server is [a Worker of Cloudflare](../samples/server/worker/README.md). **Nothing of it is online until you do this,** and until then the page has no button for it.

## What it costs

| | Free plan | Paid plan |
|---|---|---|
| price | nothing | 5 dollars a month for the account |
| requests | 100,000 a day, then none until midnight UTC | 10 million a month, then 0.30 dollars a million |
| processor time | 10 ms for each request | 30 million ms a month, then 0.02 dollars a million |
| what fits | scripts with at most 500,000 steps: the examples of the page, only *Too much memory* ends for lack of steps, in the browser beside it too | 20 million steps, and events with many tests |
| **at most** | **nothing, whatever happens** | **no fixed limit by itself:** set one, below |

[Cloudflare's prices](https://developers.cloudflare.com/workers/platform/pricing/) and [limits](https://developers.cloudflare.com/workers/platform/limits/), read on 2026-12-31. **Begin with the free plan.** The settings in the repository are for it.

**On the paid plan a stranger can cost you something.** All visitors together may ask 1,000 times a minute in each place of Cloudflare, `EVERYBODY` in [wrangler.jsonc](../samples/server/worker/wrangler.jsonc). Somebody who does that all day in one place, with the worst scripts there are, costs some 0.70 dollars a day with 500,000 steps, some 1.50 with 5 million, and some 5 with 20 million, once the 5 dollars of the month are used up. In ten places it is ten times as much.

**He can also use up the 1,000 for everybody else.** One visitor may ask 120 times a minute, and somebody with IPv6 counts as one with his whole net of 2^64 addresses. Nine such visitors are enough, and who rents a server often gets 65,536 nets. Then the button of the page says *wait a minute*. It costs no more than above, and nobody sees anything of others.

**Cloudflare's [spending limit](https://developers.cloudflare.com/workers/platform/spend-management/) stops all Workers of the account,** and it is not exact. So set it only in an account that has nothing else in it. Where your site lives in the same account, take a [budget alert](https://developers.cloudflare.com/billing/manage/budget-alerts/) in its place: *Manage Account > Billing > Billable Usage > Create budget alert*. It sends one mail when the costs of the month go over an amount, and stops nothing.

## Once

1. **An account** at [dash.cloudflare.com](https://dash.cloudflare.com).
2. **An address:** open *Workers & Pages* once and choose the name in front of `workers.dev`. Without it the first publishing stops.
3. **An empty Worker** with the name `pocketwasm`: *Workers & Pages > Create*, the smallest example that Cloudflare offers. The token of the next step can change a Worker and cannot make one. The workflow puts ours in its place.
4. **A token for this one Worker:** *Manage Account > Account API tokens > Create Token*, with the scope *Specified Workers*, `pocketwasm`, and the role *Editor*. So nobody who gets hold of it reaches your other Workers. [Cloudflare's list of roles](https://developers.cloudflare.com/workers/authorization/), read on 2027-01-01.
5. **On GitHub:** *Settings > Environments*, a new one with the name `cloudflare`. *Deployment branches and tags*: only `main`. In it two secrets: `CLOUDFLARE_API_TOKEN`, and `CLOUDFLARE_ACCOUNT_ID`, which stands on the page *Workers & Pages*. The second one is no key, but the logs of a public repository are public.

## Publish

1. Push to `main`. When the push changes the engine or a file of the Worker, the workflow *server* builds the engine, plays all cases, and publishes. By hand: *Actions > server > Run workflow*, on `main`.
2. It stops with *engine.sum has another one*? Then the engine changed since somebody tested it: [three steps](../tools/server/README.md#build-it).
3. The address stands at the end of the job *publish*, `https://pocketwasm.NAME.workers.dev`. **Play the cases there,** some minutes: `node tools/server/test/test.mjs out/server --worker https://pocketwasm.NAME.workers.dev`.
4. **The button:** *Settings > Secrets and variables > Actions > Variables*, a variable `SERVER` with this address and nothing behind it. Then publish [the page](publish-page.md#publish) again.

**From a computer where `wrangler` is logged in,** without a token, also a Mac. Run the workflow with the tick *Publish it* taken away, and then, in the repository at the same commit:

```sh
new="$(mktemp -d)"; gh run download RUN -n engine -D "$new"
(cd "$new" && shasum -a 256 -c "$OLDPWD/tools/server/engine.sum") && cp "$new/engine.wasm" samples/server/worker/
pnpm --dir samples/server/worker install --frozen-lockfile
printf '{"SECRET":"%s"}' "$(openssl rand -hex 8)" > "$new/secret.json"
pnpm --dir samples/server/worker exec wrangler deploy --secrets-file "$new/secret.json"
```

The file comes into a folder of its own, and only `engine.wasm` of it goes on, when it is the one of `engine.sum`. [What the secret is for](../samples/server/worker/README.md#anybody-can-ask-a-public-address).

**From a terminal with a token** in place of the workflow, on Linux:

```sh
CLOUDFLARE_ACCOUNT_ID=... tools/server/publish.sh
```

It asks for the token when all is built and played.

`tools/server/publish.sh try` does all but the last step and needs no token.

## The paid plan

In [wrangler.jsonc](../samples/server/worker/wrangler.jsonc) set `STEPS` higher, up to `20000000`, take `limits` out of the comment, and publish again: a Worker keeps the limit of the plan that it was published in. **The workflow does both by itself,** with 5 million steps, for our Worker is on this plan. On the free plan take that step out of [server.yml](../.github/workflows/server.yml): Cloudflare refuses `limits` there.

## Switch it off

| You want | |
|---|---|
| no button on the page | delete the variable `SERVER`, publish the page again |
| no server, at once | in Cloudflare *Workers & Pages > pocketwasm > Settings > Domains & Routes*, at `workers.dev` *Disable*. The button then says that the server gave no answer |
| no server at all | the same place, *Delete*. To publish again after that, begin with step 3 of [once](#once): the token cannot make the Worker anew, and perhaps does not know the new one |
| nobody publishes any more | delete the token in Cloudflare |

## What the server sees

The script that a visitor sends, and the address of the visitor, for the limit of 30 a minute. The Worker keeps neither, and its logs are off in `wrangler.jsonc`. Cloudflare sees both, as it does for each page that it serves.
