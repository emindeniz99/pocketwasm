# The faster main loop in real builds

2026-12-27, the two ticks "Faster main loop" at “feat(csharp-wasm-core/unity): put a jump behind each operation” (2026-12-26, not in this repository), in Unity 2022.3.62f3, 6000.3.27f2 and 6000.6.7f1 on a Mac, Xcode 27.2, and on a Moto G Play 2024.

**No build fails because of the ticks, and without them each library is Unity's own again, to the last byte. On the Moto the loop takes 25 % of the time away, and all tests are right. On iOS the tick does almost nothing as it is: Apple's compiler puts the jumps together again. One option of clang brings them back, and it must not be given blindly, for older compilers and 2022.3 refuse it.**

## Android

| | 2022.3 | 6000.3 | 6000.6 |
|---|---|---|---|
| APK: clean, again without a change, with the tick, without | right | right | right |
| AAB; ARM64 and ARMv7 at once; C++ configuration Master | right | right | right |
| Exported project: with, without, with again; then Gradle | right | right | right |
| Only the first tick, and an APK | as il2cpp wrote it | the same | the same |
| Script build with Mono | nothing changes | the same | the same |
| The path has a space | right | right | |
| Build And Run on the Moto, with and without | right | right | right |
| Batch mode with `-quit` | right | right | right |
| Indirect jumps in the library, without and with | 2,631, 2,791 | 2,473, 2,633 | 2,589, 2,749 |

"Right" means: the C++ is changed or not, as the ticks say; the library has the same SHA-256 as each other build with these ticks, so also after the cache, a failed build and another architecture; and afterwards `DOTNET_STARTUP_HOOKS`, the argument of il2cpp and `ProjectSettings.asset` are as before.

### Builds that do not end

| | What is left | The next build without the tick |
|---|---|---|
| il2cpp is ended | nothing | Unity's own |
| a hook of the game throws after the package's | nothing | Unity's own |
| the game's code does not compile for a player | nothing | Unity's own |
| the same, and the editor loads its code again | nothing | Unity's own |
| **the editor itself is ended while il2cpp runs** | the argument `--assembly-method=PocketWasm_...` in `ProjectSettings.asset`, on the disk | Unity's own, and the argument goes |

The last one is harmless, but it can get into a commit. It stays until a build, or until the editor is open for more than one start with `-quit`.

A project in a folder with "ö" does not build for Android at all. Unity says "Invalid project path", with and without the ticks.

### What the Console says

One line for each build, and it was right each time:

- `WebAssembly: the faster main loop is in this build.`
- `... as il2cpp wrote it. It is right, only slower. The reason: ...` with script debugging (`SEQ_POINT`), and when something else uses the variable.
- After a build that ended early, the line that names the tick. **It is missing when the build begins at once after Unity has loaded the code again,** as a script can do and a person hardly: `Loaded` has put `Clear` into `delayCall`, that runs first, and then `Failed` finds nothing. All is cleaned up, only the line is not there. `EditorApplication.delayCall -= Clear` in `OnPreprocessBuild` should do. It was missing after the builds whose code did not compile too, and those began in the same way, so I cannot say what it does there.

**A development build has the loop in 6000.6 and not in 2022.3 and 6000.3.** Those compile C# with `/optimize-` for it, and the Console says "line 582 of Store.Run is not as expected: 1 ways back to the switch". Somebody who measures in a development build needs other words: "a development build, whose C# is not optimized".

With only the first tick an APK says nothing. A line "for APKs there is a second tick" would help there.

In 6000.6 the package gives a warning, UAC0009: `DEVELOPMENT_BUILD` in `WasmBehaviour.cs` is deprecated.

### On the Moto

The whole trial with both ticks: **23 of 23 parts right,** with the official tests in three ways, `use` and Stacks (91,184 tasks, 1.8 million pauses, 0 wrong). How deep calls may go is the same as before.

| 22 loads, three rounds by turns, ms | without | with | |
|---|---:|---:|---:|
| loop of 1,000,000 | 45.6 | 37.7 | -17 % |
| C matrix | 42.6 | 28.5 | -33 % |
| C particles | 23.7 | 15.5 | -35 % |
| QuickJS starts | 45.3 | 40.3 | -11 % |
| JS fib(20) | 169.7 | 113.9 | -33 % |
| JS 20,000 objects | 1,040 | 788 | -24 % |
| JS events | 53.6 | 43.4 | -19 % |
| **all 22, geometric mean** | | | **-25 %** |

## iOS

Unity's build is right in all three versions, also into a project that is there already, with the tick, without, and with it again, and Xcode compiles each. But:

| Indirect jumps in `Store.Run` | without the tick | with it | with it and `-mllvm -tail-dup-pred-size=5000` |
|---|---:|---:|---:|
| 2022.3 | | 22 | 161 |
| 6000.3 | 1 | 22 | 161 |
| 6000.6 | | 27 | 161 |

clang makes one jump of all `goto *` in a function and copies it only at the end. Newer ones stop that when more than 16 blocks lead there and more than 16 leave. Android's clang 18 and older have no such limit.

What it is worth, with the same compiler on an M2, 22 loads, no other work on the machine:

| Against the loop without the tick | large cores, time | cycles | small cores, time | cycles |
|---|---:|---:|---:|---:|
| the tick | -7 % | -7 % | -21 % | -9 % |
| **the tick and the option** | **-19 %** | **-19 %** | **-28 %** | **-17 %** |

### How the option can get there

Two ways that look simple break builds:

- **2022.3 compiles with `-fembed-bitcode`, and then clang refuses `-mllvm`.** `-fembed-bitcode=off` before it helps. Apple takes no bitcode any more.
- **A clang without the option ends with "Unknown command line argument".** Unity's NDKs do so, clang 9 to 18. I have no older Xcode here, so say the same of it until somebody has tried.

So the script in the Xcode project has to ask its own compiler. [ask.py](scripts/faster-loop/ask.py) changes this one line of it, after `--configuration="$IL2CPP_CONFIG"`:

```sh
--compiler-flags="$(xcrun clang -mllvm -tail-dup-pred-size=5000 -x c -c /dev/null -o /dev/null 2>/dev/null && echo -fembed-bitcode=off -mllvm -tail-dup-pred-size=5000)"
```

| | 2022.3 | 6000.3 |
|---|---:|---:|
| clang knows the option | 161 jumps | 161 jumps |
| it does not (tried with a name that no clang knows) | builds, 22 jumps | builds, 22 jumps |

- A game's own `--compiler-flags` stays beside it: il2cpp takes both.
- `PlayerSettings.SetAdditionalIl2CppArgs` brings such a flag into the Xcode project too, in all three versions. But it stands in the settings for all platforms, and Android's clang refuses the option.
- `asm goto` in place of the option is no way: nine times the code, and wrong results.

**Recommendation:** ship the ticks. For iOS let the package change that line in the same hook that changes the C++, and count nothing on iOS before that. If the line is not there to the letter, say so in the Console and leave it.

## Not tried

An iPad: it is locked, and three signed apps wait, without the tick, with it, and with the option ([steps.txt](scripts/evening/steps.txt)). Windows. Build profiles of Unity 6 with settings of their own.

[Builds.cs](scripts/faster-loop/Builds.cs) with [the lists](scripts/faster-loop/lists.txt) runs all of it in one editor, as somebody does who sits there: the ticks by the page's own `Apply`, a build, a pause, and then what the Console, the variable, the settings and the C++ say.
