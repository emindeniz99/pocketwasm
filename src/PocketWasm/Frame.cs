#if ENABLE_IL2CPP
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PocketWasm
{
    // Whether clang optimized the game. Unity's C++ configuration Debug and Xcode's scheme of that name do not, and no symbol tells C# about the second. Each value in between has a place of its own on the thread's stack then, so everything takes many times as much of it.
    static class Frame
    {
        static byte nothing;
        internal static readonly bool IsLarge = IsFar(ref nothing, 2);

        // Whether a variable and the same one of the call around it are more than 200 bytes apart. It is 48 to 96 with -O1, -O2, -O3, -Os and -Oz, for x64 and ARM64, and 416 and 496 with -O0. The spans only compare two places, and nobody reads through them.
        // Not with Overlaps, which would say how far at once, and not with != either: nothing else uses those two of .NET, and the second one alone is 5 KB of code.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool IsFar(ref byte above, int n)
        {
            byte here = 0;
            int x = n;
            for (int i = 0; i < n; i++)
            {
                x = (x * 31 + i ^ x >> 3) * 17 + (x << 5 ^ i * 3) + (x >> 7) * (i + 9);
                x = (x * 37 + i ^ x >> 5) * 19 + (x << 3 ^ i * 5) + (x >> 9) * (i + 7);
            }
            if (n > 0)
                return IsFar(ref here, n - 1) | x == int.MinValue;
            ReadOnlySpan<byte> from = MemoryMarshal.CreateReadOnlySpan(ref here, 1 << 16),
                to = MemoryMarshal.CreateReadOnlySpan(ref above, 1);
            n = 0;
            while (n <= 200 && !(from.Slice(n, 1) == to))
                n++;
            return n > 200;
        }
    }
}
#endif
