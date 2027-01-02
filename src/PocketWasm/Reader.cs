using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace PocketWasm
{
    // The hash code of names that modules choose. That of .NET has a secret for each process, but that of Unity's class library is the same everywhere: a file could bring 60,000 names of one code, which take 24 s to read.
    sealed class NameHash : IEqualityComparer<string>
    {
        public static readonly NameHash Compare = new NameHash();

        // Refuses what is no text. Not in Reader: with a static field there, IL2CPP asks in each of its methods whether the class is ready.
        public static readonly UTF8Encoding Strict = new UTF8Encoding(false, true);

#if !WASM_NO_SNAPSHOTS
        // For Instance.Tie, another number for each run of the program. Here, and not in Instance, for the same reason.
        public static readonly ulong Key = Random();
#endif

        readonly ulong secret = Random() | 1;

        static ulong Random()
        {
            return (ulong)Guid.NewGuid().GetHashCode() << 32 | (uint)Guid.NewGuid().GetHashCode();
        }

        public bool Equals(string x, string y)
        {
            return string.Equals(x, y);
        }

        public int GetHashCode(string s)
        {
            ulong h = secret;
            foreach (char c in s)
            {
                h = (h ^ c) * secret;
                h ^= h >> 29;
            }
            return (int)(h >> 32);
        }
    }

    // Reads the binary format. Nothing is read beyond End, whatever a length in the file says.
    partial class Reader
    {
        protected byte[] b;
        public int P,
            End;
#if !WASM_NO_SIMD
        // The upper half of the last constant of 128 bits.
        public long High;
#endif

        // The operands of the last constant, and the upper halves of vectors, which fields of an object can need. Constant writes each before it reads it.
        public long[] Values = new long[2];
#if !WASM_NO_GC
        public long[] Highs = new long[2];
#endif

        public Reader(byte[] bytes, int start, int end)
        {
            b = bytes;
            P = start;
            End = end;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public int Byte()
        {
            if (P >= End)
                Fail.Malformed("unexpected end");
            return b[P++];
        }

#if !WASM_NO_FUNCTION_REFERENCES
        // The next byte, which stays, or -1.
        public int Peek()
        {
            return P < End ? b[P] : -1;
        }
#endif

        // 32 bits without sign; an int above 2^31 is negative.
        // Two files with the same number are the same, as far as mistakes go. It says nothing against somebody who wants to make another file with it: that needs a signature, or Instance.Tie.
        public static int Sum(byte[] bytes, int length)
        {
            int h = length;
            for (int i = 0; i < length; i++)
                h = (h ^ bytes[i]) * 0x01000193;
            return h;
        }

        // Most numbers have one byte. The others have a method of their own, so that this one needs no registers to save.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public int U()
        {
            int p = P,
                x;
            if (p >= End || (x = b[p]) > 127)
                return Longer();
            P = p + 1;
            return x;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        int Longer()
        {
            int r = 0;
            for (int s = 0; ; s += 7)
            {
                int x = Byte();
                if (s == 28 && x > 15)
                    Bad(x);
                r |= (x & 127) << s;
                if (x < 128)
                    return r;
            }
        }

        // One of 64 bits without a sign.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public long Large()
        {
            long r = 0;
            for (int s = 0; ; s += 7)
            {
                int x = Byte();
                if (s == 63 && x > 1)
                    Bad(x);
                r |= (long)(x & 127) << s;
                if (x < 128)
                    return r;
            }
        }

        // A whole number with sign, of so many bits.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public long S(int bits)
        {
            int one;
            if (P < End && (one = b[P]) < 128)
            {
                P++;
                return one << 25 >> 25;
            }
            long r = 0;
            for (int s = 0; ; s += 7)
            {
                int x = Byte();
                if (bits - s <= 7)
                {
                    // The last byte: what is above the bits has to repeat the sign.
                    int rest = x << 25 >> 25 >> (bits - s - 1);
                    if (x > 127 || rest != 0 && rest != -1)
                        Bad(x);
                }
                r |= (long)(x & 127) << s;
                if (x < 128)
                    return s < 57 && (x & 64) != 0 ? r | -1L << s + 7 : r;
            }
        }

        static void Bad(int last)
        {
            Fail.Malformed(last > 127 ? "integer representation too long" : "integer too large");
        }

        // How many entries follow. Each has a byte at least, so a small file cannot ask for much memory.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public int Count()
        {
            int n = U();
            if ((uint)n > (uint)(End - P))
                Fail.Malformed("unexpected end, length out of bounds: the file is cut off or damaged");
            return n;
        }

        // Goes into the first custom section of a module with this name, from P to End, or says that there is none.
        public bool Find(string name)
        {
            P = Ints.Min(8, b.Length);
            while (P < b.Length)
            {
                End = b.Length;
                int id = Byte(),
                    end = Count() + P;
                // Nobody has looked at the signature yet. A name that goes on behind its section would cost the rest of the file, once for each section.
                End = end;
                if (id == 0 && Name() == name)
                    return true;
                P = end;
            }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public int Skip(int n)
        {
            if ((uint)n > (uint)(End - P))
                Fail.Malformed("unexpected end");
            P += n;
            return P - n;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public long Fixed(int bytes)
        {
            long r = 0;
            int at = Skip(bytes);
            for (int i = 0; i < bytes; i++)
                r |= (long)b[at + i] << i * 8;
            return r;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public string Name()
        {
            int n = Count(),
                at = Skip(n);
            try
            {
                return NameHash.Strict.GetString(b, at, n);
            }
            catch (ArgumentException)
            {
                Fail.Malformed("malformed UTF-8 encoding");
                return null;
            }
        }

        // A type of a value, as the byte in the file. 0 is no type.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public ValType ValueType()
        {
            int t = Byte();
            if (t >= 0x7C && t <= 0x7F || t == Type.Func || t == Type.Extern)
                return (ValType)t;
#if !WASM_NO_SIMD
            if (t == Type.V128)
                return (ValType)t;
#endif
#if !WASM_NO_EXCEPTIONS
            if (t == Type.Exn)
                return (ValType)t;
#endif
#if WASM_NO_SIMD
            if (t == 0x7B)
                Without("WASM_NO_SIMD");
#endif
#if WASM_NO_EXCEPTIONS
            if (t == 0x69)
                Without("WASM_NO_EXCEPTIONS");
#endif
#if !WASM_NO_FUNCTION_REFERENCES
            return Reference(t);
#else
            if (t == 0x63 || t == 0x64)
                Without("WASM_NO_FUNCTION_REFERENCES");
            if (t > 0x69 && t < 0x78)
                Without("WASM_NO_GC");
            Fail.Malformed("malformed value type");
            return 0;
#endif
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public ValType ReferenceType()
        {
            ValType t = ValueType();
            if (!Type.IsReference(t))
                Fail.Malformed("malformed reference type");
            return t;
        }

        public ValType[] Types()
        {
            var r = new ValType[Count()];
            for (int i = 0; i < r.Length; i++)
                r[i] = ValueType();
            return r;
        }

        // A module that needs a part which is not in this build: the error names the define that took it out.
        public static void Without(string define)
        {
            Fail.Malformed("the module needs a part that " + define + " took out of this build");
        }

#if !WASM_PROPOSALS
        public static void Proposal()
        {
            Fail.Malformed("the module needs a proposal that is only in a build with WASM_PROPOSALS");
        }
#endif

        static void Unknown(int op)
        {
#if WASM_NO_SIMD
            if (op == 0xFD)
                Without("WASM_NO_SIMD");
#endif
#if WASM_NO_EXCEPTIONS
            if (op == 0x08 || op == 0x0A || op == 0x1F)
                Without("WASM_NO_EXCEPTIONS");
#endif
#if WASM_NO_TAIL_CALLS
            if (op == 0x12 || op == 0x13)
                Without("WASM_NO_TAIL_CALLS");
#if !WASM_NO_FUNCTION_REFERENCES
            if (op == 0x15)
                Without("WASM_NO_TAIL_CALLS");
#endif
#endif
#if WASM_NO_FUNCTION_REFERENCES
            if (op == 0x14 || op == 0x15 || op >= 0xD4 && op <= 0xD6)
                Without("WASM_NO_FUNCTION_REFERENCES");
#endif
#if WASM_NO_GC
            if (op == 0xD3 || op == 0xFB)
                Without("WASM_NO_GC");
#endif
#if !WASM_ATOMICS
            if (op == 0xFE)
                Fail.Malformed("illegal opcode: atomic instructions need a build with WASM_ATOMICS");
#endif
            if (op == 0x06 || op == 0x07 || op == 0x09 || op == 0x18 || op == 0x19)
                Fail.Malformed(
                    "illegal opcode: exceptions from before 3.0. wasm-opt --translate-to-exnref turns them into the new ones"
                );
            Fail.Malformed("illegal opcode");
        }

        // ---- operations: the next one, and what stands behind it

        public int X,
            Y;
#if !WASM_NO_MEMORIES
        public int M;
#endif
        public long W;

        // The type of a block.
        public FuncType Block;
        readonly FuncType[] single = new FuncType[128];

        public int Next(Module m)
        {
            if (P >= End)
                Fail.Malformed("unexpected end");
            int op = b[P++];
            X = Y = 0;
            W = 0;
            if (op >= Op.FirstLoad && op <= Op.LastStore)
            {
                Address(m);
                return op;
            }
            switch (op)
            {
                case Op.Block:
                case Op.Loop:
                case Op.If:
                    BlockType(m);
                    break;
                case Op.Br:
                case Op.BrIf:
                case Op.Call:
                case Op.RefFunc:
                    X = U();
                    break;
                case Op.LocalGet:
                case Op.LocalSet:
                case Op.LocalTee:
                case Op.GlobalGet:
                case Op.GlobalSet:
                case Op.TableGet:
                case Op.TableSet:
                    X = U();
                    break;
                case Op.CallIndirect:
                    X = U();
                    Y = U();
                    break;
                // X: where the targets stand. Y: how many before the last one.
                case Op.BrTable:
                    Y = Count();
                    X = P;
                    for (int i = 0; i <= Y; i++)
                        U();
                    break;
                case Op.SelectTyped:
                    {
                        ValType[] t = Types();
                        if (t.Length != 1)
                            Fail.Invalid("invalid result arity");
                        Y = t[0];
                    }
                    break;
                case Op.I32Const:
                    W = S(32);
                    break;
                case Op.I64Const:
                    W = S(64);
                    break;
                case Op.F32Const:
                    W = (int)Fixed(4);
                    break;
                case Op.F64Const:
                    W = Fixed(8);
                    break;
                case Op.MemorySize:
                case Op.MemoryGrow:
                    X = OneMemory();
                    break;
#if !WASM_NO_FUNCTION_REFERENCES
                case Op.RefNull:
                    Y = HeapType();
                    break;
                case Op.CallRef:
                case Op.BrOnNull:
                case Op.BrOnNonNull:
                    X = U();
                    break;
                case Op.RefAsNonNull:
                    break;
#if !WASM_NO_TAIL_CALLS
                case Op.ReturnCallRef:
                    X = U();
                    break;
#endif
#else
                case Op.RefNull:
                    Y = ReferenceType();
                    break;
#endif
#if !WASM_NO_TAIL_CALLS
                case Op.ReturnCall:
                    X = U();
                    break;
                case Op.ReturnCallIndirect:
                    X = U();
                    Y = U();
                    break;
#endif
#if !WASM_NO_EXCEPTIONS
                case Op.Throw:
                    X = U();
                    break;
                case Op.ThrowRef:
                    break;
                // X: where the clauses stand. Y: how many.
                case Op.TryTable:
                    BlockType(m);
                    Y = Count();
                    X = P;
                    for (int i = 0; i < Y; i++)
                    {
                        int kind = Byte();
                        if (kind > 3)
                            Fail.Malformed("malformed catch clause");
                        if (kind < 2)
                            U();
                        U();
                    }
                    break;
#endif
#if !WASM_NO_GC
                case Op.RefEq:
                    break;
                case 0xFB:
                    return Object();
#if WASM_SWITCHING
                case 0xE0:
                case 0xE1:
                case 0xE2:
                case 0xE3:
                case 0xE4:
                case 0xE5:
                case 0xE6:
                    return Switching(op);
#endif
#endif
                case 0xFC:
                    op = U();
#if WASM_PROPOSALS
                    if (op >= 19 && op <= 22)
                        return op + 0x100;
#else
                    if (op >= 19 && op <= 22)
                        Proposal();
#endif
#if !WASM_NO_MEMORIES
                    if ((uint)op > 18)
                        Fail.Malformed("illegal opcode");
#else
                    if (op == 18)
                        Without("WASM_NO_MEMORIES");
                    if ((uint)op > 17)
                        Fail.Malformed("illegal opcode");
#endif
                    op += 0x100;
                    if (op < Op.MemoryInit)
                        break;
                    if (op == Op.MemoryCopy)
                    {
                        X = OneMemory();
                        Y = OneMemory();
                        break;
                    }
                    if (op == Op.MemoryFill || With.Memories && op == Op.MemoryDiscard)
                    {
                        X = OneMemory();
                        break;
                    }
                    X = U();
                    if (op == Op.MemoryInit)
                        Y = OneMemory();
                    else if (op == Op.TableInit || op == Op.TableCopy)
                        Y = U();
                    break;
#if !WASM_NO_SIMD
                case 0xFD:
                    return Simd(m);
#endif
#if WASM_ATOMICS
                case 0xFE:
                    return Atomic(m);
#endif
                default:
                    if (
                        op > Op.RefIsNull
                        || op > Op.LastPlain && op < Op.RefNull
                        || op > Op.Return && op < Op.Drop
                        || op > Op.Select && op < Op.LocalGet
                        || op > Op.Else && op < Op.End
                        || op == 0x27
                    )
                        Unknown(op);
                    break;
            }
            return op;
        }

        // The number of a memory.
        [MethodImpl(MethodImplOptions.NoInlining)]
        int OneMemory()
        {
            int i = U();
#if WASM_NO_MEMORIES
            if (i != 0)
                Without("WASM_NO_MEMORIES");
#endif
            return i;
        }

        // X: the offset. Y: the logarithm of the alignment. M: the memory.
        void Address(Module m)
        {
            Y = U();
#if !WASM_NO_MEMORIES
            M = 0;
            if ((Y & 64) != 0)
            {
                Y &= ~64;
                M = U();
            }
            bool wide = (uint)M < (uint)m.Items[2].Length && m.Items[2][M].Wide;
#else
            if ((Y & 64) != 0)
                Without("WASM_NO_MEMORIES");
            const bool wide = false;
#endif
            // It has up to 64 bits in the file for each memory.
            long offset = P < End && b[P] < 128 ? b[P++] : Large();
            X = (int)offset;
            if ((ulong)offset > uint.MaxValue)
            {
                if (!wide)
                    Fail.Invalid("offset out of range");
                // Behind 32 bits nothing is there.
                X = -1;
            }
            if ((uint)Y > 31)
                Fail.Malformed("malformed memop flags");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void BlockType(Module m)
        {
            int t = Byte();
            if (t == 0x40)
                t = 0;
            else if (t > 0x40 && t < 0x80)
            {
                P--;
                t = ValueType();
            }
            else
            {
                P--;
                long i = S(33);
                if (i < 0)
                    Fail.Malformed("malformed block type");
                if (i >= m.Types.Length)
                    Fail.Invalid("unknown type");
                Block = m.Types[(int)i];
#if !WASM_NO_GC
                if (Block.Form != Type.Func)
                    Fail.Invalid("type mismatch: a block of no type of functions");
#endif
                return;
            }
#if !WASM_NO_FUNCTION_REFERENCES
            if (t >= single.Length)
            {
                Block = new FuncType(new ValType[0], new[] { t });
                return;
            }
#endif
            Block = single[t]
                ?? (single[t] = new FuncType(new ValType[0], t == 0 ? new ValType[0] : new[] { (ValType)t }));
        }
    }
}
