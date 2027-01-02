# How many steps a call needs

2027-01-01. An endless loop may not hold a game for seconds, and no honest program should be stopped. So: how many steps do honest calls take, and how long are they on a cheap phone? It decides *Million Steps* of the Unity component, which was 500 for everything.

**The answer: 20 million for a call, and 500 million for what may take long.** All starts and nearly all calls fit into 20. What does not is the reading of large scripts and tables, and that belongs to the start.

## What was counted

[The program](2027-01-01-how-many-steps-a-call-needs/Program.cs) looks for the smallest `Limits.Fuel` with which something ends, to one in a hundred. Steps are the same on each device. The engines are those of the package, and the Python of `plugins/guests/build.sh`.

| | Million steps | In 20 million |
|---|---:|---|
| QuickJS starts; Lua starts; Python that comes started | 0.6; 0.1; 0.4 | yes |
| a script of 50 letters, the first one: JavaScript, Lua, Python | 0.2, 0.1, 0.5 | yes |
| Lua, 400 small functions, 36 KB | 5.8 | yes, up to some 125 KB |
| JavaScript, `JSON.parse` of 1,000 rows, 112 KB, [from before](2026-12-31-scripts-of-a-whole-game.md) | 14 | yes |
| JavaScript, five files of a compiler, 455 KB, only read, from there too | 65 | no: up to some 140 KB |
| JavaScript, a table of 166 KB in a script, read and parsed | 28 | **no** |
| JavaScript, acorn with 241 KB, read and run | 83 | **no** |
| Python, 100 functions, 7 KB | 22 | **no** |
| Python, 1,000 functions, 74 KB | 223 | **no** |
| Python that starts itself, `BARE` | 71 to 86 | **no** |

A frame of the sample games takes at most a tenth of 5 million steps, and a window with 100 parts 0.05 million.

**Python costs 3,000 steps for each letter that it reads**, twenty times as much as the others. Its scripts belong into the start, or into [a file that has started](../../tools/started/README.md).

## What a step takes on a phone

A Moto G Play 2024, release build: 9 to 14 ns in scripts ([measured on this day](2027-01-01-a-whole-game-on-a-phone.md)), 7.5 ns in a plain loop ([on the 26th of December](2026-12-26-phones.md)).

| Million steps | on that phone, calculated | .NET on a PC, measured |
|---:|---:|---:|
| 20 | 0.15 to 0.3 s | 26 ms |
| 500 | 4 to 7 s | 0.65 s |

Older pages say half a second for 20 million, and 12 seconds were said for 500. Both are about twice what this phone took. A slower phone may need that.

## What follows

- **20 for a call.** It is the number that [the page](../../tools/page/README.md), the server for it, the sample for events and the sample with windows have too. So a script that was tried there ends at the same place.
- **500 for the start, and for all that the game does in `Started`.** Games read their scripts there, as [the first guide](../../unity/first-script.md) does. With 20 for that too, a library of 241 KB would not run, nor a Python script of 7 KB.
- **500 for `Begin` too.** It is made for what takes many frames, and holds nobody up: 20 million steps are only some 100 frames of 2 ms on that phone. A program with a `main` that runs for as long as the game does is one single call.
- **20 for the function of each frame,** also when it goes on over many frames. An endless one is found after a second or two and not after half a minute or more.
- **Limits of .NET stay at 10 billion.** They are for servers and tools, which set their own.

Not tried: any of it on a phone.
