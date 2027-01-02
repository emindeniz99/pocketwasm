# A fifth look at what cannot come later

2027-01-02, before 0.1.0, at the commit `860936d1`. An app stays on phones for years, and its engine does not change. Four looks asked what such an app would lack: [the first](2026-12-31-what-cannot-come-later.md), [the second](2026-12-31-a-second-look-at-later.md), [the third](2027-01-01-the-third-look-before-the-release.md) and [the fourth](2027-01-02-what-no-download-brings.md). This one asked from five sides that were used less: the years after the release, what the team at home cannot see, what the door between the game and a plugin does not let through, what other hosts give, and the numbers and names that stay in files.

**Nothing is missing in the core. Three small things are missing around it, and one large door is closed.** The three are in the component of Unity and in the kit for a live game, which are in the app as the engine is. The fourth look found its gaps with one question: what does a game get that has the component and the kit alone? The same question found these.

Nothing is built. The tries lie [beside this page](2027-01-02-the-fifth-look/Program.cs.txt), and [a script](2027-01-02-the-fifth-look/run.sh.txt) played them in a minute: .NET 10 on x64, the component and the kit with the defines of *Tiny*, on [the stand-in for Unity](../../unity/Check/UnityStub.cs). **Nothing ran in Unity or on a phone, and no size was measured:** each cost is a guess beside a number of [sizes.md](../sizes.md), and that page says itself that a line is good to about 3 KB.

| | What an app of today can never do | Closes it | My advice |
|---|---|---|---|
| [1](#1-what-the-phone-says-of-itself) | give one system version, one model or phones with little memory another version of a plugin, and tell a plugin where it runs | three words in `LivePlugins.cs`, some ten lines in `WasmBehaviour.cs` | build it |
| [2](#2-some-players-first-the-same-ones-each-time) | give a version to fewer than 1 of 100 players, or to other players first than the last time | two lines in `LivePlan.cs` | build it: it is free only before the first release |
| [3](#3-a-plugin-that-nobody-calls-has-no-time) | give a plugin time of its own, when the game's C# named no function for each frame | some five lines in `WasmBehaviour.cs` | build it. It is the weakest of the three, for the guides name such a function |
| [4](#4-one-plugin-on-a-second-core) | let a plugin that computes much do so beside the game | some 80 lines in the component, days | not before 0.1.0. Write it down as a closed door, and correct one sentence |

There is no fifth. [What was looked at and dropped](#looked-at-and-dropped) has a line for each.

## 1. What the phone says of itself

**The lack has two halves, and one list of facts closes both.**

**The plan cannot name what a report names.** A report of the kit says `phone: motorola moto g play, Android OS 14`. The plan can tell phones apart by `app-2.1`, by `ios`, `android`, `web` or `other`, and by words that the game's C# set before the release (`LivePlugins.Known`, line 339). That was the reason for `app-2.1` on 2026-12-31: a report named the app, and nobody could act on it. The same holds now for the rest of that line. A system version that comes out after the app, such as the Android of 2028, has no word, and the game could not have given it one.

| Shop 6 breaks | today | with the words |
|---|---|---|
| on Android 16 alone, which came after the app | off for all of that app, or all live with it | `--only os-16` gives these phones version 5 |
| on one model | the same | `--only phone-samsung-sm-a155f` |
| on phones with 2 GB, where 64 MB of a plugin are too much | a word `slow` that the game chose before the release, with the number that it chose then | a line that needs `ram-3` is for phones with 3 GB and more, and the line below it for the others |

What the phones found on 2027-01-02 is of this kind: [four things in sockets and answers](2027-01-02-what-the-phones-found.md) were other on one system than on the other, and no computer showed them.

**A plugin hears nothing at all.** The door has had the place for it from the first day: `app.text` with list 1 gives the variables of the environment ([its line](../doors.md)), and `Services.Environment` is the field for them. Whether the `getenv` of each language ends there was not followed. The component never fills it (`WasmBehaviour.Prepare`, line 1300, sets the arguments alone), and no C# of a game can, for `services` is private there.

```text
app.text(1, 0), the first variable of the environment: -1 (-1: there is none)
a field of the component for the game's C# to set them: none
the words of this phone for the plan: 0.1.0 lower pause stacks-1 join app files http app-2.1 other
a line of the plan for Android 14 alone: this phone lacks "android-14"
```

This half answers the question of what the team at home cannot see. A plugin can tell its own server much already: the time of a function with `app.time`, its memory, that the app ended in the front the last time (a mark in its folder, which `app_event` 1 takes away). **It cannot say on which phone that was,** nor in which app, language or time zone, unless the game copied [Phone.cs](../../unity/Samples/JavaScript/Phone.cs) and gave its functions to plugins. The first look put the time zone there, for scripts. A compiled plugin in a game with the component and the kit alone has no way to it.

**Others have both.** Unity's own Remote Config targets `unity.osVersion`, `unity.model`, `unity.ram` and `unity.cpu` beside the app and the platform ([its page](https://docs.unity3d.com/Packages/com.unity.remote-config@3.0/manual/GameOverridesAndSettings.html), read 2027-01-02). Fastly tells a WebAssembly program where it runs by nine variables of the environment, `FASTLY_SERVICE_VERSION`, `FASTLY_POP` and others ([its page](https://www.fastly.com/documentation/reference/compute/ecp-env/)). proxy-wasm has [`proxy_get_property`](https://github.com/proxy-wasm/spec/blob/main/abi-versions/v0.2.1/README.md) for what the host knows.

**The smallest thing.**

- *In the kit,* three kinds of words more in `Known()`: `os-14`, the first number of the system's version; `phone-motorola-moto-g-play`, the model in small letters with `-`; and `ram-1`, `ram-2`, `ram-3` and so on for each whole GB that the phone has, so that "needs `ram-3`" means at least 3 GB, as a need should. `SystemInfo.deviceModel` and `operatingSystem` are in the kit already, for the report.
- *In the component,* a public field for variables, which the game and the kit may add to, and some that it fills by itself: the version of the app, the system and its version, the model, the memory in MB, the language, the minutes ahead of UTC at the start, and `Module.Parts`. The names are for ever, as each name at the door. Take none that a library reads by itself, such as `LANG` or `TZ`, for a program may act on it in a way that nobody tried. A prefix of our own, such as `APP_`, keeps clear of them.

**Costs:** 0.2 to 0.5 KB for both, as a guess: the limit of a download was 0.2 at most, and the question of a plugin 0.5 to 0.8. A day with tests. Little danger: a plugin of today reads no variable, and a plan of today names none of these words. On phones it needs one look at what `operatingSystem` and `deviceModel` really say on Android and iOS, for the stand-in says what we wrote into it. **Without it:** a plugin that breaks on one system version or model goes off for everybody with that app, and a plugin's own numbers come home without a phone.

## 2. Some players first: the same ones each time

`percent` of a line is a whole number, `PartOf` gives 0 to 99 (`LivePlan.cs`, line 217), and `publish.mjs` says "--percent is a whole number from 0 to 100". The hash is made of the name of the plugin and of the player, and of nothing else.

```text
PartOf(player 0) = 14 of 0 to 99
PartOf(player 3) = 0 of 0 to 99     ->  player 3 is among the first of each version of shop, for as long as the app lives
```

- **The smallest group is one player of a hundred.** In a game with two million players that is 20,000 who get a version that nobody has tried on a phone of players. Firebase Remote Config goes down to 0.000001 percent ([its page](https://firebase.google.com/docs/remote-config/condition-reference), read 2027-01-02), and Google Play takes any fraction between 0 and 1 for a staged release ([`userFraction`](https://developers.google.com/android-publisher/api-ref/rest/v3/edits.tracks)).
- **It is the same group for each version.** The summary of `PartOf` says "not always the same players are the first", and that is true between two plugins. For one plugin the player with the number 0 meets each bad version of it. Firebase has a seed for that, "to select a new randomly-assigned group".

No download changes either. The plan comes from a fixed address without a word about the player, so a server cannot choose, and a field that an old app does not know is passed over. A plugin could carry both versions and choose by a number in its folder, and gives up the way back of the kit with that.

**The smallest thing:** `percent` as a number with a point, `PartOf` from 0 to 9,999, and a field `seed` of the line that goes into the hash. A plan without a seed is as today, and "who has it at 10 has it at 100" holds for each seed. `publish.mjs` learns `--percent 0.1` and `--seed`.

**Costs:** some tens of bytes, half a day with the tests of the kit. **It has to be now:** another `PartOf` puts each player into another part, which costs nothing before the first release and a second rollout for everybody after it. Not tried: what Unity's `JsonUtility` makes of `"percent": 0.5` in the field of today.

## 3. A plugin that nobody calls has no time

Sockets, answers that stay open and a sleep that waits went in this week, each because no download brings it later. All three work "only from a call with `Begin` or the function for each frame, which can wait" (the tooltip of *Servers*). Whether a plugin has such a call is C# of the game: *Frame Function* in its `Prepare`. A game whose first plugin only answers `price()` has no reason to name one, and it must not name one that its plugin does not export:

```text
200 frames, no Frame Function in the app: the plugin ran 0 times by itself
price() wants to wait a second for its server: it waited 0 ms
with Frame Function = tick in the app: 208 times
a plugin without that export, in the app that names it: could not call tick: Unlinkable: the module exports no function tick
```

So a shop of a later year that wants a live table of prices, a timer for an offer, or to try a request again can do none of it in such an app. It runs when the game calls it, for the length of that call, and a plain `Call` waits for nothing.

**Against this find:** both guides name a frame function, `frame` in [live-game.md](../live-game.md#build-it-in) and `update` in `first-plugin.md`. A game that copies them has it, and each later version of its plugin then exports that name. The gap is the game that took the line out, because the start failed without the export.

**Others let the plugin ask for its time.** proxy-wasm has `proxy_set_tick_period_milliseconds`, and "the host will call `proxy_on_tick`". Chrome's extensions have [`chrome.alarms`](https://developer.chrome.com/docs/extensions/reference/api/alarms), "useful for event pages", which else run only when something calls them.

**The smallest thing,** in the way of `app_event` and `_initialize`: when *Frame Function* is empty and the module exports `app_frame`, which takes nothing or the seconds, it is the function of each frame. No plugin of today has that name, and one that does not export it pays nothing. That is the difference to what [the decision on `app_event`](../decisions.md) left out: a number of `app_event` in each frame would have cost every plugin that listens.

**Costs:** some five lines in `Launch`, under 0.2 KB as a guess (`app_event` was guessed at 0.2 to 0.4). Half a day, with a line in [doors.md](../doors.md) and in `tools/forms.py`, for the name stays. Little danger: the path is that of *Frame Function*. **Without it:** the line of the guide is all that stands between a game and a plugin that can never wait. If it is not built, say in [the check list](../live-game.md#the-week-before-the-release): keep *Frame Function*, also when your first plugin does nothing in it.

## 4. One plugin on a second core

[The decision of 2026-12-28](../decisions.md) against real threads says: "two plugins run on two cores already." That is true of the core: stores run on different threads of C#, and `test/AttackGuests` runs eight at once. **It is not true of a game with the component.** There everything runs in `Update`, and the one thing on another thread is the reading of a file (`Send`, line 1042). A plugin gets *Milliseconds Per Frame*, 2 at first, so an eighth of one core at 60 frames a second, and the plan can raise that only at the price of the game's own frames.

A call of 500 million steps that asks the game eight times, on a PC:

```text
in one go, and the game stands still: 1389 ms
with Begin, 2 ms of each frame: 649 frames. At 60 frames a second 10.8 s, at 30 21.6 s, at 120 5.4 s
on another thread, with the core's public functions: 1230 ms, 76 frames of the game went on, the longest took 1.3 ms of them, 8 answers of the game on its own thread, result the same
```

On a cheap phone 500 million steps are 4 to 7 seconds ([counted](2027-01-01-how-many-steps-a-call-needs.md)). In slices of 2 ms that is 33 to 58 seconds at 60 frames a second and about two minutes at 30, which an iPhone in low-power mode has: calculated, not measured. A screen of 120 Hz gives the same plugin four times as much as one of 30.

The third line of the try is what a game's own C# can write today, and what a component cannot be told. The call runs on another thread. A function of the game answers with `c.Later()`, which the core has for answers that come later, and the thread of the game gives the answer in its next frame. The stand-in checks that Unity is asked on its own thread, and it was. This is **not** the real threads of the decision: nothing is shared, and one store still runs one thing at a time.

**Who would miss it:** a plugin that computes. The next move in a board game, a level that is made on the phone, Python with a real program, a language that translates its programs with `join`. Roblox ran scripts on one thread for years and then added Parallel Luau, because "by default, scripts execute sequentially" and heavy logic made games lag ([its page](https://create.roblox.com/docs/scripting/multithreading), read 2027-01-02). Events, rules and prices do not compute.

**What it would take:** a field of the component that the plan can set as a limit; the calls of `Begin` and the start in slices on a thread of the pool; each function of the game and of the component behind `Imports.Each`, which the kit uses already, so that it answers on the thread of the game. In WebGL it is as today. **Costs:** 1 to 2 KB as a guess, for `Begin` of the component was 1.8 to 2.0 ([the decisions](../decisions.md)); three to five days, with the model in `proof` that calls that wait need; a round on phones. **Danger:** the largest here. A function of the game on the wrong thread ends an app without an exception, each answer of the game comes a frame later, and the try above is 40 lines on .NET with one function.

**Not before 0.1.0.** Nobody has asked, what the engine is for does not need it, and the three small things together cost less than this one's tests. But it belongs beside real threads as a door that is known to be closed, and the sentence in the decisions should say "in a game that writes the C# for it". A game that foresees heavy plugins can write those 40 lines before its release, and a sample for it can come with any later version, for the apps that are built then.

## Two lines for the check list

No code, and no download brings them:

- **Call your plugin with `Begin` wherever its answer may one day need a server.** A `Call` cannot wait, and the C# that calls is in the app for good.
- **Think of the words before the release,** as the page says already. With find 1 the system, the model and the memory are there by themselves.

## Looked at, and dropped

| | Why |
|---|---|
| Two plugins that talk to each other | one plugin can carry the other: `join` takes bytes that came over `http`, and they share its memory. proxy-wasm has shared queues for it; here the names of plugins are fixed by `Live.Use` anyway |
| A plugin name that the app never used | the same: a plugin that is there brings it with `join` |
| A newer version while the game plays | the kit waits for the next start. `--back` and a new number bring it at once, and `app_event` 4 lets the old one save |
| A download that goes on where it broke off | a small plugin can fetch a large one in pieces with `Range`, keep them in its folder and join them |
| That the app ended in the front, after the first frame of a version | the kit sees it during a start alone, and that was weighed. A plugin can see the rest itself: a mark in its folder, taken away by `app_event` 1, and a request at the next start |
| Time by function, memory over time, a log of one player | a tool can put calls of `app.time` around functions before the upload; `memory.size`; `http` to the team's own server. With find 1 they also say which phone |
| Why a start was slow | the plugin can count from its first instruction, and not the download and the check before it. The team has the file and a phone of that model |
| A question to one phone | the plan reaches a phone by a word, which only the game's C# gives, and that is [on the list](../live-game.md#functions-to-give-before-the-release). The number of the player does not leave the phone, by decision |
| The memory and the values of a plugin that broke, as Wasmtime's core dumps | a report says no text and no large number, by decision. A memory says all of them |
| How many steps a call has left | the plan raises the limit. Wasmtime gives the number to the host alone ([its page](https://docs.wasmtime.dev/examples-interrupting-wasm.html)) |
| Large data without a copy: a picture, a mesh, sound | C# reads the memory in pieces of 64 KB, so 4 MB are 64 copies. The function that takes them is the game's, and stands [on the list](../live-game.md#functions-to-give-before-the-release). Not measured |
| An answer of C# that comes later, stopping a call, objects that both sides hold | there: `Later`, `Stop`, the counts of [the decisions](../decisions.md) |
| A function that must wait one day and did not at first, as in Figma, where `getNodeById` had to become `getNodeByIdAsync` ([its page](https://developers.figma.com/docs/plugins/migrating-to-dynamic-loading/)) | rule 5 of [the doors](../doors.md): each function can hold up the call |
| A version number for the whole door, as Zed has, where "extensions created using newer versions of the API won't be compatible with older versions of Zed" ([its page](https://github.com/zed-industries/zed/blob/main/crates/extension_api/README.md)) | names that never change, -52, and the question of a plugin do more: one file runs in apps of all ages |
| Settings in a manifest, as [Extism's](https://extism.org/docs/concepts/manifest/) `config` | the second look: the plugin comes from the same server |
| WASI 0.3 and 1.0, a compiler that stops writing the old form, new instructions | [`tools/lower`](../../tools/lower/README.md#what-it-cannot-do) and the converter. Each row of "what it cannot do" is for a later tool, and none for the app |
| A phone with 1 GB | *Memory Megabytes* by the plan, `app_event` 3, and the word of find 1 |
| 30 frames a second, 120 Hz | *Milliseconds Per Frame* by the plan; a part of the frame was left out on 2026-12-31. What is left is find 4 |
| The plan at 100 KB | a line of the kit's own trial has 235 bytes. A plugin that calls 100 functions of the game has some 3 KB, so 30 lines |
| The forms in files: `about`, the signature, `WCS4`, `WCK1`, `WFS1`, `live`, `needs`, `limits`, `Module.Parts` | read again. Each says its form or passes over what it does not know. The signature is the last section, so another kind can stand before it, and `about` is read up to its version |
| More numbers of `app_event`: the focus, the network, the language | the decision of 2026-12-31 holds, and a later app can say more |
| Sockets off at first, the plan without a signature, a second key | decided, and nothing new speaks against it |

## What was not looked at

- Events, `all.json` and the host of events; scripts as text; WebGL.
- Unity and phones. What `SystemInfo` says there, and what `JsonUtility` does, are the two things that a phone has to show for finds 1 and 2.
- Of the other hosts one page each was read today, those that are linked. Nothing of Shopify Functions, and of Envoy only that [the form of proxy-wasm has stood at 0.2.1](https://github.com/proxy-wasm/spec), with a next one that was written and never built. The complaints of their users were not read beyond that.
- No size was measured, and find 4 ran with one function of the game and no component.

## Run it again

```sh
try/run.sh      # REPO=a clone of pocketwasm, the SDK of .NET 10, wasm-tools. A minute
```

It ran on 2027-01-02 on x64, and [out.txt](2027-01-02-the-fifth-look/out.txt) has what it said.
