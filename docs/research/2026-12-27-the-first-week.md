# The first week of a team

2026-12-27, on the core at `febbc9f8a`. A developer puts `WasmBehaviour`, `WasmFile`, `ScriptHost` and the event host of the sample into an ordinary game, and does ordinary things wrong or in another order. What happens, and does anybody tell them?

The tests are the part `week` of [test/AttackGuests2](../../test/AttackGuests2/README.md): 79 checks, on .NET 10 with stand-ins for Unity. 13 failed when I began. All pass now, with repairs of a few lines each, which are in the same commit. [Real editors, a Moto and an iPad](#in-real-editors-and-on-two-devices) then showed what the stand-ins cannot.

## What broke, the worst first

**1. On a computer in Swedish, Norwegian or Finnish no class with `[Guest]` compiles.** These languages write the minus of a number as `−`, and not as `-`; Estonian, Lithuanian, Croatian and Slovenian do too, and Hebrew, Persian and Arabic put a letter that nobody sees in front of it. That is what .NET has from the library ICU, on Linux, Mac and new Windows. The source generator wrote it that way into the C# that it makes:

```text
Guests.g.cs(9,274): error CS1056: Unexpected character '−'
```

The number is a sum over the names of a class, so it is negative for about every second one, and renaming a member can bring the error or take it away. Nobody saw it because all our tests ran with .NET's neutral culture. *Repaired* in `GuestGenerator.cs`, and the DLL in the Unity package is made anew.

**2. `Started +=` in `Start` is never heard.** Unity shows a new script with a `Start`, so that is where people write:

```csharp
void Start() { GetComponent<WasmBehaviour>().Started += b => b.Call("begin"); }
```

When the component stands above this script, its module has started already. The listener waited for ever, and the Console was empty. Below the component it failed, above it worked. *Repaired:* who comes late is called at once. `Imports.Add` in `Start` was well already: the error says "in Awake".

**3. The object of the game is off for a moment, and no event begins any more.** `UnityEvents` asks for `all.json` with a coroutine of `UnityGame`. A menu that switches this object off ends the coroutine without a word. `Look` then waited for an answer that could not come, until the app was closed. The same happened to one event while its module was on the way. *Repaired:* after two minutes `Look` asks again.

**4. Somebody deletes the saved files, presses Play, and still has the old player.** New projects of Unity 6.6 keep static fields from one Play to the next: [*Reload Scene only* is the default there](https://docs.unity3d.com/6000.6/Documentation/Manual/configurable-enter-play-mode.html). `UnityGame` keeps what it has read in a static field, so a reward that was given stayed given, though its file was gone. *Repaired:* it forgets them at each Play. The core and the component have nothing of this kind; [Play and Stop 100 times](2026-12-27-life-of-a-scene.md#what-held) left nothing there.

**5. One listener that throws takes the others with it.** A scene goes while two calls of `Begin` are open. The function of the first one touches a window that is gone, which is an exception in Unity. The second one never heard of its end, and `Load()` stopped in the middle, so no module ran afterwards. *Repaired:* the exception is in the Console, and the rest goes on.

**6. A script in Lua that an editor of Windows saved does not run.** Some put a mark (BOM) in front of a file: `unexpected symbol near '<\239>'`. JavaScript and Python took it. Line ends of Windows did no harm anywhere, and the line of a mistake was right. *Repaired* in `ScriptHost.Run` for all.

**7. Small ones.** All *repaired.*

- *Frame Function* written into the Inspector while the game plays did nothing. Now one yellow line says that it counts from the next `Load()`.
- After an hour asleep the editor said that a call "stands in the middle of its work for 5 seconds", after three frames.
- `DemoGame.Begin` while an event was open left the first one alive without frames.
- The message `no price: 2.5` had a comma on a Turkish phone. A script that compares it saw another text.

## What held

- **Languages.** I ran the tests of the sample's host, of JavaScript, Lua, Python and compiled plugins, of money and of the scene in Turkish, Swedish and Arabic, by hand. Nothing broke but texts of messages. Numbers of scripts have a point everywhere. No name of a file, function or header goes through a change of case that knows the Turkish i.
- **Names of files** with a blank, `ä`, `Işık İğne`, `+` and `#`: the module starts, and its saved start goes on.
- **A prefab with QuickJS 200 times:** each has its own gold. The first took 43 ms and 1.8 MB, each other one 12 ms and 1.8 MB (.NET). So 200 at once are 2.4 seconds and 350 MB: use one engine for all scripts of a kind. I tried to share the module between them. It saved 0.2 MB of each and no time, so I took it out again.
- **Numbers in the Inspector** that make no sense. *Million Steps*, *Million Steps Per Frame* and *Megabytes* of 0 give an error that names a field; for *Per Frame* it names *Million Steps*, which is the wrong one. *Milliseconds Per Frame* and *Lines Per Frame* of 0 work.
- **The component off and on** in the middle of a call of many frames: it goes on. The asset taken out while the module runs: it runs on. The same functions given again in each `OnEnable`: no harm.
- **A clock that goes back** an hour in the middle of a call.
- **`Load()` with the script of [first-script.md](../../unity/first-script.md):** an error, "these scripts have an engine; make a new object for another one". It is clear, but there is no way to do it on the same component other than new functions and a new listener.
- What earlier rounds had tried: a download while the object is off or gone, the app asleep in it, an app that is killed in a save.

## Two copies of the engine

Somebody installs the package and still has the C# files of an older try in `Assets`. As a C# project of .NET that gave 1,356 warnings `CS0436` and an error where both meet, "Cannot implicitly convert type `PocketWasm.Imports` to `PocketWasm.Imports`". Unity has rules of its own for two assemblies with one name, so this is on the list below.

## In real editors and on two devices

The same day, at 76bb2ee4e: Unity 6000.3.27f2, and 6000.6.7f1 for the second line, which was on the Mac. A Moto G Play 2024 with Android 14, and an iPad Pro 11" with an M5 and iPadOS 27.2.1. The programs are in [scripts/first-week](scripts/first-week).

| | Tried | What came |
|---|---|---|
| 1 | Six classes with `[Guest]` compiled in Swedish | **With the DLL from before 20 errors,** `Unexpected character '−'`, **and with the new one none.** The language was that of the process, `LC_ALL=sv_SE.UTF-8`. `-AppleLocale sv_SE` behind the arguments of the editor reaches neither it nor the compiler, so a Mac that is set to Swedish was not tried |
| 2 | Play, take the gift, Stop, delete the folder `events`, Play, in a new project of 6.6 | **Without `Forget` the gift stays taken and the files stay away; with it the player is new,** and no line of ours is in the Console. Such a project does keep static fields (`DisableDomainReload`) |
| 3 | A script and a JSON with a BOM as a *TextAsset* | Unity takes the mark out of `TextAsset.text`, in the editor and on both devices. **`JsonUtility` refuses a text with it:** "JSON parse error: Invalid value". So an `all.json` or a `NAME.json` on a server that a Windows editor had saved began no event. *Repaired* in `UnityGame.Read`, with a test |
| 4 | `two words.wasm`, `Käse.wasm`, `İş.wasm?x=1 2`, `a%20b.wasm` as an address | all arrive: `UnityWebRequest` escapes them, and leaves `%20` as it is. `#` ends the address. The same in the editor and on both devices |
| 5 | `Käse.wasm` with `ä` as one letter and as two, as *Place* | The Mac and the iPad find either by either. **Android finds only the same one,** and says "Could not find file" with a name that looks right. A file that was copied from a Mac to the iPad is found |
| 6 | A copy of `src/PocketWasm` in `Assets` | With its `.asmdef`: `Assembly with name 'PocketWasm' already exists`, with both paths, and nothing compiles. Without it: 2,085 warnings `CS0436`, and an error only where both meet, "Cannot implicitly convert type `PocketWasm.Instance`". [first-plugin.md](../../unity/first-plugin.md#when-something-is-wrong) has both now |
| 7 | Another package with an importer for `.wasm` | **Unity refuses both:** "Multiple scripted importers are targeting the extension 'wasm' and have all been rejected". Each `.wasm` is a file without a type then, and no field takes it. It is in first-plugin.md too |
| 8 | Two minutes away, then the first frame | `realtimeSinceStartup`, `Stopwatch` and `unscaledDeltaTime` count all of it, 120 of 120 s and 122.5 of 122.5; `deltaTime` is 0.02. On the Moto with the screen off and with another app in front, on the iPad with another app in front. **No device was in deep sleep:** the Moto was on its charger, and the iPad's screen was on |

**Open:** line 8 with a phone that is not on a charger, whose processor may stop; there the clock of a server rests on `realtimeSinceStartup`. A Mac that is set to Swedish. For line 5, `Place` could look for the other way to write the name on Android. For line 7, the package could keep its files with an ending of their own when another importer is there.

## All tests after the repairs

All of `test/AttackGuests2`: 1,441 tests, 21 known faults from before, and one wrong, "1,000 scripts in two seconds" in Python: 2.7 s beside two other test runs. Alone on the machine it passes. `test/check.sh core guests` had the same line wrong for the same reason, and everything else right. `unity/check.sh` passes.

## Not tried

- IL2CPP and Mono for the new part. The repairs in C# are compiled with Unity's own compiler (`unity/check.sh`, 2022.3 is not among what I had: 6000.0).
- `unity/Trial/check.sh`: a program for its HTTP part could not be built here. I changed two types in its stand-in for the new attribute, and compiled that file alone.
- The repair of the generator has no planted fault in `test/Faults`, for that run does not change the language. The BOM has one.
