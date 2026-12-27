# The engine that a phone has already

Every iPhone and nearly every Android phone can run WebAssembly: its browser does. So why bring an engine? As read and measured on 2026-12-27. **No phone was tried yet**; the table at the end waits for that.

**Take the phone's engine** when the module and all that it touches can live in a web page: a mini game, a page of an event, a tool with its own screen. It makes machine code there and is many times as fast. **In a WebGL build** it is the browser's too, and [`Browser.Use`](browser.md) gives it your modules.

**Take this core** when your C# calls the module in the middle of a frame and needs the answer in the next line.

## What an app gets

| | Web view, iOS and Android | JavaScriptCore in the app, iOS | `androidx.javascriptengine`, Android |
|---|---|---|---|
| WebAssembly | yes | **since iOS 18.4**, not before | yes, a feature that you ask for |
| Machine code | yes | no, it interprets | the pages do not say |
| Where it runs | [another process](https://docs.webkit.org/Deep%20Dive/Architecture/WebKit2.html) | in your app | [another process](https://developer.android.com/develop/ui/views/layout/webapps/jsengine) |
| Your code calls the module | the answer comes later, [on the main thread](https://developer.apple.com/documentation/webkit/wkwebview/evaluatejavascript(_:completionhandler:)) | at once | the answer comes later, as text |
| The module calls your code | by a message on iOS. Android can [block until your method returns](https://developer.android.com/develop/ui/views/layout/webapps/native-api-access-jsbridge) | at once | no function of yours; messages since version 1.1.0 |
| An endless loop | does not stop your game | **stops your game**: the time limit is [not in the public API](https://github.com/WebKit/WebKit/blob/safari-7625-branch/Source/JavaScriptCore/API/JSContextRefPrivate.h) | you can close the sandbox |
| Bring along | a native plugin, for each platform | a native plugin | a library, a plugin, and a phone whose WebView has it (Android 8 or later) |

None of them is there on a console, on a Linux server or in the editor on Windows, so your team would test another engine than your players have.

## WebAssembly in JavaScriptCore: what is true today

Many pages say that an app's `JSContext` has no WebAssembly. That was right, and it changed:

| When | What | Source |
|---|---|---|
| November 2023 | "it's never been possible to run Wasm on iOS via a JSC API client", since it needed the JIT, which an app does not have | a WebKit engineer in [bug 265151](https://bugs.webkit.org/show_bug.cgi?id=265151), closed as intended |
| October 2024 | switched off on purpose where there is no JIT | [bug 281857](https://bugs.webkit.org/show_bug.cgi?id=281857), also for the branch before Safari 18.4 |
| 31 March 2025 | "Added support for JIT-less Wasm" | [Safari 18.4](https://developer.apple.com/documentation/safari-release-notes/safari-18_4-release-notes), for iOS 18.4 |
| 15 September 2025 | "Added support for an in-place interpreter for Wasm" | [Safari 26](https://developer.apple.com/documentation/safari-release-notes/safari-26-release-notes) |
| iOS 27 | still so: without a JIT the interpreter stays on | WebKit's branches for [27.0](https://github.com/WebKit/WebKit/blob/safari-7625-branch/Source/JavaScriptCore/runtime/Options.cpp) and [27.3](https://github.com/WebKit/WebKit/blob/safari-7626-branch/Source/JavaScriptCore/runtime/Options.cpp), `Options.cpp` |

[Bug 261403](https://bugs.webkit.org/show_bug.cgi?id=261403), "WASM should not depend on JIT", is still open, though the work was done under other numbers. Apple's page on [`JSContext`](https://developer.apple.com/documentation/javascriptcore/jscontext) says nothing about WebAssembly. So ask on the device, in one line: `JSContext()!.evaluateScript("typeof WebAssembly")`.

For Android: [the features by version](https://developer.android.com/reference/kotlin/androidx/javascriptengine/JavaScriptSandbox), of which `JS_FEATURE_WASM_COMPILATION` is there since 1.0.0, and [the releases](https://developer.android.com/jetpack/androidx/releases/javascriptengine), 1.1.1 of 23 September 2026 the newest stable one.

## Measured on a PC

JavaScriptCore of WebKitGTK 2.52.6 with its JIT off, as in an app, against this core as IL2CPP code, on one core of a Xeon at 2.10 GHz. How many times as long JavaScriptCore took:

| | JavaScriptCore / this core |
|---|---:|
| 8 small programs in C | 1.28, from 0.95 to 2.44 |
| 11 scripts in QuickJS | 1.54, from 1.25 to 2.25 |
| to start QuickJS | 1.78 |
| **all 20** | **1.44** |
| the same 20 with its JIT, as in a web view | 0.13, from 0.06 to 1.77 |

- **A call through its C API:** 420 ns into the module and 470 out of it. This core needs some 50 ns for a call out. C# and your plugin come on top there.
- **Its memory:** `JSObjectGetArrayBufferBytesPtr` refuses the memory of a module. A pointer comes only by way of a `Uint8Array`, and you need a new one when the memory has grown.

The interpreter is Apple's, but the processor and the compiler were not. An iPhone can give another picture.

## On devices

| | iPad | Moto G Play 2024 |
|---|---|---|
| `typeof WebAssembly` in a `JSContext` | not measured yet | there is none |
| the 20 programs in it, against this core | not measured yet | there is none |
| a call from C# to a module and back: `JSContext` | not measured yet | there is none |
| the same through a web view | not measured yet | not measured yet |
| the same through `androidx.javascriptengine` | there is none | not measured yet |
| the same in this core | not measured yet | not measured yet |

To repeat: [`loads.js`](../bench/programs/loads.js) has the 20 programs for any such engine, and [`jsc-border.c`](../bench/programs/jsc-border.c) the calls.
