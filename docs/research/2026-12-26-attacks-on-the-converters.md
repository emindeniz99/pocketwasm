# Attacks on the converters of components

Done on 2026-12-26 by an AI agent that did not write them and had attacked the core before. `plugins/components/join` (`join.wasm`) shall make a module of a component on the phone. `tools/join-component` does it on the developer's computer and writes the C# as well. The attacker is whoever made the component. The judges are wasmtime 52 and the loader in C#. Tests: [test/AttackJoin](../../test/AttackJoin/README.md). Nothing in `src`, `plugins` or `tools` was changed.

**In none of these tests did a component reach the game's memory or put a word of its own into the C#. The bad faults hit right components, which get wrong data or stop.** 89 tests with a name, 35 known faults with some 20 causes, all in [known.txt](../../test/AttackJoin/known.txt).

## Repaired on the same day

`tools/join-component` is gone, and nothing of what follows stands in `join.wasm` or the loader any more. The tests now run without a known fault, together with 6,000 random components that give the same in the converter, the loader and wasmtime, and 60,000 damaged ones.

- **The time of small files** is counted in steps of the engine and not by a clock. `ComponentConverter.MostSteps` is 20 million and 500 for each byte of the files. Good ones take 10 to 90 for each byte. Names and types of functions are found by a hash, so a file of 1 MB with 60,000 names takes 48 million steps.
- **The loader** counts work too: a million and 32 for each byte. Good components need up to 2 for each byte. A file of 10 KB that asked for 200,000 types ends after 0.2 s in place of 0.9.
- **Start functions** run module by module. When one runs before the data or tables of a later module, code writes these.

One thing stays by design: all parts of a converted component share one memory.

## What broke, worst first

1. **Two interfaces with a type of the same name.** `join-component` keeps types by their short name. The second record `item` is read with the layout of the first: the game got the price 32 and the name `\0\0\0..` where wasmtime reads 7 and `abc`. The enum value `large` arrived as `Green`. Nothing says so. (`csharp.rs:83, 98, 106`)
2. **A text from the game for a component that takes none.** With `run: func()` and `name: func() -> string` the module exports no `cabi_realloc`, and the first call of `name` ends it. Both converters. (`join.c:967`, `main.rs:465`)
3. **A destructor that calls something.** `join.wasm` forbids it, as for a function that gives memory. The standard allows it, and Rust makes such destructors for each resource that owns another one. (`runtime.c:93`)
4. **A plugin that gets a text from the game** reads it at a wrong place: 4 in place of 10804. Both converters refuse parameters of this kind and let results through. (`join.c:868`, `main.rs:189`)
5. **Resources and streams between the game and the component** are refused by `join-component` with a sentence. `join.wasm` makes a module that hands out bare numbers. (`join.c:657`)
6. **Small files that take long in `join.wasm`.** The fuel and the memory of the game end each of them, so give it little of both. A phone needs several times as long as this server.

   | File | `join.wasm` | Loader |
   |---|---:|---:|
   | 815 bytes, a type that doubles 24 times | 7.0 s | 0.01 s, refused |
   | 1.3 KB, instances that double 60 times | 5.8 s, 512 MB | 0.6 s, refused |
   | 240 KB, 20,000 types of functions | 13.2 s | 0.1 s |
   | 340 KB, 20,000 names | 11.2 s | 0.1 s |
   | 27 KB, one module 1,000 times | 6.2 s, makes 20 MB | 0.1 s |

7. **Types deeper than 100.** The loader and wasmtime refuse them. After `join.wasm` a value 400 lists deep arrived with 375, because the stack of the runtime grew into its data. (`join.c:183`)
8. **The order of the start.** All data and all tables are written first, then all start functions run; a component goes module by module. A start function that reads what a later module overwrites gives another result in both. (`join.c:914`, `main.rs:409`)
9. **Smaller ones:**
   - data outside of its memory lands in the next one (both);
   - a function with the name `memory` or `cabi_realloc` makes a module that the engine refuses with "duplicate export name" (both);
   - a `post-return` for an `f64` or `s64` traps, and an exception crosses into the other component (`join.wasm`);
   - UTF-8 that is none crosses, and a borrowed handle that nobody drops is no trap (`join-component`).
10. **One in the loader.** A negative `s8`, `s16` or `s32` in a variant that also has 64 bits arrives with ones in the upper half. (`Values.cs:775`) Compiled code cuts that half off. Both converters are right here.

**Names that end in a C# error, not in wrong data:** a field with the name of its record, a case `case` or `cases`, a function `instance`, `take` or `allocate`, a type `memory`, `instance`, `math`, `encoding`, `wasm-trap`, `i-host` or with the name of the class, and two interfaces with the same last name and function. The developer sees it at once and can only rename the interface. A namespace for the types and one for our own helpers would end the whole group.

## What held

- **C# text cannot be put in through a name.** I tried quotes and code in `url=<..>`, `integrity=<..>` and versions. wasmtime's check, which the tool runs first, allows letters, digits, hyphens and `:/.@+`. `join.wasm` checks no names. Whoever writes a class from what it reads has to.
- **Values that lie:** 7,500 random components with lists, texts in three encodings, variants and a `realloc` that lies. `join.wasm` differed from wasmtime only by `post-return`.
- **Handles that lie:** 16,000 random components with four parts that give, lend, drop and guess handles. `join.wasm` never took a wrong one. All its differences are item 3.
- **Damaged files:** 234,000. No exception but `WasmTrap`, no file above 0.4 s, and each refusal had its reason in words. 150,000 of them began as components without a known fault: two gave another result than the loader, both for item 3. The other 84,000 began with those of `cases.txt` too, and I did not look at each of their differences. One or two in 100 run although the loader refuses them, for a name, a duplicate field or a wrong type in code that nobody calls.
- **A `cabi_realloc` that lies to the game's C#:** minus, behind the end, odd, a trap, without end, and one that calls the game again. Each ended in a `WasmTrap` or in wrong text of the component's own making.
- **The raw functions behind the WASI plugin** can be imported by the program itself. The loader allows it too, and `Services` looks at each call.
- **Real programs** of 22 KB to 2.4 MB with the WASI plugin take 0.25 to 0.4 s.

## Advice for what is not written yet

- **The class for C#:** when the tool runs out of memory it says nothing (`make`, `join.c:16`). Set a text first. A saved result needs a name made of the bytes of the component, of its plugins and of the converter, for a component's own name can be anybody's.
- **Check the result before you trust it.** 1 to 2 in 100 damaged files gave a module that only the engine's validator refused. So a build without the validator must not run this tool.
- The planned C# classes with `[Guest]` had a design and no code that day, so there was nothing to attack.

## What nobody tried

- A phone, or the converter as IL2CPP code. Everything ran on .NET 10 on Linux.
- Converted programs of real compilers against the loader, but for what `tools/join-component/test/run.sh` does. I converted three.
- `join-component` with damaged files. It checks them with wasmtime's library first.
