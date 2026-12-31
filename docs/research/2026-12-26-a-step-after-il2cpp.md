# Can a package change il2cpp's C++ before it is compiled?

Measured on 2026-12-26 on a Mac with Unity 2022.3.62f3, 6000.3.27f2 and 6000.6.7f1. [Probe.cs](scripts/after-il2cpp/Probe.cs) has numbers that il2cpp writes into C++, [Hooks.cs](scripts/after-il2cpp/Hooks.cs) changes them at one moment or another, and the compiled file says which change came in time. The Android apps of the clean and the cached way said it on a Moto too; for iOS the compiled program was read.

**Yes, on both, in all three editors. For iOS and for an exported Gradle project with Unity's public hooks. For an APK that Unity builds itself those come too late; there it works with an il2cpp folder of our own, through a variable that Unity does not document.**

The labels of [the report before](2026-12-26-combined-form-on-devices.md) went in that way, in a whole build by Unity. On the Moto the official tests give the same with them as without, line by line.

## Which way works where

The same in all three editors:

| | APK built by Unity | Exported Gradle project | iOS |
|---|---|---|---|
| `IPostGenerateGradleAndroidProject` | **too late** | works | |
| `PostProcessBuild` | too late | | works |
| Own folder in `UNITY_IL2CPP_PATH` | **works** | not tried | works |
| Change `Library/Bee`, build again | works, see below | not tried | not tried |

The two hooks and the own folder for an APK were tried with a clean build and with a second one after a change in C#, the own folder also with a second build without any change. Our change was in the program each time, and so was the new C#. For iOS the own folder was tried with one build in each editor.

**Why the Gradle hook is too late.** Unity compiles the C++ itself, before it writes the Gradle project. In 6000.3: C++ at 20:43:32, `libil2cpp.so` at 20:43:43, the hook at 20:43:44. The Gradle project then has the library in `src/main/jniLibs` and no `Il2CppOutputProject`. Only an export has that folder, and Gradle compiles it afterwards.

No public hook lies between the two moments. `IPreprocessBuildWithReport`, `IPostBuildPlayerScriptDLLs` and `IUnityLinkerProcessor` come before there is any C++, all others after the library.

## The own folder

Unity asks the variable `UNITY_IL2CPP_PATH` for il2cpp's folder. Set by a script with `[InitializeOnLoadMethod]`, it holds for every build of that editor, without a change in the editor's files. [mirror.sh](scripts/after-il2cpp/mirror.sh) makes such a folder, some 350 links to the editor's own files. Only the program `il2cpp` is ours: [tool.sh](scripts/after-il2cpp/tool.sh) calls the real one and then changes the C++.

What speaks against it:

- **Unity takes the folder for one of its own developers** and looks for the programs and libraries where they lie there: `il2cpp/bin/x/y/il2cpp`, `UnityLinker/bin/x/y/UnityLinker`, `Unity.Options` and five more. That differs from editor to editor: `repos/UnityOptions` in 6000.3, `external/UnityOptions` in 6000.6, and 2022.3 loads its libraries from beside `il2cpp`. One folder with all of it served all three. The next editor may want something else, and then every build of the game fails, not only ours.
- 2022.3 gives il2cpp a file with the arguments (`@file.rsp`), the others give them directly.
- On Windows the program has to be an `il2cpp.exe`, so a script is not enough. Not tried.
- A game that uses the variable already, for another tool, cannot have both.

**When our step fails,** the build fails, and what the step wrote stands in the Editor log. So it can stop a build, or say one line and leave the C++ as it is. The second is better for a game: slower, and right.

Without the variable the next build is Unity's own again, also with caches.

## Build twice

After a build the C++ lies in `Library/Bee/artifacts/Android/il2cppOutput/cpp`. Changed there and built again, only the C++ is compiled: 4 to 13 s more for this small project, and the change is in the APK. It needs no variable and no folder. As soon as the C# changes, il2cpp writes the file anew and the change is gone, without a word. So a package would have to do both builds each time, and Unity's *Build* button does one.

## Compiler flags

`PlayerSettings.SetAdditionalIl2CppArgs("--compiler-flags=...")` reaches the compile commands of an APK and the Xcode project (6000.3). That matters for Apple's clang, which with two more flags made the labels faster still (-34 in place of -30 % on the M2). Unity's clang for Android does not need them.

## The labels, built by Unity

The trial at 86a8a92a5, Unity 6000.3.27f2, on the Moto, once as it is and once with [labels.py](scripts/after-il2cpp/labels.py) as the step:

| | As it is | With labels |
|---|---:|---:|
| Official tests, in one go, in slices, with modules as C# | 4 wrong of 64,450 | the same 4 |
| WASI 0.1, `use` | right | right |
| Calls into C# and back until the app ends, on a thread | 1,512 | 1,512 |
| The 22 loads | | **-29 %** time, -50 % against today's core, one start |

The 4 are `f64.trunc` of a signalling NaN; that branch does not have the repair yet. `labels.py` checks that the `switch` has its 256 cases and stops otherwise. It knows this form of the main loop only.

## What I would do

- **iOS: `PostProcessBuild`.** Public, and it came in time in every build.
- **Android: the own folder, as a tick that a game sets itself,** off from the start, with the way back in the error text. The eight copies of the `switch` in C# need none of this and stay the default.
- **Exported Gradle projects: the public hook.**

Not tried: Windows and Linux, an AAB, WebGL, a build server that starts without the package's editor script, and the labels on an iPhone or iPad.
