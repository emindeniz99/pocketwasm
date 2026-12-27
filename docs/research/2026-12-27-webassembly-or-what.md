# WebAssembly, or what else could carry the plugins

2026-12-27

What WebAssembly does for us: a small part, pure safe C#, stays in the app for
years on iOS and Android under IL2CPP, with no machine code made at runtime.
Everything else — plugins, script engines, rules — arrives from a server as a
`.wasm` file. The file is checked before it runs, its functions and imports
have names and types, its memory has a limit and can grow, and it cannot jump
into the middle of an instruction. We get all of that from the format itself,
for free, and it has been a frozen W3C standard since 2019 with a conformance
suite we run against.

The question here: is that the best way, or does something else carry the same
load better? Below, each candidate against the same bar — small
in the app, pure safe C# we can audit, stable for ten years, open to many guest
languages. Honest, even where it goes against us.

## The field

| Candidate | Better than us at | Worse | Unknown |
|---|---|---|---|
| **HybridCLR** [1] | Ships C# straight from a server; no new guest language to learn | Not pure safe C#: a C++ fork of `libil2cpp` plus a patched Unity build pipeline — the opposite of a small, audited part. C# only | How long the fork tracks new Unity/IL2CPP releases |
| **ILRuntime** [2] | Pure managed C#, no engine fork; runs C#/CIL from a server | C#/CIL only, not many languages; adapter/binding boilerplate per bound type; no validator for untrusted CIL | Whether its internals stay off `unsafe` on every path |
| **RISC-V guest** (libriscv [3], PolkaVM [4]) | Mature C/C++/Rust toolchain; slightly smaller guest files; a smaller bare interpreter (trial) | Gives **none** of the free guarantees — the embedder builds validation, typed entry, named imports, limits, growth. Reference engines are native, not safe C#. ~3× slower in our trial | — (measured; see the trial) |
| **eBPF** (uBPF [5], solana-sbpf [6]) | Tiny, verifiable ISA with a real static verifier | Built for bounded event handlers: proven-terminating loops, a verify cap, tiny stack, helper-only calls, no growable memory. Fights general scripting | How far the model bends before the verifier is the thing you rewrite |
| **Lua bytecode** [7] | Compact; a whole language for free | Officially unsafe to load untrusted (verifier dropped in 5.2; Luau removed bytecode loading); not stable across versions | — (the vendors say not to) |
| **JVM bytecode** [8] | A real mandatory verifier; many languages | No pure-C# safe JVM to reuse; no linear-memory model; a heavy spec to carry | Cost of a from-scratch safe verifier in C# |
| **.NET CIL** [9] | Our own language; verifiable in principle | IL2CPP AOT cannot load and run new IL on iOS, so you interpret CIL yourself — rebuilding what we have, minus a maintained validator | — |
| **One script engine** (Jint [10], MoonSharp [11]) | Proven on IL2CPP today; smallest audit surface for one language | Locks to one language — defeats "many languages" | — |
| **Web view** (WKWebView / Android WebView) [12] | OS-maintained; WKWebView gets a JIT | Out of process, no shared memory with the game; ~100 ms+ startup; two different engines across platforms; App Review 2.5.2 grey zone for downloaded code | How Apple treats downloaded JS case by case |
| **Data without code** | Smallest, most auditable, clearly store-safe | Cannot express arbitrary logic; a DSL creeping toward Turing-complete recreates the untrusted-code problem without the guarantees | Where the line sits for our actual plugins |

## Bottom line

Against our bar, nothing clearly beats a safe-C# WebAssembly interpreter. The
two that ship C# from a server (HybridCLR, ILRuntime) are one-language and
either fork the engine or lack a validator. The verifiable ISAs (eBPF, JVM) are
either built for a narrower job or have no safe-C# runtime to reuse. A single
script engine is the strongest *narrow* alternative — smaller to audit — but
only if we accept one guest language forever. RISC-V is the only thing whose
*core* can be smaller than ours; the trial
([2026-12-27-risc-v-trial.md](2026-12-27-risc-v-trial.md)) measures the bare core:
a tenth of ours, and a third of the speed. It did not build the guarantees, so that
they would eat most of the difference is our judgement.

WebAssembly's real value here is not speed or size in isolation — it is that
validation, typed and named boundaries, limits and growable memory come bundled
as one frozen standard, so the part we keep in the app stays small *and* safe at
once. Every alternative either drops one of those or makes us build it.

## Sources

1. HybridCLR — <https://github.com/focus-creative-games/hybridclr> (MIT); docs at <https://hybridclr.doc.code-philosophy.com/en/>.
2. ILRuntime — <https://github.com/Ourpalm/ILRuntime> (MIT).
3. libriscv — <https://github.com/libriscv/libriscv> (C++ RISC-V userspace emulator).
4. PolkaVM — <https://github.com/koute/polkavm> (Rust RISC-V VM; Linux-only sandbox via recompile + seccomp).
5. uBPF — <https://github.com/iovisor/ubpf>.
6. solana-sbpf (rBPF lineage) — <https://github.com/anza-xyz/sbpf>; verifier rationale in the Solana docs.
7. Lua bytecode safety — Lua 5.2 manual (undump verifier removed); Luau removed bytecode loading, <https://luau.org/>.
8. JVM verification — "The Java Virtual Machine Specification", §4.10 (verification).
9. .NET: PEVerify is legacy and absent from modern .NET; `Assembly.Load` of new IL is unavailable under IL2CPP AOT, <https://docs.unity3d.com/Manual/ScriptingRestrictions.html>.
10. Jint — <https://github.com/sebastienros/jint> (pure-C# JS, tree-walking).
11. MoonSharp — <https://github.com/moonsharp-devs/moonsharp> (pure-C# Lua).
12. App Store Review Guideline 2.5.2 — <https://developer.apple.com/app-store/review/guidelines/#software-requirements>.
