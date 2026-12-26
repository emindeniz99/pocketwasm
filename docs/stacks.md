# Stacks: many calls of one module by turns

A module can have calls of its own functions that stand still in the middle, and go on with them in any order. With that a **plugin** can bring what otherwise the engine has to have: tasks, `async`, generators, green threads.
You need this page when you write such a plugin. A game that only wants its own calls to take many frames uses [`Begin` and `Run`](../README.md#use), and paused calls of a game go on in any order too.

## The five functions

The module imports them from `stacks-1`. The class `Stacks` gives them to it.

| Function | What it does |
|---|---|
| `new(f, argument) : stack` | makes a call of the function at place `f` of the module's first table. It takes one `i32` and gives nothing. Nothing of it runs yet |
| `resume(stack) : ended` | runs it until it suspends itself (0) or comes to its end (1) |
| `suspend()` | goes back to whoever resumed this one |
| `end(stack)` | gives one up that is not running. A stack that came to its end is gone by itself |
| `own(stack, owner)` | the stack lives as long as the object `owner`, an `externref`. When nobody can reach that any more, a collection ends the stack. Null: until `end`, as at first |

A stack is a number from 1 on, so 0 can stand for none. A stack can make and resume others. Values go through the memory of the module.

`own` is for languages with garbage collection, whose programs drop a generator in the middle and do not say so. The owner is some object of the module, such as the generator, by `extern.convert_any`. The registers of the stack may know their own owner, or that of another stack: a circle that nobody else reaches goes as a whole. C and Rust call `end`, and do not import `own`.

## These functions or the instructions of the proposal?

The [stack switching proposal](https://github.com/WebAssembly/stack-switching) has instructions for the same: `cont.new`, `resume`, `suspend` and four more. **A tool of today should make the calls.** The proposal can still change, and a game that is in the shops cannot change with it. These five functions keep their names and meaning. No compiler made the instructions in December 2026, as far as we know. If one makes them one day, a converter turns them into the calls before the module goes to the device.

That the calls can carry all of the proposal is tested, not hoped: [test/Stacks/proposal](../test/Stacks/proposal/src/main.rs) is such a converter, in 350 lines of Rust and 110 of WebAssembly. All 85 commands of the proposal's tests that run something pass with it, its 17 examples too, and [cases that they leave out](../test/Stacks/switching.wast), each also in slices of 7 steps and of 1.

| Instruction | What it becomes |
|---|---|
| `cont.new` | `new` with a function that calls the right one, and `own` with an object that stands for the continuation |
| `cont.bind` | a new object with the same stack and the values so far. The old object loses its stack, so a second use traps |
| `resume` with handlers | the values go into a list, then `resume`. When the stack comes back, its tag says which handler goes on, and the module branches there with the values and a new object for the stack |
| `suspend` | the tag and its values go into the list, then `suspend` |
| a tag that the nearest `resume` has no handler for | the module that resumed suspends itself, and the next one looks. Once resumed, it resumes the inner stack. Nobody left: a trap, as the proposal says |
| `resume_throw`, `resume_throw_ref` | `resume`. Before a stack goes on it looks whether it has to throw something |
| an exception that leaves a stack | the first function of the stack catches it, and whoever resumed it throws it again |
| `switch` | `suspend` to the nearest handler for the switch, which resumes the other stack. That is one turn more than with the instruction |
| a continuation that nobody has any more | `own`: a collection ends its stack |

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
- **A trap ends the call and the stacks that were running**, which is the one with the trap and those that wait for it. `Run` throws it, and its `Calls` are those of the stack where it was.
- **All other stacks stay**, also when the call is done, and a later call can go on with them. Between two calls they hold their memory, so give them up with `Stop` when you go on with a module after a trap.
- **Each paused call counts against `Limits.Bytes`**: 200 bytes, 8 for each register, 12 for each function that waits, and 300 for the stack itself. That bounds how many a module can make.
- A C# function that a stack calls may say [`c.Wait()`](../README.md#use). Then `Stacks.Run` gives back false until the result is there: **all stacks wait**. A scheduler that wants to go on with others in that time asks the game with a function that answers at once.
- `resume` and `suspend` cannot go through a C# function that calls the module again, nor through functions that were [compiled to C#](../tools/to-csharp/README.md).
- A state cannot be saved while a call is paused or a stack stands.

## What it costs

One `resume` and one `suspend` take 0.8 µs together (IL2CPP, x64, `-O3`), and make no garbage. The main loop has no new work. The class adds 4 KB to a game that pauses calls (ARM64, `-Os`, zipped): [sizes.md](sizes.md). `WASM_NO_STACKS` takes it out, and so does the stripping level High in a game that does not use it.

`test/Stacks` runs 91,000 tasks in random order and compares each with what C# computes. `test/Stacks/proposal.sh` runs the tests of the proposal.
