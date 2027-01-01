# Topple and Sand in a real Unity

2027-01-01, main at d51bebec with the repairs of `feat/unity-2021.3`. Unity 2021.3.45f2 and 2022.3.62f3 on a Mac, the editor without a window, the Built-in Render Pipeline, Metal. A script played: it looked for the blocks, tapped through the command `touch`, measured the bodies and took the pictures.

**Both games run, and look as they were drawn.** All of the sample compiles in both versions without a warning, shaders too, and nothing is pink. **Two things were wrong in Topple, and no test could see them:** level 2 fell by itself, and no tower ever slept. Both are repaired.

![All eight levels, ten seconds after they were made](2027-01-01-topple-and-sand-in-unity/topple-all-levels.avif)

## Topple

| | |
|---|---|
| does each tower stand? | with the repair all eight do: after ten seconds no block is farther than 0.01 m from its place |
| does the ball fly to the finger? | six taps in each version, in a tall picture and in a wide one, at the left, the middle and the right of the tower: the middle of the ball, whose radius is 0.45, came within 0.2 m of the place under the finger |
| an endless loop in `frame` | stopped after 5 million steps with a red line, and the tower stands |
| a script in a frame | 0.2 ms on an M2 Pro |

Five balls, each on the block that is nearest to the middle of what is left. It is no clever player, and physics differ from one run to the next:

| level | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|---|
| 2021.3 | 3 stars | 3 | 3 | 3 | the tree fell | 2 | 2 | 1 |
| 2022.3 | 3 stars | 3 | 3 | the tree fell | the tree fell | 3 | 2 | the tree fell |

![A hit, a level that is won, one whose tree fell, and after an endless loop](2027-01-01-topple-and-sand-in-unity/topple-plays.avif)

**Level 2 fell by itself,** and half of it was gone before the first ball. Its ring has eight boards of 1.25 m, and the inner corners have room for 1.04: each board stood in its neighbours, and PhysX throws such things apart. The physics of the test does not. The boards are 1 m now. **So things of a level must not stand in each other.**

**No body ever slept,** so `world.still()` was never true and a phone would have got warm. All physics scenes of Unity have one gravity; the sample sets its own before each step and puts the game's back, and Unity wakes each body when that number changes. With the same number in the project, all 16 bodies of level 1 slept. Now a world in which nothing has moved for half a second takes no steps, until the script does something. Tried in both versions: it wakes when a post is taken away, when the pull turns, and when a block is pushed.

![The ball on its way to the corner](2027-01-01-topple-and-sand-in-unity/topple-ball.avif)

## Sand

The sand has grains and no squares, runs along the glass to the lip, falls and makes a heap. Four pours in level 1 and four in level 13, in both versions, and each layer arrived where it belongs.

![Level 1 and level 13, each at the start and while it pours](2027-01-01-topple-and-sand-in-unity/sand.avif)

## Not tried

A phone, a browser, the Universal Render Pipeline, Unity 6000, sounds, and a hand: whether a hit feels heavy, whether a finger finds each jar of level 13. The frames a second of an editor without a window say nothing about a phone. In 2021.3 the editor said some times `JobTempAlloc has allocations that are more than 4 frames old`, at some 2,000 frames a second; 2022.3 did not, and where it comes from is not known.
