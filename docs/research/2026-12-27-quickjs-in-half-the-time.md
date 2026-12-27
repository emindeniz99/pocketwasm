# QuickJS in half the time

2026-12-27. On a Moto the nine small games took [370 ms on the mean in QuickJS, 207 in Python and 123 in Lua](2026-12-27-on-an-ipad.md). Outside of this core QuickJS is no three times slower than Lua. So what costs so much here, and what can go?

**Its file was made for size.** `quickjs-wasi` on npm is compiled with `-Oz` and shrunk once more. A compiler for machine code hides that; an interpreter pays for each instruction. We compile QuickJS-ng 0.18.0 from its source now, with `-O2` and [a patch](../../plugins/guests/quickjs.patch) of 14 changes. **The games take 37 ms on the mean, where they took 80.** The file is 29 KB larger, zipped.

IL2CPP code for x64 with `-O3`, one core of a shared cloud machine, the best of 14 runs that took turns, ms:

| | npm's file | `-O2` alone | with the patch | Lua |
|---|---:|---:|---:|---:|
| entities | 67.4 | 43.4 | **33.2** | 28.6 |
| vectors | 110.5 | 72.6 | **40.0** | 39.6 |
| particles | 43.2 | 34.3 | **24.6** | 15.7 |
| path | 93.0 | 67.0 | **50.8** | 32.3 |
| events | 216.9 | 158.9 | **60.0** | 13.1 |
| inventory | 91.4 | 67.9 | **40.6** | 57.8 |
| results | 104.9 | 69.0 | **37.9** | 11.0 |
| behaviour | 18.1 | 12.7 | **10.2** | 9.0 |
| parse | 120.6 | 96.8 | **85.7** | 50.4 |
| **geometric mean** | 80.1 | 57.3 | **37.1** | 23.5 |
| reading the file, then its start | 7.4 and 5.9 | 8.3 and 4.9 | 9.2 and 5.0 | 3.6 and 1.9 |

**No phone ran it yet.** The part `engines` of [the trial app](../../unity/MAC.md) measures it as before.

## Each step

Steps are what `Limits.Fuel` counts, the same at each run, where a time on this machine differs by 30 %. Thousands, the geometric mean of the nine games:

| Step | Steps | KB, zipped | Where it helps |
|---|---:|---:|---|
| npm's file | 30,535 | 279.0 | |
| `-O2`, without the checks for who works on QuickJS | 21,966 | 307.0 | all |
| The loop: a `switch`, two hints for clang, no counter for interrupts, a shorter hash for names | 20,894 | 306.6 | all |
| Numbers with a fraction compared at once, and equal texts by their address | 20,499 | 306.7 | entities 8 % |
| A field of a literal goes straight into its object | 20,175 | 306.9 | inventory, results 6 % |
| The shapes of small objects stay | 18,844 | 307.1 | inventory, results 17 %, vectors 11 % |
| `f(...list)` without an iterator and without a copy | 17,911 | 307.2 | events 37 % |
| `for (x of list)` | 17,695 | 307.3 | path 7 % |
| malloc and free with one look at the size, and a ring for the shapes | 17,283 | 307.5 | events 5 %, parse 4 % |
| The next element of a list that C makes, and `i++` of a `let` | 17,064 | 307.5 | parse 6 % |
| Stack for what calls itself, and two repairs | 17,072 | 307.7 | none: [safety](#depth) |

**"Events" was the worst for one reason.** `l[i](...args)` made an iterator object, asked for its `next`, put each element into a new list by the general way for properties, and copied that list for the call: 6,700 steps for each `emit` with npm's file, where Lua takes 820. It is 2,700 now.

**Shapes** are QuickJS's lists of the fields that an object has. A shape goes with its last object, so a loop that makes `{ a, b }` and drops it built the shape anew each time. Now those of up to 8 fields stay until 256 newer ones came or the garbage is collected.

## The suspects

| Suspect | Answer |
|---|---|
| `-Os` where `-O2` would inline | **Yes**, it was even `-Oz`: 28 % of the steps |
| Atoms and shapes that hash | **Yes**: shapes made again and again, and seven instructions for a hash where three do |
| The allocator of the library | Hardly asked. QuickJS 0.18 has its own for blocks up to 512 bytes, which looked up the size of each block twice |
| Checks at each call | The counter for interrupts was a load and a store at each call and each jump. Fuel does its work here |
| Reference counting as a call | No: the count is inline, and only the end of a value is a call |
| Values of 16 bytes | No: on 32 bits QuickJS packs them into 8 already |
| Passes of wasm-opt | They make it slower, by 2 % with `-O3`. We use only those that shrink the file |
| SIMD or bulk memory for copies | Nothing to win: 11,000 copies among 42 million cells in "events" |
| Sorting by a callback | None of the nine games sorts |

**Other choices of the compiler:** `-O3` and link-time optimisation take 2 to 3 % more steps than `-O2`, and a larger file. clang's own limit for inlining, 225, makes a file 36 KB larger, zipped, for 0.4 % fewer steps; we take 75. With 25, or with `-Os`, the file has 26 to 31 KB less and scripts take 11 % more steps.

## Depth

WebAssembly keeps most of a frame where QuickJS cannot measure it. So a parser that calls itself 15 times for each bracket ends all calls that the core allows, and with them the engine, before QuickJS sees anything. The people of `quickjs-wasi` met this too. In our build without a remedy 29 of 91 ways to go 100,000 levels deep ended the engine.

Each function that looks at the stack takes 64 bytes of it now, and the parser more. No way ends the engine any more, also when the core allows 5,000 calls and not 8,192. One, a text that grows at both ends, takes longer than a minute with either file: [below](#what-is-left). Three of them, `in`, `Object.keys` and `getPrototypeOf` on a chain of 100,000 proxies, end the engine with npm's file. A function that calls itself gets 835 levels deep, 830 before.

## On the core of the same evening

While this was made, the core got fewer cells for the same work, and the bridge a shorter way from JavaScript into the game. Both engines once more on that core, the best of 10 runs that took turns, and `bench/calls.sh` for one call:

| | npm's file | ours |
|---|---:|---:|
| nine games, mean | 74.0 ms | **35.2 ms** |
| the same, busy functions as C# | 13.3 ms | **8.1 ms** |
| what that C# adds to a game, zipped | 169 KB | 199 KB |
| two numbers into C#, one back | 1.18 µs | **0.83 µs** |
| a record with three fields into C# | 16.6 µs | **9.0 µs** |
| C# calls a function of the script | 1.91 µs | **1.70 µs** |

Lua needs 22.0 ms for the games there and Python 41.1. So QuickJS passed Python.

## Is it still JavaScript?

- **test262**, with QuickJS's own runner on x64: 82,220 tests, 40 errors, the same 40 with the patch and without. They are in QuickJS's list of known ones. The run found two faults of the patch on the way: `delete` read a hash table in the old way, and the name of a symbol counted as a text of its own.
- **With AddressSanitizer** the whole of it ends the same way, with no wrong access. 10,763 tests for lists, objects, calls, classes, proxies, JSON and regular expressions ran with a garbage collection at each allocation too, with nothing new.
- **By hand:** `f.apply(x, list)` uses the list itself when nobody else holds it. A script could reach it by a `WeakRef` during the call and shorten it. No test of test262 does that; a list with such a reference is copied now.
- `test/AttackGuests` has a test for each short way and 19 more for depth. 13 faults planted into the patch are all noticed.

What a script can see: an error for a chain of 100,000 proxies in `Array.isArray`, which had an answer. And the object behind the prototype of a class goes with the garbage collection, as it did, though a small object made from it keeps it until then.

The module asks WASI for the time and for nothing else, where npm's file also asked for random numbers and files. The time zone of scripts is UTC, as before.

## What is left

- **The loop of QuickJS** has most of the steps in games that count and call, three quarters in "entities". An empty `for` takes 132 steps for its 8 instructions.
- **Regular expressions and texts:** "parse" gained least, 1.4 times.
- **`s = 'a' + s + 'b'` in a loop is slow in QuickJS itself,** with the square of the rounds: 0.7 billion steps for 8,000 rounds. `s += 'a'` and `s = 'a' + s` are not. Collect the parts in a list and join them.
- Lua was not looked at. It is compiled with `-O2` already.

## Do it again

[scripts/quickjs](scripts/quickjs): `try.sh games`, `try.sh deep`, `try.sh micro` for single things of the language, `try.sh profile parse FILE` for the C functions, and `test262.sh`. `plugins/guests/build.sh quickjs OUT.wasm` builds the module in 13 seconds, the same bytes each time.
