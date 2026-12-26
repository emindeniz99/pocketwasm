# The door for tasks: a trial

2026-12-26. The components session wrote [what tasks as a plugin need](2026-12-26-door-for-tasks.md). This is the trial in the core, with numbers. **Nothing of it is in the core yet:** it waits for a yes. The whole change is [scripts/door-for-tasks.patch](scripts/door-for-tasks.patch); `git apply --directory=projects/csharp-wasm-core` takes it.

## What it costs

ARM64, `-Os`, zipped, on top of the core with the validator and pausing:

| | High | Minimal |
|---|---:|---:|
| 1. Paused calls go on in any order | 1.1 KB | 1.2 KB |
| 2. `Stacks`: a module makes, resumes, suspends and ends them | 3.4 KB | 2.7 KB |
| **Both** | **4.5 KB** | **3.9 KB** |

- **The main loop is the same:** 822,500, 303,068 and 832,271 instructions for the three programs of `bench/count.sh` on ARM64, before and after.
- **A resume and a suspend take 0.76 µs together** as IL2CPP code (x64, `-O3`), 0.17 to 0.28 µs on .NET. The wish was 1 µs. They make no garbage.
- **A paused call counts** 200 bytes, 8 for each register and 12 for each function that waits. `Limits.Bytes` ends a module that makes too many.
- Part 1 has no define of its own: it replaces the old order. Part 2 goes with `WASM_NO_STACKS`.

## How part 1 works

**At most one paused call lies on the stack of the store.** When another one begins or goes on, the first one's registers and waiting functions move to an array. When it goes on, they come back. A game with one paused call never copies anything.

It can come back at another place: then the core adds the difference to the places of the waiting functions. So a call that paused at the top can go on inside a C# function that a module called.

This also ends a rule that surprised people: two long calls of one frame no longer wait for each other, and `Stop` ends one call and not those that began after it.

**Programs for threads win most.** Today a woken call stands still until those that began later are done, so two threads that wait for each other by turns never end. With the patch they do: `test/Threads` runs a Rust program whose threads ask and answer through channels, and the host is a loop that gives each open call its turn. That is a small thread pool on one thread.

`Tasks.cs` of the components had the same mechanism above the core. 100 lines of it go, and all 1,876 official tests pass.

## How part 2 works

| Function of the module `wasm` | |
|---|---|
| `stack.new(f, argument) : stack` | a call of the function at place `f` of the caller's first table. Nothing runs yet |
| `stack.resume(stack) : ended` | runs it until it suspends itself (0) or ends (1) |
| `stack.suspend()` | back to whoever resumed this one |
| `stack.end(stack)` | gives one up that is not running |

C# makes the scheduler with `Function.Begin` and goes on with `Stacks.Run(call, steps)`. All stacks share these steps, and each turn costs 50. A trap in one ends all of them.

## Is it the first step to the proposal?

The mechanism is. In the stack switching proposal `resume` puts the calls of a continuation above the caller's, and `suspend` takes them off again: the same move, with the same change of places. What differs:

- A continuation of the proposal is used up by `resume`, and each `suspend` gives a new one. Here a stack keeps its number.
- `suspend` names a tag there, and can hand over values. Here a module puts values into memory.
- They are instructions there. That needs a kind of types, six instructions in the validator and the compiler, and two or three cases in the main loop. I guess 5 to 8 KB, and did not measure it.

No released compiler makes these instructions on 2026-12-26, as far as I know, so I would wait with them. The functions stay useful beside them.

## Tests

- `test/Stacks`: 64 places, tasks that suspend below five calls with numbers, vectors and objects in their variables, tasks that resume tasks, some given up in the middle. C# computes what each has to give. 91,184 tasks in slices of 1, 7, 1,000 and all steps: all right on .NET and as IL2CPP code.
- 16 mistakes and attacks, such as stacks without number, without end, too deep, or a trap in one while another call is paused.
- The tests of atomics: who waited first is woken first, whichever goes on first.
- 300 calls of `Function.Begin` in any order, 60,000 turns, and no byte stays counted.
- Not done: ARM64, Mono, planted faults, and a page for users. They come with the yes.

## Found on the way

A call that waited for C# gave the module free steps when C# had the result at once: a loop of such calls had no end. The repair is in the core, with a test.

## Questions

1. **Yes or no to part 1?** I would take it even without tasks as a plugin, for the threads and for games with two long calls.
2. **The names** `stack.new`, `stack.resume`, `stack.suspend`, `stack.end`: the module sees them, so they are hard to change later.
