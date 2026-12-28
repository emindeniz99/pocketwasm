# SQL for plugins and scripts, over the SQLite that a game has

2026-12-28. Asked: [sqlitehost](https://github.com/emindeniz99/sqlitehost) runs scripts written in SQL on the SQLite that a game ships anyway. What of it is worth having here? [The page](../sql.md) says how to use it. This is what was measured, and what was tried and left.

## Answers

1. **A search belongs into SQLite.** The ten best of 10,000 rows take 0.5 ms from a script this way, and 101 ms in the script.
2. **Reading is safe with two checks, and not with one.** `PRAGMA query_only` stops `WITH ... DELETE`, which begins with a harmless word. The first word and "one statement" stop a second statement that would switch `query_only` off.
3. **A query without an end can only be stopped in C.** No check of the text finds it, and our fuel does not count there.
4. **Nobody has to write the needs of a plugin down.** They stand in the file: [the plan of the live game](../live-game.md#apps-of-different-ages) reads them there.

## Times

JavaScript in QuickJS, IL2CPP for Linux, x64, `-O3`, the best of 30 rounds in milliseconds, 10,000 heroes. `IL2CPP=1 test/Sql/run.sh time`, and the same with `TICKS="WASM_GUESTS;WASM_COMPILED;WASM_FAST_JAVASCRIPT"` for the last columns. The tick *Fast JavaScript* [left the package](../decisions.md) on the same evening, so those two columns are for who makes C# of the engine with `tools/to-csharp`.

| | 3.45.1 in C | 3.19.3 in C | ours, 3.55.0, as a plugin | the script alone | in C, Fast JavaScript | the script, Fast JavaScript |
|---|---:|---:|---:|---:|---:|---:|
| the ten best | 0.53 | 1.14 | 10.5 | 101 | 0.50 | 38 |
| the sum of all | 0.26 | 0.24 | 6.3 | 5.1 | 0.25 | 1.6 |
| one by its number | 0.022 | 0.021 | 0.14 | 2.5 | 0.010 | 0.98 |
| 100 rows of two columns | 0.27 | 0.27 | 0.59 | | 0.12 | |
| 1,000 rows of two columns | 2.5 | 2.5 | 4.5 | | 1.2 | |

SQLite as a plugin does not win everywhere: a sum over all rows takes as long as in the script.

## How the rows get into the script

Three ways, on .NET 10 with 3.19.3, 100 rows of two columns and one row of one:

| | 100 rows, ms | one row, ms |
|---|---:|---:|
| a struct of lists, and 60 lines of JavaScript that make objects of it | 1.9 | 0.12 |
| a text of JSON, and `JSON.parse` | 0.70 to 0.79 | not measured |
| `object` in the class: the engine makes the objects | 0.35 | 0.033 |

JSON has no whole numbers of 64 bits and no bytes. The first way also named a line of its own library for each error. The third one needed 80 lines in the generator and is what stayed.

## Weight

`2026-12-28-sql-for-guests/size.sh`, ARM64, `-Os`, the program and its metadata, zipped:

| Added to a game with | stripping *High* | *Minimal* |
|---|---:|---:|
| scripts | 9.4 KB | 7.7 KB |
| scripts and compiled plugins | 17.9 KB | 16.9 KB |

The first version of the file weighed 35.9 KB. `List<long>`, `List<double>`, a number as text and `Split` made half of it: each generic type with a number in it is machine code of its own.

## Not tried

- A phone, and the SQLite of iOS or of an Android game.
- A game with `sqlite-net`. Its functions `Prepare2`, `Step`, `ColumnType` and those for the values gave a number, a text and bytes in a program of ten lines (`sqlite-net-pcl` 1.9.172, .NET). Nobody wrote the two methods over it, nor over a wrapper with a `Reader`.
- WebGL.
