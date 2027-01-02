using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace PocketWasm
{
    /// <summary>
    /// The memory of a module. An address is an <see cref="int"/>, as a module gives it to a C# function, and stands for 32 bits without a sign. A place that does not exist is the fault of the module that names it, so it ends in a <see cref="WasmTrap"/>.
    /// It consists of pieces of 64 KB, each of which exists after somebody wrote to it: docs/memory.md.
    /// </summary>
    public sealed partial class Memory : Extern
    {
        // Whole words, because an access to one is a single check for .NET. The bytes stand as WebAssembly wants them, the lowest first, on each processor that Unity supports.
        // The main loop has the list in a register, and calls the static functions with it. Their check of the list is the check of the standard: a memory whose size no piece ends at has another check before.
#if !WASM_NO_PIECES
        const int Log = 16,
            Piece = 1 << Log,
            InWords = (Piece >> 2) - 1; // Compiled.cs relies on it: each piece has this length.
        internal int[][] Words = NoWords.List;

        // The list and its pieces are never null here, and each piece has InWords + 1 words. So il2cpp leaves out what could not fail. Its check of the list is the check of the standard, and stays.
        [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
        [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static ref int In(int[] piece, long e)
        {
            return ref piece[(int)e >> 2 & InWords];
        }

        // What the main loop looks at first, so that a trap knows its place. IL2CPP's own check of the list says the same and goes away.
        [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool IsOutside(int[][] m, long e)
        {
            return (uint)(int)(e >> Log) >= (uint)m.Length;
        }

        // Whether AtLong and ToLong take the slower way.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool IsSplit(long e)
        {
            return (e & 7) != 0;
        }

        // The word around address e, and the place of it for one who writes.
        [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static int At(int[][] m, long e)
        {
            int[] q = m[(int)(e >> Log)];
            return q != null ? In(q, e) : 0;
        }

        [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static ref int To(int[][] m, long e)
        {
            return ref In(m[(int)(e >> Log)] ?? Make(m, e), e);
        }

        // The same for 8 bytes.
        [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static long AtLong(int[][] m, long e)
        {
            if ((e & 7) != 0)
                return Get(m, e, 8);
            int[] q = m[(int)(e >> Log)];
            return q != null ? (uint)In(q, e) | (long)In(q, e + 4) << 32 : 0;
        }

        [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void ToLong(int[][] m, long e, long x)
        {
            if ((e & 7) != 0)
            {
                Set(m, e, 8, x);
                return;
            }
            int[] q = m[(int)(e >> Log)] ?? Make(m, e);
            In(q, e + 4) = (int)(x >> 32);
            In(q, e) = (int)x;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static int[] Make(int[][] m, long e)
        {
            return m[(int)(e >> Log)] = new int[Piece >> 2];
        }
#else
        internal int[] Words = NoWords.List;

        // What the main loop looks at first, so that a trap knows its place. IL2CPP's own check of the list says the same and goes away.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool IsOutside(int[] m, long e)
        {
            return (uint)(int)(e >> 2) >= (uint)m.Length;
        }

        // Whether AtLong and ToLong take the slower way.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool IsSplit(long e)
        {
            return (e & 3) != 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static int At(int[] m, long e)
        {
            return m[(int)(e >> 2)];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static ref int To(int[] m, long e)
        {
            return ref m[(int)(e >> 2)];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static long AtLong(int[] m, long e)
        {
            if ((e & 3) != 0)
                return Get(m, e, 8);
            int k = (int)(e >> 2);
            return (uint)m[k] | (long)m[k + 1] << 32;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void ToLong(int[] m, long e, long x)
        {
            if ((e & 3) != 0)
            {
                Set(m, e, 8, x);
                return;
            }
            int k = (int)(e >> 2);
            m[k + 1] = (int)(x >> 32);
            m[k] = (int)x;
        }
#endif

        // The most pages.
        internal readonly long Max;

        // How many bytes it had at the start. No module can take one away.
        internal readonly long Least;
#if !WASM_NO_MEMORIES
        // Whether an address has 64 bits. Such a memory stays a page below 4 GB, so that there is an address of 32 bits that it does not have.
        internal readonly bool Wide;

        // The logarithm of the size of a page: 16, or 0.
        internal readonly int PageLog;
#else
        const int PageLog = 16;
#endif

#if WASM_ATOMICS
        /// <summary>Whether it is one that agents may share: a module that imports a shared memory takes no other. Set it before.</summary>
        public bool Shared;
#endif

        /// <summary>A memory for modules to import.</summary>
        public Memory(Store store, int pages, int maxPages = 65536)
            : this(store, (long)pages, maxPages) { }

#if !WASM_NO_MEMORIES
        internal Memory(Store store, long min, long max, bool wide = false, int pageLog = 16)
            : base(store, ExternKind.Memory)
        {
            Wide = wide;
            PageLog = pageLog;
#else
        internal Memory(Store store, long min, long max)
            : base(store, ExternKind.Memory)
        {
#endif
            Max = max;
            // Megabytes, rounded up: what Limits.Bytes needs at least.
            if (min < 0 || Grow(min, false) < 0)
                Fail.Limit(
                    "memory too large: it begins with "
                        + ((min - 1 >> 20 - PageLog) + 1)
                        + " MB, above Limits.Bytes or what the core can hold"
                );
            Least = Size;
        }

#if !WASM_NO_MEMORIES
        internal override bool Fits(Item wanted)
        {
            Stays();
#if WASM_ATOMICS
            if (Shared != wanted.Shared)
                return false;
#endif
            return Wide == wanted.Wide && PageLog == wanted.PageLog && Inside(Pages, Max, wanted);
        }
#else
        internal override bool Fits(Item wanted)
        {
            Stays();
#if WASM_ATOMICS
            if (Shared != wanted.Shared)
                return false;
#endif
            return Inside(Pages, Max, wanted);
        }
#endif

        // For a memory that lies in the browser: an error, because only its module and C# can reach it. Without WASM_BROWSER there is no such thing, and this call neither.
        partial void Stays();

        /// <summary>How many bytes it has.</summary>
        public long Size
        {
            get { return size; }
        }
        long size;

        /// <summary>The size in pages of 65,536 bytes, or in those that the module chose for it.</summary>
        public long Pages
        {
            get { return Size >> PageLog; }
        }

        /// <summary>How many bytes it takes. A part that nobody wrote to takes none, and one that <c>memory.fill</c> cleared does not either.</summary>
        public long BytesHeld
        {
            get
            {
#if !WASM_NO_PIECES
                long r = 0;
                foreach (int[] one in Words)
                    if (one != null)
                        r += Piece;
                return r;
#else
                return Size;
#endif
            }
        }

        // What a memory of this size can take: whole pieces, also when its pages have one byte. Otherwise thousands of memories with a byte each would take 64 KB each and count as nothing.
#if !WASM_NO_PIECES
        static long Counted(long size)
        {
            return size + Piece - 1 >> Log << Log;
        }
#else
        static long Counted(long size)
        {
            return size;
        }
#endif

#if !WASM_NO_JOIN
        // What the store counts for it.
        internal long Counts
        {
            get { return Counted(Size); }
        }
#endif

        /// <summary>Makes it larger by so many pages, as <c>memory.grow</c> does, and gives the size before, in pages. -1 when <see cref="Limits.Bytes"/> or its own greatest size does not allow it, and then nothing changed. In a function that a module called it costs fuel.</summary>
        public long Grow(long pages)
        {
            return Grow(pages, Store.IsBusy);
        }

        // The most pages that the core can hold.
        long Most
        {
            get
            {
#if WASM_NO_PIECES
                // An array of C# has less than 2^31 bytes here.
                return 32767L << 16 - PageLog;
#elif !WASM_NO_MEMORIES
                return (Wide || PageLog != 16 ? 65535L << 16 : 1L << 32) >> PageLog;
#else
                return 1L << 32 - PageLog;
#endif
            }
        }

        // The size before in pages, or -1. pay: a module asks, so its fuel pays for the work.
        internal long Grow(long by, bool pay)
        {
            long was = Pages,
                most = Most;
            if (by < 0 || by > most || was + by > Ints.Min(Max, most))
                return -1;
            if (by == 0)
                return was;
            long size = Size + (by << PageLog),
                more = Counted(size) - Counted(Size);
            if (!Store.Has(more))
            {
                Store.Refused = true;
                return -1;
            }
#if WASM_BROWSER && UNITY_WEBGL && !UNITY_EDITOR
            if (Away != null)
                return Away.Grow(this, by) ? was : -1;
#endif
#if !WASM_NO_PIECES
            if (pay)
                Store.Spend(Words.Length);
            Array.Resize(ref Words, (int)(size + Piece - 1 >> Log));
#else
            if (pay)
                Store.Spend(size >> 6);
            Store.Drops(Size);
            try
            {
                Array.Resize(ref Words, (int)(size + 3 >> 2));
            }
            catch (OutOfMemoryException)
            {
                return -1;
            }
#endif
            Store.Charge(more);
            this.size = size;
            return was;
        }

#if !WASM_NO_SNAPSHOTS || WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        // For a state: another memory of this kind with so many bytes, all 0. It counts when it changes its place with this one. more: what is taken beside, and then with it.
        internal Memory Another(long size, ref long more)
        {
            if (size < Least || (size & (1L << PageLog) - 1) != 0)
                Fail.Malformed("the state is damaged");
            more += Counted(size) - Counted(Size);
            if (size >> PageLog > Ints.Min(Max, Most) || !Store.Has(more))
                Fail.Limit("memory too large");
#if !WASM_NO_MEMORIES
            var one = new Memory(Store, 0, Max, Wide, PageLog);
#else
            var one = new Memory(Store, 0L, Max);
#endif
#if !WASM_NO_PIECES
            one.Words = new int[(int)(size + Piece - 1 >> Log)][];
#else
            one.Words = new int[(int)(size + 3 >> 2)];
#endif
            one.size = size;
            return one;
        }

        internal void Swap(Memory other)
        {
            Store.Count(Counted(other.size) - Counted(size));
            var words = Words;
            Words = other.Words;
            other.Words = words;
            long had = size;
            size = other.size;
            other.size = had;
        }
#endif

        // ---- an address that is not aligned, or a value of which nothing else is known. The compiler of the core does not call these for memory of its own module only.

#if !WASM_NO_PIECES
        // So many bytes, 1, 2, 4 or 8, in the lowest bits of the result. What is above them is not 0.
        internal static long Get(int[][] m, long e, int bytes)
#else
        internal static long Get(int[] m, long e, int bytes)
#endif
        {
            int k = (int)e << 3 & 31,
                bits = k + bytes * 8;
            long r = (uint)At(m, e);
            if (bits > 32)
                r |= (long)At(m, e + 4) << 32;
            r = (long)((ulong)r >> k);
            return bits > 64 ? r | (long)At(m, e + 8) << 64 - k : r;
        }

#if !WASM_NO_PIECES
        internal static void Set(int[][] m, long e, int bytes, long x)
#else
        internal static void Set(int[] m, long e, int bytes, long x)
#endif
        {
            int k = (int)e << 3 & 31,
                bits = k + bytes * 8;
            // The last byte exists, or nothing changes.
            if (At(m, e + bytes - 1) == 0) { }
            long mask = bytes == 8 ? -1 : (1L << bytes * 8) - 1;
            x &= mask;
            Put(ref To(m, e), mask << k, x << k);
            if (bits > 32)
                Put(ref To(m, e + 4), mask >> 32 - k, x >> 32 - k);
            if (bits > 64)
                Put(ref To(m, e + 8), (long)((ulong)mask >> 64 - k), (long)((ulong)x >> 64 - k));
        }

        static void Put(ref int w, long mask, long x)
        {
            w = w & ~(int)mask | (int)x;
        }

        // ---- whole ranges, which the caller has checked

        // The bytes of a piece, or none when it is not there. from: where the range starts; it gets the place in the piece, and size how many of them stand there.
#if !WASM_NO_PIECES
        Span<byte> Part(long at, long size, bool make)
        {
            int from = (int)at & Piece - 1,
                n = (int)Ints.Min(size, Piece - from);
            int[] q = Words[(int)(at >> Log)] ?? (make ? Make(Words, at) : null);
            return q == null ? default : MemoryMarshal.AsBytes(new Span<int>(q)).Slice(from, n);
        }
#endif

        internal void Copy(ReadOnlySpan<byte> from, long to)
        {
#if WASM_BROWSER && UNITY_WEBGL && !UNITY_EDITOR
            if (Away != null)
            {
                Away.Write(from, to);
                return;
            }
#endif
#if !WASM_NO_PIECES
            while (from.Length > 0)
            {
                Span<byte> part = Part(to, from.Length, true);
                from.Slice(0, part.Length).CopyTo(part);
                from = from.Slice(part.Length);
                to += part.Length;
            }
#else
            from.CopyTo(MemoryMarshal.AsBytes(new Span<int>(Words)).Slice((int)to));
#endif
        }

        // From this one or another one. The ranges may overlap.
        internal void Copy(Memory other, long from, long to, long size)
        {
#if !WASM_NO_PIECES
            // The end first when it goes to a higher place, so that nothing is read after it was written. What one step takes lies in one piece on both sides.
            bool back = to > from;
            while (size > 0)
            {
                long a = back ? from + size - 1 : from,
                    b = back ? to + size - 1 : to;
                int here = (int)a & Piece - 1,
                    there = (int)b & Piece - 1,
                    n = (int)Ints.Min(size, back ? Ints.Min(here, there) + 1 : Piece - Ints.Max(here, there));
                long x = back ? a - n + 1 : a,
                    y = back ? b - n + 1 : b;
                Span<byte> part = other.Part(x, n, false);
                if (part.Length == 0)
                    Fill(y, n, 0);
                else
                    part.CopyTo(Part(y, n, true));
                size -= n;
                if (!back)
                {
                    from += n;
                    to += n;
                }
            }
#else
            Buffer.BlockCopy(other.Words, (int)from, Words, (int)to, (int)size);
#endif
        }

        internal void Fill(long to, long size, byte value)
        {
#if !WASM_NO_PIECES
            while (size > 0)
            {
                int n = (int)Ints.Min(size, Piece - ((int)to & Piece - 1));
                // A piece without anything but 0 need not be there.
                if (value == 0 && n == Piece)
                    Words[(int)(to >> Log)] = null;
                else if (Part(to, n, value != 0).Length > 0)
                    Fill(Words[(int)(to >> Log)], (int)to & Piece - 1, n, value);
                to += n;
                size -= n;
            }
#else
            Fill(Words, (int)to, (int)size, value);
#endif
        }

        // Span.Fill does the same and is 4 KB of machine code.
        static void Fill(int[] words, int at, int size, byte value)
        {
            int end = at + size,
                all = value * 0x01010101;
            while (at < end && ((at & 3) != 0 || end - at < 4))
            {
                int k = at * 8;
                ref int w = ref words[at++ >> 2];
                w = w & ~(0xFF << k) | value << k;
            }
            if (at == end)
                return;
            if (value == 0)
                Array.Clear(words, at >> 2, (end >> 2) - (at >> 2));
            else
                for (int i = at >> 2; i < end >> 2; i++)
                    words[i] = all;
            at = end & ~3;
            Fill(words, at, end - at, value);
        }

        // ---- for C#

        internal long Check(int at, int length)
        {
            if ((uint)at + (long)(uint)length > Size)
                Fail.Trap("out of bounds memory access");
            return (uint)at;
        }

        /// <summary>A part of the bytes, as they are now: use them before the module runs again or somebody writes. Across the edge of two pieces it is a copy.</summary>
        public ReadOnlySpan<byte> Read(int at, int length)
        {
            long e = Check(at, length);
            if (length == 0)
                return default;
            // A module with a memory of 4 GB can say so. No array of .NET has more.
            if ((uint)length > 0x7FFFFFC7)
                Fail.Limit("more than 2 GB at a time");
#if WASM_BROWSER && UNITY_WEBGL && !UNITY_EDITOR
            if (Away != null)
                return Away.Read(e, length);
#endif
#if !WASM_NO_PIECES
            Span<byte> part = Part(e, length, false);
            if (part.Length == length)
                return part;
            Store.Fits(length);
            Store.Drops(length);
            var r = new byte[length];
            for (int i = 0; i < length; )
            {
                part = Part(e + i, length - i, false);
                part.CopyTo(r.AsSpan(i));
                i += (int)Ints.Min(length - i, Piece - (e + i & Piece - 1));
            }
            return r;
#else
            return MemoryMarshal.AsBytes(new Span<int>(Words)).Slice((int)e, length);
#endif
        }

        /// <summary>Writes bytes.</summary>
        public void Write(int at, ReadOnlySpan<byte> bytes)
        {
            Copy(bytes, Check(at, bytes.Length));
        }

        /// <summary>One byte.</summary>
        public byte this[int at]
        {
            get
            {
                long e = Check(at, 1);
#if WASM_BROWSER && UNITY_WEBGL && !UNITY_EDITOR
                if (Away != null)
                    return (byte)Away.Get(e, 1);
#endif
                return (byte)Get(Words, e, 1);
            }
            set
            {
                long e = Check(at, 1);
#if WASM_BROWSER && UNITY_WEBGL && !UNITY_EDITOR
                if (Away != null)
                {
                    Away.Set(e, 1, value);
                    return;
                }
#endif
                Set(Words, e, 1, value);
            }
        }

        /// <summary>A whole number of 32 bits, as <c>i32.load</c> reads it.</summary>
        public int ReadInt(int at)
        {
#if WASM_BROWSER && UNITY_WEBGL && !UNITY_EDITOR
            if (Away != null)
                return Away.Get(Check(at, 4), 4);
#endif
            return (int)Get(Words, Check(at, 4), 4);
        }

        /// <summary>Writes a whole number of 32 bits.</summary>
        public void WriteInt(int at, int value)
        {
#if WASM_BROWSER && UNITY_WEBGL && !UNITY_EDITOR
            if (Away != null)
            {
                Away.Set(Check(at, 4), 4, value);
                return;
            }
#endif
            Set(Words, Check(at, 4), 4, value);
        }

        /// <summary>Text as UTF-8, from its place and length.</summary>
        public string Text(int at, int length)
        {
            return Encoding.UTF8.GetString(Read(at, length));
        }
    }

#if WASM_ATOMICS || !WASM_NO_LOWERED && !WASM_NO_PIECES
    partial class Store
    {
        /// <summary>A new memory as large as the first one that a module imports, or null when it imports none. A program for threads never brings its own, and some of tools/lower are larger than their language says: give it this one, under the names that <see cref="Module.ImportNames"/> has.</summary>
        public Memory MemoryFor(Module module)
        {
            foreach (Item one in module.Imports)
                if (one.Kind == ExternKind.Memory)
                {
#if !WASM_NO_MEMORIES
                    var memory = new Memory(this, one.Min, one.Max, one.Wide, one.PageLog);
#else
                    var memory = new Memory(this, one.Min, one.Max);
#endif
#if WASM_ATOMICS
                    memory.Shared = one.Shared;
#endif
                    return memory;
                }
            return null;
        }
    }
#endif

    // Not in Memory: with a static field that has a value at the start, IL2CPP looks at each access of the main loop whether the class is ready.
    static class NoWords
    {
#if !WASM_NO_PIECES
        public static readonly int[][] List = new int[0][];
#else
        public static readonly int[] List = new int[0];
#endif
    }
}
