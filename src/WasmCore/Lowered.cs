#if WASM_LOWERED
using System;

namespace WasmCore
{
    /// <summary>What a module wants from the game that tools/lower has made of one with garbage collection.</summary>
    public static class Lowered
    {
        /// <summary>Adds the four functions of it. tools/lower/README.md says how a game keeps an object of the module.</summary>
        public static Imports AddTo(Imports imports)
        {
            HostFunction all = Do;
            return imports
                .Add("lower", "roots", "iiiii:i", all)
                .Add("lower", "whole", "ii:i", all)
                .Add("lower", "box", "i:e", all)
                .Add("lower", "unbox", "e:i", all);
        }

#if WASM_LOWERED_VALUES
        /// <summary>The memory that a module imports, as large as it wants it: its objects stand in there too.</summary>
        public static Memory MemoryFor(Store store, Module module)
        {
            foreach (Item one in module.Imports)
                if (one.Kind == ExternKind.Memory)
                    return new Memory(store, one.Min, one.Max);
            return null;
        }
#endif

        // One function for the four, for each more costs a game some 150 bytes. How many arguments there are says which it is.
        static long Do(Call c)
        {
            int n = c.Count;
            if (n == 5)
                return c.Roots();
            if (n == 2)
            {
                // A call from C# into the module is never paused, so what its collector may not leave half done comes through here.
                Function f = c.Caller.Function("lower.slow");
                if (!c.HasTypeOf(f))
                    Fail.Unlinkable("lower.slow has another type");
                return f.Call(c.Int(0), c.Int(1));
            }
            // The place of an object in a list of the module, as a value of the game and back.
#if WASM_NO_GC
            // Only numbers that are no object of C# and no function go out.
            return c.IsReference ? c.Int(0) : c.Int(0) | int.MinValue | 1;
#else
            return c.Box();
#endif
        }
    }

    public readonly partial struct Call
    {
        internal int Count
        {
            get { return type.Params.Length; }
        }

        internal bool IsReference
        {
            get { return type.Key[0] == Type.Extern; }
        }

        internal bool HasTypeOf(Function f)
        {
            return f.Type.Key == type.Key;
        }

        internal long Roots()
        {
            return store.Roots(Memory, Int(0), Int(1), Int(2), Int(3), Int(4), at);
        }

#if !WASM_NO_GC
        sealed class Boxed
        {
            public int Place;
        }

        internal long Box()
        {
            // A value of the game that is none of these is place 0, which no list has.
            return !IsReference ? store.Reference(new Boxed { Place = Int(0) })
                : store.Object(Long(0)) is Boxed one ? one.Place
                : 0;
        }
#endif
    }

    partial class Store
    {
        // What the running functions hold. A module cannot tell in WebAssembly, and here all variables of all calls of a store stand in one array, or in one for each stack and each paused call whose place another one took. So a module sees numbers of the others in its store when they look like places in its own memory: modules of strangers get a store each, as always.
        // from..to of the heap; where the numbers go that may be references to there, room for how many with the 0 behind them, and which register is next. Gives the next one, or 0 after the last.
        internal long Roots(Memory memory, int from, int to, int place, int room, int i, int size)
        {
            long[] registers = Stack;
            int begins = 0,
                end = place + 4 * room - 4;
#if !WASM_NO_PAUSE
            int k = 0;
#endif
#if !WASM_NO_STACKS
            int n = 0;
#endif
            // A module of strangers may ask for anything.
            while (i >= 0)
            {
                Spend(Math.Max(0, size - i + begins) >> 3);
                for (; i - begins < size && place < end; i++)
                {
                    int x = (int)registers[i - begins];
                    if ((uint)(x - from) < (uint)(to - from) && (x & 7) == 7)
                    {
                        memory.WriteInt(place, x);
                        place += 4;
                    }
                }
                if (i - begins < size)
                    break;
                begins += size;
#if !WASM_NO_PAUSE
                if (k < apartCount)
                {
                    registers = apart[k].Registers;
                    size = apart[k++].Size;
                    continue;
                }
#endif
#if !WASM_NO_STACKS
                if (n < stackCount)
                {
                    Stacks.One one = stacks[n++];
                    // The registers of an open one are among those above. One that did not begin has its argument.
                    registers = one.First != null ? new long[] { one.Argument } : one.Registers;
                    size =
                        one.IsOpen ? 0
                        : one.First != null ? 1
                        : one.Size;
                    continue;
                }
#endif
                i = 0;
                break;
            }
            memory.WriteInt(place, 0);
            return i;
        }
    }
}
#endif
