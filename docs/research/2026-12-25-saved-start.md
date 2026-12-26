# A started engine from a file

2026-12-25. `SavedStart` does the start of a module and the game's own first part once, saves the state in a file, and goes on from it at the next starts. This note says what it saves, what it costs and what it cannot do.

The day after we tried [a started module from a server](2026-12-26-started-by-a-tool.md), which needs nothing in the app and is as fast.

## Numbers

QuickJS with a library of the game: classes with four methods each, and ten objects of each class. Milliseconds, the best of 30, as il2cpp code of Unity 6000.0 for x64 with `-O3`. No phone took part. The file system had the files in memory.

| Library | start | first start, which saves | saved start | file |
|---|---:|---:|---:|---:|
| none | 12.4 | 15.3 | 2.7 | 213 KB |
| 5 KB | 27.9 | 31.9 | 3.1 | 283 KB |
| 52 KB | 173 | 180 | 4.9 | 849 KB |
| 208 KB | 729 | 748 | 9.5 | 2.8 MB |

Before all of them the module is read: 8.2 ms with the validator, 0.7 without. The first script after a saved start takes 2 to 3 ms more than after a normal one, because the core makes the code of QuickJS's functions at their first call.

With `-Os` the times are up to 15% longer and the picture is the same. [run.sh](2026-12-25-saved-start/run.sh) makes the table.

It adds 7 KB to a game, of which 3.5 KB are saving and restoring a state: ARM64, `-Os`, zipped, stripping High. A game that does not use it pays nothing at that level.

## When it does not use a file

It starts from the beginning and writes the file again when the file

- is cut off, or has one byte that is wrong: the tests try each length and each byte of a small state;
- is of another version, which is a number of the game;
- is of another module: the state has a sum of the module's bytes;
- needs more memory than the limits allow.

A new file goes to a second place and to the disk itself, and only then the old one is deleted. One thread or process writes at a time. So a game that ends while it writes finds a whole file or none. When the device has no room, the module runs, and `NotSaved` has the exception.

## What a changed file can do

The sum protects against accidents and not against people. Whoever changes the file changes the memory of the module: another price in a script, or another script. That is as much as somebody can do who changes the module, and a signature of the module does not cover the state. The engine around it stays as safe as it is: 2,000 states that were
changed and had the right sum went on or started anew, and none left its memory. So:

- take only files that this device wrote, never one from a server or another player;
- let a server decide what is worth money, as with any data on a device;
- save no secrets: the file has the whole memory.

## What a state brings along

- **Random numbers.** QuickJS chooses the seed of `Math.random` when it starts, so each saved start draws the same numbers. Give scripts a function of the game: `Math.random = chance`. The hash seeds of a program in Rust are the same case.
- **Functions of C#** are in the state by their names or numbers. Give the same ones, and raise the version when they change.
- **Numbers that C# gave out for its objects** mean nothing after a new start.
