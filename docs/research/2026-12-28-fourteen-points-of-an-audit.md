# Fourteen points of an audit, held against the tests

2026-12-28. Another assistant wrote down what an audit of the core should look at, without having looked itself. This page says for each point what is there already. **One gap was real: two ticks together were compiled only in Tiny, Full and the smallest build.** The good questions are in [the text for the review from outside](../ask-for-a-review.md) now.

| Point | What there is | |
|---|---|---|
| The whole core, and how its parts meet | [two reviews](2026-12-28-second-review.md) by somebody who did not write it, one after the other | for the review from outside again |
| Code that is not needed | [some 40 checks were tried without](../decisions.md#not-built-and-why), and 5 of them were needed | a second text for the reviewer |
| Places without a check of the array | `tools/checks.py` keeps the list, each place with its reason. `test/Sanitizers/run.sh` runs programs of il2cpp with clang's AddressSanitizer | there |
| The file of a module can change after the check | the constructor says not to. Who does it harms the module itself and those in its store, and never C#: modules that nobody checked are tested for that. A copy would take the size of the file once more, 0.8 MB for QuickJS and more for Python, at the moment when a small phone has the least room | stays |
| Modules in one store that see each other's numbers | [stores.md](../stores.md) says so, and each component in Unity has a store of its own | stays |
| Memory that ends in the middle | `test/NoMemory` lets each array fail, one after the other, and looks at what runs afterwards | there |
| Fuel outside of the main loop | `test/Attack` and `test/Safety` have hostile files, and a check of the time for each byte | there, and a question for the reviewer |
| What holds the last reference | the second review found the last faults of this kind, [repaired](2026-12-28-second-review.md) | a question for the reviewer |
| The compiler's shortcuts | random modules against V8, the official tests, 577 planted faults in the core, none missed | there |
| **Mixes of ticks** | 72 builds, each tick alone in and out, and they are only compiled | **a test for each pair, in work** |
| Tests that pass without testing | planted faults. The places of three of them had moved, and the script checks all places at its start since then | there |
| Ed25519 | off when nobody ticks it, and waits for an expert | known |
