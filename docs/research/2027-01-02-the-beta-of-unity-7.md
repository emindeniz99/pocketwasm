# The beta of Unity 7: what works and what does not

2027-01-02. Unity 7000.0.0b2 with the package of `main` at f700832a, and the whole [trial](../../unity/MAC.md) on two devices. It is a beta, so this is a note and no promise that Unity 7 is supported.

**The package builds at the first try, without an error or a warning of C#, and nothing in it had to change.** What was wrong came from the tests and from Unity.

| The whole trial, release build with IL2CPP | Right | Wrong |
|---|---:|---:|
| Moto g play 2024, Android 14 | 22 | 1 |
| iPad Pro 11 M5, iPadOS 27.2.1 | 21 | 2 |

- **`wasi-0.1`, on both:** the test compared with `new string('\0', 200)`, which is wrong there, see below. What the package read was right.
- **`converter`, on the iPad:** the test asks .NET for the most memory that the app had. Scripts compile against .NET 10 now, which sets the symbol `NET`, and on iOS that question ends with a `PlatformNotSupportedException`.

## `new string('\0', n)` holds old memory

With IL2CPP of 7000.0.0b2 it gives n letters of whatever stood there before, in place of n zeros. It was so with each length tried, 100 to 8,388,608 letters, and nearly each time. Unity 6000.7.1f1 on the Moto gives zeros, up to the 524,288 letters that had run when the time was over.

[The smallest program](2027-01-02-the-beta-of-unity-7/Zeros.cs.txt) says "200 of 200 letters are not zero" on the Moto. [The one that looked at all lengths](2027-01-02-the-beta-of-unity-7/Clean.cs.txt) fills and drops texts and arrays and looks at new ones, and [these are its lines](2027-01-02-the-beta-of-unity-7/clean.txt).

**The package does not use it, and what it uses is clean.** That was the question, for a module must not read what another one left. Lengths from 200 bytes to 16 MB, 20,000 to 60 times each, on both devices, no letter or number wrong:

- new arrays of `byte`, `char`, `int`, `long`, `double`, of a struct and of objects, and an `int[][]` as a memory has it
- the new part after `Array.Resize` and after `MemoryStream.SetLength`, and `stackalloc`
- `new string(new char[n])`, `PadLeft`, and a `StringBuilder` that gets zeros

`string.Create` gives old memory too when its function writes nothing. .NET promises nothing there, and 6000.7.1f1 does the same.

**Why: a guess.** .NET 10 writes the letters only when they are not zero, for its own new texts are zeros already. Those of IL2CPP seem not to be.

## What else is other than in Unity 6

- **The Xcode project** has the name of the product, as its scheme has, and no longer `Unity-iPhone`.
- **No picture without a render pipeline.** The built-in one is gone, and a project without URP gets a warning and draws nothing.
- **The symbol `NET`** is set for scripts. In `src` and `unity/Components` only `TwoPlaces.cs` looks at one of this family, for a game on a desktop.
- **Old `.pfx` files** can be refused: one that OpenSSL wrote with `-legacy` was, and the same certificate in today's form was not.
- **[The second of two requests](2027-01-02-two-requests-in-one-frame.md) waits as in 6000.7,** tried on the Moto: two took 952 ms, and 501 with the flag.

## Not tried

- Two copies of a desktop game that write the same file were not tried with Unity 7. `TwoPlaces.cs` leaves the lock to .NET there, and whether that keeps the second one out depends on the class library that Unity 7 has with IL2CPP on a desktop.
- The editor's windows, CoreCLR on a desktop, and a web page.

Nothing was reported to Unity.
