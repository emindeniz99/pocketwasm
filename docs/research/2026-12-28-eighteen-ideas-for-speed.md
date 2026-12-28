# Eighteen ideas for speed, sorted

2026-12-28. A brainstorm with another assistant listed 18 areas in which this interpreter could get faster. This page holds each against what we measured. **Nothing here was built or measured for this page:** the last column is a judgement, and a cheap trial may prove it wrong.

## Two things that decide the order

1. **Who gets the gain.** A faster core reaches only apps that are built after it. A faster `quickjs.wasm`, or a script that a server prepares better, also reaches the apps that are on phones already, and adds nothing to them. So the core comes before the release, and the guests have time.
2. **Who feels it.** In an event [the main loop had 14 to 37 % of the time](2026-12-27-where-an-event-goes.md), so 5 % fewer cells are 1 or 2 % there. Speed of the loop is for scripts that work in each frame. For those [Fast JavaScript](2026-12-27-fast-scripts-with-one-tick.md) exists, 4.5 times as fast for 201 KB. wasm3, the fastest other interpreter that we measured, takes [0.76 of our time](2026-12-27-speed.md) for scripts.

**Later the same evening:** Fast JavaScript and Fast Lua go out of the package before the first release, because the C# in the app and a file from a server have to be the very same engine. So the speed of the interpreter itself counts for more than this page says, and trials 1 and 2 are worth more too.

**Then the trials:** ideas 1, 2 and 3 and the two small cells of 4 [were tried and stopped](2026-12-28-two-trials-in-the-loop.md).

## The list

| Idea | What we know | Judgement |
|---|---|---|
| 1. Keep the last result in a register of the processor | [wasm3 and wasmi 2.0 do it](2026-12-26-is-our-fast-form-right.md). We left it out because each operation needs up to three forms and x64 has no register free. **We never measured it, and phones are ARM64, which has more registers** | **a trial**, with the ten cells that run most |
| 2. Calls of functions | `C fib` is where wasm3 is 1.27 times as fast. Nobody took our call apart, step by step | **a trial**, measuring first |
| 3. The chain of the instruction pointer | [Ertl and Paysan](https://drops.dagstuhl.de/entities/document/10.4230/LIPIcs.ECOOP.2024.14) gain a factor above 2 in loops and 1.1 to 1.3 elsewhere, in a Forth whose instructions are very short. Ours take many machine instructions each, so the chain should hardly be the slowest part | look at it inside trial 1 |
| 4., 5. Three and more instructions in one, traces | Pairs [gave 9 % for 1.6 KB](2026-12-27-fewer-cells.md). Its table has two small ones left: constants of 64 bits, 4.1 % of the cells in events for 160 bytes, and two globals at once, 2.4 % for 40 bytes. Longer ones are rarer | the two small ones, if a trial opens the loop anyway |
| 6. Translate only the blocks that run | half of the translated code never runs. It would save time at the first start of an event and memory. `Prepare` on a loading thread hides the time already | the next one, when the first start is still felt on a cheap phone |
| 7. An optimizing translator | in the core it costs KB in each app. On a server it is a tool that makes WebAssembly out of WebAssembly | later, on the server |
| 8. More forms of the jump to the next instruction | [five forms were tried](2026-12-27-a-second-switch-from-csharp.md), the best one is in the phones' builds | done |
| 9. Cells of 4 bytes | wasmi's author tried 4 and 8 and stayed with 8 | no, until memory is short |
| 10. Code for a thousand instances | an event has one to three | no |
| 11. Access to memory | memory in pieces costs 3 %, the checks of C# nothing that can be measured | little to win |
| 12. Guests built for an interpreter | **[QuickJS takes half the time](2026-12-27-quickjs-in-half-the-time.md) since we did this once.** An empty `for` still takes 132 steps for its 8 instructions. Lua and Python were not looked at | **the best one, at any time** |
| 13. A script and its engine made into one module on the server | [weval](https://github.com/bytecodealliance/weval) does this. A server knows the scripts that it sends. The result is plain WebAssembly, so old apps run it | **the largest hope,** research after the release |
| 14. SIMD, Burst | few plugins use SIMD, and Burst wants unsafe code and a package of Unity | not now |
| 15. Pauses of the collector | in Tiny the collector comes with the plugin, so a better one can come from a server | later |
| 16. Other kinds of interpreters | [looked at](2026-12-26-is-our-fast-form-right.md#4-without-translation) | done |
| 17. Flags of the C++ compiler | a game's build settings are the game's | no |
| 18. How to measure | instructions, jumps and time on two phones are there. Missing: the slowest frames of many, and energy | the slowest frames, together with a trial |

## When a trial is good enough

On the Moto G Play and the iPad, scripts have to take at least 5 % less time, for at most 3 KB in the download, with the same results in all tests and no program more than 3 % slower. Otherwise it stays a page here. A trial that wins goes in before the look from outside, so that they look at the loop that ships.
