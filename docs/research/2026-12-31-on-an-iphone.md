# On an iPhone

2026-12-31, the core of [the round on the Moto and the iPad](2026-12-31-new-names-and-open-doors-on-devices.md), f8cc49cb, with the same apps. An iPhone 14 Pro with iOS 27.3.1, and an iPad Pro 11" with an M5 beside it. Unity 6000.3.27f2, IL2CPP, ARM64, Release, Minimal. One run of two minutes.

**All that ran is right, and nothing crashed:** the 52 later plugins, both open doors, and the five parts of the trial that the time was enough for. **The scripts of the trial and the frames of the start did not get their turn.**

| | iPhone 14 Pro | iPad |
|---|---|---|
| the app of *Tiny*, and what a server brings later | 52 of 52 right, 2.0 s | 52 of 52 right, 1.3 s |
| small door, Minimal | 152 tests, 0 wrong | 152 tests, 0 wrong |
| large door, Minimal, with its `link.xml` | 276 tests, 0 wrong | 276 tests, 0 wrong |
| trial: the official tests | right, 2.9 s | right, 1.8 s |
| trial: the same in pieces of steps | right, 3.2 s | right, 1.8 s |
| trial: components | right, 2.3 s | right, 1.5 s |
| trial: values of configuration and log | right | right |
| trial: the first start of the app | right | right |

What stripping leaves of UnityEngine is the same as on the iPad, name for name.

## What was not run

- **Of the trial:** files, second start, speed and the engines for scripts. The part *files* ends the app on purpose and wants it started again. The script for this run did not do that, so the rest of the time went by. That is a fault of the script and not of the engine.
- **The longest frame of the first start of QuickJS** came after that, and there was no time left.
- JavaScript, Lua and a plugin in Rust did run, in the tests of both doors. The engines for scripts of the trial were right on this phone [on 2026-12-28](2026-12-28-the-last-run-on-two-devices.md#on-an-iphone), with the core of that day.
- The doors with High.
