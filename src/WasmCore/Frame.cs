#if ENABLE_IL2CPP
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace WasmCore
{
    // Whether clang optimized the game. Unity's C++ configuration Debug and Xcode's scheme of that name do not, and no symbol tells C# about the second. Each value in between has a place of its own on the thread's stack then, so everything takes many times as much of it.
    static class Frame
    {
        static byte nothing;

        // Size gives 48 with -O1, -O2, -O3 and -Os, for x64 and ARM64. With -O0 it gives 400 and 464.
        internal static readonly bool IsLarge = Size(ref nothing, 2) > 200;

        // The bytes between a variable and the same one of the call around it. The spans only compare two places, and nobody reads through them.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Size(ref byte above, int n)
        {
            byte here = 0;
            int x = n;
            for (int i = 0; i < n; i++)
            {
                x = (x * 31 + i ^ x >> 3) * 17 + (x << 5 ^ i * 3) + (x >> 7) * (i + 9);
                x = (x * 37 + i ^ x >> 5) * 19 + (x << 3 ^ i * 5) + (x >> 9) * (i + 7);
                x = (x * 41 + i ^ x >> 7) * 23 + (x << 7 ^ i * 7) + (x >> 5) * (i + 5);
                x = (x * 43 + i ^ x >> 9) * 29 + (x << 9 ^ i * 9) + (x >> 3) * (i + 3);
            }
            if (n > 0)
                return Size(ref here, n - 1) + (x & 0);
            MemoryMarshal
                .CreateReadOnlySpan(ref here, 1 << 16)
                .Overlaps(MemoryMarshal.CreateReadOnlySpan(ref above, 1), out int bytes);
            return bytes;
        }
    }
}
#endif
