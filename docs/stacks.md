# Stacks: many calls of one module by turns

A module can have calls of its own functions that stand still in the middle, and go on with them in any order. With that a **plugin** can bring what otherwise the engine has to have: tasks, `async`, generators, green threads.
You need this page when you write such a plugin. A game that only wants its own calls to take many frames uses [`Begin` and `Run`](../README.md#use), and paused calls of a game go on in any order too.

## The four functions

The module imports them from `stacks-1`. The class `Stacks` gives them to it.

| Function | What it does |
|---|---|
| `new(f, argument) : stack` | makes a call of the function at place `f` of the module's first table. It takes one `i32` and gives nothing. Nothing of it runs yet |
| `resume(stack) : ended` | runs it until it suspends itself (0) or comes to its end (1) |
| `suspend()` | goes back to whoever resumed this one |
| `end(stack)` | gives one up that is not running. A stack that came to its end is gone by itself |

A stack is a number from 1 on, so 0 can stand for none. A stack can make and resume others. Values go through the memory of the module.

These are `cont.new`, `resume` and `suspend` of the [stack switching proposal](https://github.com/WebAssembly/stack-switching), without its types and tags. No compiler made those instructions in December 2026, as far as we know. If one does, the core can take them beside these functions.

## An example

Two tasks count, and take turns:

```c
#define FROM(module, name) __attribute__((import_module(module), import_name(name)))
FROM("stacks-1", "new") int stack_new(void (*f)(int), int argument);
FROM("stacks-1", "resume") int stack_resume(int stack);
FROM("stacks-1", "suspend") void stack_suspend(void);
FROM("game", "say") void say(int number);

static void count(int from) {
    for (int i = 0; i < 3; i++) { say(from + i); stack_suspend(); }
}

__attribute__((export_name("run"))) int run(void) {
    int a = stack_new(count, 10), b = stack_new(count, 20), rounds = 0;
    while (a || b) { // says 10 20 11 21 12 22
        if (a && stack_resume(a)) a = 0;
        if (b && stack_resume(b)) b = 0;
        rounds++;
    }
    return rounds;
}
```

```csharp
var stacks = new Stacks();
var instance = new Instance(new Module(file), stacks.AddTo(imports), new Store());
Execution run = instance.Begin("run");
while (!stacks.Run(run, 100000)) yield return null; // so many steps in each frame, for all stacks together
```

**C, C++ and Rust need one thing more.** They keep some variables in memory, on a stack of their own whose end is the global `__stack_pointer`. Each task needs its own part of the memory for it, and the scheduler has to set that global before and after each `resume`. The tasks above have only variables that fit into registers.

## What holds

- **Use `Stacks.Run`, not `Execution.Run`**, for a call whose module uses these functions. One object serves one call at a time. In any other call the four functions are a trap.
- **All stacks share the steps** of `Stacks.Run`. A turn costs 50 of them.
- **A trap in one stack ends all of them.** `Run` throws it, and its `Calls` are those of the stack where it was.
- **When the first call is done, its stacks end too.** `Stop` gives up everything at once.
- **Each paused call counts against `Limits.Bytes`**: 200 bytes, 8 for each register, 12 for each function that waits, and 300 for the stack itself. That bounds how many a module can make.
- A C# function that a stack calls may say [`c.Wait()`](../README.md#use). Then `Stacks.Run` gives back false until the result is there: **all stacks wait**. A scheduler that wants to go on with others in that time asks the game with a function that answers at once.
- `resume` and `suspend` cannot go through a C# function that calls the module again, nor through functions that were [compiled to C#](../tools/to-csharp/README.md).
- A state cannot be saved while a call is paused.

## What it costs

One `resume` and one `suspend` take 0.8 µs together (IL2CPP, x64, `-O3`), and make no garbage. The main loop has no new work. The class adds 3 KB to a game that pauses calls (ARM64, `-Os`, zipped): [sizes.md](sizes.md). `WASM_NO_STACKS` takes it out, and so does the stripping level High in a game that does not use it.

`test/Stacks` runs 91,000 tasks in random order and compares each with what C# computes.
