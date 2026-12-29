# Ask somebody from outside for a review

For the maintainer. The text below is for a reviewer who did not write this engine: another AI, such as Codex, or a person. Paste it as it is, with this repository open. It says what must never happen and how to report, and not where we think that the faults are.

Give it a day of its own, before a release. Let the reviewer finish before you show them our own reports: whoever reads first where others looked, looks there too.

## The short way, also from a phone

A reviewer that has the repository open can read the text itself. Paste this:

```text
Read projects/csharp-wasm-core/docs/ask-for-a-review.md and do what the
part "The text" in it asks, to the end. Take your time and use it all.
The project is the folder projects/csharp-wasm-core; leave the others.
Write the report to projects/csharp-wasm-core/docs/research/review-from-outside.md
and your programs that show a fault into a folder of that name beside it.
Change nothing else. Then open a pull request with these files.
```

It needs two tools to run what it writes. Where a cloud asks for a *setup script*, give it this, which takes ten seconds:

```sh
curl -fsSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 10.0 --install-dir /usr/local/dotnet
ln -sf /usr/local/dotnet/dotnet /usr/local/bin/dotnet
curl -fsSL https://github.com/bytecodealliance/wasm-tools/releases/download/v1.264.0/wasm-tools-1.264.0-x86_64-linux.tar.gz | tar xz -C /usr/local/bin --strip-components 1 wasm-tools-1.264.0-x86_64-linux/wasm-tools
cd projects/csharp-wasm-core/samples/try && dotnet build -c Release
```

The last line fetches what the compiler needs, for later there may be no network.

## The text

```text
You review an engine for WebAssembly, written in C#, in the folder of
this repository that has docs/how-it-works.md in it. Games ship it inside
their app and send it plugins from a server later. An app stays on phones
for years and most people never update it, so a fault in the engine cannot
be repaired after the release. You did not write it, and nobody from
outside has looked at it yet. Find what is wrong.

WHAT MUST NEVER HAPPEN, whatever file somebody sends:
1. A module reads, writes or calls something that the game did not give
   it: another module's memory, a C# object it never got, a file outside
   of its folder, a server that is not on the game's list.
2. The process ends, or an exception comes out that is neither a WasmTrap
   nor one that the game's own function threw.
3. A module runs on after its fuel, or holds much more memory than Limits
   allows. docs/security-check.md lists three things that come on top.
4. A module leaves the engine or another module in a state that harms what
   runs later. That includes a call that was paused, stopped or that
   trapped in the middle, and a state that was saved and restored.
5. A valid module gives another result than the standard says.
6. A player loses what was saved, or gets a reward twice, because the app
   or the battery ended at a bad moment (Loader, plugins/files, and
   samples/scripts/host/EventHost.cs with a host such as DemoGame).
7. A file that this version accepts and keeps on the disk makes the app
   fail at every later start.
8. A report of a failure says who plays: a text of the player, a number
   that names them, or a secret (samples/live-game, LastCalls.cs).

READ FIRST: SECURITY.md, then docs/how-it-works.md. Its part "What nobody
checks again" lists every promise that one part relies on without looking.
Its last table gives the order of reading and the lines of each file.

WHERE TO SPEND THE TIME, most first:
a. src/WasmCore: Validator, Objects, References, Compiler, Cells,
   Interpreter, Store, Memory. LoopTwice.cs is made from Interpreter.cs by
   tools/twice.py: check that it says the same, and read only one of them.
b. What waits while something else runs: Pause (with the class Pending),
   Stacks, Joiner, Snapshot, and
   plugins/components/host/ConvertedComponent.cs. Lowered and
   LoweredHeap: the collector for modules that tools/lower translated.
   Which place can hold the last reference to an object?
c. What reads a file that somebody could have changed: Reader, Module,
   Loader, KeptFile, SavedStart, Services, ServicesFiles, plugins/files.
   And what goes out to a server: WasiHttp, unity/Components/UnityHttp.cs.
d. What lies between C# and a plugin: src/WasmCore.Guests, and the code
   that its generator writes. ScriptHost.First goes over many frames.
e. unity/Components and unity/Editor: what a game gets by default, and
   whether a default is unsafe. A start there uses a second thread, while
   the game may switch the object off, destroy it or load another module.
f. The files that a game copies: samples/live-game and samples/repairs. A
   repair that fails must leave the game as if it had not been there.

QUESTIONS TO ASK IN EACH OF THESE PLACES
- What must stay as it is after the check, and who could still change it:
  the file, the translated code that two instances or threads share, the
  constants, a restored state?
- When this stops in the middle, by a trap, a full memory or a player who
  leaves: is something half done, and does the next call still work? Look
  at what runs afterwards, not only at the exception.
- When a limit or the device says no: is something counted that is not
  there, or there and not counted? Does the same store take the next try?
- What does a small file make the engine do outside of the main loop:
  reading, checking, translating, collecting, copying? Is it paid for in
  fuel, and is a number near 2^31, 2^63 or below zero right there?
- Which two define symbols together leave a check out, or a way without an
  owner?
- Which check would you take out as useless, and in which build is it not?
- Where does il2cpp do something else than .NET? Known: checked((int)n)
  says nothing when n is too small. Is there more, and who relies on it?

HOW TO WORK
- Try to break each promise yourself before you believe it. Take one, ask
  who makes it, and follow every way on which it could be false.
- Prove each finding with a program that fails. Without Unity you need the
  .NET 10 SDK and wasm-tools only: samples/try is the shortest start,
  and test/Attack shows how a module as text becomes a test.
- Unity builds the same C# with il2cpp. Where a check of an array would be
  missing there, say so: src/WasmCore/Checks.cs.
- The define symbols change what is compiled. Look at the build of a small
  game too (the list "tiny" in unity/check.sh), not only at the full one.
- Do not weaken a test, and do not repair anything. Report.
- After you have your own list, read docs/research, test/Attack/known.txt
  and proof/README.md, and strike out what is known. Then say which of
  their claims you do not believe, and why.

THE REPORT, one file, the worst first. For each finding:
- what an attacker or a bad moment does, in one sentence
- which of the eight points it breaks
- the file and line, and the promise that is false
- the module or program that shows it, and what it printed
- in which build: .NET, IL2CPP, with which defines
- how sure you are: shown, or only read
Then a table with each file of src/WasmCore: every line read, parts read or
not read, and against which part of the standard. Be strict: a file that you
only searched is not read. And two lists: what you tried to break and could
not, and which part you would rewrite because nobody can be sure of it.
Say it plainly when you found nothing in a part. Style, names and speed are
not of interest.
```

## A second text, for a day after that

Simpler code is a wish of its own, and it gets in the way of a search for faults. So ask for it only when the first report is there, and best in a new session.

```text
Read src/WasmCore of this engine again, now for what is not needed. What
an app carries for years should be as small and as plain as it can be.
Look for code that nothing reaches in any build, the same rule written
twice, a field that another one says already, a function that does two
things, and a transformation in Compiler.cs that saves less than it costs
to understand. The define symbols make many builds of one source: a line
that is useless in one can be the only check in another, and
docs/decisions.md tells of six such lines.
For each proposal: the file and line, why it is the same in every build,
what gets shorter, in lines and in KB if you can measure it, and the test
that would notice a mistake. The ten best ones, the best first, and no
more. Say also what looks useless and has to stay, with the reason. Change
nothing, and propose no new part, no new layer and no new library.
```

## When the report is there

1. Run each program that it gives. A finding that nobody can show stays in the list as *not shown*.
2. Repair the cause, and plant the fault in `test/Faults`, so that a test notices it from then on.
3. Ask where else the same mistake could stand, and look there.
4. Put the report into `docs/research`, with what became of each finding. Then correct [security-check.md](security-check.md), which says today that nobody from outside has looked.
