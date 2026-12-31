# Building blocks for events: what they cost and what was tried

The list and the reasons are in [building-blocks.md](../../tools/scripts/docs/building-blocks.md). This is what was measured on 2026-12-26, in a cloud container. All eight groups are built, 7 and 8 last.

## In the download of a game

`docs/research/scripts/building-blocks/size.sh`: code of Unity's il2cpp for Linux x64, program and metadata zipped, against the host of commit `3d399cccc`. The game in it draws nothing.

| Stripping, optimization | version 2, no group used | all six groups |
|---|---:|---:|
| Minimal, `-Os` | 17.0 KB | 17.6 KB |
| Minimal, `-O3` | 22.5 KB | 22.9 KB |
| High, `-Os` | 17.8 KB | 19.9 KB |
| High, `-O3` | 18.1 KB | 20.8 KB |

These have [the repairs after the ninth round of attacks](2026-12-26-repairs-of-the-building-blocks.md). Before them it was 10 to 15 KB.

With groups 7 and 8, measured in the same way on the evening of the same day. The game in it has none of the interfaces of 7 and 8:

| Stripping, optimization | version 3, no group used | groups 1 to 6 used |
|---|---:|---:|
| Minimal, `-Os` | 27.8 KB | 28.3 KB |
| Minimal, `-O3` | 34.2 KB | 34.6 KB |
| High, `-Os` | 27.8 KB | 28.1 KB |
| High, `-O3` | 30.0 KB | 29.4 KB |

The comparison is with the host of `3d399cccc` on the core of that moment. By symbol it is all code of the host: no class of .NET came along but the reading of a number.

- The host asks `game is IEventViews` while the game runs, so the linker keeps all of it. That is the price of "implement only what you want".
- The very first version took 25 KB. One `HashSet<string>` in a function of ten lines was 40 % of the new machine code, because nothing else in such a game uses that class. A list does the same work for 60 parts.

## While an event runs

The template `race`: 89 KB, 38 KB with gzip. The wheel of fortune has 79 KB. Steps on PocketWasm, of the 20 million that a call may take:

| | Steps |
|---|---:|
| the start, with eight questions to `has` | 76,000 |
| the first view, seven or eight parts | 98,000 |
| a level is won: the bar and the text change | 15,000 |
| the last level: reward, counting, a window | 36,000 |

The host gives the game one tree for each frame in which something changed. Twenty views of 60 parts in one frame took 20 ms on .NET with the stand-in for Unity, nearly all of it in the script and in JSON.

## What was tried

- `samples/scripts/host/run.sh`: each limit with a script that wants more, a game that has none of the groups, and the template as a whole. Unity's own compiler takes the C#.
- `test/AttackAround`: `DemoGame` on a stand-in draws each kind of part with values that no screen has: a bar at 1e300, a share below 0, tabs without a page, an unknown style.
- The template on four engines, and in the panel in Chromium, in English and Turkish.
- `unity/Trial/check.sh`: the app for phones in a dry run, with this host in it, as code of Unity's il2cpp for Linux. It plays the events of version 1; none of its parts opens a view.
- `group`: 2,000 players and 4 groups gave between 430 and 570 players for each. A second test mixed them anew.

**Not tried of groups 1 to 6:** a phone, a running Unity, a drawing with the UI of a real game. `DemoGame` uses `OnGUI` and leaves the moves out. The older and smaller sample *Event* in the Unity package has none of this.

## Groups 7 and 8

- **An ad and the window for sharing open for a touch,** once for each touch. An event cannot begin one by itself, whatever it asks.
- **A thing in the scene has an object as its name between host and game.** Two events can each have a thing `a`, and one that was slow to load cannot take the place of the next one.
- **Reminders are counted in the saved data,** because a phone does not say what waits on it. One whose time is over counts no more.
- **No default does something real** but `UnityStage`: ads, sharing and messages are services that a team chooses. `DemoGame` shows on the screen what would happen.

Tried: 56 checks in `host/run.sh`, among them things that load slowly, are taken away meanwhile or come after the end; `UnityStage` on a stand-in for a scene, with moves that end in the middle; the template *Balloon* on four engines and in the panel; the preview against the host, 7,200 random calls with each of three seeds. The app for phones carries this host and passes its dry run, without a view, an ad or a thing. **Not tried:** a scene of Unity, a phone, any ad, any message on a phone.

## Half the size

The question was whether half of the host could be the script's own library, which comes from a server and costs the app nothing.

**Moving work into scripts would save little.** The layout, the texts, the wheel and the countdown are scripts already: a template brings them. What is left in C# draws, pays, saves, or refuses. A check in the script protects nobody, because the script is what it checks. The one thing that could move is `changeView`, which puts changes into the view before: `Change` and `Remove` are 2 KB of the 66 KB of code that the host has more than version 1, before it is zipped. No other function has more than 2 KB either.

**Leaving files away saves more.** The host is one class in five files now, joined by partial methods. A method without its file is no code at all, so nobody has to edit anything. The table stands in [building blocks](../../tools/scripts/docs/building-blocks.md#what-it-costs), made by `scripts/building-blocks/size.sh`: 29 to 35 KB with all files, 14 to 18 with windows alone, 8 to 11 with none of the four. Each column is what the file adds behind those to its left, so a difference of 1 to 2 KB between two rows says little.

## One class for all languages: the plan

The binding for all languages is not in the project yet on the evening of 2026-12-26. As its page stands then, a class with `[Guest]` serves plugins of Rust, C, C++ and Go, and scripts of QuickJS and Lua. Its page says that JZ has no generator, so **an event of the panel cannot use such a class yet.** The steps, once it is there:

1. **A class `Events` with `[Guest("events")]`** has the functions of `game.d.ts` as methods, one interface for each group as today. `EventHost` stays what it is: the limits, the answers that come later, and the saved data. The class only calls it.
2. **`Task<T>` in place of the id at the end** of a function that answers later. `Later(id, value)` becomes the end of a task.
3. **The generator writes `game.d.ts`.** Two things of ours have to come with it: `@since 3`, from which the check says which players do not get an event, and the texts for the author. Both can stand in the comments of the C#.
4. **JZ gets what it needs from the generator too:** the table of functions with their number of arguments, and lists and objects as JSON. That is `EventHost.Functions` today, a dictionary written by hand.
5. **The test that decides:** each template on JZ and on QuickJS, and one event in Rust, give the same calls in the same order.

Open: the half for plugins costs 16 KB and the one for scripts 36 by that page. A game with events in TypeScript alone should pay neither, so step 4 must not need them.

## Found on the way

In the preview, a field lost letters when somebody typed fast: the script's answer brought back an older text. The page now keeps what the player typed, unless the script writes something of its own. A drawing in Unity does not have this, because the host has each letter before the script hears of it.
