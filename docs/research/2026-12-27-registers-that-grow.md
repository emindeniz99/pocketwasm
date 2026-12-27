# Registers that begin small

**A new store takes 55 KB in place of 1,191, and is there after 11 µs in place of 147. Programs do not get slower: 6 % faster on this PC, and as many or fewer instructions on ARM64.** The code waits for [the fast form](2026-12-26-is-our-fast-form-right.md), because both change how a call finds its registers. Until then it is a patch: [registers.patch](scripts/registers-that-grow/registers.patch).

| | before | with it |
|---|---:|---:|
| a store, an instance and a call of a small module | 1,191 KB, 147 µs | **55 KB, 11 µs** |
| calls of `shout.wasm` in a second on four cores, each with a new store ([net.md](../net.md)) | 3,900 | **20,500** |
| 25 programs as IL2CPP code, x64, five layouts | 1.00 | 0.94 |
| instructions of the main loop on ARM64: loop, calls, sorting | 1.000 | 1.000, 0.985, 0.993 |

"Before" is the fast form at 2b5f1602 joined with the core at 9419f9c4, but for the calls in a second: those are of the core before the fast form, so a part of that gain is not from here.

## How it works

- `Limits.Registers` and `Limits.Depth` stay the limits. A store begins with 1,024 registers and places for 256 calls, and doubles them when a module needs more. What is more than at first counts against `Limits.Bytes`.
- The main loop asked one question at each call already: are there clean registers up to here? If not, it leaves for `Store.Begin`. There they grow.
- The same for the places of calls: the loop compared the depth with the limit, and now compares it with how many places there are.

## What went wrong first

The first version let the main loop take the new array and go on. All tests were right, and .NET was as fast as before. **As IL2CPP code all programs were 13 % slower, also a loop without any call**, because a variable that is assigned twice is no longer where clang had it.

So the loop does not know of it. It ends, as it does for C# functions far down, and `Store.Further` begins it anew at the function that stands there. Calls behind a `return` to C# went the same way, which took code out of the loop: that is where the 6 % come from.

Whoever changes the main loop has to measure it as IL2CPP code, with `bench/speed.sh` and `bench/count.sh`.

## What does not grow

- Builds with `WASM_COMPILED`: code that was compiled with the game keeps the array in a variable. They begin with the whole limit, as before.
- Builds with `WASM_SWITCHING`, for the same reason.

## Tests

On the joined state: `test/check.sh`, `test/il2cpp.sh safety stacks use`, and twelve planted faults, all noticed. The new cases let registers and places grow while calls stand below, through a C# function, in slices, at the end of a function, and for a stack of a plugin that comes back further up.

## To take it in

After the fast form is in: `git apply --3way docs/research/scripts/registers-that-grow/registers.patch`, then `test/check.sh`, `bench/count.sh` and `bench/layouts.sh`. The patch has its pages too: `net.md`, `security-check.md` and `how-it-works.md`.
