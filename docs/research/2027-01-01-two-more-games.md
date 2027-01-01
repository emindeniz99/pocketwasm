# Two more games: a tower to knock over, and sand to sort

2027-01-01. Two more games for the demo page, without pixel pictures: a tower in 3D that one turns around and knocks over, and a sorting game with something that does not mix in real life. This page was written before the code, and what came out stands below it.

## The tower: three ideas

1. **Over the edge.** A tower of wood, stone, glass and barrels stands on a round table high in the air. You turn the view with a finger and tap, and an iron ball flies to where you tapped. Everything has to go over the edge with few balls, but the small tree in its pot has to stay.
2. **The blasting crew.** You walk around a building and put three charges on it, then you press once. All of it comes down, or it does not. The thinking is before the bang, and nothing is to do while it falls.
3. **The egg comes down.** An egg lies on top of a tower. You tap blocks away, one after the other, and it has to reach the table whole. It is slow and careful, the opposite of smashing.

**The first one.** Each tap does something at once, and turning has a purpose: a tower is strong from one side and weak from another, and the tree stands behind something from most sides. Number 2 is one moment in a minute. Number 3 is a game that exists many times. From number 2 comes the barrel, which takes its neighbours with it. From number 3 comes the tree, which makes one careful.

## The sorting: what does not mix?

| | True? | How it looks and moves |
|---|---|---|
| Oil, water, syrup | they lie above each other by their weight, in one order only, and there is nothing to sort | good |
| Nuts on bolts | yes | a turn of a nut is the same each time, and many games have it |
| Beads on a rod | yes | they drop, and nothing pours |
| **Coloured sand in jars** | yes: people sell layers of sand in bottles as a souvenir. The top one slides first, and the others stay | it trickles, makes a heap with a slope of its own, and settles with a knock on the glass |

**Sand.** A layer stays a layer as long as nobody shakes the jar, so the game is close to the truth. And the surface of sand in a jar that leans is not level as that of water is: it slides only where it is steeper than some 30 degrees. One thing is easier than in reality: sand below the upper layer would begin to slide too when a jar lies nearly flat, and here it stays.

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

## What came out

**Both games play on the stand-in for Unity, and nobody has seen them in Unity yet.** The C# compiles with the compiler and the assemblies of Unity 6000.0, as editor and as player, with physics and without. [What somebody has to look at in a real Unity](../../unity/MAC.md#the-games-made-of-scripts), part 5.

| | Lines | What it has |
|---|---:|---|
| `topple.js` | 318 | eight towers, three stars, a bar that fills, glass that breaks, barrels that set each other off, a stop of a blink at the first hit |
| `sand.lua` | 457 | levels with 3 to 9 colours, undo, one jar more, a cork for a finished jar, two jars that pour at once |

**`world` has 19 functions.** The forms are made in code with edges that are cut off, for these take the light. Two small shaders make the picture, without a light, a shadow map or a texture: a shadow is the thing once more, pressed flat onto the table. Both games share one camera with the flat stage, which stands a metre before the eye, for with the Universal Render Pipeline a second camera would hide the first.

**`stage` has 32 functions and not 29:** `corners`, `join` and `finger`. Sand is a filling as `box` is one, and a colour can have two digits more for how much one sees of it.

### How much of a frame the scripts take

`test/ScriptGames/run.sh cost`, ten seconds of play, three runs on .NET. The machine had a load of 28 on 4 cores, so only the middle of the times means something. Steps are exact.

| | Arena, wave 10 | Topple | Sand, 9 colours |
|---|---:|---:|---:|
| Calls of the host for each frame | 2.9 | 4.6 | 10.9 |
| Steps of `frame()`, mean | 17,000 | 31,000 | 46,000 |
| the most in one frame | 68,000 | 128,000 | 344,000 |
| The script in a frame, in the middle | 0.07 ms | 0.12 ms | 0.23 ms |
| Things on the screen | 27 to 37 | 23, and 30 solid ones | 155 |

- **A phone ten to twenty times as slow would need 1 to 5 ms of a frame for the scripts,** of 16.7 at 60 and 8.3 at 120. No phone has measured it.
- **Sand works only while it pours.** With nobody at the screen its `frame` makes no call.
- **No frame came near the limit** of 5 million steps in 2,500 taps anywhere and in some hundred played towers: the test fails at a tenth of it.
- **What PhysX and the drawing take is not in it.** Nobody can tell before a real Unity runs it. 200 solid things are the most, and physics has 60 steps in a second with three in a frame at most.

### What it weighs

KB of 1,000 bytes, zipped, for ARM64 with Android's `-Os`, by the il2cpp of Unity 6000.0, machine code and metadata. [size.sh](2027-01-01-two-more-games/size.sh) measures it.

| The C# of the sample | Stripping Minimal | High |
|---|---:|---:|
| before both games | 112 | 104 |
| now, in a project without physics | 152 | 151 |
| now, with the world in 3D | 232 | 226 |

- **So both games cost an app 120 KB of C#.** Lists of numbers and of `Vector3`, and a function that no game used, were 34 KB more and are gone. Who copies the sample and wants no 3D leaves *Physics* out of the project and has 40 KB more than before.
- **PhysX itself is not in it, and nobody measured it here.** It is a part of Unity's own program, which is not there without an editor. A build of the demo page with all of Unity's modules, its shop and its analytics was [5.1 MB larger](2027-01-01-the-event-demo-in-unity.md) than one with what it needs, and physics was among them: so it is less than that, and we guess half a megabyte to one. The next build says it: the four files in `web/Build` beside those of before.
- A script is 5 to 6 KB, zipped.

### How the levels were checked

- **Each tower can be won.** The test puts [Jitter2](https://www.nuget.org/packages/Jitter2), a physics engine in C#, behind the stand-in for Unity. A player who stands opposite of a block and shoots at it wins each of the eight, and five of them with three stars, in at most twelve tries. Each tower also stands by itself for five seconds. Jitter2 is not PhysX: towers can tremble there that stand here.
- **Each of the first 200 levels of sand can be solved.** A solver that knows only the rules finds a way for each. The script deals from the number of the level, so they are the same on each phone. After level 200 nothing is proved.
- **Scripts change in the middle of a throw and of a pour.** The ball flies on from its place, and the sand runs on from its moment.

### What the tests found

1. **A force for each body keeps it awake.** Gravity for each thing by itself was simple, and with it `still()` would never have been true and a phone never idle. Unity has one gravity for all physics scenes, so the view sets it for the time of its own step and puts yours back.
2. **Each level left a table behind,** for only the host takes away what `build` made, and the script called `build` itself. After sixty levels there was no room for a tower.
3. **Things taken away in a frame still counted** when the script put as many new ones there.
4. **The last cork hung in the air:** the jars began to jump while it fell.
5. **Who tapped fast lost a tap,** because a jar was busy until its heap had sunk.

**24 faults planted by hand are noticed,** such as a blast that reaches all, a tree that may fall, an undo that does the same again or a jar that leaves the screen. Eight got through at first, and the tests for them were written then.

### What is not good

1. **The pictures of this report are not from Unity.** three.js drew them from the same numbers with the same two shaders, written once more in GLSL. Sharp edges of forms may look rougher in Unity, for `corners` smooths nothing.
2. **The build of the demo page has to be made anew before the two scripts get there.** An older build has no `world` and no `stage.corners`, and would show an error for both.
3. **How a hit feels** is set by numbers that nobody has felt with a finger.
4. **A part of a thing can have no part,** and nothing that is fixed can move. Both games need neither.
