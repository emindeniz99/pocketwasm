# Register code on disk: measured, not built

2026-12-25. The core makes register code of a function at its first call. The question was whether a game should save that code and read it at the next start.

**No.** A start gets up to a fifth faster with the validator on, and most starts less than 15%. To skip the validator for a file that the device has checked before saves two to four times as much and needs no new code.

## Numbers

Milliseconds, the best of 30 starts, of a program that Unity 6000.0's il2cpp made for x64 with `-O3` and stripping level High. No phone took part. Three earlier runs, one of them with `-Os`, differ by 6 points at most.

| Start | today | of it compiling | code only copied | with file and check | saved |
|---|---:|---:|---:|---:|---:|
| QuickJS | 16.4 | 2.0 | 15.1 | 15.5 | 5% |
| QuickJS and a script | 21.4 | 5.3 | 17.1 | 18.5 | 13% |
| QuickJS from a saved state | 10.0 | 0 | 10.0 | 10.1 | 0 |
| QuickJS from a saved state and a script | 16.0 | 3.9 | 12.5 | 13.2 | 17% |
| Lua and a script | 12.1 | 2.0 | 10.0 | 10.6 | 13% |
| An event in TypeScript, 77 KB, with three calls | 2.9 | 1.1 | 2.2 | 2.4 | 19% |
| An event in TypeScript, 42 KB, with two calls | 1.4 | 0.4 | 1.1 | 1.2 | 18% |

The same starts without the validator:

| Start | today | with file and check | saved |
|---|---:|---:|---:|
| QuickJS | 8.8 | 8.0 | 9% |
| QuickJS and a script | 13.8 | 10.5 | 24% |
| QuickJS from a saved state | 2.6 | 2.6 | 0 |
| QuickJS from a saved state and a script | 8.5 | 5.7 | 33% |
| Lua and a script | 8.8 | 7.2 | 18% |
| An event in TypeScript, 77 KB, with three calls | 1.8 | 1.3 | 29% |
| An event in TypeScript, 42 KB, with two calls | 0.9 | 0.5 | 41% |

*Code only copied* is the most that saved code can give: the instructions lie in memory, and nobody looks at them. *With file and check* reads them from a file and checks the operands of each instruction. That check is not complete, so a real one would be slower. Here the
percentages reach 41, but the time is 0.4 to 3 ms on this machine.

## Why not

- **The code is large.** QuickJS runs 328 functions in the fourth row: 190 KB of WebAssembly and 813 KB of register code, on the device's disk for each module.
- **A changed file could do more than a changed module.** Register code names registers, globals and functions by their numbers in the store. A changed number reaches those of another module, and a jump back without its counter never ends. So the core would need a second validator, for its own code, with tests of its own.
  A sum with a secret of the device does not help, because whoever can change the file can also read the secret.
- **It is bound to more:** to the version of the core, its ticks, and the order in which a store gets its functions.

## What to do instead

1. **Do not check a module twice.** The validator takes 8 of QuickJS's 16 ms. A changed module that nobody checks can compute nonsense and still cannot leave its memory or its limits; `test/Safety` tests that. So a file that the loader checked when it came can start with `Validate = false`. The component for Unity does that.
2. **Save the state of a started engine.** That takes QuickJS from 16.4 to 10.0 ms, and with the first point to 2.6.

[run.sh](2026-12-25-saved-code/run.sh) makes the table: it patches a copy of the core.
