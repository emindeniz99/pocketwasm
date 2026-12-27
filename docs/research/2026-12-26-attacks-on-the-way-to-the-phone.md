# Attacks on the way of a file from a server to the phone

**Faults 1, 4, 5 and the smaller ones of `LiveEvent` are repaired since:** [signed orders](2026-12-26-signed-orders.md).

2026-12-26, against `f9af4062a`, on .NET 10 with stand-ins for Unity and its downloads. The code is in [test/AttackWay](../../test/AttackWay). 51 checks, 15 fail, and each has a line in [known.txt](../../test/AttackWay/known.txt) with its place. I changed nothing in `src`, the samples or the tools.

## What the pages promise, and whether it holds

| Promise | |
|---|---|
| A SHA-256 from the game's configuration protects against a file that was changed on its way or on the device | **holds** |
| A signature takes only modules of this name and version from this key | **holds** |
| A key prevents that somebody who can change `NAME.json` changes the event (`programmer.md`) | **does not hold** |
| Until the new file is on the server, nothing runs (`unity/README.md`) | **holds with a key, not without** |
| Who trusts the server and uses HTTPS needs no key (`unity/README.md`) | holds for the way, **not for the device** |
| When the disk is full, use `Read` (README) | holds in `Loader` and in the component, **the script of the page does not do it** |
| A started module has all of the memory in it | holds, and is to be taken at its word |

## What broke, worst first

**1. A key does not protect an event.** The signature covers the module. `NAME.json` is not signed, and it decides what the event gives, when it begins and ends, which functions it may call, and which version runs. I changed 5 gems to 100 beside the team's own signed module, and the player got 100, the most that `EventRules` allows. With a new end in `NAME.json` last year's event came back. An attacker needs to write on the server or its CDN, which is the case that a key is for.

**2. The old file under the new number.** The component without a key keeps a download under *Lowest Version*, whatever the file is. When the new game comes out before the new file, or a CDN still has the old one, the phone keeps version 1 as version 2 and never asks again. Those players have the old module until the next build raises the number. With a key the component refuses the old file, and the new one comes when it is there.

**3. A version that the team takes back stays.** With a key in place of the SHA-256, `Find` takes the newest file from the wanted version on. `NAME.json` goes back from 2 to 1, and phones that have 2 go on with 2.

**4. No event on a full phone.** `LiveEvent` of `programmer.md` catches `WasmTrap` alone. The exception of the file system ends the script at each start. `Keep` followed by `Read` would play the event.

**5. The way with an approval cannot sign.** `approve.mjs` takes no key. Who signs its file afterwards changes the SHA-256, and `LiveEvent` then refuses the module. The panel does both in one step.

**6. The older of two downloads can win.** `Keep` replaces a newer file with an older one, so a slow download, or an old signed file that somebody plays to the game, puts the phone back.

**Smaller:** `LiveEvent` has no timeout, no limit for the size and follows 32 redirects, where `UnityGame.cs` beside it has all three limits. The component follows redirects too. A phone that had the build for the test server keeps that server's module in the store's build. A player can change a module that was kept without a key.

## What a team has to know

- **A signature has no game, no server and no end.** One key for two games, or for the test server too, makes the files of one good for the other, when name and version fit. Take a key for each. Nothing takes a signed file back; only a higher lowest version does.
- **Sign each version number once.** Two different files with one name and version both pass, and a phone that has the first keeps it.
- **The clock of the phone decides** when an event of `DemoGame` begins and ends. The sample *Event* takes the time of the server; copy that part.
- **What a player can change on the phone:** gifts, coins and states of the sample, saved starts also of a signed module, and conversions of components, whose mark is a sum and no signature. The pages say it for the first three. I read the last one in the code and did not try it.
- **In a started module** stand the comments of the library, texts that nobody uses, and texts that the library had deleted. Folders, the user's name and the environment of the computer did not.

## What held

- Each single bit of a signed file changed, bytes in front or behind, no signature, another name, another version: refused.
- 1,500 strange modules with sections named `about` and `signature`, long forms of numbers and sizes that lie, signed by the team: C# read the team's name and version, or refused the file.
- The panel signs byte for byte as `tools/sign.mjs` does. By reading: the key goes into the page's memory as one that cannot be taken out again, and nowhere else.
- A kept module that the player changed, with a key or a SHA-256, also with a higher number or the mark of a checked file.
- A wrong module with the mark of a good one, without a key: it ended without harm.
- Eight files that are no `NAME.json`: no gift came of them.
- A key without a name, and a key with an unsigned file: the component takes nothing.

## What I did not try

- Unity's own downloads: redirects, compressed answers, caches. For redirects I looked whether the code sets a limit.
- A real phone with a full disk. A folder in the place of the lock stood for it.
- The mathematics of the curve, which waits for an expert.

## What became of it

Repaired the same day, points 2, 3 and 6 and three of the smaller ones:

- **2.** A file says its name and version, also without a key: `node tools/sign.mjs about coins 2 IN.wasm OUT.wasm`. With *Lowest Version* above 0 the component takes no file that says a lower one, another name or nothing. It keeps nothing then and asks again at the next start.
- **3.** `loader.Find("gift", 1, 1)` takes version 1 and no other, and `Keep` with the same end puts it in the place of 2. The script of `programmer.md` has to ask that way.
- **6.** `Keep` leaves a newer file that the game takes. The module of the older file is still given back, so this start runs it.
- A kept module of the component belongs to its server. It follows no redirect.
- Without a key nobody can tell that a player changed the kept file. The README says that now, and the test expects it.

Points 1, 4 and 5 and what is small in `LiveEvent` are still in [known.txt](../../test/AttackWay/known.txt).

Ran on these repairs: `test/check.sh` with 57 of 57, `test/mono.sh`, and `Use`, `Safety` and `Wasi` as IL2CPP code. Not tried in Unity itself: whether a download with `redirectLimit` 0 says in words of its own that the address sends on. On both phones it is `ConnectionError` with code 302.
