# Rules for agents: pocketwasm

Read [README.md](README.md), then [docs/decisions.md](docs/decisions.md): what is settled and why. [docs/how-it-works.md](docs/how-it-works.md) explains the code.

## Code

1. **Safe C# only.** No `unsafe`, no `Unsafe.*`, no reflection, no native code, nothing that makes code while the app runs.
2. **C# 9 and .NET Standard 2.1** in `src`. Tests and tools may use .NET 10; a test that also runs as an IL2CPP program keeps to C# 9.
3. **Every byte counts.** IL2CPP makes machine code of each generic type with a struct in it: no `List<T>` or `Dictionary<K,V>` of a struct, no LINQ, no array of a new struct without a reason. A method costs 60 bytes beside its code, a long body in a `try` twice its checks, and a generic method of .NET that nothing else uses up to some KB ([what costs bytes](docs/research/2026-12-27-bytes-that-buy-nothing.md)). `bench/size.sh` before and after a change.
4. **A module ends in a `WasmTrap` and in nothing else**, whatever is in it, and within its limits. Each loop over something that a module chose costs fuel or is in proportion to the size of the file.
5. **Nothing static that changes.** Many stores live in one process.

## Tests

- `tools/format.sh` gives all C# one form; `test/check.sh` fails when it did not run. A script that looks for code in a `.cs` file does it with `tools/find_code.py`, never by lines and blanks.
- `test/check.sh` before each push, 20 minutes; `test/check.sh -help` names its parts, and `LONG=1` before a release plays more seeds. After a change of the core also `test/il2cpp.sh` and `test/mono.sh`: .NET hides faults that a phone or the editor shows. After a change below `unity` or of what `unity/Trial` carries, `unity/check.sh` and `unity/Trial/check.sh`. After a change of the tests, or a new part, `test/Faults/plant.py`, and with `twice` for the main loop of phones.
- Does it change what is on phones, on servers or in projects? [docs/versions.md](docs/versions.md) says what to raise, and `tools/forms.py -check` stops when you forgot.
- After a change of saving (`TwoPlaces`, `KeptFile`, `Loader`, the host of events) or of calls that wait (`Pause.cs`, `Stacks.cs`): the model in [proof](proof/README.md) first, then the code, `proof/run.py` and `proof/test/run.sh`.
- After a change of `Compiler.cs`, `Cells.cs`, `Interpreter.cs`, `Numerics.cs`, `Memory.cs` or `Validator.cs`: the proofs of [numbers.md](proof/numbers.md), 40 minutes.
- After a change of the main loop, `Store.Run` in `Interpreter.cs`, run `tools/twice.py`: phones have the loop that it makes. `tools/checks.py` stops when you forgot.
- The official tests decide what is right. A test that fails for a reason stands in `test/Spec/known.txt` with that reason.
- Each branch of Tiny, the core that a game gets at first, is taken by a test. `test/coverage.sh` names those that are not, in two minutes: write the test, take the code away when nobody can get there, or say in `test/Coverage/why.txt` why it stays.
- A fault of Unity, Android or iOS that we work around gets a line in `unity/Trial/known.txt` and a check in `Faults.cs`. A fault of ours that only a phone showed gets a test on Linux: [how](unity/MAC.md#the-faults-of-others). `unity/Trial/phones.py` runs all of it on a Mac with phones.
- A test goes only when `test/Faults/table.py` shows that others notice what it notices, and after a look at what it was written for.
- Each behaviour has a test that fails when it breaks: plant the fault and look, and add it to `test/Faults/faults.txt`, or to `faults-converter.txt` there for `plugins/components/join`.
- The official tests, engines and Unity's files are downloaded into `~/.cache`, never committed. Nothing that holds Unity's code may be published.

## Work

- Commits: `<type>(<area>): <what it does>`, the area always there, and a body that says why. [CONTRIBUTING.md](CONTRIBUTING.md#commits) has the types and areas. An agent names itself in a `Co-Authored-By:` line.
- Merge with a merge commit. Never squash, never rebase what is pushed, and never push to `main` by force: the single commits are the record.
- A number in a document says how it was measured. For size and speed only IL2CPP counts.
- Reports go to `docs/research/YYYY-MM-DD-<slug>.md`. Changed a decision? Change [docs/decisions.md](docs/decisions.md) first. Changed what users see? [CHANGELOG.md](CHANGELOG.md).
- A fault in software of others goes into [docs/faults-of-others.md](docs/faults-of-others.md): what it is, the smallest example, and the text of the report, sent or not. Only the maintainer sends one. A fault that endangers people who use that software stays out of this public repository: tell the maintainer.
- Code taken from others keeps its notice in the file and gets a line in `THIRD-PARTY-NOTICES.md`.
- No secrets, no names of people, no paths or names of your machine in files or messages.
- Do not publish: no release, no package, no tag. The maintainer does.
