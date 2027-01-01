# Two more games: a tower to knock over, and sand to sort

2027-01-01. The owner asked for a smash game and for a sorting game. He then said: no pixel pictures this time, the first one in 3D that one can turn, the second one with something that does not mix in real life. This page was written before the code, and what came out stands below it.

## The tower: three ideas

1. **Over the edge.** A tower of wood, stone, glass and barrels stands on a round table high in the air. You turn the view with a finger and tap, and an iron ball flies to where you tapped. Everything has to go over the edge with few balls, but the small tree in its pot has to stay.
2. **The blasting crew.** You walk around a building and put three charges on it, then you press once. All of it comes down, or it does not. The thinking is before the bang, and nothing is to do while it falls.
3. **The egg comes down.** An egg lies on top of a tower. You tap blocks away, one after the other, and it has to reach the table whole. It is slow and careful, the opposite of smashing.

**The first one.** It was asked for, each tap does something at once, and turning has a purpose: a tower is strong from one side and weak from another, and the tree stands behind something from most sides. Number 2 is one moment in a minute. Number 3 is a game that exists many times. From number 2 comes the barrel, which takes its neighbours with it. From number 3 comes the tree, which makes one careful.

## The sorting: what does not mix?

| | True? | How it looks and moves |
|---|---|---|
| Oil, water, syrup | they lie above each other by their weight, in one order only, and there is nothing to sort | good |
| Nuts on bolts | yes | a turn of a nut is the same each time, and many games have it |
| Beads on a rod | yes | they drop, and nothing pours |
| **Coloured sand in jars** | yes: people sell layers of sand in bottles as a souvenir. The top one slides first, and the others stay | it trickles, makes a heap with a slope of its own, and settles with a knock on the glass |

**Sand.** A layer stays a layer as long as nobody shakes the jar, so the game tells no lie. And the surface of sand in a jar that leans is not level as that of water is: it slides only where it is steeper than some 30 degrees.

## Who does the heavy work?

**Unity's own physics, and the script has the rules.** An interpreter is not for a solver in each frame, and that was measured before: 20 boxes in 3D take [1.3 ms here in Box3D](2026-12-26-physics-in-3d.md), and a cheap phone takes [about ten times as long in a frame](2026-12-26-what-a-frame-holds.md) as this machine. That is a whole frame at 60 in a second. A game that has Unity has PhysX. So a script says once what there is and how heavy it is, and hears once in a frame who was hit and what fell.

| | For it | Against it |
|---|---|---|
| a solver in the script | nothing new in the app | each frame of it costs a hundred times as much as the rules |
| a compiled plugin for physics | can come after the release of an app that has none | interpreted too, and a file of hundreds of KB |
| **PhysX, behind a class for scripts** | fast, and what a studio does | has to be in the app from the first day |

## What scripts need for it

- **`world`**, a second class beside `stage`: things in 3D with a form, a size and a material, a push, a blast, where one looks from, what lies under the finger, who was hit, what lies still. `stage` stays in front of it for texts, buttons, sounds and the finger.
- **For `stage`**, each useful to other games too: a form with corners and colours of its own, a thing that goes along with another one, where the finger is now, and a filling that looks like sand.

Both games are in the sample *Script games* and not in samples of their own: the change of a script while it plays, `tools/live`, the page and the saved data are the same.
