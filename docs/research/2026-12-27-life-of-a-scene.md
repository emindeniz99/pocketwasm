# The life of a scene in Unity

2026-12-27, on the core at `ebda2b57`. Scenes that load again and again, objects that go in the middle of a call, copies, an app that sleeps, an app that is killed, Play and Stop, and a compile while the game plays.

The tests are the part `scene` of [test/AttackGuests2](../../test/AttackGuests2/README.md): 45 checks, 13 fail, with 5 causes. They ran on .NET 10 with a stand-in for Unity that I wrote from its manual. **Real editors say the same**: [what came out](#in-real-editors-and-on-a-phone). I changed nothing in `src`, `plugins` or `unity`.

## What broke, the worst first

**1. A window that closes in the middle of a call stops its plugin for good.** `unity/README.md` and `docs/use.md` show this coroutine, and `docs/guests.md` shows one like it:

```csharp
Execution call = b.Instance.Begin("solve", 42);
while (!call.RunFor(2)) yield return null;
```

Unity ends a coroutine when its object is switched off or destroyed, and does not go on with it when the object is on again. The call then stands in the middle and nobody runs it. From there on:

- the *Frame Function* is not called any more. `Error` is null and the Console is empty;
- `b.Call` throws "a paused call stands in the middle of its work";
- only a new instance or a `Stop` helps, and the game no longer has the `Execution`.

A window that keeps its call and does `call?.Stop()` in `OnDisable` is well: the frames and `b.Call` went on (test `a window that stops its call in OnDisable`). `Stop` leaves the memory of the module in the middle of its work, as `use.md` says, so for real plugins a new instance is safer.

*Repair:* change the three pages first. Better: a call that the component itself runs, such as `b.Begin("solve", 42)` with a function for the result, so that no other object can cut it off. A line in the Console when a paused call has kept the *Frame Function* waiting for some seconds would show the rest.

**2. A copy without its `First` spoils the saved start of all others.** Unity copies the fields it saves, and a delegate is none. So a prefab or template with `WasmSavedStart` gives copies whose `First` is null:

```csharp
saved.First = i => i.Call("library");        // on the template
GameObject copy = Instantiate(template);     // copy: First is null
```

The copy starts, loads no library, and writes that state under the same file name. The next object, which has its `First`, goes on from it and has no library either. So do all later starts on this device, until the file goes or *Version* is raised. No line says so. The tooltip asks for two names when two components do something else at the first start; here nobody knows that they do.

*Repair:* put into the file whether there was a `First`, and do not take a file where that differs. That costs one bit of the version.

**3. A download is asked for once.** When the first request fails, the component is dead until its scene is loaded again: 3,000 frames later, with a network, it had asked one time. Switching it off and on changes nothing, and there is no function to load again. A game can only destroy the component and make a new one, with its imports.

The same happens after an hour in the background, because Unity counts the time asleep as part of *Timeout Seconds* (60): [seen on an Android phone](#in-real-editors-and-on-a-phone).

*Repair:* a public `Load()` that starts from the front, also after an error.

**4. A download outlives its object.** The component has no `OnDestroy`, and only its `Update` looks at *Most Megabytes*.

| What the player does | What came |
|---|---|
| leaves the scene in the middle of a download | the download goes on, and its result is thrown away |
| goes back and forth 20 times on a slow net | 12 downloads of the same file at a time |
| leaves the scene, and the server sends without end | 201 MB in 200 frames at 1 MB each; the limit is 16 |
| the object is only switched off, the same server | the same 201 MB |

*Repair:* `void OnDestroy() { download?.Abort(); }`. I tried this in a copy: the first three pass. The object that is switched off needs its limit in a place that does not wait for `Update`, such as a `DownloadHandlerScript`.

**5. Code that is compiled while the game plays ends each plugin without a word.** Unity then makes all C# objects anew and puts back only what it saves. `Instance`, `Imports` and the *Frame Function* are gone, and `Start` does not come again. `b.Call` says "is not loaded yet: use Started", and `Started` never comes. This is only in the editor, and only with "Recompile And Continue Playing".

*Repair:* one line in the Console, "the code was compiled while the game played: press Play again".

## No fault, but good to know

- **`Started` can come while the object is off,** when a download ends then. A `StartCoroutine` in a listener is an error of Unity in that case.
- **A destroyed component that the game still holds keeps 1,132 KB** (.NET), most of it the registers. A static event of the game with a listener that uses `b` is enough. Letting go in `OnDestroy` would not do: a script behind the component on the same object may call the plugin in its own `OnDestroy`, and today that works.
- **A listener of `Started` that throws** keeps the listeners behind it from hearing of the start, as with every event of C#. The plugin itself runs on.
- **The component does nothing on `Application.lowMemory`,** and has no way to let its instance go but to be destroyed.

## What held

- **A scene that is loaded 200 times,** half of them left in the middle of a long call of the *Frame Function*: each ran, and none of the 400 instances and modules was still there. The test allows ten, for Mono and IL2CPP.
- Two scenes at once with the same plugin count for themselves, and one goes on when the other is unloaded.
- The component switched off and on in the middle of a long *Frame Function*, and switched off before its first frame.
- A function of the game that destroys the object of the plugin that calls it, with `Destroy` and with `DestroyImmediate`.
- `b.Call` from `OnDestroy`, in front of the component and behind it, also when a long *Frame Function* stands in the middle.
- An answer that comes for a plugin whose object is gone, and an answer after an hour.
- **An hour in the background:** the plugin gets a third of a second and not 3,600, because Unity caps `Time.deltaTime`. With `timeScale` 0 the *Frame Function* comes with 0 seconds.
- An exception of the game in the *Frame Function* is in the Console with its text, and `b.Call` works after it.
- **25 apps that were killed** at a random moment of `Loader.Keep` or a saved start: each found a whole module, never an older one than was said to be kept, and at most three files. `kill` does not empty the cache of the disk as a dead battery does.
- **Play and Stop 100 times without a new domain:** all that the static fields of the core reach, about 50 objects, is the same after the first time and after the last. For the editor's part I only read the code: the settings page keeps ticks that nobody applied, and forgets them when it is made again.
- A file that is imported again while its module runs: the old one runs on, a new component takes the new one.
- A copy whose own object gives the functions in `Awake` works, and one without functions says what to do.

## Where unity/Check is kinder than Unity

| | `unity/Check/UnityStub.cs` | Unity, and `Strict.cs` of these tests |
|---|---|---|
| `Destroy` | at once | at the end of the frame; `DestroyImmediate` at once |
| a coroutine | never ends by itself | ends with its object, for good; `enabled = false` does not end it |
| `SetActive`, `enabled` | not there | `OnEnable`, `OnDisable`, and `Awake` and `Start` wait |
| `OnDestroy` | always comes | only when `Awake` came |
| a copy | not there | only the fields that Unity saves |
| scenes | not there | unloading ends all objects in them |
| an exception in a message | ends the test | is a red line, and the game goes on |
| `Time.deltaTime` | always 0.25 | the time that passed, up to `maximumDeltaTime` |
| a download | ends within frames | slow, endless, without a network, or asleep |
| a compile while the game plays | not there | see fault 5 |

## For the Mac session

`SceneLife.cs` uses only what a real editor has. It compiles against the assemblies of Unity 6000.0.85f1 without a warning; 2022.3 was not tried.

1. **The tests.** Put `SceneLife.cs` and `LifeModule.cs` from `test/AttackGuests2/scene` into a project with the package, add *SceneLife* to an empty object and press Play. It says `LIFE 26 tests, N wrong`. On the stand-in six are wrong: five of the coroutine and the one of the saved start. **Any other result means that `Strict.cs` is wrong there**, so please write it down.
2. **The same as a build with IL2CPP,** on one phone. `a scene 200 times: nothing stays` allows ten that a number on the stack looks like; more would be news.
3. **Play and Stop** some 20 times with *Enter Play Mode Settings: Do not reload Domain*, each time in the middle of the tests. No red line may come after Stop. *Window > Analysis > Memory Profiler* may show no `PocketWasm.Instance` in Edit Mode.
4. **A compile while it plays.** *Preferences > General > Script Changes While Playing: Recompile And Continue Playing*, an object with a *Frame Function*, then save any script. Does the Console say something?
5. **Asleep in a download.** A phone, a component with an address that sends slowly, *Timeout Seconds* 60. Put the app into the background for two minutes and come back. Which error does Unity give, and does it count the time asleep? Do it on iOS and Android.
6. **A scene that is left in a download.** With the same address: does the server see the connection end, or does the file go on?

## In real editors and on a phone

2026-12-27, the core at 6227455b8, by [the scripts](scripts/scene-in-unity/LifeEditor.cs) that do the six steps in batch mode: Unity 2022.3.62f3, 6000.0.85f1 and 6000.3.27f2 on a Mac, and a build of 6000.3 with IL2CPP, Release, on a Moto G Play 2024 with Android 14.

**`Strict.cs` is right: 26 tests, the same 6 wrong, in all three editors.**

| Step | What came |
|---|---|
| 1. The tests | 26 tests, 6 wrong: five of the coroutine, one of the saved start |
| 2. As a build, on the phone | 7 wrong, the six and one more, which is the test's (below). `a scene 200 times: nothing stays` is right with IL2CPP |
| 3. Play and Stop 20 times without a new domain, each at another moment | no red or yellow line after Stop, and 0 of some 4,000 instances alive |
| 4. A compile while it plays | the Console says nothing of the package. The object is there, its `Instance` is gone, the *Frame Function* stands |
| 5. Asleep in a download | **the time asleep counts** |
| 6. A scene that is left in a download | the download goes on, in the editors and on the phone |

**Asleep.** *Timeout Seconds* 60, a server that sends 2 KB in a second, the app in the background from the 16th second for two minutes. The component then has the error "Request timeout". The server saw its connection end after 62 seconds, so Unity did not wait for the app to wake: its network goes on while the game stands still. A bare `UnityWebRequest` without a timeout got 265 KB until the app came back, and went on.

- So `timeout` is the whole time of a request, not the time without an answer: **a module that takes longer than 60 seconds on a slow net fails too, also with the app in front.**
- A repair of the timeout alone does not need the time asleep. `Load()`, as proposed above, helps in both cases.

**A scene that is left.** It went after 5 seconds, and the server sent on until the timeout: 120 KB in the editors and 123 on the phone, not 10.

Where Unity differs from what this page says:

- **After a compile `Error` is an empty text and not null,** for Unity keeps the private field of a string and makes "" of null. `b.Call` then throws an `InvalidOperationException` without any text, and not "is not loaded yet". A game that asks `b.Error != null` hears of an error that has no words.
- **The seventh on the phone,** `a copy without the functions says what to do`: the advice "in Awake: the module starts in Start" is only in the editor and in development builds, on purpose. The test has to leave it out in other builds.

Not done: iOS, whose iPad was locked, so whether an iPhone counts the time asleep is open. The Memory Profiler: weak references to each instance that was seen say the same. The phone was put to sleep with its Home button, not with the screen off.

## Not tried

- `Application.quitting`, a real scene file with prefabs in it, additive loading with `allowSceneActivation`, Addressables.
- WebGL, where a tab in the background gets no frames.
- The importer in a real editor. `unity/check.sh` plays it on its stand-in.
