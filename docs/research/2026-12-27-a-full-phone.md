# A full disk: APFS and a phone

2026-12-27, `test/AttackFiles` twice on both: at 0f444620d with the `files.wasm` before the repairs, which 86b6452d5 has too, and at 11f8b9506 with the repaired one. **Both say the same, 0 wrong.** The numbers in the table are of the first.

**On both a file can be deleted when the disk is full, and nothing is lost.** But a game that fills an Android phone does not start again: Unity itself refuses.

| | APFS, 200 MB in a file on a Mac | Moto G Play 2024, Android 14, f2fs |
|---|---|---|
| Filled | 193 MB | 7,660 MB, to 0 MB free |
| `WriteFile` over a save, with more bytes | is refused, the old save is whole | the same |
| A program deletes, and something else takes each block that gets free | 10 of 10 work | 10 of 10 work |
| `Close` | works | works |
| After it, and after a new start | 30 of 30 files whole | 30 of 30 files whole |
| Deletes after the new start | 10 of 10 | 10 of 10 |
| The game deletes a file of its own, then saves | works | works |
| With room again | 20 of 20 files, the new save | 20 of 20 files, the new save |
| Wrong | 0 | 0 |

So the question of each iPhone has its answer from a small APFS disk. An iPhone itself was not filled.

## What the phone does beside that

- **Unity does not start on a full disk.** The app's second start showed "Not enough storage space to install required resources." on black, and no script ran. It is Unity's text, before any code of the game. For the test to go on I took 70 MB from the file that fills the disk, and the app filled them again at once. The same came in the second run, which filled 8,528 MB.
- Android lays its own window over the app at 3.6 GB, "Storage space running out", and Unity stands still behind it until somebody touches it. The test cannot go on without a hand for that.
- Android helps itself: between the two starts it threw away about 1 GB of what apps can load again. After the test the phone had 8,687 MB free, 7,722 before, and after the second one 8,700, 8,574 before.

The app was removed, and with it its folder.

## For the test

- `by-hand.sh mac` cannot attach its disk below an external drive: "attach failed - Permission denied". `TESTS` on the internal one helps.
- `phone/make.sh` should say the two things above. A `reserve` of some 100 MB that the app gives back before it ends would let Unity start.
