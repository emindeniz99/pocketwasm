# RISC-V as a guest: a one-day trial

2026-12-27

RISC-V was the one alternative in
[2026-12-27-webassembly-or-what.md](2026-12-27-webassembly-or-what.md) whose
*core* might be smaller than ours — a fixed, regular ISA with a strong C
toolchain. So I built a throwaway RV32IMFD interpreter in safe C#, the way we
build the real core: decode once into cells, no `unsafe`, no reflection, no
runtime code generation. Then the same eight C programs as `bench/programs`,
compiled with clang for both targets, measured under IL2CPP.

The question underneath: **is RISC-V's smaller core real, or does it vanish the
moment you add back what WebAssembly gives for nothing?** The trial shows the
first half: the bare core is about a tenth of ours. The second half was not built,
so it is a judgement and no measurement.

The interpreter and its loader are kept beside this note in
[`scripts/rv32/`](scripts/rv32/) (Rv32.cs, Run.cs, Rv32.csproj — all our own
code). It is thrown away after this; it is not maintained.

## What was built

A translate-once interpreter: each 4-byte word of the executable range becomes
one `Cell { Op; A; B; C; Imm }`, then a `switch` runs cells. RV32IMFD —
integer, multiply/divide, and hardware single/double float (`F`+`D`), because
the benchmark programs do real floating-point. Guests are freestanding ELF32,
loaded flat; the eight entry points are resolved from the symbol table. A
trivial ELF loader and a timing harness sit in Run.cs.

**Correctness:** all eight match the native (clang, run directly) results, under
both .NET and IL2CPP x64 — integer, double, recursion (`fib`), and the
function-pointer indirect call in `qsort` (`jalr`). So the numbers below are
from a correct interpreter, not a sketch.

## Numbers (IL2CPP x64, `-O3`; the authoritative target per AGENTS.md)

Same eight programs, same bench inputs, same 2-second-loop harness for both.

| program | our core (ms/call) | RV32 interp (ms/call) | RV / core |
|---|---|---|---|
| loop | 16.58 | 49.63 | 3.0× |
| fib | 1.67 | 6.79 | 4.1× |
| sieve | 8.59 | 19.49 | 2.3× |
| checksum | 3.55 | 10.52 | 3.0× |
| sort | 2.44 | 4.85 | 2.0× |
| planets | 2.70 | 10.07 | 3.7× |
| matrix | 3.73 | 12.60 | 3.4× |
| particles | 2.72 | 5.54 | 2.0× |

**Our core is ~3× faster** (geometric mean of RV/core ≈ 2.9×). That says nothing about
registers against a stack, for our core translates each function into register code
too. Two things are in the number and were not taken apart: RISC-V is lower-level, so
it runs more guest instructions for the same work (a call has a prologue, an epilogue
and spills), and our core joins pairs of instructions and was tuned for days, while
this one is a day's work. A tuned one would be faster, and larger.

### Size

Machine code, IL2CPP x64 `-O3`, our own generated C++ only (`.text`):

| | code |
|---|---|
| RV32 interpreter **engine** | ~13.1 KB |
| RV32 ELF loader + harness | ~7.2 KB |
| RV32 total | ~20.3 KB |
| our core, **minimal MVP** build | ~132 KB |
| our core, full build | ~291 KB |

So the bare interpreter is ~10× smaller than even a minimal MVP core. Source is
286 lines (Rv32.cs) plus 122 for the loader/harness, against the core's
thousands. Guest files are slightly smaller too: the RISC-V loadable image is
3,500 B against `plain.wasm`'s 4,732 B.

This is the whole case for RISC-V, and it is real — but read the next section
before believing it.

(x64, not ARM64 `-Os`, was measured; the ratios — ~3× slower, ~10× smaller — are
what the decision rests on and would not invert on ARM64. QuickJS-on-RISC-V was
not attempted; the deciding question below settles the matter without it.)

## The deciding question

*What would you have to add to this interpreter until it has what WebAssembly
gives for free?* The interpreter is 13 KB **because it has none of it**:

- **Checking a file before it runs.** WASM validates every instruction once, up
  front — types line up, the stack cannot underflow, every branch is in range.
  A flat RISC-V image has no structure to validate, and whether arbitrary
  machine code is memory- or control-safe is undecidable. Loads and stores
  are checked while the program runs in both: our core does it for each access
  too, so that is no difference. What a RISC-V core has to do on top is to check each
  **computed jump**, and it learns of a wrong instruction only when it gets there.
- **Functions with types.** WASM functions have signatures, checked at the
  boundary. RISC-V has addresses and a calling convention. My harness hard-codes
  "argument in a0, result in a0/fa0" — no types, no checking. A real system
  invents a typed-entry ABI and marshals by hand.
- **Imports with names.** WASM resolves `import("env","f")` by name and type.
  RISC-V has an `ecall` number or a trampoline address; you build the
  name→number registry and its type checks yourself.
- **Limits.** WASM declares and enforces memory/table bounds. RISC-V has a flat
  address space; you impose and check a software bound (the `mem.Length` check).
- **Growing memory.** WASM's `memory.grow` is first-class and bounded. RISC-V
  has no notion of it; you define a convention and still bounds-check every
  access against the current size.
- **No jump into the middle of an instruction.** WASM's structured control flow
  makes this impossible. RISC-V base is 4-byte aligned, but `jalr` computes any
  target, so a misaligned or out-of-range jump must be caught at runtime; add
  the C extension (2-byte instructions) and jumps can land mid-32-bit
  instruction, needing per-target decode. (I left C out for this reason: the
  trial says "C extension only if cheap" — it is not.)
- **Floating point.** WASM has f32/f64 as core types. RISC-V base has no float.
  Either put F+D in the interpreter (I did — that is the 4 KB `Float` method,
  nearly a third of the engine) **or** compile soft-float into every guest
  (rv32im needs ~12 helper routines per guest, so bigger and slower guests).
  WASM sidesteps the choice.

Add those back and you are not building a smaller WASM core. You are
reimplementing — against a lower-level, harder-to-validate ISA, with no frozen
standard and no conformance suite — the machinery WASM standardizes and our core
already has. The 13 KB is small because it does less. How much it would be with all of
this nobody measured.

## Verdict

RISC-V has a core that is really smaller, and it has no format, no rules and no
standard for plugins; for ours those are the point. Its other win is the toolchain: clang targets `riscv32` directly and the guest files are a little
smaller. That matters only if producing guests is the bottleneck — and for
small, audited, decade-stable plugins, it is not. Recommend staying with
WebAssembly.
