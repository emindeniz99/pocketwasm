#if WASM_PROPOSALS && !WASM_NO_GC
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PocketWasm
{
    // The proposal "JIT interface": func.new makes a function from the bytes of its code in a memory, which sees only what an environment of the module lists. The text of 2026-07-27, phase 1: it has no tests yet and can change.
    // Joiner.cs does the same for whole modules and needs no proposal. The code of such a function stays as long as its store, because nobody can say when the last reference is gone.

    // What new code sees: for each kind of an export, and 5 for types, the numbers in the module that lists them. The code counts each kind from 0.
    sealed class Environment
    {
        public readonly int[][] Lists = { new int[0], new int[0], new int[0], new int[0], new int[0], new int[0] };
        public int Count;
    }

    partial class Reader
    {
        // func.new: a 0 for later, a memory (X), a type (Y), an environment. Where these three stand.
        protected int Sees,
            NewAt;

        void NewFunction()
        {
            if (Byte() != 0)
                Fail.Malformed("malformed func.new: zero byte expected");
            NewAt = P;
            X = U();
            Y = U();
            Sees = U();
        }
    }

    partial class Module
    {
        internal readonly List<Environment> Environments = new List<Environment>();

        // A section 14 is one environment, and there can be several. The text does not say where they stand, so anywhere.
        void ReadEnvironment(Reader r)
        {
            if (r.Byte() != 0)
                Fail.Malformed("malformed environment: zero byte expected");
            var one = new Environment { Count = r.Count() };
            // An empty one takes room too.
            if ((left -= (one.Count + 3) * 100L) < 0)
                Fail.Limit("the module has too many parts");
            var counts = new int[6];
            for (int i = one.Count; i > 0; i--)
            {
                int kind = r.Byte();
                if (kind > 5)
                    Fail.Malformed("malformed kind in an environment");
                ref int[] list = ref one.Lists[kind];
                if (counts[kind] == list.Length)
                    Array.Resize(ref list, Ints.Max(4, list.Length * 2));
                list[counts[kind]++] = r.U();
            }
            for (int kind = 0; kind < 6; kind++)
                Array.Resize(ref one.Lists[kind], counts[kind]);
            Environments.Add(one);
        }

        // When all other sections are read. A function in an environment is one that new code may ref.func, as if it was exported.
        void CheckEnvironments()
        {
            foreach (Environment one in Environments)
                for (int kind = 0; kind < 6; kind++)
                    foreach (int i in one.Lists[kind])
                    {
                        if ((uint)i >= (uint)(kind == 5 ? Types.Length : Items[kind].Length))
                            Fail.Invalid("unknown function, table, memory, global, tag or type in an environment");
                        if (kind == 0)
                            Refer(i);
                    }
        }

        // The module that new code sees: parts of the one that made it. The types are the same objects, so everything that compares types goes on as before.
        internal Module(Module outer, Environment sees, byte[] code)
        {
            Bytes = code;
#if !WASM_NO_TRACES
            Name = (outer.Name ?? "wasm") + "/new";
#endif
            List = outer.List;
            int[] types = sees.Lists[5];
            Types = new FuncType[types.Length];
            Numbers = new int[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                Types[i] = outer.Types[types[i]];
                Numbers[i] = outer.Numbers[types[i]];
            }
            for (int kind = 0; kind < 5; kind++)
            {
                int[] list = sees.Lists[kind];
                Items[kind] = new Item[list.Length];
                Imported[kind] = list.Length;
                for (int i = 0; i < list.Length; i++)
                    Items[kind][i] = outer.Items[kind][list[i]];
            }
        }
    }

    partial class Instance
    {
        Instance(Instance outer, Module module, Environment sees)
        {
            Module = module;
            Store = outer.Store;
            places = outer.places;
            Types = new FuncType[module.Types.Length];
            Numbers = new int[Types.Length];
            for (int i = 0; i < Types.Length; i++)
            {
                int at = sees.Lists[5][i];
                Types[i] = outer.Types[at];
                Numbers[i] = outer.Numbers[at];
            }
            for (int kind = 0; kind < 5; kind++)
            {
                int[] list = sees.Lists[kind];
                Items[kind] = new Extern[list.Length];
                for (int i = 0; i < list.Length; i++)
                    Items[kind][i] = outer.Items[kind][list[i]];
            }
            Main = Memory ?? Store.NoMemory;
            DataLengths = new int[0];
            Elements = new int[0][];
        }

        // at: where the numbers of func.new stand in the module.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal int NewFunction(int at, long start, long length)
        {
            var r = new Reader(Module.Bytes, at, Module.Bytes.Length);
            var memory = (Memory)Items[2][r.U()];
            int type = r.U();
            Environment sees = Module.Environments[r.U()];
            // To check a byte takes as long as some instructions.
            start = (uint)start;
            length = (uint)length;
            Store.Within(start, (int)Ints.Min(length, int.MaxValue), memory.Size, "out of bounds memory access");
            Store.Spend(1000 + length * 10 + sees.Count * 4L);
            long bytes = 1000 + length + sees.Count * 16L;
            // With the function that Store.Add counts.
            Store.Room(bytes + 128, "new code");
            var code = new byte[length];
            memory.Read((int)start, (int)length).CopyTo(code);
            var module = new Module(Module, sees, code);
            try
            {
#if !WASM_NO_VALIDATOR
                new Validator(module, 1 << 14).CheckNew(Module.Types[type]);
#endif
            }
            catch (WasmTrap e) when (e.Kind == TrapKind.Malformed || e.Kind == TrapKind.Invalid)
            {
                Fail.Trap("func.new: " + e.Message);
            }
            var made = new Function(Store, Types[type], new Instance(this, module, sees), null)
            {
                Start = 0,
                End = code.Length,
            };
            // Only now: code that is wrong, or for which the device has no memory, is gone again.
            Store.Charge(bytes);
            return made.Address;
        }
    }

#if !WASM_NO_VALIDATOR
    partial class Validator
    {
        internal void CheckNew(FuncType type)
        {
            Body(type, 0, End);
        }

        void NewFunction()
        {
            if ((uint)Sees >= (uint)m.Environments.Count)
                Fail.Invalid("unknown environment");
            FuncType t = TypeAt(Y, Type.Func);
            int at = Memory(X);
            Pop(at);
            Pop(at);
            Push(t.Reference | Type.NotNull);
        }
    }
#endif
}
#endif
