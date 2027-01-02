# A second core for plugins: the case against, before 0.1.0

2027-01-02, at main of today. I was asked to argue against and to weigh need and risk. [The other side](2027-01-02-a-second-core-for.md) was written apart from this. Where the other side is right I say so.

**My answer: not in 0.1.0, and nothing in the engine for it. The door for a later engine is open already, and I tried it. What stays closed is a second core for a game that has the component and the kit alone, and that price is real.**

Three things go by the word "threads":

| | What it is | Today |
|---|---|---|
| Real threads | several threads inside one plugin, on one memory | out since 2026-12-28. I agree: results would differ from run to run |
| A plugin on a second core | one plugin, whole, runs beside the game. Nothing is shared | find 4 of the fifth look. **This paper** |
| Fork, child, helper | a plugin starts something below itself | `wasm.join` (a child in the same plugin) and `stacks-1` (tasks by turns) are there. A helper with a memory of its own on another core is a second plugin, so the line above |

## 1. The need

I opened the pages of Roblox and Figma myself on 2027-01-02. The others I know from what a search showed of them. **I found no number for how many games use Parallel Luau, and none for Web Workers. The issues of xLua, HybridCLR and MoonSharp I could not read** (GitHub was closed to this session, and the search found none). Solar2D was not looked at. Not found is not the same as not there.

| Who | What they give | What users do and say |
|---|---|---|
| [Roblox](https://create.roblox.com/docs/scripting/multithreading) | Parallel Luau, years after the first scripts. For "NPCs, raycasting validation, and procedural generation" | The page warns: "Even in parallel, long computations can block execution of other scripts and cause lag." A user asks "why people don't use it more often"; another says games "all ran just fine" on one core ([2024-08-07](https://devforum.roblox.com/t/why-use-parallel-luau/3107906)). "Have not read any accounts of actors being successfully used in real servers" ([2023-03-25](https://devforum.roblox.com/t/are-actors-active-on-real-roblox-servers/2228810)) |
| [Figma](https://developers.figma.com/docs/plugins/frozen-plugins) | plugins on the main thread | "The best way to keep the UI responsive is to split your work into chunks." A worker "won't have access to the `figma` global or any nodes" |
| Shopify Functions | no threads, 11 million instructions a run | users hit the limit; Shopify made the limit grow with the cart |
| [Extism](https://extism.org/docs/questions) | "Plug-ins are single threaded" | "Your host application can do whatever it wants!", such as a pool of plugins on its own threads |
| [Cloudflare Workers](https://developers.cloudflare.com/changelog/post/2025-03-25-higher-cpu-limits/) | more time: up to 5 minutes since 2025-03-25 | the answer to heavy work was time |
| [Defold](https://forum.defold.com/t/how-does-defold-handle-multithreading/65306) | Lua on one thread | the forum says coroutines first, then a native extension ([Slow AI](https://forum.defold.com/t/slow-ai/77423)) |
| [Unity in a browser](https://docs.unity.com/en-us/engine/6000.7/manual/platform-specific/webgl/develop/web-multithreading/intro) | no threads of C#, also in 6000.7 | jobs with Burst only |

**What this shows.** Each host first gives slices or a limit of time. Where a second core exists, the host owns it, and the worker may not touch the scene. Nobody in this list had it in a first release. **The other side is right in this:** Roblox did add it in the end, and the cases are real ones.

**Who computes more than 2 ms a frame, and who should do it:**

| In a game | Who does it best | The plugin's part |
|---|---|---|
| The way of 200 units over a map | the game's C#, with Unity's jobs on all cores | gives the order; the answer comes later (rule 5 of doors.md) |
| A level made on the phone | the plugin, behind a loading screen | `Begin` with more of each frame |
| The level of the day, a table of prices | the game's server | gets the result |
| Checking a player's score | the server, always | nothing |
| A picture, a mesh, sound | the game's C#: 10 times faster here, and the memory is copied in pieces of 64 KB | gives the order |
| **The next move in chess, Python with a real program, a language that translates with `join`** | **the plugin, while the game plays** | **this is the case that a second core serves, and only this** |
| Events, rules, prices | they do not compute | |

## 2. The risks

The core is in better shape than I expected. It has one static field that changes, `Store.here`, with `[ThreadStatic]`. Translated code that stores share goes through `Volatile` (`KeptCode.cs`). `Pending.Done` has a lock and a model with "answers from two threads". `Services` refuses a second thread with an exception. Eight stores run at once in `test/AttackGuests`. **The danger is not there. It is in the component, 2,143 lines written for `Update`, and in the functions of each game.**

| Risk | How likely | How bad | Repair in an app that is out | To find it before |
|---|---|---|---|---|
| A race in the core | low | a plugin's memory is wrong, silently | no | sanitizers, and IL2CPP on two devices |
| A race in the component: `Error`, the list of calls, the flush, `Load()` | high at first | a lost save, an app that ends | no | a new model in `proof`, planted faults |
| A game's C# function on the wrong thread | certain without a hop for each one | Unity throws, or the app ends | no. With the hop each answer waits a frame: see below | the stand-in checks it; a game's own code nobody checks |
| Results that differ from run to run | low: one plugin still runs one thing at a time | the frame in which an answer comes differs, not the answer | the plugin, yes | `store.Now`, seeds |
| The plugin ends and its worker goes on (`OnDestroy`, a new scene) | high | the game waits for the worker, or the worker calls a game that is gone | no | planted faults |
| The app goes to the background | certain | `app_event` 1 "does not come in the middle of a call of `Begin`". A worker is always in the middle, so **the plugin never hears "save now"** | no | a phone |
| Battery and heat | medium | a plugin with a fault takes a whole core, where it has an eighth today; a hot phone slows the game itself | the plan can lower it | a phone, not measured |
| The collector of IL2CPP | not known | it stops all threads, so what the worker allocates pauses the game's frames | no | a phone. Nobody measured it |
| Memory of a helper | certain | a second instance that wrote 16 MB took 16.1 MB more (measured) | the plan, with the word for memory of find 1 | |
| WebGL | certain | the same plugin takes 1.4 s in one app and 11.6 s in the other. A fault of timing shows in one alone | no | every test twice |

**The hop has a price that I measured.** A plugin that asks the game at each step, such as `game.wall(x, y)` for each square:

```text
300 questions, on the thread of the game: 0.010 ms, 34 ns each
on another thread, the game answers in its next frame: 4840 ms, 299 frames
100,000 questions: 5 ms, against 28 minutes (calculated)
```

So a plugin on a worker has to be written in another way: ask seldom, take the map as one block.

**The tests.** The fifth look says three to five days and a round on phones. I hold that for too low by half, which is a guess too. This week's fault in `sockets3.wasm` shows why: 3,020 runs on a real network did not show it, and a network whose order a seed chooses showed it in half of 300 seeds. Nobody can give the threads of a phone a seed. And that fault was in a plugin, which a server replaced. The same fault in the component stays in every app.

## 3. The cheap ways

Measured on 2027-01-02: .NET 10 on x64, the core alone, 500 million steps that ask the game eight times. **No phone, no IL2CPP, so the numbers for a cheap phone are calculated** from the 4 to 7 seconds that the repository counted for these steps. The script and what it said lie [beside this page](2027-01-02-a-second-core/against-run.sh.txt).

| Way | In an app of 0.1.0 | Here | Cheap phone, 60 frames a second | Covers |
|---|---|---:|---:|---|
| `Begin`, 2 ms of each frame | yes | 11.6 s | 33 to 58 s | all that can wait |
| The plan raises it to 4 ms | yes, by the server | 5.7 s | 17 to 29 s | the same, at the price of frames |
| 12 ms while a loading screen shows | yes: one line of the game's C# sets *Milliseconds Per Frame* | 2.0 s | 6 to 10 s | a level, the start of a language |
| All in one frame | yes | 1.4 s | 4 to 7 s, and the game stands | nothing: Android calls that "not responding" |
| **A second core** | **no** | 1.2 s (the fifth look) | 4 to 7 s | work while the game plays |
| The game's C# does the heavy part | only if it was given before the release | 0.14 s, 10 times faster | not measured | ways, noise, pictures, sorting |
| The server computes | yes | | a request | the level of the day, checks |
| The plugin translated to C# (`WASM_COMPILED`) | it is in the app, not from a server | | | a plugin that is known before |

Behind a loading screen a second core is 1.4 times as fast as 12 ms of each frame. While the game plays it is 8 times as fast as 2 ms. **The whole gain lies in heavy work during play,** the one bold row of part 1.

A game that foresees such plugins can have a second core today: the 40 lines of the fifth look are C# of the game.

## 4. The smallest thing that keeps the door open

Nothing is needed. I gave an engine of today two plugins of 2029:

```text
app.HAS-worker in an engine of today: 0 (0: not here). app.worker(0, 0): -52
a plugin that imports app.worker and never asks: it starts, and app.worker(0, 0) gives -52
```

So a later plugin writes `if (has_worker()) ... else slices`, and runs in apps of all ages. A later engine adds a word to `Module.Parts`, and servers and plans pass over words that they do not know.

Two things make the way without a worker good in every app, and both are decided or written: **time of its own for each plugin** (find 3, which the owner chose), and the line of the check list, "call your plugin with `Begin` wherever its answer may one day need more".

**What no small thing does:** bring a second core to an app of 0.1.0 later. That needs C# in the app. The other side may propose to ship it switched off, with a limit that the plan sets. I am against that most of all: code that no player's phone ever ran, switched on in 2028, with no way to repair it.

## 5. The same question for the other layers

| Layer | It answers | Belongs there | Does not |
|---|---|---|---|
| Engine | can this file run, within its limits? | modules, limits, answers that come later, names that say "not here" | threads, frames, players |
| Component for Unity | when does it run? | frames and their milliseconds, the start, `app_event`, time of its own, what the phone says of itself | which version, which player |
| Kit, which people copy | which file is the good one for this phone? | the plan, the words for system, model and memory, some percent first, the way back, the report | who the player is |
| The game's server, Remote Config, LaunchDarkly | who gets what? | groups, countries, payers, tests of A against B, dates | to run code |

**The line:** a decision that needs to know the *phone and the app* is the kit's. One that needs to know the *player* is the server's, and the plugin gets the answer as a value through a function of the game. The plan is a file at a fixed address without a word about the player, by decision, and that keeps the kit small.

Is "some percent first" our job, which the owner doubted? Yes, as far as it is about code that may be broken: nobody else can take a plugin back, and Google Play does the same for apps. A finer percent and a seed serve that. Testing two offers against each other is not our job, and no field of the plan should be made for it.

## 6. What I recommend

1. **Build nothing for a second core in 0.1.0,** neither in the engine nor in the component, and not switched off either.
2. **Correct the sentence in decisions.md:** "two plugins run on two cores already" holds for a game that writes the C# for it. Write "a plugin on a second core" there as a door that is known to be closed, with the numbers of part 3.
3. **Build find 3,** so that slices work in every app.
4. **Three lines for the check list** before a release: call with `Begin`; raise *Milliseconds Per Frame* while your loading screen shows; give the heavy functions of your game (ways, noise, pictures) before the release, for C# is 10 times faster and has all cores.
5. **A sample with the 40 lines** when the first game asks, for the apps that are built then.
6. **Measure on a phone before anybody decides again:** 500 million steps on a worker, as IL2CPP code on the Moto G Play and an iPhone, with the times of the game's frames, the pauses of the collector and the heat. Half a day, and nothing of it goes into the product.

**What it costs, said plainly:** a game with the component and the kit alone, released with 0.1.0, will never give a plugin a second core. A chess plugin of 2028 thinks in slices there: 17 to 29 seconds at 4 ms where a worker would need 4 to 7 (calculated). I accept that, because such a game can write 40 lines before its release, and because what the engine is for, events, rules and prices, does not compute.

**What would change my mind:**

- one real game that says: our plugin computes for more than a second while the game plays, and slices are not enough;
- the measurement of point 6 with no pause of the collector and under 1 ms more in the game's frames, on both phones and on the oldest and newest Unity;
- a way for the game's functions to answer without a frame for each question, with a model in `proof` that breaks with each planted fault;
- a word on WebGL that the owner accepts: slower there, and tested twice;
- the first users turn out to make board and puzzle games, and not shops and events.

With two of these I would build it in the next version, off at first, for the apps that are built then. If "never closed" counts for more than "never wrong in an app that is out", the other side wins, and then plan two weeks and a round on phones, not five days.
