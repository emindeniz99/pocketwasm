# Windows from a server in a real Unity

2026-12-31, main at 09a8389c. The list is [MAC.md](../../unity/MAC.md#windows-from-a-server). Unity 6000.6.7f1, and for the last part 6000.3.27f2 and 2022.3.62f3. A Moto G Play 2024 with Android 14, an iPad Pro 11" with an M5, Chrome 159 on a Mac.

**A stripped app shows a window that was made after it:** on Android, on iOS and in WebGL, at *High* too. Two faults were found that nobody could have repaired after a release:

1. **A text of TextMeshPro stays empty in an app without the *TMP Essential Resources*,** on Android and iOS.
2. **A device keeps a file of the wrong version for good.** The right one under the same name never comes. Repaired with this report.

![Android without the TMP Essential Resources, Android with them, the iPad with them](2026-12-31-windows-in-a-real-unity/late-1.jpg)

All apps were built before the windows, their font, their pictures and their script existed. In each app was [a probe](2026-12-31-windows-in-a-real-unity/Probe.cs.txt) that writes the log, the tree of objects and the time of each frame. It names nothing of Unity UI, animation or particles, so it keeps none of them. [A script of the editor](2026-12-31-windows-in-a-real-unity/Late.cs.txt) made the windows in place of a designer.

## What came, in the six apps and after them

| | WebGL, *Minimal* and *High* | Android, *Minimal* and *High* | iOS, *High* |
|---|---|---|---|
| `late-1`: list, switch, slider, field, mask, pictures, clip | there, nothing pink | there, nothing pink | there, nothing pink |
| its text in TextMeshPro, without the *TMP Essential Resources* | there, by luck | **empty** | **empty** |
| the same with them | not tried | there | there |
| touched for real, *High* | mouse and keys: all answer | finger and the phone's keyboard: all answer | nobody was there |
| `late-2`, with particles and a new script | no crash, both are missing | the same | the same |
| `late-3`, which is not there | the 404 with the address | the same | the same |
| a start without the server | says that nothing came | `late-1` comes from the device | the same |
| the scene is left in a slow download | no error | no error | no error |
| gone after 0, 1, 2 … 59 frames, twice | no error, in the editor | no crash, nothing left | no crash, nothing left |

- **What the log says of `late-2`:** `Could not produce class with ID 198. This could be caused by a class being stripped from the build even though it is needed`, the same for 199, and `The referenced script (LateScript) on this Behaviour is missing!`
- **Gone in the frames after a download:** Unity warned 3 to 6 times in 120 that `AssetBundle.Unload was called while the asset bundle had an async load operation in progress`. It waits, and that is all.
- In place of flight mode the connection to the server was cut. The back key of the Moto closes the upper window.
- The editor, step 2, does all that the list wants. Escape was a call of `Windows.Back()`, for no keyboard was there.

## TextMeshPro

The log of the phone:

```
NullReferenceException: Object reference not set to an instance of an object.
  at TMPro.TMP_Settings.get_fallbackFontAssets ()
  at TMPro.TMP_Text.GetEllipsisSpecialCharacter (TMPro.TMP_FontAsset fontAsset)
  at TMPro.TextMeshProUGUI.LoadFontAsset ()
  at TMPro.TextMeshProUGUI.Awake ()
```

`TMP Settings` is a file in `Resources` that Unity imports with the first text of TextMeshPro. An app without such a text does not have it, and no window can bring it. **With the import in the project before the build the text is there.** It costs 563 KB of APK. A release for WebGL does not check for null, so the browser shows the text and hides the fault.

## The first window

The Moto, release, *High*, 90 frames a second. The frame in which a window opens, in ms ([the script](2026-12-31-windows-in-a-real-unity/first-window.js)):

| | First time | Second time |
|---|---:|---:|
| `offer`, five cold starts | 62 to 64 | 9 to 10 |
| `shop` as the first window, two | 64 and 65 | 10 |
| `shop` after `offer`, two | 10 | 10 |
| `late-1` as the first window, two | 158 and 172 | 15 to 18 |
| `late-1` after `offer` and `shop`, two | 170 and 206 | 15 to 17 |

**Opening a window once behind the loading screen makes it fast, and it has to be that window.** The iPad, at 80 frames: `offer` 18 to 51 ms the first time, `late-1` 25, and 12 after that.

What the Profiler says of the first `offer`, 71 ms in a development build: 20 for reading the font from its file, 20 for making the shader, 16 for `Update` of the sample with 6 for `Instantiate`, and some 10 for texts and layout. Of the 180 ms of `late-1` 59 go into letters of new sizes for the font, 45 into `TextMeshProUGUI.Awake`, 20 into the shader. The start of the sample has two slow frames of its own, 67 and 57 ms.

## `link.xml`

At *High*, with a window that has each component of the file, and `Dropdown`, `TMP_Dropdown` and `PositionAsUV1`:

| | With `link.xml` | Without it | What it costs in the APK |
|---|---|---|---:|
| 6000.6 | all but `TMP_Dropdown` | `TextMeshProUGUI` is missing too | 174 KB |
| 6000.3 | the same | the same | 187 KB |
| 2022.3 with TextMeshPro | the same | the same | 145 KB |
| 2022.3 without the package | no TextMeshPro at all | the same | 114 KB |

**All of Unity UI stays in these three versions without the file,** also what no scene and no code of the app uses. Why was not found. In 6000.6 the parts were touched for real without the file, and they work. What the file is needed for is `TextMeshProUGUI`.

## Files of another version

| App | Files of 6000.6 | of 6000.3 | of 2022.3 |
|---|---|---|---|
| 6000.6 | all there | all there | the text of TextMeshPro is empty, the rest is there |
| 6000.3 | refused | all there | the text of TextMeshPro is empty, the rest is there |
| 2022.3 | refused | not tried | all there |

*All there* is of `late-1`, in apps with the *TMP Essential Resources*. A refused file does no harm: `the window late-1 did not come: it is no file with a window for this version of Unity: ADDRESS`, and three red lines of Unity's own. **So an app that moves to a newer Unity can still open the windows of the older one, but no app opens a window of a newer Unity.** One step was tried in each case.

**The device keeps the refused file.** Unity writes it down by its name before it looks into it. With the right file on the server under the same name the app says the same at each start, without asking the server. The sample now throws such a file away, `Caching.ClearAllCachedVersions(name)`. Tried on the Moto: the right file comes at the next start, and an update of the app heals a device that has the bad file already, at its second start. The request says that it was a success only until `GetContent` was called, so the sample has to ask before. A web page in place of a file, as a hotel's network sends it, is not kept.

**A file that gets a new name on the server alone** is refused while the old one is open: `another AssetBundle with the same files is already loaded`. The name has to be that of the prefab when the file is made.

## Sizes

`late-1` is 244 to 259 KB for each system and `late-2` 272 to 287, with a font of 68 letters. The `.wasm` of the web build, zipped: 7.68 MB at *Minimal*, 5.97 at *High*. The APK: 23.14 and 18.24 MB.

The folder has more than a server needs: only the files without an ending are asked for, and not the one with the name of its folder.

## Not looked at

Touches on the iPad, *Minimal* on iOS, flight mode itself, iOS and WebGL with the older versions, a newer app with files that are more than one step older than 2022.3, a phone with little memory, and a page over real `https`.
