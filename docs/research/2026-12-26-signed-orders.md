# Signed orders: what the team signs is what the game does

2026-12-26, after [the attacks on the way to the phone](2026-12-26-attacks-on-the-way-to-the-phone.md). Faults 1, 4, 5 and the smaller ones of `LiveEvent` are repaired here; 2, 3 and 6 were repaired in the loader and the component.

## The form

`NAME.json` is the order to the game, and the last field is its signature:

```json
  "start": "{...}",
  "startIs": "json",
  "signature": "88 letters of base64"
}
```

The signature is Ed25519 over each byte in front of `,\n  "signature": "`. The phone looks at the last 110 bytes, compares the fixed letters, and checks the bytes before them as they came. It reads the JSON only after that.

| Considered | Why not |
|---|---|
| A second file, `NAME.json.sig` | Two files come apart in the middle of an upload or in a CDN, and then no phone has an event |
| A field anywhere, over the JSON without it | Somebody has to write the JSON again to check it, and two programs write it in two ways |
| An envelope with the order as base64 in it | Nobody can read what a server has |
| Only the module's signature, with all of it in the module | The settings of a template change without a new module |

The same key can sign modules. An order begins with `{` and a module with a zero, so one is never the other.

## What is in it

`game` and `channel`, `serial`, `version`, `begins`, `ends`, `functions`, `gifts` and `giftsInDay`, the settings, and the SHA-256 of the module. The module needs no signature of its own then.

- **`serial` and not `version`** keeps old orders away, because going back to version 1 is a new decision. `approve.mjs --again 1` gives it a new number. The panel has no memory, so it takes the version as the number.
- **`gifts` only make the table of the game smaller.** An order for a million gems gives what `EventRules` allows.
- **The time** is that of the server's answer, with the `Age` of a CDN, and that of the phone without one.

## What was tried

`test/AttackWay` has 82 checks for this part now, and `known.txt` is empty: each of the 10,800 bits of an order changed, fields added in front and behind, another end of the file, another key, a key of zeros, another game, another channel, an old order, version 1 under a new number, four kinds of limits, a phone that is full, a server that sends without an end. `approve.mjs` was played at a terminal with its key, without one, and with `--to-sign`. The panel in Chromium signs byte for byte as `tools/sign.mjs` does.

**Found by these tests:** three changed bits did not matter at first. The last letter of base64 has four bits that count for nothing, and .NET does not mind them. Only one text is taken now.

## What stays

- **Whoever holds the server can keep the newest event from players,** and can say a wrong time in the answer. An event with an end can so begin again on a phone that has not followed a newer order.
- **A phone that has followed nothing yet** takes any order that the team ever signed for this name, game and channel, when it has no end.
- **A player** can delete what the phone remembers. That helps them to nothing that a new phone does not have.
- **Nobody can take a key back** but with a new build of the game.
- `mcp/approve.mjs` signs with a file on the computer. A key in a safe place needs `--to-sign`.

**Not tried:** a phone, Unity's own downloads, a CDN. The check of Ed25519 is that of the core, and an expert has not looked at it yet.
