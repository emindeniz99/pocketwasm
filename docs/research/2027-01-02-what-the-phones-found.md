# What phones found in sockets and in answers that come in pieces

2027-01-02. Both parts were built and tested on Linux, with .NET, Mono and Unity's il2cpp, and with something in the place of Unity. There all was right. Then the [trial](../../unity/MAC.md) ran on a Moto G Play (Android 14) and an iPad Pro M5 (iPadOS 27.2.1), with Unity 6000.7.1f1 and 6000.3.31f1. This page lists each thing that was other there, whose it is, and what became of it.

## Ours, and repaired

| Where | What happened | Cause | Now |
|---|---|---|---|
| Moto, both versions | a plugin asked `localhost` and got no connection | the phone itself has the name `localhost`, and Unity's library then gives the address of its network card alone | `Sockets.cs` answers 127.0.0.1 when no address of the phone itself is among them |
| iPad | a send after a reset said that the connection is shut down (-10058) | that is how Apple's systems call it | it says a reset (-10054) as everywhere, when the plugin did not shut it down itself |
| iPad | a packet of UDP with 65,507 bytes did not go | Apple's systems send 9,216 bytes before one asks for more room | each socket for UDP asks for 64 KB |
| iPad, with that room | a packet above 65,507 bytes was taken and lost | the system says nothing | we refuse it ourselves, on each system: 65,507 bytes, or 65,527 with IPv6 |
| iPad, 3 of 4 runs with 6000.7 and 2 of 5 with 6000.3 | a Rust program that listens ended with "cannot have concurrent operations active on a future/stream" | in the plugin for sockets: wasm-tools 1.264 made one function of two, one that waits and one that does not. It happens each time when a guest knocks before the program is in `accept()`, and the iPad is fast enough for that | the plugin asks in one way only, a test chooses the order by a seed, and the build refuses a plugin with both ways |
| both | the converter's programs for sockets ended with "unknown import" | the trial did not give them the plugin | it does |

`ready` on a socket that nobody connected, and `accept` on one that does not listen, say 0 and -1 on the iPad and an error elsewhere. Both are answers that the door allows, and the plugin for WASI knows itself what it connected.

With 6000.7 both devices then had 643 of 643 checks right. The longest call was 2.5 ms on the iPad and 9.8 ms on the Moto.

## Unity's and Apple's: we cannot repair them

| Where | What happens | What to do |
|---|---|---|
| each version on both | the status and the headers come only with the first byte of the body | the server writes a line at once, such as `: hello` |
| iPad with 6000.3 | small pieces are held back until the end, without a `Content-Type` and with `text/plain`. At once with `text/event-stream`, `application/json`, `application/x-ndjson`, `application/octet-stream`, `text/html`, or with `X-Content-Type-Options: nosniff` | the server says what it sends |
| iPad with 6000.3 | an answer in chunks that breaks off has the result `Success`, no error, and 4 of its 8 bytes. One with a `Content-Length` is an error there too. With 6000.7 and on the Moto it is a `ConnectionError`. By Unity's notes iOS went from Apple's network code to curl with 6000.5 | the server says the length, or the program looks for an end |
| Unity 6 on Android, from 6000.7 on iOS too | while an answer stays open, other requests to the same server go one after the other, over HTTP/1.1 | HTTP/2, or a line of C#: [two requests in one frame](2027-01-02-two-requests-in-one-frame.md) |

[The guide](../components.md#ask-a-server) says all four.

An answer that says nothing for 70 seconds stayed open on both, and the first line of one was there after 0.01 to 0.02 seconds.

### The app in the background for a minute

An answer without an end, from a public server over https, one run each:

| | In the second of coming back |
|---|---|
| Moto and iPad with 6000.7 | `AnswerTooLong`: more than the 1,000,000 bytes that the test allowed. The pieces went on arriving, it seems, and nobody took them while the app slept |
| iPad with 6000.3 | `Terminated` |

A Rust program that waited for the next line of a server inside the app went on after that minute on the iPad. On the Moto it wrote nothing in that run, and why is not known yet.

## Open

- **Seen once each, with 6000.3:** "the other way is open" was wrong on the iPad, and on the Moto a server that reads slowly never made the sending wait. The second may be our test, which hopes for a small buffer of the system.

## What we take from it

- A stand-in for Unity cannot show what Unity and the system do. Each part that talks to the system runs on both devices before it counts as done.
- A test that says "wrong" without its number costs one more round on the phone. The two checks that only said yes or no print what came now.
