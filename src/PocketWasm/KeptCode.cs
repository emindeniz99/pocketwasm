using System.Threading;

namespace PocketWasm
{
    // What the compiler made of a function. Nobody changes it afterwards, so instances share it.
    sealed class FunctionCode
    {
        public long[] Code,
            Constants;
        public int Locals,
            Frame;
#if !WASM_NO_SIMD
        public bool Wide;
#endif
#if !WASM_NO_EXCEPTIONS
        public Region[] Regions;
#endif

        // What it took to make it. Who finds it ready pays the same, or an event would need other steps at its second start.
        public long Steps;
    }

    // The code of a module, for its next instance: to make it takes more than half of the time of a short event. Code holds the numbers that a store gave, and those are the same when each instance gets a store of its own.
    sealed class KeptCode
    {
        // All of the store that stands in code.
        public long[] Sees;

        // By the number of the function. Instances on several threads may read and write here at once.
        public FunctionCode[] All;
    }

    partial class Function
    {
        internal void Take(FunctionCode made)
        {
            Given = Type.Params.Length;
            Main = Home.Main;
            Locals = made.Locals;
            Constants = made.Constants;
            Cost = 1 + (Locals >> 3);
            Store.Longest = Ints.Max(Store.Longest, made.Code.Length - 1);
#if !WASM_NO_EXCEPTIONS
            Regions = made.Regions;
#endif
#if !WASM_NO_SIMD
            Wide = made.Wide;
#endif
            Code = made.Code;
            // Last: the main loop takes a function that has a size for one that has code. When .NET has no memory for the arrays of its code, the next call compiles it again.
            Frame = made.Frame;
        }
    }

    partial class Instance
    {
        // Null for one whose code is its own: it has other numbers than it began with.
        internal KeptCode Kept;

        void Keeps()
        {
            var sees = new long[Types.Length * 2 + Items[0].Length + Items[1].Length + Items[3].Length * 2];
            int n = 0;
            for (int i = 0; i < Types.Length; i++)
            {
                sees[n++] = Types[i].Id;
#if !WASM_NO_FUNCTION_REFERENCES
                sees[n++] = Numbers[i];
#endif
            }
            n = Numbered(0, sees, n);
            n = Numbered(1, sees, n);
            int globals = n;
            n = Numbered(3, sees, n);
            // One that never changes is a constant in the code.
            foreach (Item one in Module.Items[3])
            {
                long address = sees[globals++];
                sees[n++] = one.Mutable ? 0 : Store.Globals[address];
            }
            KeptCode kept = Volatile.Read(ref Module.Kept);
            n = 0;
            while (kept != null && n < sees.Length)
                if (kept.Sees[n] != sees[n++])
                    kept = null;
            if (kept == null)
                Volatile.Write(
                    ref Module.Kept,
                    kept = new KeptCode { Sees = sees, All = new FunctionCode[Module.Bodies.Length >> 1] }
                );
            Kept = kept;
        }

        int Numbered(int kind, long[] to, int n)
        {
            foreach (Extern one in Items[kind])
                to[n++] = one.Address;
            return n;
        }
    }
}
