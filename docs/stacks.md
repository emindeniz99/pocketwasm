# Stacks: many calls of one module by turns

A module can have calls of its own functions that stand still in the middle, and go on with them in any order. With that a **plugin** can bring what otherwise the engine has to have: tasks, `async`, generators, green threads.
You need this page when you write such a plugin. A game that only wants its own calls to take many frames uses [`Begin` and `Run`](use.md#calls-over-many-frames), and those of one store wait for each other.

## The six functions

The module imports them from `stacks-1`. The class `Stacks` gives them to it, and the component of the Unity package does so by itself.

| Function | What it does |
|---|---|
| `new(f, argument) : stack` | makes a call of the function at place `f` of the module's first table. It takes one `i32` and gives nothing. Nothing of it runs yet |
| `resume(stack) : how` | runs it until it suspends itself (0), comes to its end (1), or waits for an answer of the game (2) |
| `suspend()` | goes back to whoever resumed this one |
| `end(stack)` | gives one up that is not running. A stack that came to its end is gone by itself |
| `own(stack, owner)` | the stack lives as long as the object `owner`, an `externref`. When nobody can reach that any more, a collection ends the stack. Null: until `end`, as at first. An object of a module that `tools/lower` translated is an owner like any other |
| `wait()` | for a scheduler whose stacks all said 2: the game gets its turn, until there is an answer for one of them. It also ends when another call of the game went on with a stack meanwhile, so look again and then call it again |

A stack is a number from 1 on, so 0 can stand for none. A stack can make and resume others. Values go through the memory of the module.

**2 is why one slow answer does not hold up the others.** The game says [`c.Later()`](use.md#calls-over-many-frames) in a function that a stack called. The stack then stands still like one that suspended itself, and the scheduler goes on with the rest. It resumes the waiting one again whenever it likes: that costs 20 steps and gives 2 until the answer is there. When every stack that is left says 2, call `wait`. Without it the scheduler asks in a circle until the steps of the frame are used up.

`own` is for languages with garbage collection, whose programs drop a generator in the middle and do not say so. The owner is some object of the module, such as the generator, by `extern.convert_any`. The registers of the stack may know their own owner, or that of another stack: a circle that nobody else reaches goes as a whole. C and Rust call `end`, and do not import `own`.

## These functions or the instructions of the proposal?

The [stack switching proposal](https://github.com/WebAssembly/stack-switching) has instructions for the same: `cont.new`, `resume`, `suspend` and four more. **A tool of today should make the calls.** The proposal can still change, and a game that is in the shops cannot change with it. These functions keep their names and meaning. No compiler made the instructions in December 2026, as far as we know. If one makes them one day, [tools/lower](../tools/lower/README.md#stack-switching) turns them into the calls before the module goes to the device, also for an app without objects and exceptions.

**A game that wants the instructions themselves** sets the define `WASM_SWITCHING`. It is off. It adds 6.5 KB (7.3 with the stripping level High; ARM64, `-Os`, zipped), and needs garbage collection and exceptions in the build. A round of one `resume` and one `suspend` with a value takes 0.64 µs with the instructions and 0.8 to 0.9 through the converter. Both can be in one game.

That the calls can carry all of the proposal is tested, not hoped: the first step of `tools/lower` is such a converter, in [400 lines of Rust](../tools/lower/src/switching.rs) and [110 of WebAssembly](../tools/lower/src/switching.wat). All 85 commands of the proposal's tests that run something pass with it, its 17 examples too, and [cases that they leave out](../test/Stacks/switching.wast), each also in slices of 7 steps and of 1. The instructions pass the same tests, and so do the modules when `tools/lower` has translated them to the end, on a core that has neither the instructions nor objects nor exceptions. Two modules that hand each other continuations have to be made one before, with `wasm-merge`.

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
        if (a && stack_resume(a) == 1) a = 0;
        if (b && stack_resume(b) == 1) b = 0;
        rounds++;
    }
    return rounds;
}
```

```csharp
var store = new Store();
var stacks = new Stacks(store);
var instance = new Instance(new Module(file), stacks.AddTo(imports), store);
Execution run = instance.Begin("run");
while (!run.Run(100000)) yield return null; // so many steps in each frame, for all stacks together
```

**C, C++ and Rust need one thing more.** They keep some variables in memory, on a stack of their own whose end is the global `__stack_pointer`. Each task needs its own part of the memory for it, and the scheduler has to set that global before and after each `resume`. The tasks above have only variables that fit into registers.

Tasks change their turn only where they say so, in `suspend` and where they ask the game. So `malloc` and other code of the module is never left in the middle, and tasks of C can share a heap. That holds against other tasks. The steps of a frame can end anywhere, so the engine lets C# into the module only when the call as a whole is done or waits.

## What holds

- **Every call can use stacks**: one with `Begin` and `Run`, a plain `Call`, and a call that a C# function makes. A stack that one call left can go on in the next. Only `c.Later()` still needs `Begin`.
- **All stacks share the steps** of the call that resumes them. A turn costs 20 of them, and a little for its registers.
- **An exception that leaves a stack ends it and goes to whoever resumed it**, as in the proposal. It ends the call only when nobody takes it.
- **A trap ends the call and the stacks that were running**, which is the one with the trap and those that wait for it. `Run` throws it, and its `Calls` name the functions of all of them.
- **All other stacks stay**, also when the call is done. They hold their memory, so give them up with `Stop` when you go on with a module after a trap. `Stop` leaves those alone that a call runs.
- **A stack that waits for the game keeps its question** when the call ends or is stopped. The answer reaches it when somebody resumes it, and does no harm when the stack is gone. A wrong answer is a trap in the stack that asked.
- **Each stack counts against `Limits.Bytes`**: 300 bytes, 8 for each register, and 12 for each function that waits. That bounds how many a module can make.
- C# can make a stack too: `stacks.New(function, argument)` gives its number, for the module to resume. So a module without a table can use stacks.
- A stack begins with a function of a module. For one of C#, write a function that calls it.
- `resume` and `suspend` cannot go through a C# function that calls the module again, nor through functions that were [compiled to C#](../tools/to-csharp/README.md).
- A state cannot be saved while a call is paused or a stack stands.
- **A slice ends anywhere, also in the middle of the module's `malloc`.** `Run` came back, and the module is not at a place that its author chose. A function that C# calls then finds half a list of free blocks. So the engine takes a call from C# only then: from a function that the module called, or after its scheduler said `wait`. What the game wants at another time it keeps, and the scheduler asks for it between two turns. The [converter for components](../plugins/components/join/tasks.c) does it with an export `wish` that sets one variable, the only thing that may run at any time, with `store.AnyOrder`, and an import `enter` that the scheduler calls when that is set. The same holds for every module that you call while a call of `Begin` stands in a slice, with stacks or without.

## What it costs

One `resume` and one `suspend` take 0.11 to 0.14 µs together (IL2CPP, x64, `-O3`), and make no garbage. The main loop has no new work. Stacks add 10.1 KB (10.2 with the stripping level High; ARM64, `-Os`, zipped): [sizes.md](sizes.md). `WASM_NO_STACKS` takes them out.

`test/Stacks` runs 91,000 tasks in random order and compares each with what C# computes, and lets 300 stacks ask the game, which answers in any order. `test/Stacks/proposal.sh` runs the tests of the proposal.
