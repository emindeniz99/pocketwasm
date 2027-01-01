# A Worker that runs your game's scripts

A server of Cloudflare that runs a script or an event in PocketWasm and says what came out. **The same script with the same input gives the same bytes as in your game:** result, printed lines, errors with their lines, steps and memory. Copy this folder and change it. Your server is in Java? [That one](../java/README.md).

| File | |
|---|---|
| `worker.mjs` | the Worker: what may be asked, the limits, an answer for each mistake |
| `claim.mjs`, `rules.lua` | an example of a real server: did the player earn that? |
| `visitor.mjs` | which addresses are one visitor |
| `pocketwasm.mjs` | the engine for JavaScript: `run` a script, `play` an event. It also works in Node |
| `engine.wasm` | PocketWasm in one file, 3.2 MB. It is not in git: [tools/server](../../../tools/server/README.md) builds it |
| `wrangler.jsonc` | the name, the limits, and which page may ask |

## Try it on your computer

You need Node 24, pnpm 12, the SDK of .NET 10 and Linux x64 for the build of the engine.

```sh
tools/server/build.sh out/server && cp out/server/engine.wasm samples/server/worker/
pnpm --dir samples/server/worker install --frozen-lockfile
pnpm --dir samples/server/worker exec wrangler dev
```

Then in another terminal:

```sh
curl http://127.0.0.1:8787/ -d '{"language": "lua", "script": "print(game.player) return 0.1 + 0.2"}'
```

```json
{"prints":["Ada"],"text":"0.30000000000000004","result":0.30000000000000004,"steps":105038,"kilobytes":902,"clock":1798747194082,"seed":-1583010172,"limit":500000,"megabytes":32}
```

[How to publish it](../../../docs/publish-server.md): one command, what it costs, and how to switch it off.

## Did the player earn that?

The usual reason for such a server. The game runs `rules.lua` for the player. The player's phone then says "level 12, 30 kills in 80 seconds, 540 gold", and the server plays the same file with the same input and compares:

```sh
curl http://127.0.0.1:8787/claim -d '{"level": 12, "kills": 30, "seconds": 80, "gold": 540}'    # {"right":true,"gold":540}
curl http://127.0.0.1:8787/claim -d '{"level": 12, "kills": 30, "seconds": 80, "gold": 5400}'   # {"right":false,"gold":540}
```

- **The rules lie on your server.** Never take the script from the player.
- **Do the rules use luck?** Then your server gives the seed, before the round, and passes it to `run`. For JavaScript that is the clock, for its random numbers begin with it. [What to send home](../../../docs/script-host.md#run-it-again-on-a-server).
- It proves the sum and not the input: whether there were 30 kills, only your game can say. `rules.lua` refuses what no round can have.

## What you can ask

`POST /` with JSON. A script:

| Field | |
|---|---|
| `language`, `script` | `"js"` or `"lua"`, and the text |
| `name` | for messages. Without it `script.js` or `script.lua` |
| `function`, `arguments` | a function to call after the text has run. Its result is the answer |
| `clock`, `seed` | the time in milliseconds since 1970, and what luck begins with. Without them, now and a new one. The answer names both: with them you get the same again |
| `steps`, `megabytes` | the limits. More than `wrangler.jsonc` allows is taken as what it allows, and the answer says so in `limit` and `megabytes` |

The answer has `prints`, `steps` and `kilobytes`, and either `result` with `text`, which is the result as a person reads it, or `error`. NaN and other values that JSON lacks are null in `result`. When a script prints more than 65,536 characters, `dropped` says how many lines are missing.

**An event** with its tests, before it goes to players:

| Field | |
|---|---|
| `event` | what `tools/scripts/build.mjs` made, in base64 |
| `tests` | what `plan()` of [compare.mjs](../../../tools/scripts/compare.mjs) makes of the tests, with a `seed` if you like |

The answer has `lines`: what the script asked the game and what it gave, the same lines as in [check.mjs](../../../tools/scripts/README.md) and in the panel. One call may take a fifth of all steps.

**A wrong question** gets a status above 399 and `{"wrong": "a sentence"}`. A script that fails is no wrong question: it has status 200 and `error`.

## Anybody can ask a public address

| What somebody may try | What ends it |
|---|---|
| a loop without an end, or tests without an end | `STEPS`, for all calls of a request together |
| to fill the memory | `MEGABYTES` for the script, and 100 MB for the whole engine |
| a request or an answer without an end | 300,000 bytes in. Out at most 65,536 characters of what a script prints, as many of its result, and 1 MB for one value between script and engine |
| to read what another visitor sent | each script gets a new store with new memory; nothing is kept or logged |
| to ask from another web page | `PAGE`, the one page that may. A program that is no browser can say what it likes |
| to ask all day | `ratelimits`: 120 requests a minute for one address, and 1,000 for all addresses together, in each place of Cloudflare. With IPv6 the first half of the address counts, for a home has 2^64 of them |
| arguments that take long to read | above 2,000 bytes each byte of the question costs 30 steps, before they are read |
| names that all land in one place of a table | `SECRET`, 16 signs of 0 to 9 and a to f that you give with `wrangler secret put SECRET` or `wrangler deploy --secrets-file`, as [publish.sh](../../../tools/server/publish.sh) does. Without it a stranger can know the order of the tables. No answer depends on it |

**What remains:** somebody with many nets of addresses can use up the 1,000 of all for everybody else. Put a login in front where that matters.

**There is no login.** For your own server put one in front, and take out the general `POST /` when you only need your own rules.

## Your own game

The engine here has the class of the demo page, `game` with `gold` and `buy`. Build it with yours, the same C# file as in Unity, and scripts find on the server what they find in your game:

```sh
GAME=path/to/Game.cs tools/server/build.sh out/server
```

The class is `Game` with `[Guest("game")]`, needs a constructor without arguments, and can use no part of Unity. Or your script only gets its input as `arguments`, as the claim does: then no build of your own is needed.

## How fast

In workerd, the program that Cloudflare runs Workers with. [How it was measured](../../../docs/research/2026-12-31-the-same-result-on-a-server.md).

| Processor time of a request, ms | the first of a new Worker | later |
|---|---:|---:|
| a small script in JavaScript | 7 to 11 | 5 to 6 |
| a small script in Lua, or the claim | 4 | 2 |
| an endless loop until 500,000 steps are over | 8 | 6 |
| the same with 20 million | 80 | 70 |
| an event with 3 tests | 26 to 41 | 20 |

The Worker starts in 0.13 seconds and has 52 to 84 MB of memory.

**The free plan gives a request 10 ms,** and has some patience when a Worker rarely needs more. That is enough for scripts with at most 500,000 steps, and `STEPS` stands there. For events with several tests, or for 20 million steps, take the paid plan, from 5 dollars a month.
