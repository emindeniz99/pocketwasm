# A second independent review

A reading of the core on 2026-12-28 by a reviewer who wrote none of it, at the commit `685ad67c`. It reads what came after [the first review](2026-12-26-review.md), most of all, against the seven things that [must never happen](../ask-for-a-review.md). The page is written while the review goes on: a part that is not in the lists at the end was not read yet.

The programs are in [2026-12-28-second-review](2026-12-28-second-review): `./run.sh NAME` builds them against the core of this checkout and runs one, and each helper's folder has a `run.sh` of its own for its part — `disk/run.sh` for saved files, `http/run.sh` for HTTP and the shared `Module`, `guests/run.sh` for `PocketWasm.Guests`, `lowered/run.sh` for the collector of translated modules (which also needs `cargo`, to build `tools/lower` once). They need the SDK of .NET 10 and wasm-tools. All of them ran on .NET 10.0, x64, Release, with no define unless a finding says so.

Four parts were read by helpers that the reviewer started, each alone and without the earlier reports: saved files, HTTP with the Unity components, `PocketWasm.Guests`, and the collector for translated modules. The reviewer ran each of their programs again before a finding came into this page.

## In order of severity

The findings below are grouped by the part they are in and numbered in the order they were written. This is the reviewer's ranking of them, worst first. A module means a plugin from a server; "in a shared store" means several of them in one `Store`, which the Unity component does not do by itself but a game may.

**A module reaches or changes what the game did not give it (point 1, the worst class).**
1. **#16** — `lower.box` hands a module a reference to a C# object of the store, or to another plugin's value; in Tiny too. Shown.
2. **#17** — a module in a shared store reads the register values of other modules through `lower.clean`. Shown.
3. **#6** — restoring one module's state changes a global of another that can never change, and shrinks its memory and table. Shown.
4. **#11** — a file that passes for the packaged Lua engine writes to a global of another module. The write is shown; that a file can meet the 64-bit sum is only argued.
5. **#13** — a blank line in the `Servers` list lets a module name any server. Shown with curl; needs the blank line.
6. **#9** — with `WASM_NO_GC`, a forged saved state hands a module a C# object it never got. Shown.

**A valid module gives a wrong result, or loses the player's things (points 5 and 6).**
7. **#1** — after a script was stopped, an answer given before arrives again, and its reward with it. Shown.
8. **#18** — a translated module loses a live object when a pause falls between its tail calls. Shown.
9. **#19** — a translated module that is then compiled by `tools/to-csharp` loses live objects. Shown.

**An accepted file makes a later start fail (point 7).**
10. **#2** — a saved start this version wrote cannot be read back, and the read empties another module's memory. Shown.
11. **#10** — keeping a version that is already kept deletes the one before it. Shown.

**A module brings out an exception that is no `WasmTrap` (point 2).**
12. **#5** — a script engine with other shapes than `guest.h`. **#7** — `SavedStart.Start` while a call is paused. **#8** — a script that keeps 12,500 objects. **#22** — a translated module re-exports a game import as `lower.slow`. All shown.

**A module runs past its fuel, or holds memory the limits do not count (point 3).**
13. **#3** — resuming a stack walks all stacks and barely pays. **#20** — a collection hands fuel back when `Limits.Fuel` is set high. **#12** — four million refused requests become four million warnings in a frame. **#14** — `RequestsAtOnce` counts only open requests. **#23** — a sweep step is 45 times a module step. All shown.

**Smaller.**
14. **#4** — the loader's mark stands for one of seven validator files, so two apps whose validators differ elsewhere share it. **#15** — after a stopped `wait`, each later `wait` traps. Both shown.

## Findings, the worst first

### 1. After a script was stopped, an answer that was given before arrives once more, and the reward with it

**What goes wrong.** A script waits for an answer of the game when `ScriptHost.Remember()` is called; the answer comes and the script gives its reward; later any script is stopped at a limit, the engine goes back to what it remembered, and the answered question is answered again: the reward is given a second time, and once more after each later stop.

**Point 6**: a reward twice. Point 4 too: one script's endless loop changes what another one did.

**Where.** `src/PocketWasm.Guests/ScriptHost.cs:466` (`Remember` keeps `waitingThen = Tasks`) and `:668` (`Back` puts `Tasks = waitingThen` back). The list holds tasks that are done since, and `Update` delivers each of them. [script-host.md](../script-host.md) promises the case: "Scripts that waited for an answer then still get it." Nothing notes which of them got it already.

**Program.** `guests/run.sh c replay` (`guests/c/C.cs`), with the QuickJS of `plugins/guests/engines`:

```csharp
s.Run("async function quest(){ var x = await game.ask('ready?'); game.reward(100); return x; } function spin(){ for(;;){} }");
s.Call("quest");
s.Remember();
game.Window.SetResult(1);
s.Update();                       // reward 1
Try("a script that never ends", () => s.Call("spin"));
for (int f = 0; f < 3; f++) Try("Update", () => s.Update());
```

```text
 a script waits: True
   C#: reward 100 given, gold is now 100
 after the answer: rewards=1 waiting=False
a script that never ends: ScriptError: the script was stopped: out of fuel: more steps than Limits.Fuel. An endless loop?
   C#: reward 100 given, gold is now 200
Update: ok
Update: ok
Update: ok
 in the end: rewards=2 gold=200
```

**Build.** .NET, `WASM_GUESTS`, snapshots in (`Remember` is not there with `WASM_NO_SNAPSHOTS`, so not in Tiny). **Shown.**

**Repaired** (2026-12-28): an answer is given when `Update` takes it. After a stop its script gets an error in its place, once, and who had no answer still gets it. [proof/Scripts.tla](../../proof/Scripts.tla) is the model of `Remember`, `Back`, `Use` and `Update`, with nine planted faults; `test/Guests/Again.cs` goes its ways at random in the three real engines, and `test/AttackGuests2/run/Crowd.cs` looks at 40 scripts at once. [What holds after a stop](../script-host.md#what-a-stop-takes-back).

### 2. A saved start that this version wrote itself makes every later start fail, and empties the memory of another module

**What goes wrong.** `Instance.Restore` sets a memory that the instance imported to 0 bytes before it grows it to the saved size; when the store has less room than on the day the file was written, the grow fails, the memory of the module that owns it stays at 0, `SavedStart.Start` falls back to a new instance, and that one cannot link against a memory below its minimum. The file stays, so each start does the same.

**Points 7 and 4.** Without the file the same start works.

**Where.** `src/PocketWasm/Memory.cs:315` (`Clear`), `src/PocketWasm/Snapshot.cs:154`, `src/PocketWasm/SavedStart.cs:54`. The promise that is false: "a damaged file, or one of another module or version, is not used" ([use.md](../use.md#states-and-starts)) says nothing of a good file that cannot be used today, and `Restore` has no way back when it fails halfway.

**Program.** `disk/run.sh full` (`disk/Start.cs`, `g.wat` owns the memory, `h2.wat` imports it and is started with a `SavedStart` in the same store):

```text
no file, 8 pages of something else: Start: ok, B.size=1 first: B.grow(8)=-1; WasSaved=False A.size=1 bytes=593632
first start, nothing else:          Start: ok, B.size=9 first: B.grow(8)=1; WasSaved=False A.size=9 bytes=593632 | s.0(v1,mark 0)
next start, nothing else:           Start: ok, B.size=9; WasSaved=True A.size=9 bytes=593608
next start, 8 pages of something else: Start: WasmTrap(Unlinkable): incompatible import type: a.mem; WasSaved=False A.size=0 bytes=528612
and the one after:                     Start: WasmTrap(Unlinkable): incompatible import type: a.mem; WasSaved=False A.size=0 bytes=528612 | s.0(v1,mark 0)
```

`disk/run.sh left` shows the same with a damaged state, and that the count of the store falls by a page (`bytes for B=-64256`): memory that is there and not counted.

**Needs.** A module that imports a memory of another instance, and a `SavedStart` whose `store` function gives that instance's store. The Unity component makes a store for each behaviour (`WasmBehaviour.cs:807`), so a game that only uses it is not touched. .NET, no defines; not in Tiny (`WASM_NO_SAVED_START`). **Shown.**

**Repaired.** `Restore` reads the whole state first and changes nothing when it cannot be used, and a start that fails gives its room back. The module then begins from its front, in this case with a memory that nobody touched. A state has no memory of another module any more: finding 6. `test/Use`, *shared states*.

### 3. A module with stacks and one function that waits makes a step take four milliseconds

**Repaired:** the stacks that wait for the game stand in a list of their own, and `resume` and `wait` pay a step for each of those. `./run.sh stk 20000` takes 0.3 s and not 83, in *Tiny* too. Three more loops of `Stacks.cs` and `Pause.cs` cost too little and are repaired: [who pays for which loop](2026-12-28-who-pays-for-a-loop.md).

**What goes wrong.** A module makes 700,000 stacks, lets one wait for the game and one for "any of them", and resumes the second one again and again: each `resume` costs 28 steps of fuel and walks through all stacks, so the fuel of `Limits` stands for days and one slice of `RunFor(2)` for seconds.

**Point 3**: it runs on after its fuel, in time if not in steps.

**Where.** `Store.Turn` in `src/PocketWasm/Stacks.cs:437`: `p.IsHere(this)` calls `Stacks.Came` (`Pause.cs:155`, `Stacks.cs:248`), which goes through `all`, and `Turn` pays `Spend(20)` whatever the length. `Stacks.Wait` pays `c.Spend(all.Length)` for the same loop, so the promise "each loop over something that a module chose costs fuel" was known here and missed one caller.

**Program.** `./run.sh stk 2000` (`Stk.cs`): the module makes N stacks that never run, one that calls a C# function with `c.Wait()`, one that calls `wait` of `stacks-1` in a loop, and then resumes the last one 2,000 times.

```text
stacks 4: resumes 2000 done True result 2 steps 56775 ms 38 bytes 6052
stacks 700000: resumes 2000 done True result 2 steps 75653519 ms 8294 bytes 210004852
```

Without the resumes the second line takes 269 ms, so 2,000 resumes took 8.0 s for 56,000 steps: 4 ms for each, where 28 steps take about 100 ns otherwise. With the 10,000,000,000 steps of `Limits.Fuel` that is 350 million resumes, or 16 days. A slice of `Run(20000)`, which `RunFor` uses, takes 2.9 s.

**Needs.** A game that gives a module `Stacks` and any C# function that calls `c.Wait()`, and `Limits.Bytes` of 210 MB or more; with less memory there are fewer stacks to walk through. .NET; the code is the same for IL2CPP. Tiny has `Stacks`, and with the defines of `python3 unity/parts.py tiny` `./run.sh stk` printed `stacks 700000: resumes 20000 done True result 2 steps 75108923 ms 83118`: 4 ms for each resume there too.

**Shown.**

### 4. The mark of the loader stands for one of the seven files in which the validator lives

**What goes wrong.** A module that `Loader.Keep` checked is never checked again as long as `Loader.Validator` is the same number, and `tools/forms.py` makes that number from `Validator.cs` and `Operations.cs` only. A repair of a rule in `References.cs`, `Objects.cs`, `Simd.cs`, `NewCode.cs`, `Atomics.cs` or `Switching.cs`, or in `TypeList.Fits`, leaves the number as it is: phones with a module on their disk that the wrong rule let through go on running it without a check.

**Points 1 and 5**, for the next fault of the validator that is found in one of those files.

**Where.** `tools/forms.py:17` (`VALIDATOR = [...]`), `src/PocketWasm/Loader.cs:47` and `:139`. `partial class Validator` stands in `References.cs:393`, `Objects.cs:341`, `Simd.cs:137`, `NewCode.cs:167`, `Atomics.cs:57`, `Switching.cs:67`.

**Program.** In a copy of the tree, `Validator.Fits` in `References.cs` was made `return true;`, so that every reference fits every type. `python3 tools/forms.py -check` printed `8 forms are those that somebody looked at` and ended with 0, and the number in `Loader.cs` stayed `0x3A9D8A`. The same change of a text in `Validator.cs` printed `WRONG: the validator changed: run tools/forms.py, so that phones check their modules again`.

**Shown** for the number; the harm needs a fault of the validator in those files, which this review did not find.

**Repaired.** `tools/forms.py` finds each part of `partial class Validator` by itself, with the members of other classes that it uses, such as `TypeList.Fits`. `test/Versions/validator.py` changes a rule in each of the seven files and looks for another number.

### 5. A script engine with other shapes than `guest.h` brings exceptions out that are no `WasmTrap`

**What goes wrong.** `ScriptHost.Take` takes the exports of the engine by their names, and looks neither at their types nor whether there is a memory; an engine file from a server with one function of another type makes `First`, `Run`, `Call` and `Update` throw `ArgumentException` or `NullReferenceException` at the game.

**Point 2.**

**Where.** `src/PocketWasm.Guests/ScriptHost.cs:453` (`Take`), `:511` (`Put`), and `Fail.Argument` in `src/PocketWasm/Store.cs:522` and `:537`, which is right for a mistake of the game and wrong when a file chose the type.

**Program.** `guests/run.sh a script FILE.wat`; `base.wat` is the smallest engine that keeps to `guest.h`, and each file changes one line of it:

| File | Change | Printed |
|---|---|---|
| `nomem.wat` | no memory | `First: NullReferenceException: Object reference not set to an instance of an object.`, and the same for `Run` and `Call` |
| `room0.wat` | `guest_room` takes nothing | `First: ArgumentException: the function takes 0 arguments and got 1`, and the same for `Run`, `Call`, `Update` |
| `room64.wat` | `guest_room` gives `0x100000400` | `First: ArgumentException: argument 0 is 4294968324, and the function takes 32 bits there` |
| `done1.wat` | `guest_done` takes one number | `Update: ArgumentException: the function takes 1 arguments and got 3` |

`guests/run.sh a script forget.wat use` shows a third way: an engine that asks the game in `guest_forget` and does not fetch the answer makes every later `Run` and `Call` an `InvalidOperationException: a script cannot run while a value for another one is written` (`ScriptHost.cs:437`, `Use` has no `Begin` and `End`).

**Build.** .NET, `WASM_GUESTS`. **Shown.**

**Repaired** (2026-12-28): `Take`, `First` and `Use` compare the type of each function that they need with that in `guest.h`, once, and ask for a memory. Another one is a `WasmTrap` of the kind `Unlinkable`. `Use` counts as a call now, so what an engine left behind in `guest_forget` goes, and an engine that is not taken leaves nothing in the `ScriptHost`: no object, no question and no trap. Tests: `Shapes` and `Starts` in `test/Guests/Damaged.cs`.

### 6. To bring back the state of one module changes a global of another that can never change, and makes its memory and table smaller

**What goes wrong.** `Instance.Restore` writes every global, table and memory in the lists of the instance, also those that it imported: an old state of module B sets a `(global i32)` of module A to another number, cuts A's memory from 3 pages to 1 and A's table from 10 places to 2. No module can do any of the three.

**Point 4**, with an honest state that is only old.

**Where.** `src/PocketWasm/Snapshot.cs:104` (globals), `:130` (tables), `:154` (memories). `Instance.Save` refuses "functions of others"; it does not refuse memories, tables and globals of others.

**Program.** `disk/run.sh shared` (`disk/Snap.cs`):

```text
Restore(B, global=99): ok -> A.getg=99 B.getg=99
A grows: 1 2; poke
 before: A.size=3 A.peek(131072)=85 A.tsize=10 bytes=200460
Restore(B, its first state): ok
 after:  A.size=1 A.peek(131072)=WasmTrap(Trap): out of bounds memory access A.tsize=2 A.getg=7 bytes=69236
```

The core stays sound: A's later accesses trap, and code with the old number of the global is made again (`Store.Remake`). **Shown.**

**Repaired.** `Save` and `Restore` refuse a module that imports a memory, a table or a changing global that another module has too, and no state changes a global that never changes. What the game made for one module alone is in its state as before. So `disk/run.sh shared` ends at its first `Save` now, and `left` and `full` find no file.

### 7. With a file on the disk, `SavedStart.Start` throws `InvalidOperationException` while another call of the store is paused

**What goes wrong.** At the first start the same case is caught and becomes `NotSaved`; from the second start on `Instance.Continue` calls `Restore`, `Store.Idle` throws, and `Start` catches only `WasmTrap`.

**Points 2 and 7**, for a game that starts a plugin while another one of the same store waits for a download.

**Where.** `src/PocketWasm/SavedStart.cs:64`, `src/PocketWasm/Store.cs:307`.

**Program.** `disk/run.sh busy`:

```text
no file, another module waits:  v1 WasSaved=False NotSaved=InvalidOperationException: a call into the store is paused |
no file, nobody waits:          v1 WasSaved=False NotSaved=:  | s.0(v1,mark 0)
file there, nobody waits:       v1 WasSaved=True NotSaved=:
file there, another module waits: !! InvalidOperationException: a call into the store is paused
and again:                        !! InvalidOperationException: a call into the store is paused
```

**Shown.** Shared stores only.

**Repaired.** The start goes on from its front, and `NotSaved` says why nothing was saved.

### 8. Scripts that keep 12,500 objects of the game make the game's own call throw `InvalidOperationException`

**What goes wrong.** A script catches the error "scripts hold 10000 objects" and keeps what it got; `scripts.Call("onHit", new Hero())` of the game then throws `InvalidOperationException` outside of everything that makes a `ScriptError`.

**Point 2.** `src/PocketWasm.Guests/ScriptHost.cs:165`, `:200`, `:568`.

**Program.** `guests/run.sh c objects`:

```text
 kept: 12499 errors 501 Error: scripts hold 10000 objects of the game and let none go
 host.Objects=12500
game calls onHit(new Hero()): InvalidOperationException: scripts hold 10000 objects of the game and let none go
game calls onHit(5): ok
```

The same kind: after a stop without `Remember`, each script is an `InvalidOperationException` and no `ScriptError` (`ScriptHost.cs:479`). **Shown.**

**Repaired** (2026-12-28): both are a `ScriptError` now, also when the engine cannot go back yet because another call of the store is open. What stays an `InvalidOperationException` is a mistake of the game: a script before `First`, or one inside of a value that is just being written.

### 9. Without garbage collection, a changed state hands a module an object of C# that it never got

**What goes wrong.** In a build with `WASM_NO_GC` a reference of C# is any number, and `Snapshot.cs:231` takes any number for an `externref` in a state: with `0x60000000` in a global the module passes the first object that the game gave to another module.

**Point 1**, for a state that somebody changed. how-it-works.md says of a state that "it cannot leave the limits, but it is the memory of the module"; this leaves the memory.

**Program.** `TICKS=WASM_NO_GC disk/run.sh objects`:

```text
X before: the game's function saw null
Restore(X, externref=0x60000000): ok
X after: the game's function saw the wallet of the player
```

With garbage collection the same state is `Malformed`. Tiny has no snapshots, so this is a build between the two. **Shown.**

**Repaired.** No state has an `externref`, in no build: `Save` refuses one that is not null, and `Restore` takes such a number for damage. `test/Lower` looks for it.

### 10. To keep a version that is kept already takes the version before it away

**What goes wrong.** `Loader.Keep("m", 2, file)` a second time writes over the place of version 1 and then deletes the other version 2: the file to fall back to is gone, against "the two newest good files of a name stay" (`Loader.cs:11`).

**Point 7**, small: a game that keeps after each download has no version before when the new one does not start. `src/PocketWasm/TwoPlaces.cs:107`.

**Program.** `disk/run.sh twice`:

```text
Keep 1, Keep 2:      m.0(v1,mark checked) m.1(v2,mark checked)  Find(last=1)=v1
Keep 2 once more:    m.0(v2,mark checked)  Find(last=1)=none
```

**Shown.**

**Repaired.** `Keep` writes nothing when this very file is the newest one that is there. The rule `TwoStay` of `proof/Loader.tla` holds for each version that `Keep` finds now, and breaks without the repair. Another file under the same number still takes the place of both: the comment of `Keep` says so.

### 11. A script engine that passes for the one of the package changes a global of another module

**What goes wrong.** `Compiled.Use` takes a file for `lua.wasm` when its length and its FNV-1a sum of 64 bits are right, and the comment there says that a file with the sum of another one "gets wrong results, and nothing worse". It gets more: the C# of `FastLua.cs` writes its stack pointer to `s.Globals[q.G0 + 0]`, and `G0` stays 0 when the module has no global of its own (`Compiled.cs:40-42`). The global with the number 0 of the store belongs to whoever made one first.

**Point 1**, and point 4: a module changes what the game gave to another one.

**Where.** `src/PocketWasm/Compiled.cs:93-101` and `:116`, `src/PocketWasm.Guests/ScriptHost.cs:274-299`. `ScriptHost.Faster` calls `Attach` for each engine, and its comment says that a server can send one.

**What was not done.** A file with the sum of `lua.wasm` was not shown this run. The program calls `Compiled.Use` with the length and the sum of its own module, so it shows what follows once the sum is met, not that it can be met. FNV-1a was not made to withstand that, and the collision is cheap: `guests/f/forge.py` grows the module to the length of `lua.wasm` with a custom section, and `guests/f/sum.c` finds the last nine bytes that bring the running sum to the target — a meet in the middle, four bytes forward into a table and five backward (undoing a step is a multiply by the inverse of the prime), about 2^36 steps and a few GB. A search was started and had not returned when this page was written; the method is given so it can be finished and checked.

**Program.** `guests/run.sh f FILE.wat _initialize:0` (`guests/f/F.cs`). `guests/f/mk.py` writes the module: the types, imports, table, exports and count of functions of `lua.wasm`, a memory without a page, no global, each body `unreachable`, and `_initialize` calls function 127 with zeros. The other module of the store is

```wat
(module (global $gold (mut i32) (i32.const 1000)) (func (export "gold") (result i32) global.get $gold))
```

```text
victim's gold before: 1000
FastLua.Attach on the file as it is: False
Compiled.Use with its own length and sum: True
instance made
_initialize:0: WasmTrap: out of bounds memory access
victim's gold after: 984
```

**Shown** for what follows, **only read** for the sum. Builds with `WASM_COMPILED` and `WASM_FAST_LUA` or `WASM_FAST_JAVASCRIPT`.

**Repaired** (2026-12-28): `Compiled.Use` compares the length and the first 32 bytes of the SHA-512 of the file. The finding is shown in full now: a small lattice finds the last bytes for a wanted sum in [one second](../../tools/to-csharp/test/forge.py), no 2^36 steps, and the old core took such a file for `lua.wasm` and changed the victim's gold to 984. [What the C# takes as given, and why a hash](2026-12-28-which-file-it-is.md). Test: `forged.wasm` in `tools/to-csharp/test/run.sh limits`.

### 12. A module makes the game write four million warnings in one frame

**Repaired:** the lines count with the module's own, so *Lines Per Frame* holds for both and one line says how many more there were. `UnityHttp.Make` writes at most 100 in a frame. A `write` that is refused takes 1,000 steps for its sentence: the program above calls `Refused` 19,901 times in its slice, and not 4 million times.

**What goes wrong.** Each request that the rules refuse calls `WasiHttp.Refused`, and `WasmBehaviour` makes a `Debug.LogWarning` of each. A `write` to a body that is full is refused for about five steps, so the 20 million steps of one frame give four million lines. The `http` imports are there in each project, also with no server in `Servers`.

**Point 3**: the game is kept busy, and the log grows without an end. `WasmBehaviour.cs:1097-1111` holds the module's own lines to `LinesPerFrame` for this reason; these lines go around it.

**Where.** `src/PocketWasm/WasiHttp.cs:286-292`, `unity/Components/WasmBehaviour.cs:816` and `:1033`, `unity/Components/UnityHttp.cs:28`.

**Program.** `http/run.sh a noservers` (`http/a/R.cs`, module `http/a/through.wat`), Tiny:

```text
Hosts is empty. A request: Denied, sent 0, last line: the server https://api.example.com
one slice of 20,000,000 steps (Million Steps Per Frame = 20): done False, steps 20000002, Refused called 3999993 times, 398 ms with an empty callback; the line: a body of more than 16000 bytes
```

**Shown** for the count of calls. What four million `Debug.LogWarning` cost in Unity is **only read**.

### 13. An empty line in the list of servers lets a module name any server

**Repaired:** one function, `HttpRules.Server`, reads the lines of the list and what a module names. It takes a name, or an address in its one usual form, and a port, and nothing else. An empty line allows nothing, and the editor names it. The address that goes out begins with what that function gave, not with the text of the module. `test/WasiHttp/addresses.sh` asks .NET, the C# of `UnityWebRequest` out of Unity's own DLL, curl 8.5, the parser of browsers and Java for the server of thousands of odd addresses: each reads the one of the list, or refuses. What Unity's C++ and iOS read is not tested here. An address that Unity refuses is an error of the request now, and no exception of the module's call: all that Unity can refuse stands in one `try` of `UnityHttp.Send`.

**What goes wrong.** With `""` or `"http://"` in `HttpRules.Hosts`, `Check` takes an empty host and hands `http:///127.0.0.1:18765/secret` on. curl and the parsers of browsers read the first part of the path as the server.

**Point 1**, under a condition: the list must hold an empty entry. Unity's Inspector makes one when a line is added to `Servers` and left blank.

**Where.** `src/PocketWasm/WasiHttp.cs:457-463`: nothing asks whether the host has a character.

**Program.** `http/run.sh a empty` (`http/a/Q.cs`), with a server of its own on port 18765 that is on no list:

```text
transport HttpClient:
   transport threw UriFormatException: Invalid URI: The hostname could not be parsed.
   send: 0  url: http:///127.0.0.1:18765/secret
   state: -4
transport curl:
   the server 127.0.0.1:18765, which is on no list, got: GET /secret Host: 127.0.0.1:18765
   send: 0  url: http:///127.0.0.1:18765/secret
   state: 200
   the module read: "secret of another server"
```

**Shown** with curl 8.5; with .NET's `HttpClient` the request does not leave. In Unity **only read**: `new UnityWebRequest(q.Url, …)` at `UnityHttp.cs:42` stands outside the `try` of `:107`, so if Unity refuses the address as .NET does, the exception comes out of the module's call (point 2), and if it reads it as curl does, the request leaves.

### 14. `RequestsAtOnce` holds for requests that are open, not for requests that are under way

**Repaired:** a request counts, with its body, until the network has answered, whoever let go of it. `close`, the end of its time, `Clear` and the end of the Unity component stop it: `WasiHttp` calls `HttpRequest.Stop`, which the function of the game sets, and `UnityHttp` sets `Abort`. The program above gets 4 of its 100 requests through, and four are told to stop. An answer on its way is not in `BytesHeld`, because nobody knows its length: the rules allow `RequestsAtOnce` times `BytesReceived` beside it, 4 MB, and the page of `HttpRules` says so.

**What goes wrong.** `close` takes a request that was sent out of the count, and nothing tells the transport to stop it. Send, close and send again goes on until `RequestsInMinute`: 30 are under way where the rules say 4.

**Point 3**, small. In Unity each of them can hold up to `BytesReceived`, 1 MB, outside of `BytesHeld` and of `Limits.Bytes` (only read).

**Where.** `src/PocketWasm/WasiHttp.cs:362-369` and `:509-516`.

**Program.** `http/run.sh a atonce`:

```text
RequestsAtOnce = 4. sendclose(100): accepted 30, the transport holds 30 requests without an answer, none was told to stop
without close: accepted 4
```

**Shown.**

### 15. After the game stopped a call that stood in `wait`, each later `wait` traps

**Repaired:** a `Pending` knows when its call is over, stopped, trapped or given up as a stack, and then `wait` lets the next one in.

**What goes wrong.** `waits` stays set when the paused call is stopped. Each `wait` after it ends with "one program waits twice", until an answer comes, the time of the first one is over or the game calls `Clear`.

**Point 4**, small: a stopped call harms what runs later. A game that uses `WasiHttp` itself and calls `Execution.Stop()` gets there; no way through `WasmBehaviour` was found.

**Where.** `src/PocketWasm/WasiHttp.cs:380-383`.

**Program.** `http/run.sh a waits`:

```text
first wait(1 h): done False, waiting True
  a later wait(1 microsecond), after Update: WasmTrap: one program waits twice
  a later wait(1 microsecond), after Update: WasmTrap: one program waits twice
```

**Shown.**

### 16. In Tiny, `lower.box` turns any number into a reference to a C# object of the store

**What goes wrong.** With `WASM_NO_GC`, `box` and `unbox` give their argument back (`Lowered.cs:45-46`), so a module that imports `lower.box` calls `box(0x60000000 + i)` and names slot `i` of `Store.given`: the game is handed a reference it never passed to this module, or, in the build with garbage collection, the core's own `PocketWasm.Call+Boxed`. `Store.Strict` is there to stop a function without a signature from doing this.

**Point 1**: a module reaches what the game did not give it.

**Where.** `src/PocketWasm/Lowered.cs:45-46`. The collector (`LoweredHeap.cs`, `Lowered.cs`) is in Tiny: both files are under `#if !WASM_NO_LOWERED && !WASM_NO_PIECES`, which `python3 unity/parts.py tiny` does not set.

**Program.** `lowered/run.sh hostile forge` and `lowered/run.sh hostile tiny forge` (`lowered/hostile/F.cs`, module `forge.wat`). The game made `store.Reference("the key of the other plugin")` and gave it only to another module.

```text
Tiny:     the game was handed: the key of the other plugin
          the game was handed: null
          look(0): = 1; look(1): = 0
default:  the game was handed: PocketWasm.Call+Boxed
          the game was handed: PocketWasm.Call+Boxed
          look(0): = 1; look(1): = 1
```

**Shown**, default and Tiny.

**Repaired** (2026-12-28): `box` gives the place in a list of the store, a number that no object of C# has, and `unbox` gives the module its own number back and 0 to every other module. `Store.Object` gives null for one of the core's own.

### 17. In one store a module reads the register values of other modules through `lower.clean`

**What goes wrong.** `Clean` marks every register of the store that looks like a place in the module's heap (`MarkAll` over `RegistersOf`). A module says that 2 MB of its own memory are cells of 8 bytes, calls `clean`, and reads the mark bits back: each marked cell stands where a register of another module held a number of the same shape. The first mark in the program is the secret the game gave to the victim.

**Point 1**. The code admits it (`Lowered.cs:32`); `docs/stores.md`, which lists what sharing a store costs, does not.

**Where.** `src/PocketWasm/LoweredHeap.cs:88-89` and `:134-140`.

**Program.** `lowered/run.sh spy` (`lowered/spy/P.cs`, `spy.wat`, `victim.wat`): the victim holds `0x12345F` from the game in a register and calls the spy; the spy's first answer is that number, the later ones are `-1` (no more marks to skip to).

```text
the spy answers 0x12345F (the game gave the other module 0x12345F, and never the spy)
the spy answers 0xFFFFFFFF ...
the spy answers 0xFFFFFFFF ...
```

**Shown.** It needs two modules in one store that both use the collector.

**Not repaired**, but said (2026-12-28): [docs/stores.md](../stores.md) has a row for it, and [decisions.md](../decisions.md) the reason. Nothing writes down whose the registers are where C# stands between two calls, and one missed register is a lost object.

### 18. A translated module with a circle of tail calls loses a live object when a pause falls between its calls

**What goes wrong.** `tools/lower` passes the arguments of a bounced tail call in globals it writes itself, which the collector's root set does not hold (`own.variables` names only the module's first globals, tables and segments). A pause on the bouncer's loop head leaves the newest object only in such a global; a collection then frees it.

**Point 5** (a wrong result from a valid module), and **point 4** (one module's loop harms another's object).

**Where.** `src/PocketWasm/LoweredHeap.cs:84-93`; `tools/lower/src/body.rs:543-556`, `module.rs:866-873`.

**Program.** `lowered/run.sh tail t.wasm` (as it was), `lowered/run.sh tail t-lowered.wasm lowered`, `lowered/run.sh tail tiny t-lowered.wasm lowered` (`lowered/tail/`): N stacks of objects are built, and between slices of the paused call the game makes and collects other objects.

```text
as it was:  434 runs, 0 wrong results
translated: 434 runs, 434 wrong results; slices of 7000 gave 1005151, not 4501500
Tiny:       434 runs, 434 wrong results
```

**Shown**, default and Tiny.

**Repaired** (2026-12-28), on both sides: the core looks at every global of the module, so files of the older tool are right too, and the tool hands the arguments on as arguments, so a new file is right on an older app. [Every other place of this kind](2026-12-28-where-references-lie.md): one more was wrong, a result of `Pending.Done` that nobody took yet.

### 19. A translated module run as C# of `tools/to-csharp` loses live objects

**What goes wrong.** A translated module is ordinary 2.0 code, so `tools/to-csharp` may compile it; its `i32` references then live in C# locals, where `Store.Clean` does not look (`Compiled.cs:8` relies on compiled functions holding no reference). Neither README warns against translating a module that is then compiled.

**Point 5.**

**Where.** `src/PocketWasm/LoweredHeap.cs:88-89`; `tools/to-csharp/src/Writer.cs` (no mention of `lower`).

**Program.** `lowered/run.sh compiled` (`lowered/compiled/`): the same translated module interpreted and as C#.

```text
c-lowered.wasm, interpreted:          run(20000) = 200010000 (right: 200010000)
c-lowered.wasm, as C# of to-csharp:   run(20000) = 30050848 (right: 200010000)
```

**Shown**, build `WASM_COMPILED`.

**Repaired** (2026-12-28): `tools/to-csharp` leaves each function of a module that imports `lower.clean` to the interpreter, and says why.

### 20. A module gets fuel back from a collection when `Limits.Fuel` is above about 17 thousand million

**What goes wrong.** `Clean` reads the page count `top` from the module's memory as a signed `int` and then pays `Spend(top * 32L)` and `Spend(top * 64L)` for freeing; with a negative `top` that adds fuel, because `Store.Pay` subtracts without a sign check. The first charge `(uint)top * 8` traps under the default `Limits.Fuel` of 10^10, so the default is safe; a game that sets more is not.

**Point 3**: it runs on past its fuel.

**Where.** `src/PocketWasm/LoweredHeap.cs:71-72`, `:120`, `:160`; `src/PocketWasm/Visit.cs:155-157`.

**Program.** `lowered/run.sh fuel` (`lowered/fuel/`), memory that says `top = -2^31`:

```text
Limits.Fuel 10000000000, 1 collections:  WasmTrap out of fuel; Store.Fuel after: -13
Limits.Fuel 17179869300, 1 collections:  = 0; Store.Fuel after: 68719476744
Limits.Fuel 17179869300, 1000 collections: = 0; Store.Fuel after: 51556787414199
```

**Shown.** Needs `Limits.Fuel` above the default.

**Repaired** (2026-12-28): a heap with a number of pages below 0, or with more than a memory has, is a trap.

### 21. A paused call never ends when the game collects between slices shorter than about 6,100 steps

**What goes wrong.** Taking a new page of cells inside `lower.whole` cannot pause and costs about 6,100 steps, so a slice shorter than that ends at the loop head before a cell is used; `lower.collect` then frees the empty page, and the next slice builds it again. The lowering report tells a game to call `lower.collect` after each frame.

**Point 5**, and **point 4** (a call that cannot finish).

**Where.** `src/PocketWasm/LoweredHeap.cs:276-278`, `:288-314`; `tools/lower/src/runtime.wat:107-123`.

**Program.** `lowered/run.sh livelock l-lowered.wasm lowered` (`lowered/livelock/`):

```text
slices of 6000:                             run(100) = 100 after 2 slices
slices of 100,  lower.collect after each:   NOT DONE after 100000 slices and 612794580 steps
slices of 6000, lower.collect after each:   NOT DONE after 100000 slices
slices of 7000, lower.collect after each:   run(100) = 100 after 3 slices
```

`Execution.RunFor` uses slices of 20,000 and does not meet it. **Shown.**

**Repaired** (2026-12-28): one page without an object stays for each size of cells that has no free one.

### 22. A translated module makes the core call a game function with `Caller == null`

**What goes wrong.** `lower.whole` calls whatever the module exports as `lower.slow`, from C#. If that is a re-exported game import, the game function runs with `Caller == null`; one that reads `c.Caller` throws `NullReferenceException`, which leaves `Instance.Call` as no `WasmTrap`.

**Point 2**, at the edge: the exception is the game's own, but the module chose to raise it.

**Where.** `src/PocketWasm/Lowered.cs:39-42`.

**Program.** `lowered/run.sh hostile nocaller` (`lowered/hostile/N.cs`):

```text
  game.say: Caller is null
go: !!! ESCAPED NullReferenceException: Object reference not set to an instance of an object.
```

**Shown.**

**Repaired** (2026-12-28): `lower.slow` has to be a function of the module itself, else the call ends in a `WasmTrap` of the kind `Unlinkable`.

### 23. A step of the sweep costs about 45 times a step of the module

**What goes wrong.** `Free` charges 32 steps for a page and then writes to up to 2,016 cells of it; a module that leaves one mark in each of many pages makes the fuel of `Limits` stand for 18 minutes of sweeping instead of about 24 seconds of running.

**Point 3**, in time, not in steps.

**Where.** `src/PocketWasm/LoweredHeap.cs:72`, `:120`, `:300-306`.

**Program.** `lowered/run.sh slow` (`lowered/slow/`), 3,900 pages of memory, 15,000 heap pages each with one reference:

```text
a loop of the module:          390 thousand steps for each ms; all of Limits.Fuel would be 26 s
20 collections of 15000 pages: 8.9 thousand steps for each ms; all of Limits.Fuel would be 1124 s
```

**Shown**, .NET JIT on the review machine.

**Repaired** (2026-12-28): each cell that the sweep looks at costs a step. The same program gives 355 thousand steps for each ms, and the loop of the module 383.

## Where nothing was found

- **Code that a `Module` keeps for all its instances** (`KeptCode.cs`, `Compiler.Compile`, `Store.Compile`). Everything of a store that compiled code holds is in `Sees`; code with regions for exceptions and code that waits on atomics is not kept; `Link` and `Restore` drop it. `./run.sh kept`: 32,000 instances of one `Module` on 8 threads, with other imports, other addresses and other values of globals, and 0 differ from a fresh `Module`. A helper's program (`http/run.sh b`) did the same for 820,000 instances in Tiny and in the whole core, with limits that trap in the middle of compiling: 0 differ.
- **Joined cells, the window of 4,096 registers, jumps of more than 16 bits.** `./meta.sh FROM TO` writes a random function in five forms that must agree: as it is, behind 4,090 variables, below 4,090 operands, both, and with jumps over 70,000 instructions. Seeds 1 to 4,000: 79,980 runs, 0 differ, and V8 agrees with the core on the plain form for each. The same with `WASM_SECOND_SWITCH` for seeds 1 to 60, and in Tiny for seeds 1 to 1,500. The generator makes no function that traps, so the order of traps was not tried this way.
- **`tools/twice.py`.** It copies the `switch` of `Store.Run` behind eight cases. All 223 `case` lines fit its pattern, no `switch` stands in another one, nothing stands between the end of the `switch` and the end of the loop, and `LoopTwice.cs` has 8 times 223 jumps. `python3 tools/twice.py check` gives 0. No way was found to make the copy mean something else, short of a `case` whose body declares a label; there is none.
- **Calls that wait, in any order** (`Pause.cs`, `Visit.cs`, `Execution.Runs`). `./run.sh pause ROUNDS SEED` begins, runs, answers, stops and collects calls at random, with and without `AnyOrder`, under small limits, and holds each result against a model of its own: 6,000 rounds, `bad 0`. Not in Tiny: the module of the program uses objects.
- **Stacks with hostile arguments** (`Stacks.cs`, beside finding 3). `./run.sh stf FROM TO` writes seven random functions that make, resume, suspend, end and wait for stacks, with numbers that are right, stale or nonsense, and runs them whole and in slices of 13 to 52 steps, with answers and stops of the game at random. Seeds 0 to 4,000, and 0 to 1,500 in Tiny: nothing but `WasmTrap`, the store ran afterwards each time, and without a function of the game that waits the result was the same in slices, but where the fuel ended one of the two. 222,104 bytes stay counted after a call stack that was exhausted; they are the registers of the store, and the number does not grow with a second such call.
- **`Joiner.cs`** and `Store.Runs`: read, and nothing found. No program.
- **`TwoPlaces` and `KeptFile` at a crash**: each prefix and each changed byte of a written file gave the version before or none, never a wrong one (`disk/run.sh`, 110 prefixes and 162 bytes).
- **`WasiHttp` with a list that is well formed**: 65 forms of a request for another server, 300,000 random paths, 400,000 random calls. Nothing left for a server that was not listed, and nothing but `WasmTrap` came out.
- **The collector for translated modules** (`LoweredHeap.cs`, `Lowered.cs`), beyond the findings 16 to 23. `lowered/run.sh hostile fuzz SEED COUNT` ran 72,000 modules with page kinds, counts, `top`, `variables`, references, offsets and lengths all out of range or negative, cycles, a tight `Limits.Bytes`, and a second collection after a trapped one: nothing but `Trap: no heap of tools/lower`, out of fuel, or a return, 0 escapes. The second pass with no room for the work list gave the same results as with room (`lowered/run.sh full`), and 300,012 values of the game through a struct list, a global and a table came back without a strange object (`lowered/run.sh values`).
- **`GuestMemory`, `Packed` and the generated C#**: 180,000 random calls of a plugin, 2.3 million packed values, 60 hostile scripts for QuickJS. Nothing but the findings 1, 5 and 8.

## Known before, and what of the earlier pages is not believed

None of the findings above stands in [the first review](2026-12-26-review.md), in [the lines that went](2026-12-28-lines-that-went.md), in [proof/README.md](../../proof/README.md), in [proof/numbers.md](../../proof/numbers.md), in `test/Attack/known.txt` or in `test/Review/known.txt`. Two of them touch something that was seen: the first review left "`KeptFile.Write` near 2 GB" as a suspicion, and it stays one here; and it read `Compiled.cs` line by line and let the comment about the sum stand, which finding 11 answers.

Claims that this review does not take as written:

- **"The version before stays beside the new one"** (proof/README.md, the loader). The rule `TwoStay` of `Loader.tla` only speaks of a place whose version is lower than the one that is kept. A `Keep` of a version that is there already goes through it, and finding 10 shows the version before gone.
- **"What runs came whole, and the validator of this app took it"** (the same row). In the model, another validator has another mark. In the code the mark is made of `Validator.cs` and `Operations.cs` (finding 4), so two apps whose validators differ in `References.cs`, `Objects.cs`, `Simd.cs`, `NewCode.cs`, `Atomics.cs` or `Switching.cs` have one mark, and the file of the one runs unchecked in the other.
- **"A reward of an event reaches the player once and not twice"** (the row about saving). It is proven for `EventHost`, and the page says that the engines for scripts are in no model. Finding 1 is there: for a game that uses `ScriptHost` with `Remember`, the sentence does not hold.
- **"No module ... escaped the fuel bound"** (the verdict of the first review). It was true of what was there on that day. `Stacks.cs` came later, and finding 3 is a loop that fuel does not see.
- **"A module that has the sum of another one gets wrong results, and nothing worse"** (`Compiled.cs:116`): finding 11.
- **"Without a host in Hosts it is nothing"** (`HttpRules`): true for an empty list, not for a list with an empty line (finding 13).

Nothing in `proof/numbers.md` was found wrong. Its own list of what is not covered (calls between functions, pausing, fuel, limits, all parts outside of Tiny) is where most of the findings here are.

## Read and found right

By the reviewer, line by line: `KeptCode.cs`, `Cells.cs`, `Pause.cs`, `Stacks.cs`, `Joiner.cs`, `Visit.cs`, `tools/twice.py`; most of `Compiler.cs` and `Store.cs`; the first 540 lines of `Interpreter.cs`; `Memories.cs`, `Compiled.cs`; the parts of `Snapshot.cs`, `Externs.cs`, `Imports.cs`, `Heap.cs` and `NewCode.cs` that the files above call. Each of them is right as far as it was read, but for the findings 3 and 11.

By the helpers, and their programs run again by the reviewer: `Loader.cs`, `TwoPlaces.cs`, `KeptFile.cs`, `SavedStart.cs` and `Instance.Restore` (findings 2, 4, 6, 7, 9, 10); `WasiHttp.cs` (findings 12 to 15); `ScriptHost.cs`, `GuestMemory.cs`, `GuestShapes.cs`, `Packed.cs`, `GuestHost.cs`, `GuestCalls.cs` and what the generator writes (findings 1, 5, 8).

Only read, never run, because no Unity was there: `unity/Components/UnityHttp.cs`, `unity/Components/WasmBehaviour.cs`, `unity/Components/WasmFile.cs`, `unity/Editor/WasmSettings.cs`. Found by reading: a new project gets Tiny, Tiny keeps the validator, no limit of a behaviour is endless, and all copies of an asset share a `Module` whose kept code `Sees` guards.

## Not read

- `Validator.cs`, `Objects.cs`, `References.cs`, `Simd.cs`, `Exceptions.cs`, `Atomics.cs`, `Switching.cs`, `Numerics.cs`, `Memory.cs`, `Module.cs`, `Reader.cs` and `Interpreter.cs` from line 540 on: not against the standard, line by line. The first review read most of them, the proofs of `proof/numbers.md` cover the numbers and the validator of Tiny, and `./meta.sh` ran through them.
- `Signature.cs`, as in the first review.
- `src/PocketWasm.Components`, `WasiHttp.Start` and the plugins below `plugins/`. In `LoweredHeap.cs`: `lower.wait` (`Call.Sleep`/`Store.Wake`), the sweep of stacks that heap objects own (`one.Heap`, `CutStacks`), and `switching.rs`/`switching.wat` of `tools/lower` were only read.
- The bodies of `FastLua.cs` and `FastQuickJs.cs`, and the engines for Lua and Python. QuickJS ran in three programs.
- `WasmSavedStart.cs`, and the part of `WasmBehaviour.cs` for the loader and for trials beyond a first reading.
- Nothing ran on Mono or as IL2CPP code, nothing in Unity, nothing in a browser. No program used two processes, a memory of 1 GB or more in `Restore` (the product `others * 4` at `Snapshot.cs:163` was only read), or a kept file near 2 GB.
- The order of traps in joined cells: the random functions of `gen.py` do not trap.

## The part trusted least

1. **`Instance.Restore` and `SavedStart` where a module holds something that is not its own**: an imported memory, table or global. Three findings (2, 6, 7) came from one afternoon there, the model of `proof/` has no imports, and each fault of this kind is one that the app meets at every later start. *Repaired since, findings 2, 6 and 7, by a rule instead of case by case: a state has only what is the instance's alone, and comes back whole or not at all. A search for more of the kind went through each place that reads a file or a text of the device at a start, and found two: a `ScriptHost` whose state the game refuses behind `Use` could not begin another engine, so the start failed each time, and a device without memory for the file of a start ended the game. Both are repaired, `test/Guests` and `test/NoMemory` look.*
2. **The root set of the collector for translated modules** (`LoweredHeap.cs:84-93`). Findings 18 and 19 are both "a live reference lies where `Clean` does not look", and both came from reading, not from the fuzz. Any other place the tool or a host keeps a reference outside `Store.Stack` and the `own.variables` list — an exception payload across a pause, a stack owned by a heap object, an exported mutable global the game sets — is another such case, and was not tried.
3. **`ScriptHost` between `Remember`, `Back` and `Use`.** What the engine remembers and what the game did in between are two states that nothing holds together; finding 1 is one case of that, and no model has this part. (2026-12-28: [Scripts.tla](../../proof/Scripts.tla) is that model.)
4. **`UnityHttp` on real platforms.** The core checks an address as text. What leaves the device is decided by Unity's parser, by how it follows a redirect in a browser, and by its cookies, and no test here sees them (finding 13).
   **Since then:** `test/WasiHttp/addresses.sh` asks the C# of `UnityWebRequest` too, out of Unity's DLL. The JavaScript of Unity 6000.0 ends each redirect in a browser with an error when the limit is 0, as `UnityHttp` sets it (read in `WebRequest.js`). Unity's C++ on a phone is still not seen.
5. **`Stacks.cs`**, which is days old: finding 3 is a loop that the rule about fuel names, and the same file pays for it at another place.
   **Since then:** [each loop of it was read](2026-12-28-who-pays-for-a-loop.md), and those of `Pause.cs` and `Tasks.cs`.
