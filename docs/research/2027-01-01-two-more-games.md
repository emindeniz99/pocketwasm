# Two more games: one that falls, one that pours

2027-01-01. The owner asked for a game in which a ball knocks a tower down, and for one in which colours are sorted by pouring. This page was written before the code, and what came out stands below it.

## The plan

**`topple.js`.** A tower stands on a table. Pull anywhere, let go, and a ball flies to it. What falls from the table or breaks counts: one star for half of it, two for most, three for all. Three balls for a level. Wood is light, glass breaks, stone is heavy, a red keg takes its neighbours with it.

**`juice.lua`.** Glasses with layers of juice. A tap takes one, a tap on another pours what fits. A glass of one kind gets its straw. Levels come from a seed and a solver has solved each one. Undo, and one glass more for who is stuck.

### Who does the physics?

Three ways, one algorithm, the same tower of 24 blocks and a ball. Each is measured before one is chosen:

| | For it | Against it |
|---|---|---|
| in the script | nothing new in the app | our own guide says: no heavy work in each frame |
| a small solver in the C# of the sample | fast, and the script says once what falls | it has to be in the app from the first day |
| a module in C beside the script | can come after the release | interpreted, and a second file to build and to load |

Unity's own Physics2D is a fourth. It is not tried here: the sample wants no module of Unity that a project can lack, and a test without Unity could not play the game.

**The limit:** a Moto G Play takes [about ten times as long in a frame](2026-12-26-what-a-frame-holds.md) as this machine. At 60 frames in a second physics may have a third of a frame there, 5 ms, so half a millisecond here.

### What the stage lacks

- a body for a thing, gravity, a push, a list of knocks, and whether all lie still
- where the finger is while it is down
- a thing with corners of its own: juice in a glass that leans has a level top, and a rubber band goes from here to there
