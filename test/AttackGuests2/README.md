# A second attack on the bindings for guests

Written by somebody who had not written [the bindings](../../docs/guests.md), after [the first attack](../AttackGuests/README.md) was repaired. `./run.sh` runs all of it in about four minutes and ends in `N tests, W wrong, K known faults`. [known.txt](known.txt) has the faults that stand, with file, line and cause. A test that is named there has to fail; when it passes, `run.sh` says `REPAIRED`, and the line goes out. [The report](../../docs/research/2026-12-27-guests-attack.md) has the worst first.

| | |
|---|---|
| `names/cases.txt` | C# as games have it, for the generator. The program is that of the first attack |
| `names/ways.py` | whether the generator says what to do in place of what guests cannot have |
| `run/plugin.c`, `run/Plug.cs` | a plugin in C with wit-bindgen's files: 100 calls in slices, answers that come in the middle, calls that are stopped |
| `rust/` | the same 100 calls of a plugin in Rust that holds objects while it waits |
| `run/Script.cs` | JavaScript, Lua and Python: what they reach, how they wait, what they cost |
| `run/Crowd.cs` | 100 scripts in one engine with answers in any order, against the same scripts one after the other |
| `run/Chaos.cs` | 22,000 small pieces of scripts in any order, 73,000 with `LONG=1`, inside each other, with saved states that come back: nothing may be left at the end |
| `two/` | a game that uses the classes of another assembly |
| `many/` | the time of the generator for 300 classes |
| `update/` | a plugin and scripts that get version 2 while version 1 waits, holds objects and stands in the middle of a call; a version that ends at its start; the next version of the app itself; plugins and scripts made for one version of the app in the other one |
| `scene/` | the life of a scene in Unity: `SceneLife.cs` runs on the strict stand-in `Strict.cs` and in a real editor, `Program.cs` has what only the stand-in can do |
| `money/` | money and cheating: files that a player changes, another player's files, clocks, answers of a server, and numbers through the sample's host, `[Guest]` and plain `Imports` |
| `accident/` | what a programmer meets by accident: a state from before the class changed, a number that does not fit, a hero that Unity has destroyed, and Kotlin's class |
| `release/` | the week after: a switch for all events, what support can see, a year on a phone, and two people who publish at once. The part on a phone is in `money/` |
| `joined/` | what was made apart and meets in one game: a kept plugin whose struct changed beside events that save, one number for one object with states, waiting calls and destroyed heroes, and globals that are constants of the code |
| `week/` | the first week of a team: the component, scripts and events with ordinary mistakes, on a phone in Turkish or Swedish. The events are in `money/` |
| `component/` | the component of Unity with a bad version from a server, on the stand-in of `unity/Check`; two versions of the app with a folder each on the server |
| `many-plugins/` | five partners in C, Rust, JavaScript, Lua and Kotlin, each with a class of its own and one that all share, in one store and in five. `dotnet partners.dll hour`, `cost` and `ring` measure; its `il2cpp.sh` does the same with Unity's code |
| `il2cpp.sh`, `mono.sh` | `run/` as Unity's players and its editor run it. In `il2cpp.sh` the game is a DLL that High stripping cuts, without a `link.xml`. Nothing of the first may be published |

**Other programs on the machine change nothing here.** `../AttackAround/Cost.cs` measures work in time of the processor, or in steps, which are the same each time. A clock is for notes only.

`ONLY=lua ./run.sh` runs one part: `names`, `files`, `plug`, `js`, `lua`, `python`, `crowd`, `chaos`, `two`, `many`, `update`, `component`, `scene`, `money`, `accident`, `week`, `release`, `joined` or `partners`. `run.sh` prints the folder with the modules, and the other two scripts take it. `TALK=1` also shows each line of the generator.
