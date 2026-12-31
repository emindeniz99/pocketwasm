# Where the time of an event goes

**More than half of it went into making register code, at each start again. The module keeps that code now, so a second start takes a third of the time.** A first start takes some 10 % less.

The question came from [the last round on devices](2026-12-27-the-last-round.md): scripts got 18 % faster, and the five sample events 1 to 6 %. A run is a new instance and three days of an event, with all answers of the game in C#.

## The parts, before

Microseconds on x64 as IL2CPP builds it with `-O3`, the fastest of 200 runs, with a clock in a copy of the core ([clock.sh](2026-12-27-where-an-event-goes/clock.sh)):

| | making code | main loop | the game's functions | new instance | C# around | together |
|---|---:|---:|---:|---:|---:|---:|
| offer | 946 | 274 | 10 | 264 | 134 | 1,629 |
| daily | 1,024 | 229 | 8 | 261 | 59 | 1,581 |
| wheel | 1,141 | 427 | 14 | 273 | 57 | 1,912 |
| questions | 1,136 | 502 | 13 | 275 | 59 | 1,984 |
| hunt | 1,555 | 1,104 | 28 | 254 | 77 | 3,018 |

- **Making code has 52 to 65 %.** An event calls 170 to 218 of its 400 to 450 functions, most of them once or twice.
- **The main loop has 14 to 37 %.** So 5 % fewer cells give an event 1 or 2 %.
- **The functions of the game with their texts have 1 %.** There are 12 to 58 calls in three days. Texts without a copy would save nothing that a player notices.
- From the bytes on, 0.1 ms for reading and 1.0 to 1.2 ms for the check of all functions come on top.

## What was built

| | |
|---|---|
| The `Module` keeps the code | The next instance takes the same arrays, if its store gave the same numbers to its functions, tables, globals and types, and its constants are the same. That is so when each instance has a store of its own |
| No copy of each `Item` | An instance copied the description of each of its functions and globals, 50 KB, and nobody kept the copies |
| Constants, imports, names | One pair of arrays for all constants, no text for an import that is right, one decoder for all names |
| Numbers of one byte | The reader takes them without a loop and without a second call. The validator and the compiler both read that way |
| `script.Prepare()` | A loading thread can make the code of an event ahead, with an instance that nobody starts |

**The steps stay the same.** Who finds code ready pays what it took to make it, in steps and in bytes of the limit. An event costs the same number at each start and on each device.

**What is not kept:** functions with handlers for exceptions, which hold tags of their store, and those that wait with `memory.atomic.wait`. After `Restore` with other constants, or `Link`, an instance makes its own code and shares none of it.

**The price:** 2.2 KB in the app, zipped (ARM64, `-Os`, stripping High: Tiny 102.8 to 105.0 KB, all parts 172.0 to 174.2). The module also holds the code after its last instance is gone: 106 to 145 KB after a run of a sample event, 201 to 236 KB when `Prepare` made all of it. That is 2.4 bytes for each byte of those functions in the file.

## After

Milliseconds on x64, the fastest of 200 runs ([parts.sh](2026-12-27-where-an-event-goes/parts.sh)). "Second" is a new instance and three days with a `Module` that ran before, and "first" the same from the bytes on. "Ahead" is `Prepare` for all functions, which a loading thread can do:

| | second, before | now | | first, before | now | | ahead |
|---|---:|---:|---:|---:|---:|---:|---:|
| offer | 1.56 | 0.38 | 0.24 | 2.79 | 2.52 | 0.90 | 1.50 |
| daily | 1.61 | 0.45 | 0.28 | 2.86 | 2.63 | 0.92 | 1.63 |
| wheel | 1.86 | 0.63 | 0.34 | 3.10 | 2.75 | 0.89 | 1.51 |
| questions | 1.90 | 0.65 | 0.34 | 3.27 | 2.88 | 0.88 | 1.65 |
| hunt | 2.94 | 1.40 | 0.48 | 4.30 | 3.89 | 0.90 | 1.65 |

With `-Os` it is the same picture: 0.24 to 0.46 for a second start, 0.88 to 0.94 for a first one. A new instance alone went from 0.14 to 0.26 ms to 0.11 to 0.17. After the change the main loop has half to three quarters of a second start.

ARM64 instructions of the whole program for `offer`, `-Os` with the loop for phones, counted by qemu ([arm.sh](2026-12-27-where-an-event-goes/arm.sh)), in thousands. This was counted for the first time beyond the main loop:

| | second, before | now | first, before | now |
|---|---:|---:|---:|---:|
| main loop | 2,121 | 2,121 | 2,121 | 2,121 |
| makes register code | 6,165 | 0 | 6,382 | 6,403 |
| checks the module | 0 | 0 | 7,296 | 7,296 |
| reads the file, for the two above too | 2,886 | 128 | 8,059 | 6,192 |
| the collector and new objects | 3,225 | 2,612 | 4,529 | 3,961 |
| the rest | 1,644 | 1,216 | 2,168 | 1,961 |
| **together** | **16,041** | **6,077** | **30,555** | **27,934** |

With `-O3` a second start has 5,857 for 15,855, and `hunt` with `-Os` 13,348 for 29,080.

The collector has 40 % of a second start here. It works more often in this small program than in a game, whose heap is larger.

## What a game does with it

1. **Keep the `Module`** when an event can start again. The samples make a new one each time, which is right for an event that starts once.
2. **On a loading thread:** `var module = new Module(file); new JzScript(module, functions).Prepare();`. The first start on the thread of the game then costs what a second one costs. It makes the code of all functions, twice as many as an event calls.
3. A server that makes an instance for each request from one module gets it without a change ([such a server](../net.md)).

## Looked at and left

- **Arrays of the instance before.** Nobody tells the core when an instance is no longer used, and what a module left in them would have to be cleared, which is what a new array costs.
- **A check of a function at its first call.** It would save most of 1 ms at a first start. But a module that is wrong is refused when it is read, and the loader and the kit for a live game build on that.
- **A short way for `local.get` in the validator:** 2 % of a first start.
- **64-bit constants in `shr_u`, `and`, `shl` and `i32.eq`:** 4 % of the cells of events for 160 bytes, so 1 to 2 % of an event.
- **The component for Unity** makes a new `Module` for each copy of a prefab. With one for each asset, the second copy would start from kept code. Not built: it is a question of the package, not of the core.

## Found on the way

- **A static field in a class with short methods costs each of them.** With one in `Reader`, IL2CPP asked at each `U()` whether the class was ready, and the method saved five registers for it. The field stands in another class now.
- **`Link` before the first call** would have put code with the number of the new function into the shared arrays. That came out while the test for `Link` was written.

## How it was checked

- `test/check.sh`: 88 parts right. `test/grows.sh` got its new number. `docs/sizes.md` is not measured again here.
- After the merge with the core of the same evening (`971e61715`): `test/check.sh core safety`, 41 parts right. The slower ones ran before that merge.
- `test/il2cpp.sh`, `test/mono.sh`, `unity/check.sh` and `unity/Trial/check.sh` end well. The Trial did not compile since the kit for a live game; that is repaired.
- New: `AGAIN=1 test/Random/run.sh` runs each random module a second time in a new store with the same `Module`, and V8 judges both. `test/Safety` tries other constants, other numbers in the store, a restored state, `Link`, handlers, each amount of fuel up to 400 steps, and four threads with one module.
- 16 faults were planted in the new parts, and the tests notice all of them.

`parts.sh` also writes what callgrind counts by function. The devices have not measured this yet.
