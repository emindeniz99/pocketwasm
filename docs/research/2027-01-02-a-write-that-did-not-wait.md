# A write that did not wait

2027-01-02. On an iPad with Unity 6000.3.31f1 a Rust program that listens for connections ended in 2 of 5 runs with "cannot have concurrent operations active on a future/stream". On the same iPad with 6000.7, on a phone with Android and on computers it did not. This page says whose fault it was and how it was found.

**The plugin `sockets3.wasm` was wrong, and not the engine.** It ended each program in which a guest knocked before the program asked for one. That is every server that is busy with one guest when the next one comes. The test had its guest and its `accept` within some milliseconds of each other, so a frame decided which came first.

## The cause

The plugin gives each guest to the program through a stream. Its thread writes the guest there and is meant to wait until the program takes it. Beside that write it has a second one that does not wait, with which it looks whether the program has let go of the stream. In the source these are two imports, `[stream-write-0]` and `[async-lower][stream-write-0]`. wasm-tools 1.264 makes one function of them: the key under which it remembers such a function, `ShimKind::PayloadFunc` in `wit-component`, holds the name of the stream and not whether the call is `async`. The first import in the file decides for both, and here that was the one that does not wait.

So the write gave "not yet", the thread took that for "done", and its next look at the stream was the second operation while the first one went on. The trap of the host is the one that the standard asks for. `Copy`, `Cancel`, `Drop` and the events in `Streams.cs` were compared with the text of the Component Model line by line and say the same.

`http3.wasm` had the same pair, and there both waited. That was harmless as far as anybody saw. `wasi3.wasm` has no pair.

## How it was found

With the real network of a computer 3020 runs of that part with random frames did not show it. A network inside of the test, whose clock the test moves and whose order a seed chooses, showed it in half of the first 300 seeds, each time again with the same seed. It is [Net.cs](../../test/Sockets/Net.cs) now, and `sockets any SEED COUNT` plays [any.rs](../../test/Sockets/programs/any.rs) over it, about 6 ms a seed.

| Of 500 seeds | right |
|---|---:|
| the plugin of before | 7 |
| with only the two writes apart | 108 |
| repaired | 500 |

The middle line has two more faults, which the first one hid. Both are repaired.

- A program that took a guest and let go of the listener in one go ended with "cannot write to stream after being notified that the readable end dropped".
- A listener with a guest in front of it kept its place for a while after the program had let go of it. Binding the same place again gave address-in-use, and somebody who called it got in.

With the repair the whole program of `test/Sockets` was right in 390 of 390 runs with frames of 0 to 50 ms and pieces of other sizes, on .NET.

After the repair no socket was open three seconds after the program let go of the last one, in 20000 of 20000 seeds. Half a second is too short in 2 of 6000, where the app leaves out more than eight of ten frames of 50 ms. The memory of the store was the same after 30, 300 and 1500 listeners, so no thread stays behind.

## What stays to do

- `plugins/components/build.sh` refuses a source that asks for both ways of one stream. The fault of wasm-tools is in 1.264.0 and in its `main` of 2026-12-29 (484760a) too, and nobody had reported it by 2027-01-02. [The text for a report](2027-01-02-a-write-that-did-not-wait/report.md) is ready, with the example beside it, and [a change of six lines](2027-01-02-a-write-that-did-not-wait/fix.patch.txt) that repaired it in a build. Their rules want a person to read it, understand it and send it by hand.
- Whoever joined a program with the plugin of before makes it anew. The apps stay as they are.
- Three checks of `test/Sockets` were right by luck, and are not any more. A megabyte does not fill each system. What the server sent last came before or after the test stopped to read. And in 22 of 5600 runs the system gave a caller the port that it was calling, so "nobody listens" got a connection with itself.
- "The other way is open" in `test/Sockets` was wrong once on that iPad. No plugin takes part in that check, so it is another matter, and its cause is not known. The test plays both orders each time now and says what it got.
