# The memory of a module

Decided on 2026-12-26 with a trial, then built; the numbers below are of both. One class, `Memory`, stands for each kind of memory: several in one module, addresses of 64 bits, pages of 1 byte or 64 KB, and later shared memory.

**Decision: a memory is a list of pieces of 64 KB, and a piece exists only after somebody wrote to it.** `WASM_NO_PIECES` gives one array instead, for a game that wants the last percent of speed.

## The two shapes

| | One array | Pieces |
|---|---|---|
| Growing | makes a second array and copies; both exist for a moment | makes a longer list. Nothing is copied |
| Pages that nobody touched | take room | take nothing |
| Giving back | never | `memory.fill` with 0 and `memory.discard` over whole pieces, and a saved state that is smaller |
| The most | 2 GB, the largest array of C# | 4 GB, a page less with addresses of 64 bits |
| An access | one check of an array | two checks, and one for a piece that is not there |
| C# sees | all bytes as one `Span` | a `Span` inside of a piece, a copy across the edge of two |

## Measured

The trial, which decided. `bench/speed.sh`, IL2CPP for x64 with `-O3`, 20 programs in C and in QuickJS, two orders of the linker, without SIMD. The number is the time, with one array as 1.00.

| | pieces of 64 KB, all there | 64 KB, made when touched | 1 MB, all there | 1 MB, made when touched |
|---|---:|---:|---:|---:|
| all 20 | 1.04 | **1.04** | 1.12 | 1.09 |

As built, on 2026-12-27, five orders of the linker, the time with `WASM_NO_PIECES` beside that with pieces ([the whole table](research/2026-12-27-speed.md#what-two-parts-of-this-core-cost)):

| | pieces | one array |
|---|---:|---:|
| 8 programs in C | 1.00 | 0.96 |
| QuickJS starts | 1.00 | 1.14 |
| 11 scripts in QuickJS | 1.00 | 0.95 |
| 5 scripts that JZ compiled | 1.00 | 0.96 |
| all 25 | **1.00** | **0.97** |

At first pieces took 7 percent more time. Two thirds of that came from one static field with a start value in the class `Memory`: IL2CPP then asks at each access whether the class is ready. The field stands in a class of its own now.

What QuickJS holds, from `test/Use`:

| | held | size |
|---|---:|---:|
| after its start | 384 KB | 1,344 KB |
| with 100,000 objects of a large event | 13,056 KB | 14,272 KB |
| after they were freed | 13,056 KB | 14,272 KB |
| after `Restore` of the state from the start | 384 KB | 1,344 KB |

Its allocator does not clear what it gets back, so freeing gives nothing back. A saved state does.

## What an instance takes beside its memory

On .NET 10, x64, by [cost.cs](research/2026-12-26-a-stranger-follows-the-guides/cost.cs). *Before* is the core at 856c3f58, of the night to 2026-12-27:

| | before | now |
|---|---:|---:|
| a store with a module of two functions | 1,123 KB | **46 KB** |
| `shout.wasm` of [net.md](net.md), 28 KB, with its store | 1,198 KB | **123 KB** |
| the same after a call | 1,402 KB | **298 KB** |
| QuickJS with its store, before its start | 1,510 KB | **461 KB** |
| the code of all functions of QuickJS, when all were called | 2,275 KB | [1,049 KB](research/2026-12-26-cells-in-the-core.md#memory-and-starts) |

- **A store** begins with 1,024 registers and places for 256 calls, 40 KB. It doubles them when a module needs more, and what is more counts against `Limits.Bytes` ([how](research/2026-12-27-registers-that-grow.md)).
- **A store that nobody holds goes.** In a game and in Unity's editor the collector takes each number on a stack for an address. So the store that was called last can stay until later calls write over that place. With 100 stores it was one of them on Mono.
- **Code** is made at the first call of each function, 8 bytes for a cell, and counts too. Few modules run all of theirs.
- **The file** and what is known of it belong to the `Module`: 316 KB beside the 660 of QuickJS, once for all instances.

## Three ways to an address

1. **Memory 0 with 32 bits and pages of 64 KB**, which is nearly every module. The main loop does it: the number of the piece is `address >> 16`, and the check of the list is the check of the standard, because such a memory has only whole pieces.
2. **An address that is not aligned, or whole ranges.** Functions of `Memory`, which can cross from one piece to the next.
3. **Everything else** goes through the same loads and stores, with an instruction before them (`Memories.cs`):
   - `Narrow` makes 32 bits of an address of 64 bits and its offset. What does not fit becomes the highest address, and a memory with 64 bits stays a page below 4 GB, so nothing is there. Tables with 64 bits use the same instruction.
   - `CheckPlace` compares with the size in bytes, for pages of 1 byte, whose size no piece ends at.
   - `UseMemory` gives the main loop the words of another memory, and again those of memory 0 behind the access.

The first plan was a second set of loads and stores for the third way. The three instructions are smaller, and the usual accesses do not pay for them. An access to another memory costs three instructions in place of one: a tool that joins modules should make the busiest memory the first one.

## What counts

Growing takes the bytes from `Limits.Bytes`, not the first touch. C# grows a memory with `Memory.Grow(pages)`, which programs of Emscripten ask their host for. So `memory.grow` tells a program the truth, and no store in the middle of a program fails because the game's limit is reached. `Memory.BytesHeld` says what exists. Giving back changes that number, and not what
counts: the program may write there again.

A program has to help to give memory back. An allocator that fills a free block with zeros, or discards it, gives back each whole piece in it. One that does not keeps its pieces until the instance goes. The `malloc` of wasi-libc does not, and [heap.h](../plugins/guests/heap.h) does it for a program that has that one, in 130 bytes: QuickJS and Lua call it in [`Collect()`](script-host.md#large-tables).

`memory.discard` is a proposal in phase 1. Its text names an operation number of a trial of SpiderMonkey, `0xFC 0x12`, and this core uses that one, with the number of the memory behind it, as wasm-tools writes it. It fills whole pages with
zeros: the text widens a range that is not aligned, so a program can lose bytes beside the ones that it named. There are no official tests yet; `test/Spec/own/memories.wast` has some.

## Shared memory

With `WASM_ATOMICS` a memory can be shared, and it is an ordinary one: a store runs one thing at a time, so nothing here needs a lock ([atomics.md](atomics.md)). The rest of this section is about real threads.

The proposal for threads reserves the largest size when the memory is made, so that nothing moves. With pieces only the list has to be as long as that: 512 KB for 4 GB. A piece is put into the list with `Interlocked.CompareExchange`, and loads and stores of a word that are atomic go
through `Volatile` and `Interlocked`, on the `int[]` of the piece. Nothing of that is built.

## For C#

`Memory.Bytes`, all bytes in one `Span`, cannot exist with pieces. It goes, for both shapes, so that code for one runs with the other:

- `Read(at, length)` gives a `ReadOnlySpan<byte>`: the bytes themselves inside of a piece, else a copy. `c.Bytes(i)` is the same for two arguments of a call.
- `Write(at, bytes)` writes.
- `memory[at]` reads or writes one byte, `ReadInt` and `WriteInt` four.
