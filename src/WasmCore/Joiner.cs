#if !WASM_NO_JOIN
using System;
using System.Text;

namespace WasmCore
{
    /// <summary>
    /// Lets a module make another one while it runs and add it to itself: a language that comes as a plugin can translate its programs into WebAssembly, and they run without its interpreter.
    /// <para>It gives three functions of the module "wasm". <c>join(at, length) : id</c> takes the bytes of a module in the memory of the caller, checks it as any other, and starts it; 0 when it is refused.
    /// The new module may import from "env" what the caller exports, and always "memory" and "table", which are the caller's first ones. Its functions get into the caller's table by its own segments of elements.
    /// <c>leave(id)</c> lets go of the code when none of its functions runs any more. A call of one that is gone ends in a trap, or calls another one of the same type that was joined later and got its number: clear its places in the table, or fill them with the next one.
    /// <c>error(at, length) : length</c> writes why the last one was refused, as UTF-8 without a zero, and gives the length of the whole text.</para>
    /// <para>All that a joined module takes counts against the same <see cref="Limits"/> as its caller.</para>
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

        // What the modules of one caller may import.
        Instance lastCaller;
        Imports known;

        /// <summary>Gives a module the three functions.</summary>
        public Imports AddTo(Imports imports)
        {
            return imports
                .Add("wasm", "join", "ii:i", Join)
                .Add("wasm", "leave", "i:", Leave)
                .Add("wasm", "error", "ii:i", c =>
                {
                    byte[] text = Encoding.UTF8.GetBytes(error);
                    c.Spend(text.Length);
                    c.Memory.Write(c.Int(0), text.AsSpan(0, Ints.Min(text.Length, Ints.Max(c.Int(1), 0))));
                    return text.Length;
                });
        }

        long Join(Call c)
        {
            Instance caller = c.Caller;
            if (caller == null)
                Fail.Trap("only a module can join another one");
            Store store = caller.Store;
            Settle(c);
            // To read and check a byte takes as long as some instructions.
            ReadOnlySpan<byte> bytes = c.Bytes(0);
            c.Spend(1000 + bytes.Length * 10L);
            while (next < all.Length && all[next] != null)
                next++;
            if (next == all.Length)
            {
                store.Take(next * 16L, "a joined module");
                Array.Resize(ref all, next * 2);
            }
#if !WASM_NO_GC
            store.Tidy();
#endif
            var one = new Joined { Caller = caller, Bytes = bytes.Length * 2L };
            store.Take(one.Bytes, "a joined module");
            int id = next;
            all[id] = one;
            try
            {
                // The fuel above pays for some work of the validator with each byte, and not for the many types that a file of some KB can make it compare.
                var module = new Module(bytes.ToArray(), true, store.Rest, 1 << 14);
#if !WASM_NO_TRACES
                module.Name = (caller.Module.Name ?? "wasm") + "/joined";
#endif
                store.Take(module.Lists, "a joined module");
                one.Bytes += module.Lists;
                c.Spend(module.Lists);
                if (lastCaller != caller)
                {
                    // Two callers of one joiner can take turns.
                    c.Spend(caller.Module.Exports.Length * 100L);
                    known = new Imports(Imports).Add("env", caller);
                    if (caller.Memory != null)
                        known.Add("env", "memory", caller.Memory);
                    if (caller.Items[1].Length > 0)
                        known.Add("env", "table", caller.Items[1][0]);
                    lastCaller = caller;
                }
                store.Join(module, known, one);
                return id + 1;
            }
            catch (WasmTrap e)
                when (e.Kind == TrapKind.Malformed || e.Kind == TrapKind.Invalid || e.Kind == TrapKind.Unlinkable)
            {
                error = e.Message;
                Go(id, store, caller);
                return 0;
            }
            catch
            {
                Go(id, store, caller);
                throw;
            }
        }

        long Leave(Call c)
        {
            int id = c.Int(0) - 1;
            if ((uint)id >= (uint)all.Length || all[id] == null || all[id].Caller != c.Caller || all[id].Leaves)
                Fail.Trap("no such joined module");
            all[id].Leaves = true;
            leaving++;
            Settle(c);
            return 0;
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

    // A module that was joined: who did it, what counts for it, and the numbers of its functions in the store.
    sealed class Joined
    {
        public Instance Caller,
            Made;
        public long Bytes;
        public int[] Functions = new int[4];
        public int Count;
        public bool Leaves;
    }

    partial class Store
    {
        // While a joined module is made: its functions are noted, and take the places of others that the same caller let go.
        Joined joining;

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
            if (joining != null)
                joining.Made = one;
        }

        internal void Making(long bytes)
        {
            if (joining != null)
                joining.Bytes += bytes;
        }

        internal void Starts()
        {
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
#if WASM_COMPILED
            if (compiled > 0)
                return true;
#endif
            if (nesting > 1)
                return true;
            if (Among(one, frames, depth * 3))
                return true;
#if !WASM_NO_PAUSE
            for (int i = 0; i < apartCount; i++)
                if (Among(one, apart[i].Frames, apart[i].Calls))
                    return true;
#endif
#if !WASM_NO_STACKS
            for (int i = 0; i < stackCount; i++)
                if (
                    stacks[i].First != null
                        ? stacks[i].First.Home == one.Made
                        : Among(one, stacks[i].Frames, stacks[i].Calls)
                )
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
            for (int i = 0; i < one.Count; i++)
            {
                Function f = Functions[one.Functions[i]];
                one.Bytes += Drop(f);
                var gone = new Function(f) { Next = one.Caller.Free(f.TypeId) };
                one.Caller.Free(f.TypeId) = f.Address;
                Functions[f.Address] = gone;
            }
            Take(-one.Bytes);
            one.Count = 0;
            one.Bytes = 0;
#if !WASM_NO_GC
            for (int i = 0; i < instanceCount; i++)
                if (instances[i] == one.Made)
                {
                    instances[i] = instances[--instanceCount];
                    instances[instanceCount] = null;
                    break;
                }
#endif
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
            Note(f);
            return true;
        }

        void Note(Function f)
        {
            if (joining.Count == joining.Functions.Length)
                Array.Resize(ref joining.Functions, joining.Count * 2);
            joining.Functions[joining.Count++] = f.Address;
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
