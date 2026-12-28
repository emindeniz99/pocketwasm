#if !WASM_NO_LOWERED && !WASM_NO_PIECES
using System;

namespace WasmCore
{
    /// <summary>What a module wants from the game that tools/lower has made of one with garbage collection, or of one for threads that can wait.</summary>
    public static class Lowered
    {
        /// <summary>Adds the five functions of it. tools/lower/README.md says how a game keeps an object of the module.</summary>
        public static Imports AddTo(Imports imports)
        {
            HostFunction all = Do;
            return imports
                .Add("lower", "clean", "iii:i", all)
                .Add("lower", "whole", "ii:i", all)
                .Add("lower", "box", "i:e", all)
                .Add("lower", "unbox", "e:i", all)
                .Add("lower", "wait", "ilii:i", all);
        }

        // One function for the five, for each more costs a game some 150 bytes. How many arguments there are says which it is.
        static long Do(Call c)
        {
            // A module can export what it imports, and then C# calls it.
            if (c.Caller == null)
                Fail.Trap("only a module can call this");
            int n = c.Count;
            if (n == 4)
                return c.Sleep();
            if (n == 3)
            {
                // What the running functions hold a module cannot tell in WebAssembly. Here all variables of all calls of a store stand in a few arrays. So a module sees numbers of the others in its store when they look like places in its own memory: modules of strangers get a store each, as always.
                c.Clean();
                return 0;
            }
            if (n == 2)
            {
                // A call from C# into the module is never paused, so what its collector may not leave half done comes through here.
                // One of the module itself: a function of the game would hear from nobody who calls it.
                Function f = c.Caller.Function("lower.slow");
                if (f.Home != c.Caller || !c.HasTypeOf(f))
                    Fail.Unlinkable("lower.slow is no function of tools/lower");
                return f.Call(c.Int(0), c.Int(1));
            }
            return c.Box();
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

        // memory.atomic.wait and notify, when the module has looked at the place: the place, how long, how many to wake, and whether it waits.
        internal long Sleep()
        {
            return Int(3) != 0
                ? store.Sleep(this, Memory, (uint)Int(0), Long(1))
                : store.Wake(Memory, (uint)Int(0), (uint)Int(2));
        }

#if !WASM_NO_STACKS
        // The reference of the module's heap that a value stands for, or 0. Objects of C# have none.
        internal int PlaceOf(int i)
        {
            return store.Placed(Caller, Long(i));
        }
#endif

        internal void Clean()
        {
            store.Clean(Caller, (uint)Int(0), (uint)Int(1), at);
        }

        // A number of the module for one of its objects, as a value of the game and back. Any other value is 0, which no list has.
        internal long Box()
        {
            return type.Key[0] == Type.I32 ? store.Box(Caller, Int(0)) : store.Placed(Caller, Long(0));
        }
    }

#if !WASM_NO_GC
    // An object of a translated module, for the game and other modules: only the module that made it knows more.
    sealed class Boxed
    {
        public Instance Of;
        public int Place;
    }
#endif

    partial class Store
    {
#if !WASM_NO_GC
        internal long Box(Instance of, int place)
        {
            return Outside(new Boxed { Of = of, Place = place });
        }

        internal int Placed(Instance of, long reference)
        {
            return Outsider(reference) is Boxed one && one.Of == of ? one.Place : 0;
        }
#else
        // Objects of modules that went out: whose, and its number there. The game and other modules get the place in this list, below 0 and odd, which no object of C# has. So no module can name what it never got.
        Instance[] boxedBy = new Instance[1];
        int[] boxed = new int[1];
        int boxes = 1;

        internal long Box(Instance of, int place)
        {
            // Above 0 it is where an object stands, for "own" of stacks-1, which asks at once. The others stay as long as the module, and each has one number.
            int i = 0;
            if (place < 0)
                for (i = 1; i < boxes && (boxed[i] != place || boxedBy[i] != of); i++) { }
            Spend(i >> 2);
            if (i == boxed.Length)
            {
                Room(i * 12L, "objects of a module");
                Array.Resize(ref boxedBy, i * 2);
                Array.Resize(ref boxed, i * 2);
                Take(i * 12L);
            }
            boxedBy[i] = of;
            boxed[i] = place;
            boxes = Ints.Max(boxes, i + 1);
            return i << 1 | int.MinValue | 1;
        }

        internal int Placed(Instance of, long reference)
        {
            int r = (int)reference,
                i = (r & int.MaxValue) >> 1;
            return r < 0 && (r & 1) != 0 && i < boxes && boxedBy[i] == of ? boxed[i] : 0;
        }

        // Objects of C# that a module got as an externref, for the languages that take their texts from the game: Dart and Java. Without the core's own objects such a reference is any number of 32 bits, and these are the numbers from First on.
        internal const int First = 0x60000000;
        object[] given = new object[0];

        // Where to look for a free place, and how many more objects until a collection is worth it.
        int nextGiven,
            untilSweep = 1024;

        /// <summary>A reference for modules to an object of C#: an externref for calls, globals and results. It is good until the next call into a module, and as long as a module has it.</summary>
        public long Reference(object x)
        {
            if (x == null)
                return 0;
            while (nextGiven < given.Length && given[nextGiven] != null)
                nextGiven++;
            if (nextGiven == given.Length)
            {
                int size = Ints.Max(256, nextGiven * 2);
                Room((size - nextGiven) * 16L, "objects of C#");
                Array.Resize(ref given, size);
                Take((size - nextGiven) * 16L);
            }
            untilSweep--;
            given[nextGiven] = x;
            return First + nextGiven++;
        }

        /// <summary>The object of C# that a reference means, or null.</summary>
        public object Object(long reference)
        {
            uint i = (uint)((int)reference - First);
            return i < (uint)given.Length ? given[i] : null;
        }

        // Forgets the objects that no module has any more. Only before a function of C# begins: in the middle it may hold some that nobody else knows.
        void Sweep(int used)
        {
            var kept = new object[given.Length];
            long all = globalCount + given.Length;
            long[] registers;
            for (int i = 0; (registers = RegistersOf(i, used, null, out int size)) != null; i++)
            {
                all += size;
                for (int k = 0; k < size; k++)
                    Keep((int)registers[k], kept);
            }
            for (int i = 0; i < globalCount; i++)
                Keep((int)Globals[i], kept);
            for (int i = 0; i < tableCount; i++)
                if (tables[i].Type == Type.Extern)
                {
                    all += tables[i].Length;
                    foreach (int one in tables[i].Items)
                        Keep(one, kept);
                }
            given = kept;
            int count = 0;
            foreach (object one in given)
                if (one != null)
                    count++;
            nextGiven = 0;
            untilSweep = Ints.Max(1024, count);
            Spend(all);
        }

        void Keep(int reference, object[] kept)
        {
            uint i = (uint)(reference - First);
            if (i < (uint)kept.Length)
                kept[i] = given[i];
        }
#endif
    }
}
#endif
