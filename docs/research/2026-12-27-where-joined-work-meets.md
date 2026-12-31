# Where joined work meets

2026-12-27, on `main` at “perf(csharp-wasm-core): merge a smaller Tiny, fewer cells, a faster loop for phones, and Kotlin's repairs” (2026-12-27, not in this repository) (the core at `dc33eef22`). In the last day a second switch, a smaller Tiny, repairs of the bindings and of Kotlin, fewer cells and a faster QuickJS came together. Each was tested alone. This is the last run of all attacks on the guests before the second review, and one round on the places where two of these changes meet.

The tests are the parts `joined` and `component` of [test/AttackGuests2](../../test/AttackGuests2/README.md), on .NET 10. No phone and no Unity editor has run them.

## What broke

**1. After an update of the app a plugin could stay away for ever.** A plugin whose struct changed is refused since today, and that is right. The component keeps two versions of a module and tried two at most in one start. When the app is updated and refuses both, it ended there: nothing ran, the server was not asked, and so at each start after it, though a good version lay on the server. With one kept version it did ask. Before today both would have started, with the price for the count. *Repaired in `WasmBehaviour`:* when no kept version starts, it asks the server, once in each start. The two that have just failed are not started again when the server gives them. [The page](../../unity/server.md#a-version-that-does-not-start) says it.

**2. Eight guides gave a program files and did not say that Unity needs a tick for it.** *Tiny* has no files since today, and whoever followed them learnt it from an error of the compiler. *Repaired,* and `tools/links.py` fails now when a guide has files in it and does not name *Files for programs*.

**3. My limits for steps had become loose.** The new core takes 8 % fewer steps for a start of Lua, so an engine that did its start twice went over the limit by 1 % only. They stand a quarter above today's numbers again, also for the faster QuickJS: 0.81 million steps for a start, and 12.8 million for 1,000 scripts instead of 26.6.

**4. One test looked away.** A planted fault got through: `Loader.Keep` takes a newer file for good though the game refuses it, writes over the last good version, and keeps an older one out. The code was right. The test counted two files and did not ask which. *It asks now,* and notices the fault. Another planted fault did not compile and so tested nothing; it does now.

## What held

| | |
|---|---|
| a kept plugin whose struct changed, beside events that save with `Loader` | the plugin is refused by name, the notes of the event stay, and no reward comes twice. When the plugin is refused in the middle of a gift, the gift comes once at the next start. An app that goes back finds the plugin of before and all rewards |
| `game.boss().hp` in 100,000 frames without letting go | one object |
| the same number, with a saved state | the same instance goes back to it. When the boss was let go of since, or in the next start, the number means nobody, and no new boss gets it |
| with 20 calls that wait, each with the boss in its hand, answered in any order | each has its answer and the boss. What was let go of is gone, what was not is one object |
| with a hero that Unity destroyed | each use says so, letting go works, another hero gets another number. A hero of the game's pool that comes back is the same one with the same number, in JavaScript and Lua too, also after the way back to `Remember` |
| a global that never changes, now a constant of the code | a second instance has its own value. After a restored state the code has what C# reads, also in another instance that shares the global, and after a state that is cut anywhere |

**One thing to know:** a call that the game stops with `Stop()` cannot let go of what it holds. That object stays until the plugin ends. With the count it is one object and no longer one for each call.

## The whole series

| | |
|---|---|
| all of `test/AttackGuests2` on .NET | 1,534 tests, 0 wrong, 13 known, before the new ones |
| JavaScript, Lua, the plugin, the crowd and chaos on IL2CPP, x64 | 276 tests, 0 wrong, 1 known |
| `test/il2cpp.sh` with the specification, random modules, stacks, use and guests | 0 wrong |
| `test/Versions`, with files of two older forms | 478 tests, 0 wrong |
| `unity/check.sh` | passes |
| after the merge with the newer core at `176e68838`: all of `test/AttackGuests2` with the new tests, and `test/Versions` | 1,594 and 478 tests, 0 wrong |
| planted faults of the guests, before that merge | 195 of 197 noticed. The other two stood nowhere: the line they change is written with `Ints.Max` now. They are in their place again, and noticed |
| planted faults of the core, before that merge | 540 of 542 noticed. See 4 for the other two |

I planted seven faults for the new tests, by hand and not in the lists. Six are noticed. The seventh changed nothing: its condition was never true.

Not run in this round: `test/check.sh` as a whole, the older parts `AttackGuests`, `Month` and `AttackOrder` on their own, and ARM64.
