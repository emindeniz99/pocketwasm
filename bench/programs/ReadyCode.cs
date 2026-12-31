#define CELLS
#if WASM_TRIAL
// For the question whether a file with translated code would make a start faster. Not part of the core: starts.sh and unity/Trial put this file and one line in Store.Compile into a copy of it.
// The file holds the code of the functions that ran, as it stands in memory, and the few numbers that belong to it. A real one would need more: a check of each number, and what the code says of its store (functions, variables) put right.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace PocketWasm
{
    public static class ReadyCode
    {
        public enum Mode
        {
            // Translate, and measure how long it takes.
            Usual,

            // The same, and remember the code.
            Remember,

            // Take the code from the file that Open read.
            FromFile,
        }

        public static Mode Now;

        /// <summary>How long translating or taking the code took, and how much of it there was.</summary>
        public static long Ticks,
            Functions,
            Bytes;
        static readonly List<Function> made = new List<Function>();
        // The numbers in front of the code of a function.
        const int Head = 32;
        static byte[] file;
        static readonly Dictionary<int, int> places = new Dictionary<int, int>();

        public static void Zero()
        {
            Ticks = Functions = Bytes = 0;
        }

        // In the place of Compiler.Compile.
        internal static void Compile(Compiler c, Function f)
        {
            long from = Stopwatch.GetTimestamp();
            if (Now == Mode.FromFile && places.TryGetValue(f.Start, out int at))
                Take(f, at);
            else
                c.Compile(f);
            Ticks += Stopwatch.GetTimestamp() - from;
            Functions++;
            Bytes += AsBytes(f.Code).Length;
            if (Now == Mode.Remember)
                made.Add(f);
        }

        // Whatever an instruction is: a structure of 16 bytes, or a number of 64 bits.
        static Span<byte> AsBytes<T>(T[] code)
            where T : struct
        {
            return MemoryMarshal.AsBytes(new Span<T>(code));
        }

        static T[] New<T>(T[] like, int bytes)
            where T : struct
        {
            return new T[bytes / Marshal.SizeOf<T>()];
        }

        static int Get(int at)
        {
            return file[at] | file[at + 1] << 8 | file[at + 2] << 16 | file[at + 3] << 24;
        }

        static void Take(Function f, int at)
        {
            int bytes = Get(at + 4),
                clauses = Get(at + 24);
            f.Locals = Get(at + 8);
            f.Frame = Get(at + 12);
            f.Cost = Get(at + 16);
            f.Wide = Get(at + 20) != 0;
#if CELLS
            f.Given = f.Type.Params.Length;
            f.Main = f.Home.Main;
            f.Constants = null;
            int constants = Get(at + 28);
            if (constants > 0)
                new ReadOnlySpan<byte>(file, at + Head, constants).CopyTo(AsBytes(f.Constants = new long[constants / 8]));
            at += constants;
            f.Code = new long[bytes / 8];
#else
            f.Code = New(f.Code, bytes);
#endif
            new ReadOnlySpan<byte>(file, at + Head, bytes).CopyTo(AsBytes(f.Code));
            f.Regions = new Region[clauses];
            at += Head + bytes;
            for (int i = 0; i < f.Regions.Length; i++, at += 24)
                f.Regions[i] = new Region
                {
                    Tag = Get(at) < 0 ? null : (Tag)f.Home.Items[4][Get(at)],
                    Reference = Get(at + 4) != 0,
                    Pc = Get(at + 8),
                    At = Get(at + 12),
                    From = Get(at + 16),
                    To = Get(at + 20),
                };
        }

        /// <summary>Writes what was remembered.</summary>
        public static long Write(string path)
        {
            using (var s = new MemoryStream())
            {
                using (var w = new BinaryWriter(s, System.Text.Encoding.UTF8, true))
                    foreach (Function f in made)
                    {
                        byte[] code = AsBytes(f.Code).ToArray(),
                            constants = new byte[0];
#if CELLS
                        if (f.Constants != null)
                            constants = AsBytes(f.Constants).ToArray();
#endif
                        foreach (int x in new[] { f.Start, code.Length, f.Locals, f.Frame, f.Cost, f.Wide ? 1 : 0, f.Regions.Length, constants.Length })
                            w.Write(x);
                        w.Write(constants);
                        w.Write(code);
                        foreach (Region one in f.Regions)
                            foreach (int x in new[] { Array.IndexOf(f.Home.Items[4], one.Tag), one.Reference ? 1 : 0, one.Pc, one.At, one.From, one.To })
                                w.Write(x);
                    }
                made.Clear();
                byte[] all = s.ToArray();
                byte[] sum = BitConverter.GetBytes(Reader.Sum(all, all.Length));
                using (var o = new FileStream(path, FileMode.Create))
                {
                    o.Write(sum, 0, 4);
                    o.Write(all, 0, all.Length);
                }
                return all.Length + 4;
            }
        }

        /// <summary>Reads the file, compares its sum and finds where each function stands.</summary>
        public static void Open(string path)
        {
            file = File.ReadAllBytes(path);
            int h = file.Length - 4;
            for (int i = 4; i < file.Length; i++)
                h = (h ^ file[i]) * 0x01000193;
            if (h != Get(0))
                throw new InvalidDataException("the file is damaged");
            places.Clear();
            for (int at = 4; at < file.Length; at += Head + Get(at + 28) + Get(at + 4) + Get(at + 24) * 24)
                places[Get(at)] = at;
        }
    }
}
#endif
