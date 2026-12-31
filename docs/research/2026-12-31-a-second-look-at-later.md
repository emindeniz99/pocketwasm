# A second look at what cannot come later

2026-12-31, before 0.1.0. [The first look](2026-12-31-what-cannot-come-later.md) found five things that an app needs from its first day. This page asks the same question from other sides: the years ahead, the formats that an app fixes, what hosts that lived long had to add, and a module that is hostile or unlucky. It repeats none of the five.

**All of it was built the same evening.** The function is `app_event`, with a number that says what happened: [what the app tells a module](../doors.md#what-the-app-tells-a-module). The rest of this page is as it was before that.

**One thing more, and three riders.** The one is that no module ever hears that the app goes to the background. The riders are two more numbers for gap 4, one sample that ships an app without a way to update, and two lines for the check list. All else that was looked at holds, and [the list](#looked-at-and-no) says why.

| | What an app of today can never do | Closes it |
|---|---|---|
| [1](#1-the-app-goes-to-the-background-and-no-module-hears-it) | tell a plugin that the app goes to the background, so that it can save | some 15 lines in `WasmBehaviour.cs`, or 5 in `LivePlugins.cs` |
| [2](#2-two-more-numbers-for-the-plan) | take a plugin above 16 MB, or one that needs more than 60 seconds on a slow network | two fields beside those of gap 4 |
| [3](#3-the-first-sample-asks-its-server-once) | get a second version, in a game that copied `Download.cs` | a sentence and one line of the sample |

## 1. The app goes to the background, and no module hears it

**The lack.** `WasmBehaviour.OnApplicationPause` (`unity/Components/WasmBehaviour.cs`, line 656) marks a version on trial and looks at a download. It calls nothing in the module. A module has two calls that the component makes by itself, *Start Function* and *Frame Function*, and frames stop when the app sleeps. So a plugin cannot find out before it happens. Afterwards it can: the clock has jumped. That is too late to save.

A phone may end an app in the background without another word. So a plugin that keeps something between two saves loses it there: the state of a small game, a row of answers for the server, a database in memory. Its author can write after each change, and pays for that in each frame. No plugin of a later day can ask an app of today for the call.

**Hosts that lived long all have this call,** and some got it after data was lost:

- Chrome's extensions have [`runtime.onSuspend`](https://developer.chrome.com/docs/extensions/reference/api/runtime): "gives the extension opportunity to do some clean up", and what waits is "not guaranteed to complete".
- Figma's plugins have [`figma.on("close")`](https://developers.figma.com/docs/plugins/api/properties/figma-on/): "a good place to run cleanup actions", "run as little code as possible", and nothing that waits.
- Roblox has `BindToClose`, and [its page](https://create.roblox.com/docs/reference/engine/classes/DataModel) shows it under "Saving player data before shutting down".
- proxy-wasm calls [`proxy_on_done` and `proxy_on_delete`](https://github.com/proxy-wasm/spec/blob/main/abi-versions/v0.2.1/README.md), and each callback is "called only if exposed by the Wasm module".

All four say the same three things: the call is optional, it is short, and nothing in it may wait.

**Tried** with [a small program](2026-12-31-a-second-look-at-later/Sleep.cs) on the kit's stand-in for Unity:

```text
1. the app went to the back and came again. The module heard it 0 times
2. with OnApplicationPause of the game: told, heard 1 times, and the frame that stood in the middle ended first: 1
3. while a call of Begin stands in the middle: InvalidOperationException: a paused call stands in the middle of its work
```

Line 2 is what a game can write itself today: `plugin.Call("sleeps", 1)` in its own `OnApplicationPause`. `Call` ends a frame function that stands in the middle first. Line 3 is why three lines of the game are not enough: with a call of `Begin` in the middle, the same line throws. Only the component knows what stands where.

**The smallest thing.** In the component, when the app goes to the background and the module is there without an error:

1. Look whether the module exports the function, with the type `i:`. If not, do nothing. So no plugin of today changes.
2. Call it with 1 as `Call` does, with a small number of steps of its own. The system waits a few seconds at most, and *Million Steps* of 500 can be more than that on a cheap phone.
3. When a call of `Begin` stands in the middle, do not call. Say so on the page. A plugin that began such a call knows it.
4. A trap goes to the Console and ends nothing.

Call the same function with 0 when the app comes back. That costs one line, and a plugin can then ask its server again without comparing clocks.

**Two choices are the maintainer's.** *The name:* a field `PauseFunction` that is empty at first helps only a team that thinks of it. A fixed name that is called when it is there helps every app, and `_initialize` is such a name already. *The place:* the component, where each game gets it, or `LivePlugins.OnApplicationPause`, which is there already and is a file that a game copies. The rule at the top of the decisions speaks for the component: nobody misses this before the release.

**Scripts and events** need no code of ours. Events note what they gave when they give it, as [versions.md](../versions.md) has it; that was not played again here. For scripts add "the app goes to the background" to *What the player did* in [the functions to give before the release](../live-game.md#functions-to-give-before-the-release).

**Costs** some 15 lines in the component, 0.2 to 0.4 KB as a guess, not measured. `tools/forms.py` and [doors.md](../doors.md) get a line, for the name stays for the life of an app. **Test:** the three lines above with the answers 1, 1 and "not called", a module without the export, one whose function never ends, and one that traps in it. `unity/Check` has `OnApplicationPause` by reflection already.

## 2. Two more numbers for the plan

Gap 4 lets the plan give *Million Steps* and *Memory Megabytes*. The component has two more numbers of the same kind, and the kit leaves both as they are (`WasmBehaviour.cs`, lines 61 and 64):

| Field | At first | What a later plugin meets |
|---|---:|---|
| *Max Download Megabytes* | 16 | CPython, started, has 8.6 MB before zipping ([measured](2026-12-26-python.md)), more than half of it. A file above the limit is an error in each app, for good. Whether Unity counts the bytes before or after unzipping was not tried |
| *Timeout Seconds* | 60 | the whole download, not the wait for its first byte. 3 MB zipped need 400 kbit/s. A player below that fails at each start, pays for the bytes each time, and a failed download does not count against the version, so nothing else happens |

**The smallest thing:** two fields more in `Line`, read where gap 4 reads its two. Or no field: let the download limit follow `megabytes` of the plan, and give the time a floor that grows with it. The same sentence holds as for gap 4: `live.json` has no signature, so who holds the server can raise them.

The other numbers need nothing. A plugin can read an answer above 1 MB (`HttpRules.BytesReceived`) in pieces with `Range`, and files have 64 MB.

**Costs** as gap 4. **Test:** a file of 17 MB with and without the field, and a server that sends 1 KB each second.

## 3. The first sample asks its server once

`Download.cs` in [unity/server.md](../../unity/server.md) sets `SignedName = "coins"` and `LowestVersion = 2`, a number in the code. The page says what follows: a kept module is taken, "and the next start does not ask the server" (`WasmBehaviour.Found`, line 689). So an app that ships this sample downloads one version and never another. It has no switch either. The page says "from your configuration" forty lines further down, for the way back, and points to the kit at the end.

**The smallest thing:** one sentence above the sample, and `LowestVersion` from a field with that sentence as its tooltip: *a number that is fixed in the app means that the first download is the last one. Read it from your server, or take the kit.* No code of ours changes.

## Two lines for the check list

Both are for [the week before the release](../live-game.md#the-week-before-the-release) and [the years after](../live-game.md#the-years-after). No download brings them.

- **`services.Flush()` when the app goes to the background,** in a game that gives plugins a folder. [use.md](../use.md) and the sample `Ready.cs` say it, and the check list does not. With gap 1 in the component the plugin hears it first and the game flushes after it, so say the order.
- **Twice a year, ask your server with the oldest phone that you support.** A phone that gets no more updates keeps the certificates and the encryption of its year. The kit refuses each redirect, so the old address has to answer such phones itself, for as long as they play. Not tried here.

## Looked at, and no

| | Why |
|---|---|
| Random bytes that are good enough for a key | `Services.Fill` takes four bytes from each new GUID, whose bytes the system chooses, and a game can give its own |
| A signed file under another name, or a test file for all | the signature is for a name and a version, and the component asks for *Signed Name* |
| Going back to a signed version that had a hole | who holds the server can do it, and [the page says so](../live-game.md#publish). A floor that phones remember would end `--back`, and needs the model of the loader. A player who changes their own phone has stronger tools, and the answer to them is the server |
| A key that signs keys, so that a stolen one can be ended | the reason of the first look holds: the thief needs the server too, and a server can get new locks. A lost key is a copy in a second place |
| Ed25519 falls | a new algorithm is a section with another name, and a line of the plan with a new word. HTTPS falls at the same time |
| `live.json` with no way to grow | it has three: `live` is 1 or the file is no plan, a field that is not known is passed over, and a word that is not known is a lack. Its limit is 100 KB, some 400 lines |
| Asking every 300 seconds, a number in the app | a CDN answers it, and the file is small |
| The same players first each time | `PartOf` takes the name of the plugin into the hash |
| Languages where numbers and dates are written another way | `LivePlan.cs` compares words and names the invariant culture. Other files were not read for it |
| Files that pile up | events delete the modules of events that ended (`UnityEvents.cs`, line 124), a name keeps two versions, the list of failures 100 words |
| A compiler of 2030 that uses new parts by itself | it happened: [Rust 1.82](https://blog.rust-lang.org/2024/09/24/webassembly-targets-change-in-default-target-features/) switched two on, and such a file "cannot be decoded" by an engine without them. Here each file goes through `lower.mjs`, and `needs` keeps it from old apps |
| A number for the form of the host, as proxy-wasm exports one | the names of the modules are that number: `guest-2`, `stacks-1` |
| A plugin that must know which engine it runs on, to go around a fault | the first word of `Module.Parts` is the version. A line of the plan that needs `0.1.0` is for those apps alone (read in `Line.Lacks`) |
| Settings for a plugin in the plan, as [Extism's `config`](https://extism.org/docs/concepts/manifest) | the plugin comes from the same server and can carry them |
| "Which version was here before me", as Chrome's `onInstalled` | a plugin writes its version into its own file |
| A last call before the switch takes a plugin away | `gone` tells the game. A module that is switched off for a fault should not be asked |
| The clock in 2038 | `app.time` has 64 bits |
| A law of one country, children, a player who wants their data gone | events know the country and come from a server that decides. A report has no name and no number of a phone. What a plugin kept is on the phone and goes with the app |
| Stores that hide apps with an old target | they hide them from new players. Who has the app keeps it, and that is the case here |
| Threads, joining in *Tiny*, speed of scripts, a second key in the app | decided, with reasons that still hold |

## What was not looked at

Orders of events and `all.json`, scripts as text, `tools/scripts`, WebGL, the code of the signatures, the models in `proof`. No phone and no editor: the trial ran on .NET with the stand-in. Of Luau, Shopify Functions, WAMR, wasm3, Factorio and the hot-update systems for Unity nothing was read, so nothing is said about them. Of Roblox only the one page, which shows `BindToClose` in a sample and does not say how long it may take. Unity's page on `OnApplicationPause` was read and says nothing about a phone that ends an app; that a phone may do so is what [use.md](../use.md) says already. The costs are guesses.

## Run it again

```sh
docs/research/2026-12-31-a-second-look-at-later/run.sh OUT      # .NET 10 and wasm-tools, a minute
```

It ran on 2026-12-31 on x64.
