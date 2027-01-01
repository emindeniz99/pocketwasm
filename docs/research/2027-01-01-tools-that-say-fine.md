# Tools that said "fine" and had not looked

2027-01-01. A review before the first release looked for places where a tool for developers answers "all is well" although it did not look, or writes where it must not. It named twelve. All twelve were real. Each has a test now that failed before its repair.

## What was wrong, and what it is now

| | What a trial showed | Now |
|---|---|---|
| 1. [tools/apps](../../tools/apps/README.md) and the compiler of TypeScript | every script "fits" when one file had a mistake in its text, when `tsconfig.json` had an old option, `noCheck` or a list without the scripts, and when the compiler broke at its start | the tool writes settings of its own and reads how the program ended |
| 2. The same with the language server of Lua and pyright | `.luarc.json` and `pyrightconfig.json` switched off what matters. A mistake in the text of a script was no matter either | the same. A script with such a mistake "could not be checked", and the line says why |
| 3. The simple search | `const g = game`, `const { gift } = game`, `game['gift']`, `globalThis.game`, a `game` of the script's own: no line, and "fits" | it follows the plain forms. Every other use of the class is a line, and the script does not fit |
| 4. Comments and questions | `@ts-nocheck`, `@ts-ignore`, `---@diagnostic disable` and `# type: ignore` hid what an old app lacks. `if item.gift` or the word `"gift"` anywhere counted as a question about `game.gift` | the programs get the scripts without these comments, and a question has to be about the thing itself |
| 5. The files for editors inside the game | a line of a comment that was `#endif` ended the `#if` around them. What followed was C# in the finished game | each file is a text on one line of C# |
| 6. `typescript.wasm` | `import { type A } from './日本'; export {}; let x = 1` became `expo;          x = 1`, without an error | the pieces go from the last to the first. The column of a mistake is right behind an emoji too |
| 7. Files of somebody's own | a `game.d.ts` that a developer wrote was written over, by Unity, by `GuestFiles.Write` and by `apps keep` | only a file with *Made from* at its top is. An error names the other one |
| 8. `game.pyi` | five quotes in a comment ended the text around it, and no editor could read the file | quotes that stand together are escaped |
| 9. Two scripts, one file | `shop.js` and `shop.ts` both became `shop.js`. The last one won | an error names both |
| 10. A script from another folder | went to `upload/other/x.js`, where no app looks, and "fits" | an error |
| 11. An upload that breaks | left an app with half of the new scripts. A class or an app called `../../x`, in a file that somebody had changed, wrote outside of the folder | all files are written beside the old ones first. Names are looked at before they become a path |
| 12. `publish.mjs` of [the live game](../live-game.md) | a plan that became too long stopped it behind the signed file. The next try said that the number is taken | it checks all, and then writes |

## How the tool knows that a program looked

It puts one file more beside the scripts, with a name that nobody has and a wrong member on each class of the game. A program that does not find all of them has not looked at the types, whatever the reason is, and then its scripts "could not be checked". That counts as "does not fit". It found a case that nobody had thought of: a file of types that allows every member, `---@field [string] any`.

pyright also says how many files it read, and the tool compares. The language server of Lua leaves out files of more than 500 KB without a word. The settings of the tool lift that.

## What the simple search does not do

It is no parser, and it stays small enough for Unity to run after each save. [What it does not see](../../tools/apps/README.md#the-simple-search) is a list now. Two sides of that were measured:

- **No false alarm.** The scripts of the samples, the pages and the demo get no new line when an older game lacks something that they do not use. The test looks at them each time.
- **Time.** The first version went over the blanks of a long comment again from each of them, and did not end with a script of 750 KB. Now a script of 1 MB takes 0.2 to 7 seconds and one of a quarter of that about a quarter, in .NET on x64 while other work ran: long comments, 77,000 wrong lines, 80,000 wrong names, 50,000 names one after the other, and nothing but brackets, quotes or backticks. The slowest is a script that says `game` 200,000 times. That took 19 seconds.

[The forms](../../tools/apps/test/test.mjs) that count as right or as missing ran in a real app of the older age too, and the app said the same.

## What stays open

- An editor draws its lines with the settings of the project. Only the look before an upload has its own.
- A question can still come too late or say the opposite: `if (!game.gift) game.gift(5)`. A search without the order of a program cannot know.
- No real Unity has run the repairs. Its compiler took them, and the stand-in for Unity played them.
