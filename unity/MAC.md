# To try on a Mac

What only a real editor and a phone can show. Each step says what you should see; note what differs, with the text of the Console. Use an empty project, once with Unity 2022.3 and once with 6000.0 or later. Never commit or upload Unity's
files or a build.

## In the editor

1. `unity/stage.sh ~/wasm-trial/Packages/com.emindeniz99.csharp-wasm-core` into the project, then open it. **No error and no warning in the Console.** If Unity says that something else imports `.wasm`, note who.
2. Package Manager > In Project > WebAssembly > Samples: import all. **Five modules, among them `orbit`, `offer` and `event`; the Inspector of `orbit` says 1 KB, its four exports and `game.move`, `game.say`.** Look too whether
   the `.txt` files with the sources make trouble. They should be texts.
3. Empty object, add *OrbitSample*, Play. **An orange cube flies along a flower; the Console says "The plugin starts" and after some seconds "Round 1". After Round 9 comes Round 10.** The cube has a shader of its own now: look at it in a build from an empty
   scene too, with the Built-in and the Universal Render Pipeline.
4. Another empty object, *OfferSample*, Play. **Three lines: a handful of gems for 100 gold, the welcome back for 49 gold, no offer.**
5. An empty object, *EventSample*, *Forget* on, Play. **At the top "Ayşe, level 12, 1000 coins"; a blue window "Weekend chest" with the time that runs down from 0:02:00 and a green button "400 coins".** Click it, then *Buy*: **the window goes,
   and the top says 600 coins, 50 gem, 1 skin, with no error behind it.** Hold the phone, or set the Game view, sideways: **title, items, time, price and the player at the top stay readable.** Play again and wait: **after a minute the button says 300 coins, after two the window goes.** A project with only the new Input System (Unity 6) has another class for the mouse: note whether the
   buttons work there, and any error of the compiler. Look at the windows in portrait and in landscape.
6. *Scripts > WebAssembly* on an object: look at the Inspector. **Fields in this order: Source, Asset, Place, Public Key .. Lines Per Frame, with tooltips.** Give it `orbit` without functions, Play. **One red line:
   "WebAssembly: orbit: could not start it: Unlinkable: unknown import: game.move" or `.say`.** A click on it selects the object.
   An empty object, *WasiSample*, Play: **"greeting: Hello from greeting, in the year .."**; with *Use Plugin*: **"Hello from the plugin, in the year .."**.
   An empty object, *JavaScriptSample*, Play, with a network. **"QuickJS starts for the first time", then Ada and Alan join you, Grace stays at home, and a die.** Play again: **"QuickJS goes on from the device", the same lines, and now and then another
   number of the die.** On a phone too, with the time between the start of the game and the first line for both.
7. Copy a text file to `Assets/wrong.wasm`. **An import error: "Malformed: magic header not detected".** Delete it.
8. *Project Settings > WebAssembly*: **the choice says Full with its KB, below it what Small saves, and one tick, Signed modules, that is off.** Choose Small, then Apply. **Unity compiles once; no error.**
9. `unity/Check/make.sh ~/wasm-modules` (needs `brew install llvm lld`; Apple's clang has no WebAssembly), copy `simd.wasm` into Assets. **An import error that names the tick "SIMD" and the others that are off.** Choose Custom, tick
   SIMD, Apply. **The error is gone without a new import by hand.** If it stays, note it, and whether *Reimport* helps.
10. Tick Signed modules, take the validator away, Apply. **No error.** Then Full again, Apply, no error.
11. *Player > Managed Stripping Level*: High. **The KB on the page change.**

## On a phone, and in a browser

1. A scene with Orbit and Offer, and one with Event. Android, IL2CPP, ARM64, *Managed Stripping Level* High, not a development build. **The cube flies; `adb logcat -s Unity` shows the lines of steps 3 and 4 above.** The same with Minimal.
2. The size: build once without the package's components and samples and once with them, both times High, and compare the size of the APK. The page's table says what C# adds; note the difference.
3. Modules from a server: tick *Signed modules*. Make a key and sign: `node tools/sign.mjs new-key key.pem`, `node tools/sign.mjs key.pem orbit 1 unity/Samples/Orbit/Resources/orbit.wasm signed.wasm`.
   Serve it over **https**, for Android and iOS refuse plain http. A component with Source Url, the public key, Signed Name `orbit` and Lowest Version 1, without functions. **The error of step 6 above: so it was loaded and its signature is right.**
   Turn the network off and start the game again: **the same error, not one of the network.** Change a byte of the file under another name of the server: **"the signature is wrong".**
4. Put `unity/Samples/Event/Resources/event.wasm` on a web server and its https address into *Address* of the sample Event. **The same event.** Set the clock of the phone a year ahead: **no change.** Put the game into the background for 30
   seconds: **the time ran on.**
5. iOS with IL2CPP, the same as 1. WebGL: build and open; **the cube flies.**
6. Speed: in a development build with the Profiler, `WasmBehaviour.Update` of Orbit. Note the milliseconds and the garbage of a frame, which should be 0 bytes.
