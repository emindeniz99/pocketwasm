# The same script as text and compiled

2026-12-31. How much faster is a script that a server compiled with [JZ](../../tools/scripts/README.md) than the same script as text in QuickJS?

**4 to 42 times, about 24 in the middle.** All ways gave the same results.

| Script | JavaScript as text, ms | Lua as text, ms | JavaScript, compiled, ms | Text / compiled |
|---|---:|---:|---:|---:|
| `fib(27)`, calls of a function | 440 | 347 | 14.5 | 30 |
| a loop of 5 million rounds | 2,626 | 1,573 | 110 | 24 |
| 100,000 objects | 566 | 553 | 28.5 | 20 |
| texts, 20,000 times | 867 | | 222 | 3.9 |
| an event: JSON, classes, a map | 450 | | 10.8 | 42 |

- **Measured** with .NET 10 on x64, on a cloud machine with other work on it, the best of up to 30 rounds. It is not IL2CPP: read the last column, and take times on phones from [the last run on two devices](2026-12-28-the-last-run-on-two-devices.md).
- **The scripts** are the five of [bench/programs/jz](../../bench/programs/jz), without a change. The three in Lua say the same by hand.
- **JZ refuses some JavaScript.** Such a script runs as text. We know no compiler of this kind for Lua.
- **To run it:** `JZ=1 bench/modules.sh` prints a folder. Then `dotnet run -c Release --project docs/research/2026-12-31-scripts-as-text-or-compiled -- "$PWD" FOLDER`.
