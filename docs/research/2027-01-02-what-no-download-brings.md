# What no download brings

2027-01-02, for 0.1.0. An app stays on phones for years. Plugins, scripts and their engines come from a server, and the app itself does not change. This was the fourth look for what such an app would lack. The code and the pages were read, and nothing was run.

**Three things were missing, and two of them had one cause: the component of Unity kept its folder and its numbers to itself.** `test/Later` had proven that a game gets everything later, with a game that wrote its own C# for files and sleep. A game with the component and the kit alone, which is the way that the guides show, got neither.

## What was decided

The owner chose on the same day, by one rule: whoever writes the plugin makes the game, so trust them, and close no door.

| | What was missing | What was decided |
|---|---|---|
| 1 | **A folder for plugins.** The component made `Services` without one, so no later plugin could keep a file. *Tiny* had the 10 KB of code for it all the same | built: [each plugin has one](../../unity/settings.md#in-the-component), with no C# of the game |
| 2 | **Numbers that stay as on the day of the release:** requests in a minute, bytes, milliseconds of a frame, how deep calls go, how often the kit looks | built: [the plan can set each](../live-game.md#the-limits-of-a-plugin), and requests have [no limit at first](../components.md#no-limits-at-first) |
| 3 | **Joining:** a plugin that writes code for itself while it runs. It is off in *Tiny*, and the component never gives it | chosen too, and built by itself. This page does not say how it came out |
| 4 | **A sleep.** [The page of promises](../doors.md) says that the game goes on, and in the component it ended at once | built: a program that sleeps waits by itself |

A game with nothing but the component and the kit is now [a part of `test/Later`](../../test/Later/kit/Kit.cs). With the code of before it says `No such file or directory`, and its frames stand still while a Go program sleeps.

## What only the game can give

These need no engine and no download can add them. They are in [the list before a release](../live-game.md#functions-to-give-before-the-release) now: a picture from bytes, sound, where the fingers are, the word for one player, what the app may ask the phone for, and parts of Unity that only a later asset bundle uses.

## What was looked at and left out

- **Real threads** are still the one door that is known to be closed. The standard goes another way for now: threads by turns, which fit [the stacks](../stacks.md) that an app has.
- **WASI after 0.3** is made of modules that a server can replace.
- **Newer instructions,** such as stack switching, wide arithmetic and compact imports: [`tools/lower`](../../tools/lower/README.md) translates them before the upload.
- **A newer engine inside of the old one** would need nothing of the app. Nobody has measured it on a phone, and it would be many times slower.
- **A new SDK** for ads, purchases or consent needs an update in any app.
- **Plugins as differences:** they are small, and stay on the phone.

## What is only supposed

That a game will want item 3, and how large each item would be: the report guessed 0.5 to 1 KB for the folder and 0.4 for the numbers. What it came to is in [the sizes](../sizes.md).
