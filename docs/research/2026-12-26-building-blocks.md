# Building blocks for events: what they cost and what was tried

The list and the reasons are in [building-blocks.md](../../tools/scripts/docs/building-blocks.md). This is what was measured on 2026-12-26, in a cloud container. All eight groups are built, 7 and 8 last.

## In the download of a game

`docs/research/scripts/building-blocks/size.sh`: code of Unity's il2cpp for Linux x64, program and metadata zipped, against the host of commit `39e73100d`. The game in it draws nothing.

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

The comparison is with the host of `39e73100d` on the core of that moment. By symbol it is all code of the host: no class of .NET came along but the reading of a number.

- The host asks `game is IEventViews` while the game runs, so the linker keeps all of it. That is the price of "implement only what you want".
- The very first version took 25 KB. One `HashSet<string>` in a function of ten lines was 40 % of the new machine code, because nothing else in such a game uses that class. A list does the same work for 60 parts.

## While an event runs

The template `race`: 89 KB, 38 KB with gzip. The wheel of fortune has 79 KB. Steps on WasmCore, of the 20 million that a call may take:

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

## Found on the way

In the preview, a field lost letters when somebody typed fast: the script's answer brought back an older text. The page now keeps what the player typed, unless the script writes something of its own. A drawing in Unity does not have this, because the host has each letter before the script hears of it.
