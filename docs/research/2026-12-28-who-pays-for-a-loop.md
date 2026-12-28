# Who pays for a loop that a module makes long

2026-12-28, for `Stacks.cs`, `Pause.cs` and the `Tasks.cs` of components. [The second review](2026-12-28-second-review.md) found one loop there that cost a module nothing: with 700,000 stacks each `resume` of a certain kind took 4 ms for 28 steps. This page has each loop in the three files whose length a module chooses, read one by one.

Three things are too long for a step: what a module makes in large numbers (stacks, threads of a component), how deep its calls are (8,192 with the limits of a new project), and how many registers a function has (131,072 for all together).

## Repaired

| Loop | It was | Now | Measured on .NET |
|---|---|---|---|
| `Stacks.Came`: does the game have an answer for one of them | went through all stacks, and `resume` of a stack that stands in `wait` paid 20 steps | goes through those that wait for the game, a list of their own, and `resume` and `wait` pay a step for each | 20,000 resumes beside 700,000 stacks: 83 s before, 0.3 s now with making the stacks |
| `Store.Parked`: is the call that waits in a stack | went down through all calls, for nothing when there was none | pays a step for each call | 5,000 deep: a wait costs 4,995 steps more than one that is 5 deep |
| `Store.GoOn`: registers that nobody has written yet are made empty | paid for those that it copies back, not for those that it empties | pays for both, an eighth of a step for each | a function with room for 3,000 more: 375 steps and more for a turn |
| `Store.Forget`: a paused call leaves the pile | went through all calls that stand, up to the thousands of threads of a component, for nothing | two neighbours, and no loop | not measured |

## Right as they were

| Loop | Who pays |
|---|---|
| `Stacks.New`: the first free number | a step for each place that it looks at |
| `Stacks.End`, `Remove`, `Store.Lost`: the functions of a stack that ends | whoever put them there: `Stands` took a step for each when the stack stood still, and each is taken away once |
| `Store.Turn`, `suspend`: down to the `resume` | `Stands` takes a step for each call, behind the loop. At most 8,192 are looked at before that |
| `Store.Cut` and `GoOn`: the functions of a stack | the same step in `Stands`, one for going and coming |
| `Array.Resize` of the lists | 100 steps for each stack that made them grow |
| `MarkStacks`, `Keep`, `CutStacks`: a collection | a step for each stack in each round, and the registers count as what was looked at |
| `Tasks.Pick`, `Helper`, `Wake`: who can go on | `looked`, a step for each thread that is looked at, which `Loop` takes off behind the turn |
| `Tasks.Stop`, `Slots.Add` | once for each store, and paid when the handle was made |

## The game pays

`Execution.IsWaiting` and the begin of a `Run` go through the stacks that wait for the game, when the call itself stands in `wait`. `MakeRoom` moves the registers of the call that lies in the way. `Stacks.Stop` goes through all stacks. Each happens once for a call of the game and not again and again inside of one, so a module makes such a call longer and cannot repeat it: going through 700,000 stacks took the program of the review 4 ms.

## Open

**`Tasks.Helper` can call itself through `Ready`.** A thread that waits for a component which waits for another component asks the threads of that one, and each of those asks again. All of them count, but `Loop` takes the steps off when the look is over. Whether a component can make this long, with many threads in each of several components, was **only read and not tried**. It needs `WASM_COMPONENTS`; *Tiny* and *Full* have no `Tasks.cs`.

## What it costs

All repairs of this day for findings 3 and 12 to 15 of the review make *Tiny* 1.6 KB larger, 173.8 KB and not 172.2, and *Full* 1.3 KB, with the stripping level Minimal (`tools/sizes.py try FULL TINY` for the commits `ceb3abec0` and `ada5b535f`).

## How to try it

`test/Stacks/run.sh` has the numbers above as tests, in *Tiny* too, and [the program of the review](2026-12-28-second-review/run.sh) is `./run.sh stk 20000`.

One of these repairs was wrong at first: the price of a deep wait was taken while the counter of steps still held the place in the code, and in a short slice an answer that was there at once got lost. `test/Stacks` did not notice. `proof/test/run.sh`, which goes 20,000 random ways, did, and `test/Stacks` has that case now.
