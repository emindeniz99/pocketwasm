# A script that calls itself through C#, on a phone

2027-01-01, main at 128965b4, a Moto G Play 2024, Unity 6000.6.7f1, IL2CPP, release. [Before](2027-01-01-quickjs-0.19-on-a-phone.md) such a script held this phone for 5.7 s, and its `ScriptHost` was stopped for good. Now `ScriptHost.MaxNested` ends it with an error that the script can catch. [The app](2027-01-01-nested-calls-on-a-phone/Most.cs.txt), [what it said](2027-01-01-nested-calls-on-a-phone/moto.txt), five rounds.

| `MaxNested` | 10 | 15 | 20 | **30, the default** | 60 |
|---|---:|---:|---:|---:|---:|
| JavaScript, until the error is caught, ms | 16 | 27 | 38 | **68** | 201 |
| Lua, ms | 17 | 25 | 37 | **67** | 195 |
| JavaScript, nobody in the script catches it, ms | 14 | 23 | 35 | **64** | 197 |

**The engine goes on, 50 times of 50:** `6 * 7` is 42 after the error was caught, and the same script can try again. C# gets a `ScriptError` when the script catches nothing.

**30 stays well below a tenth of a second,** and 60 would do too. It is not the depth times itself any more, but still more than in step with it: 60 takes three times as long as 30.

## What one exception costs

`game.buy()` throws an `InvalidOperationException`, and the script catches it. Nothing is nested.

| | µs |
|---|---:|
| JavaScript | 535 |
| Lua | 452 |
| thrown and caught in C# alone | 309 |
| the same call without an exception: JavaScript, Lua | 6.5, 13 |

**More than half of it is Android's, not ours.** One for a purchase that fails is nothing. Thirty in one frame are all of its 16 ms: for what happens in each frame a method should give back `false`.

## Seen beside it

The message of the error begins with the place of each call on the way, `Error: script:1:53: Error: script:1:53: ...`, thirty times. The reason stands behind all of them, where a Console or a report may have cut it off.
