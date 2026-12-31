# Three small things for a live game: skip, last calls, SQL

*2026-12-28. What was chosen, what it costs, and what an app needs from its first day. Sizes are zipped, IL2CPP.*

| | Advice | The game writes | Costs | In the app from the first day? |
|---|---|---|---|---|
| **Skip:** an app passes over a plugin that wants what it lacks | built | nothing: `publish.mjs` reads the list out of the file | 0.2 KB with *Minimal*, nothing with *High* (x64) | **yes** |
| **Last calls** in the report of a failure | built, small | nothing, or names in *Hidden* | 5 to 9 KB in a game that takes the kit (ARM64, -Os). Others: nothing with *High*, 1 to 1.5 KB with *Minimal* (x64, -O3). 19 ns a call, no garbage | **yes** |
| **SQL** for scripts | an example on a page | its own class, some 40 lines | what the class weighs | yes, as each function of the game |

**Skip.** The plugin writes nothing either. Without the list each phone tried such a file twice and sent a report for something that is nobody's fault. An app that is out already cannot learn it, so it goes into the first one. [How it works](../live-game.md#apps-of-different-ages)

**Last calls.** The place of a failure says where, and the calls say why: `game.pay -30 # = -29`. The safe default is that a value has to be harmless by its kind: a text is only its length, a number above 999,999 is `#`, and one with a point keeps three digits. So a name, an e-mail, a purchase token or a place on the map cannot get in, also when nobody thought of it. A short code or an age can, and *Hidden* takes its function out. Names of functions are always there. [How it looks](../live-game.md#read-the-reports)

**SQL.** A search in 10,000 rows takes 0.7 ms in SQLite and 102 ms in a script, so the need is real. A method such as `HeroesAbove(level)` solves it when the question is known today. SQL is for the questions of next year, for the team's own scripts. A class of ours would be 364 lines to keep for years (built, measured and taken out: 086c58624), and the game knows its wrapper better. [The page](../sql.md)

**To play a failure again on a computer,** later. A module has no other source than its imports, so the same file with the same answers does the same. An app would have to record: each answer in full since the start or since the last `Remember`, with what the game wrote into the memory; the calls of the game with their arguments, in their order; the state of that `Remember`; and the versions of the engine and the plugin. Time and random numbers are answers too, so they need nothing of their own when a plugin gets both from the game. Texts are needed in full, so this holds what a player wrote: it is for test phones and for players who agreed, and never the default. Not measured: at 10 to 20 bytes a call, 100 calls a frame would be some 5 MB a minute, so it needs a `Remember` each minute, or a limit. The report leaves room: it is JSON, today's tools pass over a field that they do not know, and `last` stays the short form beside a later `record`. The recording can be a second function for `Imports.Each`, which is in the engine from the first day. An app that does not have the recording can never send one.
