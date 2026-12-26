# Rules for agents: csharp-wasm-core

Read [README.md](README.md), then [PLAN.md](PLAN.md): the steps, what is decided and what is open.

## Code

1. **Safe C# only.** No `unsafe`, no `Unsafe.*`, no reflection, no native code, nothing that makes code while the app runs.
2. **C# 9 and .NET Standard 2.1** in `src`. Tests and tools may use .NET 10; a test that also runs as an IL2CPP program keeps to C# 9.
3. **Every byte counts.** IL2CPP makes machine code of each generic type with a struct in it: no `List<T>` or `Dictionary<K,V>` of a struct, no LINQ, no array of a new struct without a reason. `bench/size.sh` before and after a change.
4. **A module ends in a `WasmTrap` and in nothing else**, whatever is in it, and within its limits. Each loop over something that a module chose costs fuel or is in proportion to the size of the file.
5. **Nothing static that changes.** Many stores live in one process.

## Tests

- `tools/format.sh` gives all C# one form; `test/check.sh` fails when it did not run. A script that looks for code in a `.cs` file does it with `tools/find_code.py`, never by lines and blanks.
- `test/check.sh` before each push, a minute. After a change of the core also `test/il2cpp.sh` and `test/mono.sh`: .NET hides faults that a phone or the editor shows. After a change below `unity` or of what `unity/Trial` carries, `unity/check.sh` and `unity/Trial/check.sh`. After a change of the tests, or a new part, `test/Faults/plant.py`.
- The official tests decide what is right. A test that fails for a reason stands in `test/Spec/known.txt` with that reason.
- Each behaviour has a test that fails when it breaks: plant the fault and look, and add it to `test/Faults/faults.txt`.
- The official tests, engines and Unity's files are downloaded into `~/.cache`, never committed. Nothing that holds Unity's code may be published.

## Work

- Commits: [the rules of the repository](../../AGENTS.md), with the scope `csharp-wasm-core`.
- A number in a document says how it was measured. For size and speed only IL2CPP counts.
- Reports go to `docs/research/YYYY-MM-DD-<slug>.md`.
- Do not publish: no release, no package, no tag.
