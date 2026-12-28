# Plugins of others

Your game runs plugins and scripts that somebody else wrote: a partner, a team that you do not know, or players. This page says what the engine holds them to, and what stays your work. For plugins of your own team you need none of it.

1. **Give each of them a store of its own,** with limits: [one store or many](stores.md).
2. **Give them a class of their own** with what they may do and nothing else. There are no rights within a class.
3. **Check who sent the file,** when it comes over a network: [signed modules](use.md#modules-from-a-server), [in Unity](../unity/server.md).
4. **Read [the day for security](security-check.md)** before a product depends on it. It says what tests show and what nobody has looked at.

## What a plugin or script can do

It can call the public members of [your class](guests.md) and nothing else, and it reaches its own memory only.

- **An object of the game is a number.** C# keeps a table for each guest and compares the type at each use. A number that the guest does not hold ends in a trap or, for scripts, in an error. A compiled plugin gets each number once, also after a saved state, so an old one never means another object.
- **A script that forgets an object lets it go:** the engine's collector tells C#. C# counts how often it sent an object, so one that comes back at that moment stays. `MostObjects` is 10,000. When there are a quarter more, C# asks the engine to collect. If more than 10,000 stay, the call fails.
- **Scripts may wait for 10,000 answers at a time,** `MostQuestions`. One more is an error, and your method is not called.
- **What the arguments of a call take in C# is limited** by `MostBytes`, 16 MB. Lengths and places are checked before C# makes anything, and copies cost fuel.
- **A wrong value is an error with its place:** `pay: argument 1 should be a whole number from -2147483648 to 2147483647 and is a text`.

## What stays your work

- **Check numbers as if they came from the network.** `Pay(-5)` reaches your method.
- **The message of your exception reaches the script.** Put no paths or keys into it.
- **An exception costs a script or plugin 5,000 steps,** about the time that it takes.
- **The time that your method takes costs no fuel.** A method with a count as an argument needs a limit of its own.
- **Do not give them the game's database.** With [`db.rows`](sql.md) a guest reads every table, and one query can stop the game for as long as your wrapper lets it run. Give a method that answers the question.
- **Give an object only to who may use all of it.** A script of a player that gets a `Hero` can call each member of `Hero`.
