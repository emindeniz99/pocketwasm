// Put into a copy of the core by landings.py: watches the compiler while it writes the cells of a function, and looks at the whole function afterwards.
using System;
using System.Collections.Generic;

namespace PocketWasm
{
    // A jump lands on the first cell of an instruction. And once it is known that one lands at a place, the cells before that place stay as they are, but for the lengths of jumps: an instruction behind it that became part of one before it would not run for who jumps there.
    static class Landings
    {
        [ThreadStatic]
        static State state;
        static long functions,
            cells,
            jumps,
            places;

        sealed class State
        {
            public bool[] Raw = new bool[256];
            public long[] Fixed = new long[256];
            public int Known;
            public HashSet<int> Places = new HashSet<int>();
            public Dictionary<int, int> Jumps = new Dictionary<int, int>();
        }

        static Landings()
        {
            AppDomain.CurrentDomain.ProcessExit += (o, e) =>
                Console.WriteLine(
                    "landings: "
                        + functions
                        + " functions, "
                        + cells
                        + " cells, "
                        + jumps
                        + " jumps to "
                        + places
                        + " places"
                );
        }

        static void Bad(string what)
        {
            // Not a trap, which would look like the end of a module.
            Console.WriteLine("LANDINGS: " + what);
            Console.Out.Flush();
            Environment.Exit(3);
        }

        public static void Begin()
        {
            state = new State();
        }

        public static void Put(int at, bool raw)
        {
            State s = state;
            if (at >= s.Raw.Length)
                Array.Resize(ref s.Raw, at * 2);
            s.Raw[at] = raw;
            if (at < s.Known)
                Bad("cell " + at + " is written again, and a jump lands at " + s.Known);
        }

        // A jump will land behind the last cell.
        public static int At(long[] code, int cn)
        {
            State s = state;
            if (cn < s.Known)
                Bad("the cells before " + s.Known + ", where a jump lands, went down to " + cn);
            if (cn > s.Fixed.Length)
                Array.Resize(ref s.Fixed, Math.Max(cn, s.Fixed.Length * 2));
            Array.Copy(code, s.Known, s.Fixed, s.Known, cn - s.Known);
            s.Known = cn;
            s.Places.Add(cn);
            return cn;
        }

        public static void Jump(long[] code, int cn, int jump, int to)
        {
            if (to == cn)
                At(code, cn);
            else if (!state.Places.Contains(to))
                Bad("a jump goes back to " + to + ", where nothing begins");
            state.Jumps[jump] = to;
        }

        static bool Short(int op)
        {
            return op >= Op.BrIfCompareConst && op <= Op.AddBr || op == Op.BrIfAndConst || op == Op.BrIfAndConst + 1;
        }

        static bool Jumps(long cell, out int length)
        {
            int op = (byte)cell,
                rare = (int)(cell >> 8) & 0xFFFFFF;
            length = Short(op) ? (int)(cell >> 48) : (int)(cell >> 32);
            return op == Op.Br
                || op == Op.BrIf
                || op == Op.BrIfNot
                || op >= Op.BrIfCompare && op <= Op.AddBr
                || op >= Op.BrIfCompareLong && op <= Op.BrIfLong + 1 && op != 0xFE
#if !WASM_NO_GC
                || op == Op.Rare && (rare == Op.BrOnCast || rare == Op.BrOnCastFail)
#endif
            ;
        }

        public static void End(long[] code, int cn)
        {
            State s = state;
            for (int i = 0; i < s.Known; i++)
            {
                long mask =
                    !Jumps(code[i], out _) || s.Raw[i] ? -1
                    : Short((byte)code[i]) ? 0xFFFFFFFFFFFF
                    : uint.MaxValue;
                if ((code[i] & mask) != (s.Fixed[i] & mask))
                    Bad(
                        "cell "
                            + i
                            + " was "
                            + s.Fixed[i].ToString("x16")
                            + " when a jump behind it was known, and is "
                            + code[i].ToString("x16")
                    );
            }
            for (int i = 0; i < cn; )
            {
                int op = (byte)code[i],
                    more = 0;
                if (s.Raw[i])
                    Bad("cell " + i + " belongs to no instruction");
                while (i + 1 + more < cn && s.Raw[i + 1 + more])
                    more++;
                bool right =
                    op == Op.Rare ? more == 1 || more == 3
                    : op == Op.ConstLong || op == Op.CallIndirect
#if !WASM_NO_TAIL_CALLS
                    || op == Op.ReturnCallIndirect
#endif
                        ? more == 1
#if WASM_SWITCHING
                    : op == Op.Switching ? more > 0
#endif
                    : more == 0;
                if (!right)
                    Bad("instruction " + op.ToString("x") + " at " + i + " has " + more + " more cells");
                if (Jumps(code[i], out int length))
                {
                    int to = i + 1 + length;
                    if (to < 0 || to > cn || to < cn && s.Raw[to] || !s.Places.Contains(to))
                        Bad(
                            "the jump at "
                                + i
                                + " goes to "
                                + to
                                + (
                                    to >= 0 && to < cn && s.Raw[to]
                                        ? ", in the middle of an instruction"
                                        : ", where the compiler wanted none to land"
                                )
                        );
                    if (!s.Jumps.TryGetValue(i, out int aimed) || aimed != to)
                        Bad("the jump at " + i + " goes to " + to + ", and was aimed at another place");
                    jumps++;
                }
                i += 1 + more;
            }
            functions++;
            cells += cn;
            places += s.Places.Count;
        }

        public static void Region(int from, int to, int pc, int cn)
        {
            State s = state;
            foreach (int at in new[] { from, to, pc })
                if (at > cn || at < cn && s.Raw[at])
                    Bad("a handler has the place " + at + ", in the middle of an instruction");
            if (!s.Places.Contains(pc))
                Bad("a handler begins at " + pc + ", where nothing begins");
        }

#if LANDINGS_ALONE
        static int Main(string[] a)
        {
            return Load(a);
        }
#endif

        // landings FILE...: every function of each module, whatever it imports. A file of text has a module in base64 on each line.
        public static int Load(string[] files)
        {
            foreach (string file in files)
            {
                if (file == "landings")
                    continue;
                long before = functions;
                int limits = 0,
                    others = 0;
                if (file.EndsWith(".txt"))
                    foreach (string line in System.IO.File.ReadLines(file))
                        One(Convert.FromBase64String(line), ref limits, ref others);
                else
                    One(System.IO.File.ReadAllBytes(file), ref limits, ref others);
                Console.WriteLine(
                    System.IO.Path.GetFileName(file)
                        + ": "
                        + (functions - before)
                        + " functions, "
                        + limits
                        + " at a limit, "
                        + others
                        + " modules not for this core"
                );
            }
            return 0;
        }

        static void One(byte[] bytes, ref int limits, ref int others)
        {
            Module module;
            try
            {
                module = new Module(bytes);
            }
            catch (WasmTrap)
            {
                others++;
                return;
            }
            var store = new Store(new Limits { Fuel = 1L << 50, Bytes = 1L << 40 });
            var imports = new Imports();
            foreach (Item one in module.Imports)
                if (one.Kind == ExternKind.Function)
                    imports.Add(one.Module, one.Name, null, call => 0);
                else if (one.Kind == ExternKind.Memory)
                    imports.Add(one.Module, one.Name, new Memory(store, (int)one.Min, (int)Math.Min(one.Max, 65536)));
                else if (one.Kind == ExternKind.Table)
                    imports.Add(
                        one.Module,
                        one.Name,
                        new Table(store, Letters.Show(one.Type), (int)one.Min, (int)Math.Min(one.Max, int.MaxValue))
                    );
                else if (one.Kind == ExternKind.Global)
                    imports.Add(one.Module, one.Name, new Global(store, Letters.Show(one.Type), 0, one.Mutable));
#if !WASM_NO_EXCEPTIONS
                else
                    imports.Add(one.Module, one.Name, new Tag(store, Letters.Show(one.Function)));
#endif
            try
            {
                new Instance(module, imports, store);
            }
            catch (WasmTrap e) when (e.Kind == TrapKind.Trap)
            {
                // Its data or its start function. Its functions are there.
            }
            catch (WasmTrap)
            {
                others++;
                return;
            }
            foreach (Function f in store.Functions)
                if (f != null && f.Host == null && f.Code == null)
                    try
                    {
                        store.Prepare(f);
                    }
                    catch (WasmTrap e) when (e.Kind == TrapKind.Limit)
                    {
                        limits++;
                    }
        }
    }
}
