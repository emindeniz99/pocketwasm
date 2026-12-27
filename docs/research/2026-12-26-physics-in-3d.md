# Physics in 3D and navigation: does an interpreter do?

2026-12-26. [ready-programs.md](../ready-programs.md#physics-in-3d-not-in-the-interpreter) has the advice. This is what it stands on.

**Navigation: yes. Physics in 3D: no, but as C# of `tools/to-csharp` it does.**

## The scene

50 boxes of one metre in five layers of ten, each layer a third of a box further, on a fixed floor. The upper ones fall down and push the others. 300 steps of 1/60 second, and C# reads the place and turn of each box after each step. No box may sleep, so every step has all contacts. Rapier and Jolt take their own number of rounds, Box3D four parts for a step, as its manual says.

At the end the 350 numbers of all boxes make one hash. **It is the same on .NET, in IL2CPP code, as compiled C# and in Node's V8, for all five modules.** The engines do not agree with each other, and Rapier's two files do not either.

## A step, in milliseconds

IL2CPP code for x64 with `-O3`, one core of a shared cloud machine, the best of three runs, the mean of steps 10 to 100. Single runs took up to 1.7 times as long.

| | Interpreted | As C# | V8 in Node |
|---|---:|---:|---:|
| Box3D 0.1.0 | 3.5 | 0.57, all of it 0.50 | 0.58 |
| the same with SIMD | 9.8 | | 0.29 |
| Rapier 0.21.0 | 3.6 | 0.88 | 0.61 |
| the same with SIMD | 9.9 | | 0.58 |
| Jolt 1.1.2 | 4.3 | 1.08 | 0.67 |

| Boxes, interpreted | 10 | 20 | 50 | 100 |
|---|---:|---:|---:|---:|
| Box3D | 0.55 | 1.33 | 3.5 | 11.6 |
| Rapier | 0.63 | 1.64 | 3.6 | 11.6 |
| Jolt | 0.35 | 1.75 | 4.3 | 12.0 |

When boxes may sleep, a step of the pile at rest takes 0.02 ms in Box3D, 0.14 in Rapier and 0.10 in Jolt.

**SIMD makes it slower.** V8 gains up to two times from it. Here each vector is one instruction of the interpreter that does four numbers one after the other and moves two halves around, and the engines wrote their loops for real vectors. [The report on translated modules](2026-12-26-lowering.md) found the same for other programs.

## As C#

`tools/to-csharp` with a profile of this scene took the functions with 99 % of the steps:

| | Functions | Adds to a download, KB zipped (ARM64, `-Os`) |
|---|---:|---:|
| Box3D | 8 of 122 | 175 |
| Box3D, all of it | 122 | 683 |
| Rapier | 22 of 2,920 | not measured for ARM64; x64 with `-O3`: 670 |
| Jolt | 69 of 5,085 | the same: 413 |

The profile is of boxes. A game with other shapes makes its own, or those functions stay interpreted.

## How each engine is called

- **Box3D** has no package on npm. Emscripten built its C with a file of 50 lines ([box3d.c](scripts/physics3d/box3d.c)): `start`, `box`, `step`, and one array with all places. It is the smallest by far, 374 KB, and `step` is one call for all boxes.
- **Rapier in 3D** wants the same as `samples/ready/Physics.cs` in 2D, with three axes.
- **Jolt** has short names, new in each version. We played the scene in Node with its JavaScript and wrote down which exports it calls: 25. `samples/ready/names.py` reads the 5,124 names of its JavaScript too now. `RVec3` takes doubles, and a float in its place lets boxes fall through the floor without an error.

## Navigation

Recast and Detour from npm, 340 KB, with [Ways.cs](../../samples/ready/Ways.cs). For a level of 40 x 40 units with three walls, in cells of a quarter:

| IL2CPP, x64, `-O3` | ms |
|---|---:|
| reading the module | 5 |
| the mesh | 154 |
| a way with eleven corners | 0.17 |

The corners are those of the package's own JavaScript, bit by bit, also for a target that nobody can reach. Making a mesh belongs into a loading screen. Ways do not: 10 of them take less than two milliseconds here.

## What is open

- **A phone.** None ran this. A Moto G Play 2024 took [three to six times as long](2026-12-26-what-a-frame-holds.md) as this machine for the programs of `samples/ready`, and about twice that once in a frame, because its clock goes down between two frames. That makes 10 to 21 ms of the 3.5 in a loop, and more in a game.
- **Joints, cars, characters, meshes as floors.** Only boxes were played.

## Again

```sh
docs/research/scripts/physics3d/get.sh FOLDER path/to/emcc
docs/research/scripts/physics3d/run.sh FOLDER          # BODIES=10, SHARE=100
```

`Race.cs` plays the scene, `race.mjs` the same in Node.
