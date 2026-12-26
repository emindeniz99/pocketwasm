# Attacks on the file system of plugins

[plugins/files](../../plugins/files/README.md) with the class `Services`, attacked by somebody who did not write it. [The report](../../docs/research/2026-12-26-files-attack.md) says what broke and what held.

`./run.sh` runs all, `./run.sh NAME` the tests with this in their name, and then it also says what each known fault does. [known.txt](known.txt) has the faults that stand. Repair one and its test says so: take the line out then.

| File | |
|---|---|
| `Flash.cs` | A device in memory under `files.wasm` as it is, without `Services`. It knows what is flushed, also over the end of the app, so an app can be killed, start again, and lose the battery then |
| `Model.cs` | Random programs beside a dictionary. After each call, and after each end, what is there has to be a state that the page of the plugin promises. `FUZZ="khat 1 5000" ./run.sh` runs more of them |
| `Tests.cs` | A short program for each fault, and what held |
