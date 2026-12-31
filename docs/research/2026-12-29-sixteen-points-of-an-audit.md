# Sixteen points of an audit, tried on the code

2026-12-29. Another assistant read the core at c455a2aa9 and sent sixteen points: five name a place in the code, the others say what an audit has to look at. This page says what became of the five. **All of them are true. Four are repaired, one stays and is written down now.** None gave a module something that it must not have. One could hold a load for more than a minute, in a build with the proposals that can still change, which no game has unless its team defines `WASM_PROPOSALS`.

| The point | What we saw | Now |
|---|---|---|
| Each empty environment of a module copied the list of all before it, and cost nothing (`NewCode.cs`, only with `WASM_PROPOSALS`) | 800 KB with 200,000 of them took 75 s to read | 0.09 s, and each one counts |
| `func.new` counted its code before the check, and wrong code stayed counted (the same builds) | 100 tries with 6 wrong bytes: 103,800 bytes gone from the limit of the module itself | counted when it is there |
| `Store.Reach` made the places for waiting calls before it asked the limit | twice as many places as were counted, 98 KB with 8,192 calls. More tries added nothing, and the store went on | the limit first |
| A group of types was counted before it was whole (`TypeList.Add`) | read, not shown: it takes a device without memory in the middle, or a million types in one store | counts when it is whole |
| A start that fails leaves its memory counted in the store | a module of one page that traps in its start function: 66 KB for each try, so 252 tries fill 16 MB | **stays:** the standard lets others hold what a failed start has made. The component in Unity takes a new store for each try. [stores.md](../stores.md) says it |

One more came out of its question about fuel: `Joiner` looked at each waiting stack for each module that shall leave, and stacks without a call cost nothing. Each costs a step now.

**The other points** ask for what [the list of the day before](2026-12-28-fourteen-points-of-an-audit.md) asked: the unchecked places, the file that can change after the check, the kept code, the compiler's shortcuts, code that is not needed. Two of its ideas are in [the text for the review from outside](../ask-for-a-review.md) now: whether something is counted that is not there after each "no", and a table that says of each file whether every line was read. It is right that our own two reviews did not read all files line by line, and that a proof about a model is no proof about each line of C#: [numbers.md](../../proof/numbers.md) says which are proven.

Three tests in `test/Safety` fail on the core of the day before, and five planted faults stand for the repairs.
