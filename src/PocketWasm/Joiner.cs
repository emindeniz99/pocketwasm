#if !WASM_NO_JOIN
using System;
using System.Text;

namespace PocketWasm
{
    /// <summary>
    /// Lets a module make another one while it runs and add it to itself: a language that comes as a plugin can translate its programs into WebAssembly, and they run without its interpreter.
    /// <para>It gives three functions of the module "wasm", and apps answer them for years: docs/doors.md. <c>join(at, length) : id</c> takes the bytes of a module in the memory of the caller, checks it as any other, and starts it.
    /// Below 0 it is refused and nothing changed: -45 when it is no module that can run here, -48 when <see cref="Limits.Bytes"/> has no room for it. What its start function runs into ends the call, as any other error.
    /// The new module may import from "env" what the caller exports, and always "memory" and "table", which are the caller's first ones. Its functions get into the caller's table by its own segments of elements. When a joined module joins one, that one belongs to the same caller too.
    /// <c>leave(id) : waiting</c> lets go of the code, and of a memory, tables and variables of its own, when none of its functions runs any more, and says for how many that is not so yet. With 0 it only looks again. A call of a function that is gone ends in a trap, or calls another one of the same type that was joined later and got its number: clear its places in the table, or fill them with the next one.
    /// <c>error(at, length) : length</c> writes why the last one was refused, as UTF-8 without a zero, and gives the length of the whole text.</para>
    /// <para>All that a joined module takes counts against the same <see cref="Limits"/> as its caller. A state of a module that has others with it cannot be saved.</para>
    /// </summary>
    public sealed class Joiner
    {
        /// <summary>What a joined module may import beside what its caller exports. Null: nothing.</summary>
        public Imports Imports;

        // By their id less 1. Null where one is gone.
        Joined[] all = new Joined[4];

        // No id below next is free. How many wait until their functions are done.
        int next,
            leaving;
        string error = "";

        // As everywhere at this door, docs/doors.md: errors of WASI, below 0.
        const int NoModule = -45,
            NoRoom = -48;

        // What the modules of one caller may import.
        Instance lastCaller;
        Imports known;

        /// <summary>Gives a module the three functions.</summary>
        public Imports AddTo(Imports imports)
        {
            return imports
                .Add("wasm", "join", "ii:i", Join)
                .Add("wasm", "leave", "i:i", Leave)
                .Add("wasm", "error", "ii:i", c =>
                {
                    byte[] text = Encoding.UTF8.GetBytes(error);
                    c.Spend(text.Length);
                    c.Memory.Write(c.Int(0), text.AsSpan(0, Ints.Min(text.Length, Ints.Max(c.Int(1), 0))));
                    return text.Length;
                })
                // What a later plugin asks for, and this app has not.
                .AddUnknown("wasm");
        }

        // What a joined module joins belongs to who joined that one, and not to code that can go.
        static Instance Maker(Call c)
        {
            if (c.Caller == null)
                Fail.Trap("only a module can join another one");
            return c.Caller.Maker;
        }

        long Join(Call c)
        {
            Instance caller = Maker(c);
            Store store = caller.Store;
            Settle(c);
            while (next < all.Length && all[next] != null)
                next++;
            if (next == all.Length)
                Array.Resize(ref all, next * 2);
#if !WASM_NO_GC
            store.Tidy();
#endif
            var one = new Joined { Caller = caller };
            int id = next;
            all[id] = one;
#if !WASM_NO_SNAPSHOTS
            caller.Parts++;
#endif
            try
            {
                // To read and check a byte takes as long as some instructions.
                ReadOnlySpan<byte> bytes = c.Bytes(0);
                c.Spend(1000 + bytes.Length * 10L);
                // With about 500 for the lists of it here.
                long size = 500 + bytes.Length * 2L;
                store.Charge(size, "a joined module");
                one.Bytes = size;
                // The fuel above pays for some work of the validator with each byte, and not for the many types that a file of some KB can make it compare.
                var module = new Module(bytes.ToArray(), true, store.Rest, 1 << 14);
#if !WASM_NO_TRACES
                module.Name = (caller.Module.Name ?? "wasm") + "/joined";
#endif
                store.Charge(module.Lists, "a joined module");
                one.Bytes += module.Lists;
                c.Spend(module.Lists);
                if (lastCaller != caller)
                {
                    // Two callers of one joiner can take turns.
                    c.Spend(caller.Module.Exports.Length * 100L);
                    // It has a memory, for the module came out of one.
                    known = new Imports(Imports).Add("env", caller).Add("env", "memory", caller.Memory);
                    if (caller.Items[1].Length > 0)
                        known.Add("env", "table", caller.Items[1][0]);
                    lastCaller = caller;
                }
                store.Join(module, known, one);
                return id + 1;
            }
            // When the steps are over the call ends behind this, whatever it gives.
            catch (WasmTrap e) when (!one.Starts && (e.Kind <= TrapKind.Unlinkable || e.Kind == TrapKind.Limit))
            {
                error = e.Message;
                Go(id, store, c.Caller);
                return e.Kind == TrapKind.Limit ? NoRoom : NoModule;
            }
            catch
            {
                Go(id, store, c.Caller);
                throw;
            }
        }

        long Leave(Call c)
        {
            Instance caller = Maker(c);
            int id = c.Int(0) - 1;
            if (id != -1)
            {
                if ((uint)id >= (uint)all.Length || all[id] == null || all[id].Caller != caller || all[id].Leaves)
                    Fail.Trap("no such joined module");
                all[id].Leaves = true;
                leaving++;
            }
            Settle(c);
            return leaving;
        }

        // Lets go of one that failed. Its start function may have made a stack that waits: then it goes as after "leave".
        void Go(int id, Store store, Instance caller)
        {
            if (!all[id].Leaves)
                leaving++;
            all[id].Leaves = true;
            if (!store.Runs(all[id], caller))
                Part(id, store);
        }

        void Part(int id, Store store)
        {
            store.Part(all[id]);
#if !WASM_NO_SNAPSHOTS
            all[id].Caller.Parts--;
#endif
            all[id] = null;
            leaving--;
            next = Ints.Min(next, id);
        }

        // Lets go of those whose functions do not run. A joiner can have callers in several stores: those of another one wait for a call from there, because only it knows their numbers and what runs.
        void Settle(Call c)
        {
            if (leaving == 0)
                return;
            Store store = c.Caller.Store;
            c.Spend(all.Length);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].Leaves && all[i].Caller.Store == store && !store.Runs(all[i], c.Caller))
                    Part(i, store);
        }
    }

    // A module that was joined: who did it, what counts for it, and the numbers of its functions, tables and variables in the store.
    sealed class Joined
    {
        public Instance Caller,
            Made;
        public long Bytes;
        public readonly PlaceList Functions = new PlaceList(),
            Tables = new PlaceList(),
            Globals = new PlaceList();

        // Starts: it is made, and its start function begins.
        public bool Starts,
            Leaves;
    }

    sealed class PlaceList
    {
        public int[] All = new int[4];
        public int Count;

        public void Add(int one)
        {
            if (Count == All.Length)
                Array.Resize(ref All, Count * 2);
            All[Count++] = one;
        }
    }

    partial class Store
    {
        // While a joined module is made: its functions are noted, and take the places of others that the same caller let go.
        Joined joining;

        // Places of tables and variables that went with a joined module. Only another joined one takes them: the numbers of any other module follow each other, and compiled code counts on that.
        readonly PlaceList freeTables = new PlaceList(),
            freeGlobals = new PlaceList();

        internal long Rest
        {
            get { return limits.Bytes - taken; }
        }

        internal void Join(Module module, Imports imports, Joined one)
        {
            joining = one;
            try
            {
                new Instance(module, imports, this);
            }
            finally
            {
                joining = null;
            }
        }

        // While an instance is made: what is there belongs to it until its start function runs.
        internal void Making(Instance one)
        {
            if (joining == null)
                return;
            joining.Made = one;
            one.maker = joining.Caller;
        }

        internal void Making(long bytes)
        {
            if (joining != null)
                joining.Bytes += bytes;
        }

        internal void Starts()
        {
            if (joining != null)
                joining.Starts = true;
            joining = null;
        }

        // Whether a function of it runs or waits. Between C# functions that call each other nobody knows, so the answer is yes there.
        // The frames are of those that wait. The one that runs is of the instance that calls the joiner. When its code went, another function got its number, and it went on in the code of that one.
        internal bool Runs(Joined one, Instance caller)
        {
            if (one.Made == null)
                return false;
            if (one.Made == caller)
                return true;
#if WASM_NO_GC && !WASM_NO_LOWERED && !WASM_NO_PIECES
            // For looking at each in Part.
            Spend(boxes);
#endif
#if WASM_COMPILED
            if (compiled > 0)
                return true;
#endif
            if (nesting > 1)
                return true;
            if (Among(one, frames, depth * 3))
                return true;
#if !WASM_NO_PAUSE
            // For looking at each, also at one without a call.
            Spend(apartCount);
            for (int i = 0; i < apartCount; i++)
                if (Among(one, apart[i].Frames, apart[i].Calls))
                    return true;
#endif
#if !WASM_NO_STACKS
            Spend(stackCount);
            for (int i = 0; i < stackCount; i++)
                if (
                    stacks[i].First != null
                        ? stacks[i].First.Home == one.Made
                        : Among(one, stacks[i].Frames, stacks[i].Calls)
                )
                    return true;
#endif
#if WASM_SWITCHING
            if (Stands(one.Made))
                return true;
#endif
            return false;
        }

        bool Among(Joined one, int[] calls, int count)
        {
            Spend(count);
            for (int i = 0; i < count; i += 3)
                if (Functions[calls[i]].Home == one.Made)
                    return true;
            return false;
        }

        // The code goes, and a function that traps takes the place of each of its functions: who kept a reference gets that one, or one of the same type that the same caller joins later.
        internal void Part(Joined one)
        {
            for (int i = 0; i < one.Functions.Count; i++)
            {
                Function f = Functions[one.Functions.All[i]];
                one.Bytes += Drop(f);
                var gone = new Function(f) { Next = one.Caller.Free(f.TypeId) };
                one.Caller.Free(f.TypeId) = f.Address;
                Functions[f.Address] = gone;
            }
            // What it did not import is its own, and nobody else can import anything of it.
            for (int i = 0; i < one.Tables.Count; i++)
            {
                Table t = tables[one.Tables.All[i]];
                one.Bytes += 64 + t.Items.Length * 4L;
                t.Items = new int[0];
                freeTables.Add(t.Address);
            }
            for (int i = 0; i < one.Globals.Count; i++)
            {
                int at = one.Globals.All[i];
                one.Bytes += 64;
                // A collector looks at all of them.
                Globals[at] = 0;
#if !WASM_NO_SIMD
                GlobalsHigh[at] = 0;
#endif
                freeGlobals.Add(at);
            }
            Extern[] memories = one.Made?.Items[2];
            if (memories != null)
                for (int i = one.Made.Module.Imported[2]; i < memories.Length; i++)
                    if (memories[i] != null)
                        one.Bytes += ((Memory)memories[i]).Counts;
            Charge(-one.Bytes);
#if WASM_NO_GC && !WASM_NO_LOWERED && !WASM_NO_PIECES
            // The list of objects that went out would keep the instance, and nobody counts that.
            for (int i = 0; one.Made != null && i < boxes; i++)
                if (boxedBy[i] == one.Made)
                    boxedBy[i] = null;
#endif
#if !WASM_NO_GC
            Remove(one.Made);
#endif
        }

        // For a table or a variable of a joined module: the place of one that is gone, or -1.
        int Again(PlaceList its, PlaceList free)
        {
            if (its == null || free.Count == 0)
                return -1;
            int at = free.All[free.Count - 1];
            its.Add(at);
            free.Count--;
            return at;
        }

        // Whether a function of a joined module took the place of one that is gone.
        bool Replaces(Function f)
        {
            ref int free = ref joining.Caller.Free(f.TypeId);
            if (free == 0)
                return false;
            f.Address = free;
            free = Functions[free].Next;
            Functions[f.Address] = f;
            joining.Functions.Add(f.Address);
            return true;
        }
    }

    partial class Function
    {
        // The next place of a function of this type that is gone, or 0.
        internal int Next;

        // Stands for one that is gone.
        internal Function(Function gone)
            : base(gone.Store, ExternKind.Function)
        {
            Type = gone.Type;
            TypeId = gone.TypeId;
            Address = gone.Address;
            Host = Gone;
        }

        static readonly HostFunction Gone = c =>
        {
            Fail.Trap("the function belongs to a joined module that is gone");
            return 0;
        };
    }

    partial class Instance
    {
        // Who joined it, or null.
        internal Instance maker;

        internal Instance Maker
        {
            get { return maker ?? this; }
        }

#if !WASM_NO_SNAPSHOTS
        // How many modules it joined that are still there.
        internal int Parts;

        // The memory of this one may say that they are there, and a state has none of them.
        void Whole()
        {
            if (Parts > 0)
                Fail.State(
                    "the module joined others to itself, and a state has only its own things. It has to let them go first"
                );
        }
#endif

        // For each type the first place of a function that is gone.
        int[] free = new int[0];

        internal ref int Free(int type)
        {
            if (type >= free.Length)
                Array.Resize(ref free, (type + 1) * 2);
            return ref free[type];
        }
    }
}
#endif
