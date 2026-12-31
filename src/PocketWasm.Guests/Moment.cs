#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace PocketWasm
{
    // What ScriptHost.Checkpoint keeps: a copy for this very instance. Snapshot.cs makes bytes that another start of the game can read, which takes ten times as long and is not in every game.
    public sealed partial class Instance
    {
        internal sealed class Moment
        {
            public long[] Globals,
                High;
            public int[][] Tables,
                Elements;
            public int[] DataLengths;
            public Memory[] Memories;
        }

        internal Moment Copy()
        {
            Store.Idle();
            Here("saved");
            // Another module may have it too, and the way back would change it for both.
            if (Module.Imported[1] + Module.Imported[2] + Module.Imported[3] > 0)
                Fail.State("the engine imports a memory, a table or a global, and so it cannot go back");
            var one = new Moment
            {
                Globals = new long[Items[3].Length],
                High = new long[Items[3].Length],
                Tables = new int[Items[1].Length][],
                Memories = new Memory[Items[2].Length],
                DataLengths = (int[])DataLengths.Clone(),
                Elements = (int[][])Elements.Clone(),
            };
            for (int i = 0; i < one.Globals.Length; i++)
            {
                var g = (Global)Items[3][i];
                Plain(g.Type, one.Globals[i] = Store.Globals[g.Address]);
#if !WASM_NO_SIMD
                one.High[i] = Store.GlobalsHigh[g.Address];
#endif
            }
            for (int i = 0; i < one.Tables.Length; i++)
            {
                var t = (Table)Items[1][i];
                foreach (int item in one.Tables[i] = (int[])t.Items.Clone())
                    Plain(t.Type, item);
            }
            for (int i = 0; i < one.Memories.Length; i++)
                one.Memories[i] = Copied((Memory)Items[2][i], (Memory)Items[2][i]);
            return one;
        }

        // The moment stays as it is, for the next time.
        internal void GoBack(Moment one)
        {
            for (int i = 0; i < one.Memories.Length; i++)
            {
                var now = (Memory)Items[2][i];
                now.Swap(Copied(now, one.Memories[i]));
            }
            for (int i = 0; i < one.Globals.Length; i++)
            {
                int at = Items[3][i].Address;
                Store.Globals[at] = one.Globals[i];
#if !WASM_NO_SIMD
                Store.GlobalsHigh[at] = one.High[i];
#endif
            }
            for (int i = 0; i < one.Tables.Length; i++)
            {
                var t = (Table)Items[1][i];
                Store.Count((one.Tables[i].Length - t.Items.Length) * 4L);
                t.Items = (int[])one.Tables[i].Clone();
            }
            DataLengths = (int[])one.DataLengths.Clone();
            Elements = (int[][])one.Elements.Clone();
        }

        // Another memory with what is in this one.
        static Memory Copied(Memory kind, Memory from)
        {
            long more = 0;
            Memory to = kind.Another(from.Size, ref more);
            to.Copy(from, 0, 0, from.Size);
            return to;
        }

        // Nobody would know that the moment still has an object.
        static void Plain(ValType type, long value)
        {
#if !WASM_NO_FUNCTION_REFERENCES
            type = Type.Family(type);
#endif
            if (value != 0 && Type.IsReference(type) && type != Type.Func)
                Fail.State("the engine keeps objects in a table or a global, and so it cannot go back");
        }
    }
}
#endif
