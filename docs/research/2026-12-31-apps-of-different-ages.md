# A plan: one script for apps of different ages

**Built on 2026-12-31 and 2027-01-01,** and [this is how to use it](../new-version.md#a-new-version-of-the-app). Two sentences below turned out wrong: [what was found](2026-12-31-types-that-know-old-apps.md#what-was-found-for-old-apps). Number 6 has [a page of its own](2026-12-31-plugins-that-ask.md). The owner of the project decided on 2026-12-31 what this page says. The question came from iOS: there, code asks `if #available(iOS 17, *)`, and the compiler complains when somebody forgets it. Players update an app for months, and a script on a server meets all of its versions.

## What works today

Tried on 2026-12-31 with the engines of the package, a class `Game` without the method `Gift`, and scripts that want it:

| In the script | JavaScript | Lua |
|---|---|---|
| `if (game.gift) …`, `if game.gift then …` | takes the other way | takes the other way |
| `game.gift?.(5)` | does nothing | |
| the same for an object, `hero.fly` | `undefined` | `nil` |
| `game.gift(5)` without a question | `TypeError: not a function` | `attempt to call a nil value (field 'gift')` |
| one argument more than the old app knows | is dropped | is dropped |
| one field more in a struct than the old app knows | is dropped | is dropped |
| a field left out that a new app has, `int` | error: has no price | the same |
| a field left out that a new app has, `int?` | is null | is null |
| a case of an enum that the old app does not know | error that lists the known ones | the same |

So asking for the function itself works, in each app that is out. It is better than asking for a number, for nobody can write the wrong number. A plugin in Rust, C, Go or Kotlin cannot ask: it does not start when a function is missing. With the kit for live games the old app keeps the version before.

**What is missing is somebody who reminds you.**

## What it shall do

1. **Each release keeps what it offered.** A release build writes `game.wit`, the one description from which every language gets its types, into a folder with the version of the app. The folder goes into git. In the settings stands the oldest version that still counts.
2. **All type files know all versions that count.** They have each member that any of these apps has:
   - a member that some do not have may be missing: `gift?(count: number): void` in TypeScript, `fun(count: integer)?` in LuaCATS. So the editor draws a red line below a call without a question;
   - a member that the newest app no longer has stays, marked as deprecated. Without that nobody could write the other way for the old app;
   - the text above it says since when, and until when.
3. **`[Since("1.3")]` in C# for who wants to see it there.** It is not needed. It wins where the folder knows nothing, such as in the first release that uses this. Where both speak and disagree, the build says so.
4. **The release build compares with the versions before,** and says what breaks scripts that are out: a method that is gone or has other arguments (give the new one a new name), a field of a struct that is new and not optional (write `int?`), a case of an enum that is gone.
5. **Before an upload a check runs each script against each version that counts.** For each one the types are written so that only what this app lacks may be missing. When a script passes, this app can have it. What happens to an app for which it does not pass is a setting:

   | | |
   |---|---|
   | `keep`, the default | this app goes on with the script that it has, and the newer ones get the new one |
   | `stop` | nothing is uploaded |
   | `warn` | everybody gets it |

6. **Plugins in Rust, C, C++, Go and Kotlin can ask too:** `if game::has_gift()`. Two small things in the app make that possible, and they have to be there from its first day: a question "do you have this function", and a plugin that says of a function "may be missing" starts without it. Such a function ends the plugin with a clear error when somebody calls it without asking.

## What it cannot see

- A name that a script puts together while it runs, `game['gi' + 'ft']`.
- A function that means something else with the same types. A new name is the only help.
- Lua without LuaLS on the computer. Then a simple search for `game.name` has to do, and says that it is one.

## In which order

1. The two things in the app for compiled plugins, for they cannot come later.
2. Type files that write themselves after each compile, and scripts in TypeScript that Unity and the tools turn into JavaScript.
3. The folder with the versions, the types that know them, and the comparison at a release.
4. The check before an upload with its three ways.
