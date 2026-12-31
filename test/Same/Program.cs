// Does every device give the same bits? same [FILE.wasm...]: for each instruction with floating point, scalar and SIMD, some thousand inputs, among them each kind of NaN, and one line: its number, a hash of all bits of its results,
// a hash in which every NaN counts as the same, and how many results are a NaN that is not the positive canonical one, which the deterministic profile of WebAssembly 3.0 wants. Then for each FILE, a program of WASI, a hash of what it says and of its memory.
// run.sh compares the output of .NET, Mono and il2cpp on x64 and ARM64. C# 9 and .NET Standard 2.1 only.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PocketWasm;

static class Program
{
    const int Rounds = 4000;
    static readonly int[] Small =
    {
        0,
        int.MinValue,
        0x3F800000,
        -0x40800000,
        0x7F800000,
        -0x800000,
        0x7FC00000,
        -0x400000,
        0x7FC00001,
        0x7FA00000,
        -0x5FFFFF,
        0x7F800001,
        -1,
        1,
        -0x7FFFFFFF,
        0x007FFFFF,
        0x00800000,
        0x7F7FFFFF,
        -0x800001,
        0x4F000000,
        0x4F800000,
        -0x31000000,
        0x5F000000,
        0x3F000000,
        0x3FC00000,
        0x40200000,
        0x33800001,
        0x3F7FFFFF,
    };
    static readonly long[] Large =
    {
        0,
        long.MinValue,
        0x3FF0000000000000,
        -0x4010000000000000,
        0x7FF0000000000000,
        -0x10000000000000,
        0x7FF8000000000000,
        -0x8000000000000,
        0x7FF8000000000001,
        0x7FF4000000000000,
        -0xBFFFFFFFFFFFF,
        0x7FF0000000000001,
        -1,
        1,
        0x000FFFFFFFFFFFFF,
        0x0010000000000000,
        0x7FEFFFFFFFFFFFFF,
        0x41E0000000000000,
        0x43E0000000000000,
        0x3FE0000000000000,
        0x3FF8000000000000,
        0x4004000000000000,
        0x47EFFFFFE0000000,
        0x47EFFFFFF0000000,
        0x36A0000000000000,
        0x3FF0000010000000,
        0x7FF0000020000000,
    };

    static long x = 1;

    static long Next()
    {
        x = x * 16807 % 2147483647;
        return x;
    }

    static long Bits32()
    {
        long r = Next();
        return (uint)(
            r % 4 == 0 ? Small[Next() % Small.Length]
            : r % 4 == 1 ? (int)(Next() * 2)
            : PocketWasm.Bits.Of((float)(Next() % 20000 - 10000) / (1 + Next() % 97))
        );
    }

    static long Bits64()
    {
        long r = Next();
        return r % 4 == 0 ? Large[Next() % Large.Length]
            : r % 4 == 1 ? Next() << 33 ^ Next() << 11 ^ Next()
            : PocketWasm.Bits.Of((double)(Next() % 2000000 - 1000000) / (1 + Next() % 9973));
    }

    static ulong hash,
        plain;
    static int others;

    static void Mix(long bits, int width)
    {
        hash = (hash ^ (ulong)bits) * 1099511628211;
        hash ^= hash >> 29;
        bool nan =
            width == 32
                ? ((int)bits & int.MaxValue) > 0x7F800000
                : width == 64 && (bits & long.MaxValue) > 0x7FF0000000000000;
        if (nan)
        {
            long wanted = width == 32 ? 0x7FC00000 : 0x7FF8000000000000;
            if (bits != wanted)
                others++;
            bits = wanted;
        }
        plain = (plain ^ (ulong)bits) * 1099511628211;
        plain ^= plain >> 29;
    }

    static void Line(string name)
    {
        Console.WriteLine(name + " " + hash.ToString("x16") + " " + plain.ToString("x16") + " " + others);
        hash = plain = 14695981039346656037;
        others = 0;
    }

    // An instruction as a function: the parameters are bits, the result is stored, so nothing but the instruction itself touches a NaN.
    static void Scalar(int op, char takes, bool two, char gives)
    {
        var code = new List<byte> { 0x41, 0 };
        for (int i = 0; i < (two ? 2 : 1); i++)
            code.AddRange(
                Build.Join(
                    0x41,
                    8 + i * 8,
                    takes == 'f' ? 0x2A
                        : takes == 'd' ? 0x2B
                        : takes == 'i' ? 0x28
                        : 0x29,
                    0,
                    0
                )
            );
        code.AddRange(op > 255 ? Build.Join(0xFC, op - 256) : new[] { (byte)op });
        code.AddRange(
            Build.Join(
                gives == 'f' ? 0x38
                    : gives == 'd' ? 0x39
                    : gives == 'i' ? 0x36
                    : 0x37,
                0,
                0
            )
        );
        var instance = new Instance(
            new Module(
                new Build()
                    .Type()
                    .Function(0, null, code.ToArray())
                    .Add(5, 0, 1)
                    .Export("go", 0, 0)
                    .Export("m", 2, 0)
                    .Bytes()
            )
        );
        for (int k = 0; k < Rounds; k++)
        {
            instance.Memory.Write(0, new byte[8]);
            for (int i = 0; i < 2; i++)
                instance.Memory.Write(
                    8 + i * 8,
                    BitConverter.GetBytes(takes == 'f' || takes == 'i' && k % 2 == 0 ? Bits32() : Bits64())
                );
            try
            {
                instance.Call("go");
                Mix(
                    BitConverter.ToInt64(instance.Memory.Read(0, 8).ToArray(), 0),
                    gives == 'f' ? 32
                        : gives == 'd' ? 64
                        : 0
                );
            }
            catch (WasmTrap e)
            {
                Mix(e.Message.Length, 0);
            }
        }
        Line((op > 255 ? "fc" + (op - 256).ToString("x2") : op.ToString("x2")));
    }

    static void Vector(int op, int count, int takes, int gives)
    {
        var code = new List<byte> { 0x41, 0 };
        for (int i = 0; i < count; i++)
            code.AddRange(Build.Join(0x41, 16 + i * 16, 0xFD, 0, 4, 0));
        code.AddRange(Build.Join(0xFD, Build.U(op), 0xFD, 11, 4, 0));
        var instance = new Instance(
            new Module(
                new Build()
                    .Type()
                    .Function(0, null, code.ToArray())
                    .Add(5, 0, 1)
                    .Export("go", 0, 0)
                    .Export("m", 2, 0)
                    .Bytes()
            )
        );
        for (int k = 0; k < Rounds / 2; k++)
        {
            for (int at = 16; at < 64; at += 8)
                instance.Memory.Write(at, BitConverter.GetBytes(takes == 64 ? Bits64() : Bits32() | Bits32() << 32));
            instance.Call("go");
            byte[] r = instance.Memory.Read(0, 16).ToArray();
            for (int at = 0; at < 16; at += gives == 32 ? 4 : 8)
                Mix(gives == 32 ? BitConverter.ToUInt32(r, at) : BitConverter.ToInt64(r, at), gives);
        }
        Line("fd" + op.ToString("x3"));
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        hash = plain = 14695981039346656037;
        // ceil to sqrt, add to copysign, abs and neg.
        for (int op = 0x8B; op <= 0x98; op++)
            Scalar(op, 'f', op >= 0x92, 'f');
        for (int op = 0x99; op <= 0xA6; op++)
            Scalar(op, 'd', op >= 0xA0, 'd');
        for (int op = 0x5B; op <= 0x60; op++)
            Scalar(op, 'f', true, 'i');
        for (int op = 0x61; op <= 0x66; op++)
            Scalar(op, 'd', true, 'i');
        const string from = "ffddffddiilldiillf";
        for (int i = 0; i < from.Length; i++)
        {
            // The conversions from 0xA8 on, without 0xA7 and 0xAC, 0xAD, which have only whole numbers.
            int op = new[]
            {
                0xA8,
                0xA9,
                0xAA,
                0xAB,
                0xAE,
                0xAF,
                0xB0,
                0xB1,
                0xB2,
                0xB3,
                0xB4,
                0xB5,
                0xB6,
                0xB7,
                0xB8,
                0xB9,
                0xBA,
                0xBB,
            }[i];
            Scalar(
                op,
                from[i],
                false,
                op < 0xAC ? 'i'
                    : op < 0xB2 ? 'l'
                    : op < 0xB7 ? 'f'
                    : 'd'
            );
        }
        for (int i = 0; i < 8; i++)
            Scalar(256 + i, i % 4 < 2 ? 'f' : 'd', false, i < 4 ? 'i' : 'l');
#if !WASM_NO_SIMD
        // f32x4 and f64x2: rounding, sign, square root, two operands, pmin and pmax, compared, converted.
        foreach (int op in new[] { 0x67, 0x68, 0x69, 0x6A, 0xE0, 0xE1, 0xE3 })
            Vector(op, 1, 32, 32);
        for (int op = 0xE4; op <= 0xEB; op++)
            Vector(op, 2, 32, 32);
        foreach (int op in new[] { 0x74, 0x75, 0x7A, 0x94, 0xEC, 0xED, 0xEF })
            Vector(op, 1, 64, 64);
        for (int op = 0xF0; op <= 0xF7; op++)
            Vector(op, 2, 64, 64);
        for (int op = 0x41; op <= 0x4C; op++)
            Vector(op, 2, op < 0x47 ? 32 : 64, 0);
        Vector(0x5E, 1, 64, 32);
        Vector(0x5F, 1, 32, 64);
        for (int op = 0xF8; op <= 0xFF; op++)
            Vector(
                op,
                1,
                op == 0xFC || op == 0xFD ? 64 : 32,
                op == 0xFA || op == 0xFB ? 32
                    : op >= 0xFE ? 64
                    : 0
            );
#if !WASM_NO_RELAXED_SIMD
        int[] takes = { 32, 32, 32, 64, 64, 32, 32, 64, 64, 32, 32, 32, 64, 32, 32, 64, 64, 32, 32, 32 };
        for (int i = 0; i < 20; i++)
            Vector(
                0x100 + i,
                i == 0 || i >= 13 && i < 19 ? 2
                    : i < 5 ? 1
                    : 3,
                takes[i],
                i >= 5 && i < 9 || i >= 13 && i < 17 ? takes[i] : 0
            );
#endif
#endif
        foreach (string file in a)
        {
            var module = new Module(File.ReadAllBytes(file));
            var imports = new Imports { MissingFunctionsTrap = true };
            long clock = 0;
            new Wasi
            {
                Now = () => clock += 1000000,
                Random = b => Array.Clear(b, 0, b.Length),
                Write = (stream, bytes) =>
                {
                    foreach (byte one in bytes)
                        Mix(one, 0);
                },
            }.AddTo(imports, module);
            var store = new Store(new Limits { Fuel = 1000000000000, Bytes = 1L << 30 });
            var program = new Instance(module, imports, store);
            Mix(Wasi.Run(program), 0);
            Mix(store.Fuel, 0);
            if (program.Memory != null)
                for (int at = 0; at < program.Memory.Size; at += 65536)
                    foreach (byte one in program.Memory.Read(at, 65536).ToArray())
                        Mix(one, 0);
            Line(Path.GetFileName(file));
        }
        return 0;
    }
}
