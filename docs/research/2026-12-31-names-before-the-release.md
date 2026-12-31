# The names before the first release

2026-12-31. Behind a release each other name breaks the C# of somebody. So all 385 public names were read once more, with the question: who sees this for the first time, do they understand something wrong? 31 changed. **The pages of before this day say the old names, and the table is the way from one to the other.**

| Class | Before | Now | Why |
|---|---|---|---|
| `ScriptHost` | `First` | `Start`, and `StartFor` with milliseconds | `First` is the first element of a list in .NET, and the one with a time is called in each frame |
| | `Use` | `StartRestored` | nobody could tell it from `First` |
| | `Remember` | `Checkpoint` | the engine goes back there when a script was stopped |
| | `Give` | `Add` | `Imports` says `Add` |
| | `MostQuestions` | `MaxQuestions` | |
| `Call` | `Wait` | `Later` | `Task.Wait` stands still, and this does the opposite. `HostCall.Later` was there already |
| | `Result(i, value)` | `SetResult` | `Execution.Result` reads |
| `Instance` | `Continue` | `FromState` | sounded like a paused call that goes on |
| | `Prepare` | `WarmUp` | `SavedStart.Prepare` was something else. Unity warms up shaders |
| `SavedStart` | `Prepare`, `Continue`, `Keep` | `Preload`, `Restore`, `Save` | `Instance` has `Save` and `Restore` |
| `SavedStart`, `WasmSavedStart` | `WasSaved` | `WasRestored` | was false at the very start that saved |
| | `NotSaved` | `SaveError` | is an exception and no yes or no |
| | `Again` | `Restored` | |
| `Store` | `Take` | `Charge` | takes nothing out. It counts, as `Spend` does for steps |
| | `MostSteps` | `MaxSteps` | |
| `Imports` | `Gives` | `CanImport` | is true also when a function traps because [nobody gives it](2026-12-29-nine-points-of-an-audit.md) |
| `Browser` | `Use`, `Most` | `TryUse`, `MaxInstances` | says no with a reason, as `TryParse` does |
| `GuestHost` | `MostBytes`, `MostObjects` | `MaxBytes`, `MaxObjects` | .NET says `Max` |
| `Services` | `MostBytes`, `MostOpen` | `MaxBytes`, `MaxOpen` | |
| `HttpRequest`, `HttpAnswer` | the types | `WasiRequest`, `WasiResponse` | ASP.NET has an `HttpRequest`, and a program with both did not compile |
| | `MostBytes` | `MaxBytes` | |
| `WasmBehaviour` | `StartMilliseconds` | `StartMillisecondsPerFrame` | read like a time to wait |
| | `Megabytes`, `MostMegabytes` | `MemoryMegabytes`, `MaxDownloadMegabytes` | two sizes, and neither said of what |
| | `Starts` | `StartStep` | one letter from the event `Started` |

The files that a game copies follow: `RealFolder`, `WasiValues` and `ComponentConverter` say `Max`, and the scripts of `tools/scripts` have `WarmUp`.

**Looked at and left:** `Loader.Read`, `Find` and `Keep`, for `Keep` writes nothing when a newer file is there; `Store.Hold`, `Reference` and `Object`; `Imports.AddUnknown` and `Each`; `Module`, `Store` and `Memory`, which are the words of WebAssembly.

**How:** a program with the C# compiler asked for each word which class it belongs to, in seven builds with other ticks, and changed 740 places. What stands in pages, scripts and planted faults came by its words, and by hand where it is also ordinary English.
