# A new version of the core

2026-12-27, on the core at `21d1edc00`. A team updates this package. Every file that the version before left on phones, on the server and in the project meets the new one, and the other way round for a team that goes back. Is each read rightly, known as foreign, or taken for something that it is not?

[test/Versions](../../test/Versions/README.md) makes thirteen next versions of the core out of copies and lets each meet the files of the other, on .NET 10. [docs/versions.md](../versions.md) is the page for ourselves that came out of it. No phone and no Unity editor has run this.

## What held

**Nothing inside of the core reaches a file.** Other numbers for operations, another layout of registers, a field more in `Limits`, no collector, no validator: every state, kept module, saved start and folder of `Services` was read rightly in both directions. Another QuickJS or a class with one more member makes a saved start begin anew by itself. A later form of the files of `Services` is an error that says so, and the files stay.

## What broke, the worst first

**1. An engine for scripts and a `ScriptHost` of different versions misread each other.** A team keeps `quickjs.wasm` on its server, and the bridge gets one kind of value more. Nothing said which form the engine speaks. A list came as bytes, and in the other direction as an object. In my trial each ended in an error, but one that blames the script: `row: argument 1 should be a list and is bytes`. *Repaired without a byte:* the engine asks for functions of a module `guest`. That name is the number now, the next form is `guest-2`, and an engine of another form ends at its start with a line that says it is for another version of the package.

**2. A kept module that nobody checks again ends in the middle of the game.** An app gets smaller and leaves SIMD out. A module from the version before is on the phone with the mark "checked". It starts, and ends minutes later in the one function that has a vector. The same file as a download is refused at once. So it is with a validator that has learnt to refuse more. The mark was the number 2, which somebody had to raise by hand and nobody had thought of. *Repaired without a byte:* the mark is a sum of the validator's code, which `tools/forms.py` writes, with the ticks in it.

**3. A game passes over what it does not know in an order.** The next version of the orders has a limit, such as gifts in a week. Every game that is in the stores by then would begin the event without the limit, and say nothing. Old games cannot learn that later, so it had to come before the first release. *Repaired, two lines in `EventHost`:* an event that names a function which the game lacks does not begin. An order of a later form names `order-2` there.

**4. Unity keeps what an old validator said.** The importer checks a `.wasm` file of the project once, and Unity did it again only when a tick changed. A new version of the package did not count. *Repaired:* the number that the compiler gives the package's code counts too. It is in the editor only. Not seen in a real editor.

**5. C# that `to-csharp` wrote for a version before** compiles as long as the names are the same, whatever they mean by then. *Repaired:* it names `Compiled.Form1`. With another form the compiler stops there, and the line says to run the tool again.

**6. A profile for `to-csharp` has numbers of functions and not of which module.** With another QuickJS the tool would have compiled other functions than those that take the time, and the game would only be slow. *Repaired:* its first line is a sum of the module.

**7. The version of a saved start was a number to remember** for whoever loads a library in it. *Repaired:* `SavedStart.VersionOf(library)`.

**8. A form that nobody has any more was still read.** Kept files of before 2026-12-26 had no sign at their front, and only our own trial apps wrote them. Two faults of our list were about them. *Taken out,* so each kept file says its form.

## What fails now when somebody forgets

`before/1` in `test/Versions` has files that today's core left, a translated module with objects and an event. They stay for ever. I changed a form and kept its name, seven times: six ended in `WRONG`. The first files were too tame and let four through; an event with short texts and a module that makes 48 MB of garbage see more. The seventh, another place for the list of pages in the heap of translated modules, only keeps C# from freeing something. `tools/forms.py` stops for that one, because the code changed.

In an IL2CPP program for x64 with `-Os` the core with saved starts takes 160,133 bytes, zipped, and took 160,217.

## Larger, and not done

| | What it brings | What it costs |
|---|---|---|
| a sum for each `[Guest]` struct in the files for plugins | a plugin whose struct changed is refused, and does not take the price for the count | somebody works on it, see [the release](2026-12-27-the-team-ships.md). An import and a compare for each struct |
| `Services` reads the form before when `WFS2` comes | a player keeps their files | not before there is a `WFS2`: about as much code in `files.wasm` as reading has now |
| a test with the `JzScript.cs` of the last release | events of a new JZ in old games. Today `forms.py` asks somebody to try it | needs a release first |

## Not looked at

Components that the converter made, and their list of types; the module of `plugins/signatures`; Python's engine; a key that a team changes; two versions of the package in one project.
