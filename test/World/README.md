# A simulated world

Studios, servers and phones that all follow from one number. The C# is the real one: `UnityEvents`, `UnityGame`, `EventHost`, `Loader`, the core and the events of the templates. Only what comes from outside is made: the clock, chance, the disk, the network, the player, the team, and the end of the app.

```sh
test/World/run.sh                     # 100,000 player days, some two and a half minutes on four cores
SEED=5000 test/World/run.sh 300000    # other worlds, and more of them
test/World/run.sh play 12/7           # player 7 of world 12 again, with a diary
test/World/run.sh smaller 12/7        # the same with all taken out that the fault does not need
test/World/faults.py                  # plants 14 faults, and says which promise each one broke
```

A broken promise prints the line that plays it again. `test/check.sh safety` runs 14,400 days of the same 16 worlds each time.

## What can happen

| | |
|---|---|
| Clock | hours or months wrong, changed while the app runs, a day that ends while the app is open; a phone whose clock of the app stands still while it sleeps |
| Network | gone, lost, up to 200 seconds late so that answers change places, cut in the middle with and without an error, an answer that is three days old, the page of a hotel, a server that is ill, no header `Date` |
| Disk | full in the middle of a write; a file that another program holds; one bit wrong, cut or gone; without power, each file that was not flushed is there, not there, cut, or has holes |
| App | killed while it does any one thing to the disk, taken away without a word, put away for hours, updated on some day or never, an old one put back |
| Studio | new versions while the old one runs, back to an older one, taken back, the same event again, two people with one number, `{"stop":true}`, half an upload |
| Wrong orders | no signature, another game, another channel, a wrong sum, a module that is not there, a date that is none, half a text, another name, a form of a later version |

A world has thirty days, a studio with 15 to 30 steps, and thirty players. One of four has a phone on which nothing goes wrong, and one of four a bad life.

## The promises

After each step:

- Coins are never below zero.
- One window at a time.
- An event is on from its begin to its end, by the clock of the server once that has spoken.
- Only what the studio said is on the screen: no wrong order, none that is not there yet.
- A phone never goes back to an older order. Of two orders with one number the first stays.
- A stop ends all events, and an event that is taken back is over. Nothing of it stays on the screen.
- No event begins without the server.
- The clock of the server counts, whatever that of the phone says.
- An event that did not begin changes nothing.
- No exception reaches the game.

At each start:

- What was saved is there: the last text, or the one that was on its way when the app ended.
- A damaged file is never taken for a good one.
- No reward twice. None is lost that the player saw. Coins are what was given and paid.

After a start in which nothing went wrong, whatever went wrong before:

- A good event is there for everybody, also in the old app, and whatever else lies on the server.
- What an event has noted as given, the player has. What is paid is there.

## The files

| File | |
|---|---|
| `Outside.cs` | `File`, `FileStream`, `Guid`, `DateTime` and the check of signatures, under the names of .NET and in no namespace. So the compiler takes them for the sources of the core and the sample, which have no line for this test |
| `Plan.cs` | what happens, as data, from a seed. A part can be taken out and the rest stays as it is |
| `Server.cs` | what lies on the server at each moment |
| `Phone.cs` | a game on `UnityGame` with the bag of `DemoGame`, and what its player remembers |
| `World.cs` | the life of one phone, and the promises |
| `Program.cs` | many worlds, one again, or a smaller one |
| `modules.mjs` | the events: five templates, and four small scripts of which two are wrong |

## What is not in it

- **A signature is a sum here.** `test/Signatures` and `test/Month` have the real one.
- **An event that never ends.** Its 20 million steps would take most of the time. `test/AttackGuests2` and `test/AttackTools` have it.
- **Two phones of one player,** and a server that keeps the bag: `test/Month`.
- **An app with an older engine.** The old app here has the engine of today and none of the building blocks. `test/Versions` lets files of older engines meet new ones.
- **Plugins of `LivePlugins`** and the saves of `WasmBehaviour`.
- **An app that has no memory left** ends here, and nothing else happens. IL2CPP and a phone are not in it at all.
- **One frame is up to 8 seconds long,** and a player who comes once a day stays for a dozen of them.
