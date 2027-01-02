# A connection that stays open

2027-01-02, for 0.1.0. A plugin from a server can ask servers over HTTP, and no connection stays open. An app that goes out without one gets it only with an app update. Two ways were weighed: **A**, raw sockets with the rest as a plugin, and **B**, a WebSocket in the app.

**A is small when it calls the functions of the system: 15 KB. Over .NET's own class `Socket` it is 105 KB, and B with .NET's `ClientWebSocket` is 950 KB,** most of it for TLS. TLS and WebSocket can come as plugins later, on top of A. So: A into 0.1.0, B later. [The recommendation](#what-i-would-do)

Everything here is a trial. No phone and no editor ran it.

**What came of it, the same day:** A over `System.Net.Sockets` was chosen, off in *Tiny*. [The decision](../decisions.md), [the page for users](../sockets.md), and [the door as it is now](../doors.md#the-functions), with 14 functions in place of 17.

## What each adds to a download

ARM64, `-Os`, il2cpp of Unity 6000.0, code and metadata, each zipped, in KB. The game has PocketWasm as *Tiny*, which is 181 KB by itself. Each way is there twice: in a game that asks servers with `UnityWebRequest`, and in one that asks none and leaves out our parts for it.

| | Minimal, asks | Minimal, asks none | High, asks | High, asks none |
|---|---:|---:|---:|---:|
| **A, functions of the system** ([Libc.cs](2027-01-02-a-connection-that-stays-open/Libc.cs)) | **15** | **14** | **12** | **13** |
| A, `System.Net.Sockets` ([Sockets.cs](2027-01-02-a-connection-that-stays-open/Sockets.cs)) | 105 | 107 | 113 | 207 |
| the same, only TCP to a server | 100 | 101 | 108 | 201 |
| **B, `ClientWebSocket`** ([WebSockets.cs](2027-01-02-a-connection-that-stays-open/WebSockets.cs)) | **950** | **1,055** | **999** | **1,199** |
| B, the protocol written by us, `SslStream` for TLS | 842 | 949 | 899 | 1,096 |
| B, the protocol written by us, without TLS | 123 | 124 | 129 | 221 |
| A over `System.Net.Sockets` and B of our own with TLS | 855 | 964 | 913 | 1,114 |
| An answer of `UnityWebRequest` in pieces ([Pieces.cs](2027-01-02-a-connection-that-stays-open/Pieces.cs)) | 8 | | 5 | |

Read a line as good to about 3 KB. Unity's own C++ is not in them: it has the native half of TLS, and how much of that a game without `UnityWebRequest` would get was not measured.

**Nearly all of it is .NET.** The same calls without our code around them:

| Minimal, in a game that asks, KB | Only .NET | With our door |
|---|---:|---:|
| `Socket` and `Dns` | 100 | 105 |
| `Dns` alone, one line | 88 | |
| `Socket` without `Dns` | | 97 |
| `ClientWebSocket` | 945 | 950 |
| `TcpClient` and `SslStream` | 834 | 842 |

- **TLS is the large part: 719 KB** between our WebSocket without it and with it. `SslStream` brings in .NET's own certificates, chains and async code: il2cpp writes 15 MB more of C++ for it, 5 of them from `System.dll`, 5 from `mscorlib`, 4 for generic types and 2 from `Mono.Security` ([where.sh](2027-01-02-a-connection-that-stays-open/where.sh)).
- **One call of `Dns` costs as much as all of `Socket`.** They share nearly all of it. The first form of the door over the system still asked `Dns` for names, and was no smaller than the one over `Socket`: 102 KB. With `getaddrinfo` of the system it fell to 15.

### In a browser

WebGL, `-O3`, KB, as Unity makes it when nobody chooses:

| | Minimal, gzip | Minimal, Brotli | High, gzip | High, Brotli |
|---|---:|---:|---:|---:|
| **B, the browser's WebSocket** | **5 to 7** | 1 to 5 | 5 to 7 | 3 to 5 |
| A, `System.Net.Sockets` | 74 to 80 | 50 to 52 | 85 to 160 | 56 to 114 |
| B, `ClientWebSocket` | 642 to 715 | 437 to 474 | 684 to 825 | 454 to 555 |

The lower number is mostly for the game that asks servers.

Unity [says](https://docs.unity.com/en-us/engine/6000.0/manual/platform-specific/webgl/develop/networking) that `System.Net.Sockets` and `System.Net.WebSockets` do not work there, "because browser sandboxes don't provide direct access to IP sockets". They compile all the same, so **a part for sockets has to be off in WebGL builds, or the game pays for what cannot work.**

## What works

[Run.cs](2027-01-02-a-connection-that-stays-open/Run.cs) talks to [a server in Node](2027-01-02-a-connection-that-stays-open/server.mjs) through a small module, so each call goes through the interpreter and the door, as that of a plugin.

| | .NET 10 | il2cpp, x64 | il2cpp, ARM64 in qemu | Chromium |
|---|---|---|---|---|
| A over `System.Net.Sockets` | right | right | not tried | cannot work |
| A over the system | right | right | right | cannot work |
| B with `ClientWebSocket` | right, with TLS | right without TLS | not tried | cannot work |
| B of our own | right, with TLS | right without TLS | right without TLS | |
| B with the browser's WebSocket ([.jslib](2027-01-02-a-connection-that-stays-open/WebSockets.jslib)) | | | | right |

For A: names, a megabyte there and back with a full buffer and half closing, a port where nobody listens, a server that resets, UDP, listening and accepting, options. For B: a sub-protocol, a header, text, bytes up to 800 KB in three frames with a ping between them, a server that dies or resets, back again by itself after a second, a close code. A call of the door took at most 7 ms under il2cpp for x64, on a machine that others used too.

**Not tried:** IPv6, for the machine has none. TLS under il2cpp: the C# is there, and the native half lies in Unity's player, so the program says `TLS Support not available`.

### What .NET hides and il2cpp shows

Three faults would have gone out to phones. None shows on .NET, and all are in Unity's class library:

1. **`Socket.Send` waits, also when the socket must not.** With an array or a span it tries again until all has gone. A server that read nothing for a second held the program for a second. `Send` with a list of pieces does not.
2. **The error of a connection that failed gets lost.** `Poll` asks for it and throws it away, and the connection looks fine. The option `Error` gives the number of the system, -111, where .NET has 10061. A look with `Receive` and `Peek` before and after gives the right one.
3. **Three options of keep-alive are not there** (idle time, interval, count). The system has them.

The door over the system has none of the three. It has others: the numbers of iOS and the places in `getaddrinfo` are not those of Linux.

## The doors

What an app that is out can never change. Errors are numbers below 0 out of our own list; -1 is "not now, ask again in a later frame", so nothing ever waits.

### A, `sockets`: 17 functions

An address has 6 bytes (port, IPv4) or 22 (port, IPv6, scope).

| Function | Gives |
|---|---|
| `open(kind, family)`: 1 TCP, 2 UDP; 4 or 6 | a number for the socket |
| `connect(socket, address, length)` | 0, or -1 while it goes on |
| `ready(socket, what)`: 1 to read, 2 to write | 1, 0 not yet, or why the connection failed |
| `send(socket, bytes, length)` | how many went: fewer when the buffer is full, -1 when it was full already |
| `receive(socket, into, room)` | how many came, 0 when the other side sends no more |
| `shutdown(socket, how)`: 0 reading, 1 sending, 2 both | 0 |
| `close(socket)` | 0 |
| `lookup(name, length)` | a number for the question |
| `addresses(question, into, room)` | the bytes of a list of addresses |
| `bind(socket, address, length)` | 0 |
| `listen(socket, backlog)` | 0 |
| `accept(socket)` | a number for who came |
| `address(socket, which, into)`: 0 its own, 1 that of the other side | 6 or 22 |
| `get(socket, option)`, `set(socket, option, value)`: keep-alive and its three times, hops, two buffers | the value, 0 |
| `sendTo(socket, bytes, length, address, length)` | one packet of UDP |
| `receiveFrom(socket, into, room, address)` | one packet of UDP |

- **`wasi:sockets` 0.3.2 has 41 functions:** 25 for TCP, 15 for UDP, one for names. These 17 are enough for all of them, by reading: no plugin was written. The plugin keeps what needs no system: the family, whether it listens, the default address of UDP, the streams and futures.
- **TCP waits for nothing (`TCP_NODELAY`),** for a game sends small messages. WASI has no option for it, so the app sets it always.
- **The list of servers** is not in the trial. With a list, `lookup` takes only its names, and `connect` only addresses that a lookup gave. Without one, all goes.
- **Left out:** broadcast and multicast, with which games find each other at home. On iOS the second needs [an entitlement from Apple](https://developer.apple.com/documentation/technotes/tn3179-understanding-local-network-privacy). With an option 8 for broadcast a door would have both. TCP with urgent bytes, and Unix sockets: nobody asked.

### B, `websocket`: 4 functions

| Function | Gives |
|---|---|
| `open(url, protocols, headers)`, each a place and a length | a number |
| `next(connection, into, room)` | what came, times 2^32, and its length: 1 open (the protocol that the server chose), 2 text, 3 bytes, 4 closed (code and reason), 5 lost (why), 0 nothing |
| `send(connection, what, bytes, length)`: 2 text, 3 bytes, 0 only asks | how many bytes wait to go |
| `close(connection, code, reason, length)` | |

- A browser takes no headers, and says no more than "lost" when a server dies.
- **To connect again belongs above the door.** How long to wait, what to ask for after it and with which key is a rule of the game, some ten lines, and a plugin can have a better one next month. The app only has to say "lost". The trial has it in the app, after 1, 2, 4 and up to 30 seconds.
- **No side notices a dead phone network by itself.** Neither browser nor `ClientWebSocket` says that no answer came to a ping, so a plugin sends a message of its own every some seconds. That also holds for A.

## Could B come later on top of A?

**Yes, on phones.** The trial did the hard half: [BearSSL](https://bearssl.org) 0.6 as WebAssembly made a TLS 1.2 connection to Node over the functions of A, checked a chain of certificates, and sent a megabyte there and back. The frames of a WebSocket on top are some 150 lines.

| `tls.wasm`, 90 KB, 41 with gzip | il2cpp, x64 | Steps | A Moto G Play 2024, calculated |
|---|---:|---:|---:|
| The handshake, a chain with P-256 | 55 ms | 41 million | 0.3 s |
| The handshake, a chain with RSA | 33 ms | 28 million | 0.2 s |
| A message of 1 KB, ChaCha20 | 0.08 ms | 42,000 | 0.4 ms |
| The same, AES with GCM | 0.3 ms | 200,000 | 1.3 ms |

The phone takes [five times as long](2026-12-26-is-our-fast-form-right.md) as this PC. That is a calculation and no measurement.

- **A handshake is too long for one frame.** `RunFor` cuts it: 5 ms in each frame make a second or two until the connection stands, each time that the phone comes back.
- **The plugin brings its own certificates** or knows the one of your server. It does not see those of the phone. It can be replaced from the server, where the TLS of an old app grows old: [`ClientWebSocket` of Unity knows no TLS 1.3](https://discussions.unity.com/t/unity-tls-1-3-websocket-handshake/1739288), repaired in 6000.6.9f1 and 6000.7, and the class library of 6000.0.85 stops at 1.2 for `SslStream` too.
- **It is cryptography that we would hand out.** BearSSL calls itself beta-quality and has no TLS 1.3. Which library to take is a question of its own.

**Not in a browser.** There are no sockets to stand on, so B needs its `.jslib` there. But a page in a browser is a new app at each visit: nothing closes there.

One door for both: no. A is bytes and B is messages, and only B fits into a browser. Scripts should see one thing all the same, `websocket`: on phones a plugin gives it over `sockets`, and in a browser the app.

## A third way: an answer that does not end

A server answers a request and never ends the answer, as [server-sent events](https://html.spec.whatwg.org/multipage/server-sent-events.html) do. `UnityWebRequest` gives [what arrived, once in a frame](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/networking/downloadhandlerscript). Our part *Requests of modules* waits for the whole body today.

**8 KB at most,** with the TLS and the certificates that `UnityWebRequest` has already, and no new class of .NET. What a script sends goes as a request of its own. That is enough for a live table, a chat or news for all players, and too slow for a game in which each tenth of a second counts. The door needs one function more, `stream(request)` before `send`: then `read` gives what is there. Not run: Linux has no `UnityWebRequest` without Unity's player. A WebGL build was not looked at either.

## Where it is not there

The trial is behind `#if`. A part that is off is not in the DLL, as with each `WASM_NO_...`, so it costs 0 bytes. With the stripping level High a game that does not call it pays nothing either. A plugin [asks with `HAS-open`](../doors.md#what-a-module-asks-the-app) whether the app has the door.

## What Linux cannot say about phones

| | |
|---|---|
| **Background** | iOS stops the app and may take its sockets; the next call on one fails, and it has to be closed ([Apple, TN2277](https://developer.apple.com/library/archive/technotes/tn2277/_index.html)). So each connection is lost at some point, and a plugin hears of the background by `app_event` |
| **App Transport Security** | does not apply to sockets: with "lower-level networking interfaces" the app [answers for safety itself](https://developer.apple.com/documentation/security/preventing-insecure-network-connections). Nothing stops a plugin from sending plain text |
| **The local network, iOS** | TCP or UDP to an address at home asks the player first, whatever API is used; to accept a connection does not ([Apple, TN3179](https://developer.apple.com/documentation/technotes/tn3179-understanding-local-network-privacy)). The sentence of that question stands in `Info.plist`, so in the app |
| **The local network, Android** | for apps that target Android 17, `ACCESS_LOCAL_NETWORK` has to stand in the manifest and the player has to allow it, in both directions ([Google](https://developer.android.com/privacy-and-security/local-network-permission)) |
| **Permission for the internet, Android** | Unity's setting *Auto* adds it "only if you are using a networking API" ([Unity](https://docs.unity.com/en-us/engine/6000.0/manual/platform-specific/android/getting-started/class-player-settings)). I expect that it does not see a call of the system. A game with `UnityWebRequest` has it; any other one needs *Require* |
| **Certificates** | `SslStream` asks Unity's player to check against the certificates of the system (read in the class library). Nobody ran it here |
| **The numbers of iOS** | `Libc.cs` has those of Linux, which Android has too, but for the places in `getaddrinfo`. 32-bit phones have yet other places |

## How others connect

| | |
|---|---|
| [Unity Transport](https://docs.unity3d.com/Packages/com.unity.transport@2.5/manual/websockets.html) | UDP, and WebSocket in a browser, only to its own servers |
| [Mirror](https://mirror-networking.gitbook.io/docs/manual/transports) | KCP over UDP, and a WebSocket transport for WebGL |
| [Photon](https://doc.photonengine.com/realtime/current/connection-and-authentication/secure-networks) | WebSocket with TLS in WebGL; UDP or TCP elsewhere |
| [NativeWebSocket](https://github.com/endel/NativeWebSocket) | `ClientWebSocket`, and the browser's own in WebGL. Its page names no way to connect again by itself |
| [Wasmtime](https://docs.wasmtime.dev/api/wasmtime_wasi/struct.WasiCtxBuilder.html) | `wasi:sockets` with a function that says yes or no to each address, and a switch for names. `wasi:tls` is [a draft](https://docs.wasmtime.dev/api/src/wasmtime_wasi_tls/lib.rs.html) there |
| Node, by jco | `wasi:sockets`; other hosts [vary](https://wasi.dev/releases/wasi-p2) |

So everybody has two ways: UDP or TCP on phones, WebSocket in the browser. A game with Mirror or Photon has `System.Net.Sockets` already, and pays less for the classes of .NET than the table says.

## What I would do

| | 0.1.0 | Tiny | Full | Adds, Minimal |
|---|---|---|---|---:|
| **A over the system**, with UDP, listening and names | yes, when it has run on an iPhone and on an Android phone | on | on | 15 KB |
| An answer in pieces, in *Requests of modules* | yes | on | on | 8 KB or less |
| B in a browser | later, a page is new at each visit | | | 5 to 7 KB, WebGL |
| WebSocket and TLS as a plugin over A | later | | | 0 |
| `ClientWebSocket` or `SslStream` in the app | no | | | 842 to 1,055 KB |

**Why A is on in Tiny:** it is the one thing of these that no download brings later, for 8 % more of what Tiny adds. For 105 KB I would have said no: that is more than half of Tiny, for a part that most games never use.

**Why not only A:** TLS as a plugin is a trial, and nobody has chosen a library. An answer in pieces is safe from the first day.

**What A over the system costs beside bytes:**

- **It calls C functions, by `DllImport`.** There is no `unsafe` in it and no library of ours, but a wrong length there would write outside of an array, which safe C# cannot do. "Pure safe C#" would need a sentence more. The core does not change.
- **Two bodies for one door:** the system for Android and iOS, and `Sockets.cs` for Windows, Mac and the editor, where 105 KB matter less. The same test runs both.
- **Numbers for iOS and for 32 bits** still have to be written and tried.

If that does not run on both phones in time, take `Sockets.cs`, the same door, off in Tiny and on in Full. The body can change in a later app; the door cannot.

**What each choice closes for apps that are out:**

| Without | Never |
|---|---|
| A | UDP, a protocol of one's own, a WebSocket from a phone, games at home |
| Names, UDP or listening in A | each of these, so they come together: without names A over the system is 1 to 2 KB smaller, and without UDP, listening and options that over `Socket` is 5 to 6 |
| A sentence in `Info.plist`, a line in the manifest | the network at home, with or without A. Whoever wants it adds both before the app goes out |
| The answer in pieces | news at once over Unity's own TLS; a plugin can still ask every some seconds |
| TLS in the app | the certificates of the phone for WebSockets. A plugin brings its own |

## Run it again

```sh
cd docs/research/2027-01-02-a-connection-that-stays-open
./sizes.py sockets client own ownTls tcp pieces both bare bareClient bareTls libc libcDoor socketsDoor bareNames   # 40 minutes
WEB=js ./sizes.py browser sockets client
./run.sh CLIENT              # on .NET; "./run.sh OWN il2cpp", SOCKETS=LIBC, ARCH=arm64 OPT=-Os
tls/run.sh il2cpp            # needs wasi-sdk 29
web/run.sh                   # needs Playwright
```

It needs what [bench/README.md](../../bench/README.md) says. Under il2cpp `run.sh` ends with one line `WRONG`, that for TLS.
