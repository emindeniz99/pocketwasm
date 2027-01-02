# WASI as a plugin

Programs of Rust, C, Go and others ask for an interface that is called WASI (preview 1): arguments, time, random numbers, files. This module of 4 KB (2 KB zipped) gives it to them, so a game can download it with the first program that needs it.
What it cannot do itself it asks from the class `Services` in the game, whose files are the work of a second module, [plugins/files](../files/README.md).

**In Unity the app needs the tick *Files for programs*** when a program opens files. *Full* and *Tiny* have it. No download brings it later. [A whole script for Unity](../../unity/settings.md#files-of-a-program).

```csharp
var services = new Services { Files = new Module(filesFile), Arguments = new[] { "scores", "Ada", "120" }, Folder = folder, MaxBytes = 1 << 20, Write = (stream, bytes) => Show(bytes) };
Instance program = services.Start(new Module(scoresFile), new Module(wasiFile));
int code = Services.Run(program);
services.Close();
```

`./build.sh wasi.wasm` makes the module with clang and lld. Your own program in Rust is made with `rustc -O --target wasm32-wasip1 scores.rs`, after `rustup target add wasm32-wasip1`. The folder has to be there before the program starts, and `services.Start(.., limits: new Limits { .. })` limits it as any other. [samples/files](../../samples/files) runs a Rust program that keeps high scores in a file.

## What a program can reach

- **One folder**, which it sees as `/`. Without `Folder` it has no files, and gets `No such file or directory` also when it wants to make one. Give each program its own: two programs with one folder can read each other's files.
- **No name of the program reaches the system.** On the disk are three files with everything in them. So `..`, an absolute path, a link or a Windows name such as `NUL` cannot lead out, and `Save.txt` and `save.txt` are two files on each system.
- The game reads and writes the files of the program by name: `services.ReadFile("scores.txt")`, `services.WriteFile("levels/1.txt", bytes)`, `services.FileNames()`.
- **What a program wrote is on the disk when it closes the file,** calls `fd_sync` or ends, and after `services.Flush()`. Call that from `OnApplicationPause`: the system may end a game in the background. A program that writes a log line by line loses the lines since then.
- **A file takes the place of another in one step**, so a program that writes a new file, closes it and renames it never leaves half a file, whenever the game ends. `fd_sync` returns when the system says that the file is on the disk. On iOS that means less: `fsync` there does not wait for the memory chips, and C# cannot ask for more. When the app or the system ends, everything is there; when the power goes in that moment, the last changes may be missing.
- **A change that fails did not happen.** When the device has no room, the program gets an error and `WriteFile` an exception, and the old file and its name are still there. On a full disk a program can still delete files.
- `MaxBytes` limits what all files in the folder take together, and `MaxOpen` how many are open. A file counts as a multiple of 4,096 bytes, and each file or folder 2,048 more for its name: 1,000 files of one byte count 6 MB. A file that the program removed counts until it is closed.
- Each call for a file takes 5,000 steps of `Limits.Fuel` and what the file system runs, and 200,000 for each time that something has to be on the disk, so a program cannot keep the disk busy for long. With the usual ten billion steps it can do that 50,000 times. When the steps end in the middle of a change, what the program had written and not closed is gone, as if the app had ended.
- Each new, renamed, removed or closed file writes the whole index. That is meant for tens or hundreds of files. Close the services of one program before another one uses the folder.
- There is no network, and there are no other programs to start.

A program that sleeps waits by itself when it runs with `program.Begin("_start")`, and the game goes on. With `Services.Run` or `Call` a sleep ends at once. `Sleep` of the services puts your own way in its place.

A saved state does not hold open files. Save between two runs, or when the program has closed its files.

## Where it differs from WASI preview 1

- A place outside of the memory ends the program with a trap; WASI has the error 21 for it.
- `fd_allocate` and `fd_filestat_set_size` for a file that is not open for writing give 28 (not valid), and `fd_write` gives 8.
- The times of the root folder are kept until the services close. All others stay.
- A time from 2^63 nanoseconds on, the year 2262, is not valid (28).
- There are no links: `path_link` and `path_symlink` give 58 (not supported).

## Tests

`test/Wasi/run.sh` runs the 72 [official tests](https://github.com/WebAssembly/wasi-testsuite) of preview 1 at commit `de056c60`. 65 pass. The other 7 make links; [known.txt](../../test/Wasi/known.txt) names them.

## The class `Wasi` or this plugin?

| ARM64, `-Os`, zipped, what a game saves without it ([sizes](../../docs/sizes.md)) | Stripping Minimal and High |
|---|---:|
| `Wasi`: arguments, time, random numbers, streams | 3 to 6 KB |
| `Services` without files: the same, for this plugin | 27 to 32 KB |
| Files for programs, a tick of their own | 11 to 12 KB |

A program that needs no files runs with `Wasi` and without the plugin. Take the other one out with `WASM_NO_WASI` or `WASM_NO_SERVICES`. A game with the stripping level High already has nothing of what it does not use.

`files.wasm` has 10 KB zipped more, in the game or as a download.

Another interface can stand on `Services` in the same way. Its functions and what they take are described in [files.c](../files/files.c).
