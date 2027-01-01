# What is proven

This page is about what can happen in which order. [numbers.md](numbers.md) has the proofs about numbers, memory and translated code, for all inputs.

**Four things that stay in apps for years were checked in every order in which they can happen:** saving, calls that wait, the loader, and scripts that go back after a stop. Tests try some orders. [TLC](https://github.com/tlaplus/tlaplus), the checker for TLA+, goes through all of them for small numbers, 16.6 million states in twelve minutes on a busy machine with 4 cores, and shows the shortest way to a fault. Ten faults of the code came to light on the way, and all are repaired. Readers of the code found three more: scripts had no model, the rule for the version before did not ask about a file that is kept twice, and a look at the two places was one step in the model and is two in the code.

```sh
proof/run.py             # all models, twelve minutes. Needs Java 11 and Python
proof/test/run.sh        # the same C#, for real: ended, dark, busy and failing at each call, four minutes
proof/test/faults.py     # takes each repair out again, and looks whether the test above notices. Fifteen minutes
```

## The rules, and for how many

| Rule | Checked for |
|---|---|
| **[Saving](Saving.tla).** A reward of an event reaches the player once and not twice. What the script was told is true for ever. No event goes on with something left from before | one bag, and two events with a reward each, three starts of the app; or one event with two rewards and four starts. The app or the battery ends at any step, one or two calls fail or find no room, once another program has a file. Two copies of the game at a time |
| **[The loader](Loader.tla).** When `Keep` came back, that version or a newer one is there at each later start. An older download that comes late changes nothing. Whoever looks while others write gets nothing older than what was kept before it began to look. What runs came whole, and the validator of this app took it. The version before stays beside the new one, also when the game keeps the new one a second time | three versions, four or five calls of `Keep`, three starts, also with another version of the app, two copies at a time |
| **[Calls that wait](Waiting.tla).** Each answer reaches the call that asked, once. Without `AnyOrder` nobody goes in while another one stands in the middle. Each call that began comes to its end when its answers come | three calls with two questions each, answers from two threads, late, twice or never, a trap or a stop at any step, a C# function that stops another call |
| **[Stacks](Stacks.tla).** The same for the tasks that a module keeps itself. Whoever gets the number of a task that is over does not get its answer | three tasks with two questions, or four tasks and three numbers |
| **[Scripts that go back](Scripts.tla).** After a stop the engine of the scripts goes back to `Checkpoint`, and the game does not. Each answer reaches a script once, and that of its own question. Who had it before the stop gets an error, once. Who still waits gets the answer. A number means the same object for scripts and for C# | three questions, or two with an object and two starts of the app, or two objects with two numbers; a stop at any step, also on the way of an answer, any number of times, and with a call of another plugin that keeps the engine from going back |
| **[Calls that share their tasks](Shared.tla).** An async function of a component is a call with a scheduler of its own, which goes on with the tasks of all. A call whose task is over comes to its end, whoever finished it, also when no other answer ever comes. No call goes on when nothing happened, so two never wake each other for ever. A trap or a stop takes the task that it was in, and leaves the others right | three calls with one question each, or two calls with two, with `AnyOrder` and without; answers late or never, a trap or a stop at any step, `Stacks.Stop` |

## Why a model says something about the C#

- **[steps.txt](steps.txt) has the line of C# for each step of each model.** `run.py` stops when one is gone.
- **The real C# goes the same ways.** [disk.c](test/disk.c) ends the program at each call that changes the disk, takes back what was not flushed, holds files and fails calls: 1,500 ways, on .NET and as IL2CPP code. [Walk.cs](test/Walk.cs) does the steps of the calls 7 million times at random, with the model as the judge. [Share.cs](test/Share.cs) plays 20,000 games with up to eight calls that share their tasks, on a small copy of the scheduler of [tasks.c](../plugins/components/join/tasks.c). [Again.cs](../test/Guests/Again.cs) goes 2,500 steps of the scripts at random in each of the three engines.
- **That was needed.** The first model of a reward left one step out, and the real program lost a reward there. Now both show it.
- **Each model breaks with each fault that is planted,** 46 of them, and the test in C# notices its 18. One of these needs a runtime that says when a flush fails; on another the script says that it was not tried.

## What was wrong

| Before the repair | What the player lost |
|---|---|
| The app ended between write and flush. The next save emptied the only file that was on the disk for certain, and the battery died | the whole bag |
| The bag could not be read just then, and `DemoGame` went on with an empty one | the whole bag |
| `UnityGame` looked at a file and let it go before it read it, or `Write` took a busy file for none | the last save, or all |
| The disk was full in the middle of a reward: the bag knew it in the memory only, or the next reward was noted too early, or two files got one number | that reward, or the next one |
| `UnityGame` acted on a file that was not on the disk yet | the last reward |
| A script had its answer and gave a reward; another script was stopped, and the engine went back to the moment before | nothing, but the reward came twice |
| Two threads answered one question | both were told that theirs counts |
| `Find` read the first place, then two others wrote, the first a newer file there and the second over the other place. What `Find` had read was all that it found | nothing, but one start of the app ran an older version than the one that was kept. With the gap between the two reads made 8 ms wide, 251 of 4,788 looks beside four writers gave an older one, and 0 of 5,321 after the repair |
| Mono and IL2CPP let a second copy of the game open the file that keeps it out, on Linux and most likely on a Mac | what the first copy saved |

## What is not proven

- **Larger numbers.** Four events could do what two cannot. Nothing in the code counts them, so it is not likely.
- **More than ten others who write while one looks.** `Find` looks ten times and then takes what it has. In the model it looks until nothing moves.
- **What the phone promises.** A flush brings the bytes to the disk, and with a new file its name. Take that away, and the models lose a reward. **Unity does not say when a flush fails:** Mono and IL2CPP go on as if all were well, and C# cannot know. Neither does .NET 10.0.13 on Linux: its own code gets a 1 for the error, and looks for a number below 0.
- **A file that goes bad later,** and a player who changes files. The version before counts then, and a reward of the bag that is lost does not come again.
- **A game of your own.** `Give` has to save the name with the things, and to forget it when that fails. [EventHost.cs](../samples/scripts/host/EventHost.cs) says so at `Give`, and `DemoGame` shows how. The small sample *Event* of the package keeps its player in one simple file, and is not in the model.
- **A later form of the files,** which an older app cannot read: [versions](../docs/versions.md#the-way-back).
- **Modules that share a memory, a table or a variable.** No model has two modules with one memory. The core has a rule instead: a saved state has only what one module has alone, and comes back whole or not at all. Tests look at it, in `test/Use` under *shared states*.
- **A file that is right and cannot be used today,** such as for too little room. The model of the loader has no room. `SavedStart` begins from the front then, and the same tests look.
- **`AnyOrder` off, and an answer that never comes.** The call that began last ends first. So the ones below it stand, also with their task over, until its answer is there or the game stops it: [paused calls are a pile](../docs/use.md#calls-over-many-frames). And with `AnyOrder` the game may not go into the module while a call stands in the middle of it; the models take that as given.
- **What stands above the calls:** the sets, streams and threads of components, and `GuestHost` for compiled plugins. Their tests are at random, and no model has them. Of the engines for scripts the model has the questions and the objects, and not what a script does.
- **The machine code.** The models know no processor, and the memory of threads only as far as `Pending.Done` needs it.
