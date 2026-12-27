# The engines that iOS and Android have

2026-12-27. Does a phone not have an engine for WebAssembly already? **It has, and an app may use it. In the app itself iOS only interprets, slower than this core. The fast ones are in another process, and each call there costs as much as 800 to 20,000 calls into this core.**

An iPad Pro 11" with an M5, iPadOS 27.2.1, and a Moto G Play 2024 with Android 14 and WebView 159. Small apps of ours, three starts each, no setting changed. This core is b24d2dcaf in a Release build of Unity 6000.3.27f2 with IL2CPP.

| | `typeof WebAssembly` | makes machine code | the app calls `add` and has the answer | the module calls the app |
|---|---|---|---:|---:|
| **iPad:** this core | | no | 0.035 µs | 0.037 µs, there and back |
| a `JSContext` in the app | object | no, by its speed | 0.6 µs | 0.6 µs, there and back |
| a hidden `WKWebView` | object | yes | 29 µs | 38 µs, a message without an answer |
| **Moto:** this core | | no | 0.14 µs | 0.24 µs, there and back |
| a hidden `WebView` | object | yes | 320 to 650 µs | 240 to 410 µs until the app is called, 490 to 780 µs there and back |
| `androidx.javascriptengine` 1.1.1 | object | yes | 550 to 2,950 µs | 480 to 1,300 µs, a message without an answer |

Each is the median of 1,000. In 5 of 100 the `WebView` took more than 0.6 to 1.7 ms, and the longest calls took 30 to 56 ms in the `WKWebView`.

## Speed inside a module

[The programs of bench/programs](../../bench/programs/Loads.cs), ms. In brackets: how many times as long this core takes. Below 1 it is the faster one.

| | iPad: this core | JSContext | WKWebView | Moto: this core | WebView, and javascriptengine |
|---|---:|---:|---:|---:|---:|
| C loop | 11.9 | 16.3 (0.7) | 1.8 (6) | 79.8 | 3.5 (23) |
| C sieve | 3.7 | 8.9 (0.4) | 0.43 (9) | 31.2 | 2.4 (13) |
| QuickJS starts | 6.6 | 7.6 (0.9) | 3.7 (1.8) | 41 | 5.8 and 6.6 (6 to 7) |
| JS fib(20) | 13.2 | 24.2 (0.5) | 0.53 (25) | 136 | 6.4 (21) |
| JS 20,000 objects | 82.5 | 150 (0.6) | 3.1 (26) | 802 | 34 (23) |
| JS events | 4.7 | 11.8 (0.4) | 0.19 (25) | 41.9 | 1.9 (22) |
| **8 programs in C**, mean | | **(0.6)** | **(13)** | | **(18)** |
| **11 scripts in QuickJS**, mean | | **(0.5)** | **(26)** | | **(20)** |

The results are the same everywhere. This core is faster than the `JSContext` in all 20 programs.

## What that means for a game

- **In the app, on iOS, there is nothing to win:** a `JSContext` has the same rule as we, no machine code.
- **A web view is for few and heavy calls.** On the Moto a call has to save more than half a millisecond to a millisecond before it is worth its way, on the iPad some 0.03 ms. Ten calls in a frame cost 3 to 8 ms on the Moto, and less than 0.003 ms here.
- **The answer comes later, not in the same line of C#.** `WKWebView` and `javascriptengine` cannot ask the app and wait for its answer inside of a call. Android's `WebView` can, with `@JavascriptInterface`, on another thread than Unity's.
- **The app does not see the module's memory,** and the limits for steps, memory and time of this core are not there. A start takes 60 to 170 ms in `javascriptengine`, and an empty page 220 to 740 ms.
- Which engine it is depends on the phone: the `WebView` comes with updates of Google, and an old one can lack a part of WebAssembly.

So it is a way for a module that calculates for many milliseconds and says one thing at the end. Nobody asked for that so far, and a Unity plugin in Swift and Java would have to come with it. In a browser, where a call costs next to nothing, [the core does use the browser's engine](../browser.md).

## Repeat it

[scripts/phones-own-engines](scripts/phones-own-engines): [engine.js](scripts/phones-own-engines/engine.js) is the same for all four, [Ipad.swift](scripts/phones-own-engines/Ipad.swift) and [Own.java](scripts/phones-own-engines/Own.java) are the apps, [OwnCalls.cs](scripts/phones-own-engines/OwnCalls.cs) is the call into this core, and [tiny.wat](scripts/phones-own-engines/tiny.wat) the module. The apps want a folder of files: `engine.js`, `tiny.b64`, `plain.b64` and `quick.b64`, which are `tiny.wasm`, and `plain.wasm` and `quickjs-alone.wasm` of `bench/modules.sh`, as base64, and `bench/programs/games.js` as `games.txt`.

- A clock in a page has steps of up to 1 ms. So a program runs there until 40 ms are over, and the best mean of five such turns counts. Our core's times are the best single run of several, which is a little in its favour.
- `javascriptengine` differs much between two starts, 0.5 or 3 ms for the same call. I did not look why.

## Not tried

iPhones, older versions of iOS and Android, a phone without Google's WebView, what the web view's process takes of memory, and `JSContext` with a build from the store: ours was signed for development and started without a debugger.
