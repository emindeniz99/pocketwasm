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
            return c.Int(0);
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

        internal bool HasTypeOf(Function f)
        {
            return f.Type.Key == type.Key;
        }

        // What the running functions hold. A module cannot tell in WebAssembly, and here all variables of all calls of a store stand in one array, also of those that are paused. So a module sees numbers of the others in its store when they look like places in its own memory: modules of strangers get a store each, as always.
        // The places from..to of the heap, where the numbers go that may be references to there, room for how many with the 0 behind them, and which register is next. Gives the next one, or 0 after the last.
        internal long Roots()
        {
            uint from = (uint)Int(0),
                size = (uint)Int(1) - from;
            int to = Int(2),
                end = to + 4 * Int(3) - 4,
                i = Int(4);
            Memory memory = Memory;
            // A module of strangers may ask for anything.
            if (i < 0)
                i = at;
            Spend(Math.Max(0, at - i) >> 3);
            for (; i < at && to < end; i++)
            {
                int x = (int)store.Stack[i];
                if ((uint)x - from < size && (x & 7) == 7)
                {
                    memory.WriteInt(to, x);
                    to += 4;
                }
            }
            memory.WriteInt(to, 0);
            return i < at ? i : 0;
        }

#if !WASM_NO_GC
        sealed class Boxed
        {
            public int Place;
        }

        internal long Box()
        {
            // A value of the game that is none of these is place 0, which no list has.
            return type.Key[0] == Type.I32 ? store.Reference(new Boxed { Place = Int(0) })
                : store.Object(Long(0)) is Boxed one ? one.Place
                : 0;
        }
#endif
    }
}
#endif
