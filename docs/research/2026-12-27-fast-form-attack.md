# The fast form, growing registers and the per-thread count, as a stranger

An adversarial read of three changes now in the core: cells of 8 bytes for
the instructions (`2a1cdd377`), registers that begin small and grow
(`76fd64a19`), and depth and steps counted per thread over all stores
(`60d8dda7a`), merged with the core at `07237544d`. The stranger wants a
plugin to read or write outside its own memory, to freeze the game, or to
leave the engine in a state in which the next plugin suffers.

**One finding, and it is defensive.** The engine holds up well. The register
array grows under a held old array in every place but one, and that one place
is out of reach of a module the validator accepts. The per-thread count and
the two rules of the cells are sound. The finding below is a repair that keeps
an invariant the growing-register change states for itself, so that a crafted
or a tampered module cannot run on a stale array. It is under ten lines and is
applied on this branch.

## Finding: a switch or resume that grows the registers runs on the old array

`76fd64a19` turned one place in `Switching.cs` from a limit check into a grow.
`Put`, which lays a resumed continuation's values into the registers, was:

```
if (at + c.Values.Length > limits.Registers)
    Fail.Limit("call stack exhausted");
Array.Copy(c.Values, 0, Stack, at, c.Values.Length);
```

and became:

```
Need(at + c.Values.Length);
Array.Copy(c.Values, 0, Stack, at, c.Values.Length);
```

`Need` may resize `Store.Stack`, so the copy now writes the values into a **new**
array. The main loop caches the register array once (`long[] s = Stack`) and
reads it back only when it ends and begins again. The commit's own note says so:
"The main loop knows nothing of it: it ends, and begins again at the function
that stands there." Every other place that grows keeps that promise — a host
call sets `again` from `had != Stack` and returns through `Leaves`/`Further`,
and `Begin` at a function's start returns before it goes on — so the loop reads
the fresh array.

The switch op does not. After `to = Switching(...)` it falls straight into
`goto Enter` (a switch), `goto Call` (a resume) or `goto Resume` (a suspend)
without ending the loop and without reloading `s`. When `Put` grew the array,
the continuation then runs on the old one: it reads its resumed values from
where they were **not** written, and its reads and writes land in an array that
is too short. An index past the old array's end becomes `IndexOutOfRangeException`,
which `Store.Converted` turns into a "out of bounds memory access" trap while a
call runs — so the crash case stays a trap, not a .NET escape. An index still
inside the old array is the quiet case: the continuation computes on stale
values and its results are lost when the call returns, all of it inside the
store's own registers, so it does not reach the host or another store.

**Reach.** Not from a module the validator accepts. The compiler sizes a
function's frame to hold a resume's result registers, the array is grown to that
frame when the function starts, and the array never shrinks — so at a resume
`at + c.Values.Length` is already within the array and `Need` does not grow.
The grow needs a resume whose continuation carries more values than its frame
reserves: a file the validator lets through, or translated code from the disk
that somebody changed — the two cases named for this round. It is the same
attack model the cells defend against with `Damaged`.

**Repair (applied, `Interpreter.cs`, the `Op.Switching` case):**

```
to = Switching(f, ++pc, fp, bottom);
// Put of the resumed values may have grown the registers.
s = Stack;
```

One line. It reads the array back on every exit of the switch op, so the
continuation runs on the array `Put` wrote to. `high` needs no such line: the
loop never caches it, and `Need` resizes it beside `Stack`.

**Checked.** `test/Stacks/run.sh` on .NET with the repair: 43,828 tests, 0
wrong, 91,184 tasks ended over 1,800,801 pauses — unchanged, as it must be,
since a valid module never takes the grow. Not run: `test/il2cpp.sh` and
`test/mono.sh` (heavy; the change is a field read in safe C#) and the full
`test/check.sh`. A reproduction needs an invalid-module harness for switching,
which does not exist yet; see the follow-up below.

## What held

**Growing registers, the other ways something holds the old array.**

- **A host call inside a call.** `Called` snapshots `had = Stack`, runs the
  host, and sets `again = had != Stack` on both the good and the throwing path;
  `Same` returns false when the array moved; `Leaves` reports it and the loop
  returns, and `Further` re-enters with a fresh `s`. Sound.
- **An exception that unwinds.** `Unwind` writes the exception's values into
  the `Stack` field, not a stale local, and the host-call path above carries
  the `again` back. Sound.
- **A paused call or a saved state that goes on.** The restore paths ensure
  capacity before they copy — `Need` then `Array.Copy` in `Pause.cs`,
  `Stacks.cs` and `Switching.cs` — and each runs between loop invocations, so
  the loop reads the grown array when it re-enters. Sound.
- **A trap in the middle of growing, and no memory at the growth.** `Need`
  takes the bytes against `Limits.Bytes` and would fail with a Limit trap
  **before** `Array.Resize`, so a growth that cannot be paid for changes
  nothing. Clean.

**The count per thread (`60d8dda7a`).** A call saves the thread's level, ceiling
and standing in a `Visit`, sets them for itself, and puts them back in a
`finally`. The `finally` runs whatever ends the call — a return, a trap, a .NET
exception, a pause — so the thread's `Runs` and the store's level never leak
past a call. `Here`, which raises "too deep" from the per-thread level, runs
before the state is touched, so a refusal there leaves nothing half-set. A ring
of stores that call each other on one thread, which used to end the app, is now
bounded by `Limits.Nesting` counted over the thread. A store used from two
threads in turn is fine: a store with a pending pause is not idle and cannot be
called again, so the threads do not overlap, and the `finally` has restored the
store's level to its base between them. Nothing static but the `[ThreadStatic]`
handle is kept, and it holds only a null `Runs` between calls, so an AppDomain
or a scene reload finds no count above zero. No finding.

**The two rules of the cells (`2a1cdd377`).** Each function ends in a cell that
does not go on (a `0`, `unreachable`), and a plain step moves the place by one,
so the loop cannot walk off the end; every other move of the place — a jump, a
call, a return, a step of more than one cell — checks the place is in the array
and traps "a jump out of the code" if it is not. Both rules are already tested
against the attack model for this round: `Damaged` in `test/Safety` cuts
functions short, gives cells wrong lengths and flips bits, and runs without
array checks, and `tools/checks.py` reads `Store.Run` statically so a new op
that moves the place cannot take the next cell with a plain `break`. No finding.

## Follow-up (not applied, over ten lines)

The finding is a missing case of an invariant the engine already relies on:
**an op that reaches `Need` must either return so the loop re-enters, or reload
`s`.** `tools/checks.py` already guards the cells' kin of this rule for the code
array. A sibling rule for the register array — flag an op that reaches `Need`
and then takes the next cell without reloading `s` — would have caught this
switch op and would catch the next one. Worth a static check and a
`Damaged`-style switching module that forces a grow at a resume, so the case
has a test, not only a repair.

ready to join
