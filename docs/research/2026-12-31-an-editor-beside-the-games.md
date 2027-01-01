# An editor beside the games, that knows what the game gives

2026-12-31. The games of [the page to try PocketWasm](../../tools/page/README.md) had a plain field for their scripts. This page says what stands there now, how large it is, and what was not tried.

![TypeScript beside the arena: a wrong type is marked, and a line above the call says what it wants](2026-12-31-an-editor-beside-the-games/typescript.jpg)

## What is there

Suggestions with descriptions in JavaScript, TypeScript and Lua, games in TypeScript, Monaco as a switch, and a button to share a script. [The table](../../tools/page/README.md#the-editor) says what each language has. The page with scripts has the same editor.

## Size

Zipped with gzip, from the test of the page:

| | |
|---|---:|
| more on a first visit to the games | 171 KB |
| with the first letter in JavaScript or TypeScript | 1.09 MB |
| with the switch to Monaco | 1.28 MB |

**Monaco has no TypeScript of its own here.** Its package brings one, and all of it would be 1.6 MB. Both editors ask the same worker instead, so they say the same, and only one TypeScript loads. What VS Code has beyond that, such as *Go to definition* and *Rename*, is not there.

**How long somebody waits,** three times in Chromium, a server on the same machine, a load of 6 on 4 cores from other work ([the program](2026-12-31-an-editor-beside-the-games/wait.mjs)):

| | ms |
|---|---:|
| from the first letters to the first words, with TypeScript loading | 1,071 to 1,979 |
| the next words | 225 to 236 |
| from the switch to Monaco | 594 to 832 |

## Unity is not needed for a change of the page or a script

The build of Unity has the page with the names of its files in it. `tools/page/template.mjs` reads those names and fills today's page with them. The scripts of the games go into the page too, and the game takes any script with any name. Two new games, a board and a quiz, ran that way in a build that does not know them, also after an endless loop.

## On a phone

![The words stand above the keyboard, in both editors](2026-12-31-an-editor-beside-the-games/phone.jpg)

The keyboard lies over the page, and only `visualViewport` hears of it. The editor gets no higher than what is left. A list of words that asks the window for its height stands behind the keyboard: that was so in the first pictures at 664 points, the height that Safari leaves, and not at 844. **Look at a phone page at both heights.**

## What the tests found

- A game from the cache of the browser was there before the editor. The page waits for its modules now.
- A text that somebody wrote just before they went to another tab was lost, in the plain field too.
- TypeScript proposes in JavaScript each name of the file behind `stage.`. Those are left out when there is something that fits.

31 faults were planted by hand into the editor and the template, and a check noticed each.

## Not tried

- **A real phone or tablet.** The keyboard was a stand-in that gives `visualViewport` less height, in Chromium with the size and the touch of a phone. How Safari moves the page when its keyboard opens is the thing to look at first, and whether a cheap phone has room for TypeScript beside a game.
- **Firefox and WebKit.** They were not on this machine.
- **Monaco with a finger.** It was tapped by a program. Its makers do not support phones.
