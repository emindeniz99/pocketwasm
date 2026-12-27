# A second attack on the bindings for guests

Written by somebody who had not written [the bindings](../../docs/guests.md), after [the first attack](../AttackGuests/README.md) was repaired. `./run.sh` runs all of it in about two minutes and ends in `N tests, W wrong, K known faults`. [known.txt](known.txt) has the faults that stand, with file, line and cause. A test that is named there has to fail; when it passes, `run.sh` says `REPAIRED`, and the line goes out. [The report](../../docs/research/2026-12-27-guests-attack.md) has the worst first.

| | |
|---|---|
| `names/cases.txt` | C# as games have it, for the generator. The program is that of the first attack |
| `names/ways.py` | whether the generator says what to do in place of what guests cannot have |
| `run/plugin.c`, `run/Plug.cs` | a plugin in C with wit-bindgen's files: 100 calls in slices, answers that come in the middle, calls that are stopped |
| `run/Script.cs` | JavaScript and Lua: what they reach, how they wait, what they cost |
| `run/Crowd.cs` | 100 scripts in one engine with answers in any order, against the same scripts one after the other |

`ONLY=lua ./run.sh` runs one part: `names`, `files`, `plug`, `js`, `lua` or `crowd`. `TALK=1` also shows each line of the generator.
