using System;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace PocketWasm
{
    /// <summary>A module that runs: with its memory, its variables and what it imported.</summary>
    public sealed partial class Instance
    {
        public readonly Module Module;
        public readonly Store Store;
        internal FuncType[] Types;

        // By kind and by the numbers that the module uses.
        internal readonly Extern[][] Items = new Extern[5][];

        // The memory that instructions mean. Without one, an empty one, so that nobody has to ask.
        internal Memory Main;

        // Lets functions that wait go on.
        internal Function On;

#if !WASM_NO_SNAPSHOTS || WASM_GUESTS && !WASM_NO_GUEST_PLUGINS
        // The last number that the game gave a guest for an object. It stands in a saved state, so no later one takes a number that the state means another object by.
        internal int Given;
#endif

        // Segments for memory.init and table.init. Length 0 after they were dropped.
        internal int[] DataLengths;
        internal int[][] Elements;

        // For each function that it imports: the number in the store that was made for this instance alone, or 0. See Link.
        int[] mine;

        /// <summary>Links a module and runs its start function.</summary>
        /// <param name="store">Where it lives. Modules that import from each other share one; without it the instance gets its own.</param>
        public Instance(Module module, Imports imports = null, Store store = null)
            : this(module, imports, store, true) { }

        // begin: false when a saved state follows, then neither its data nor its start function are used.
        Instance(Module module, Imports imports, Store store, bool begin)
        {
            Function start;
            Fail.IfNull(module, nameof(module));
            Module = module;
            Store = store = store ?? new Store();
            store.Refuel();
#if !WASM_NO_JOIN
            store.Making(this);
#endif
            try
            {
                start = Fill(module, imports, store, begin);
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                throw Store.Converted(e);
            }
            // Outside: an exception of a C# function passes as it is.
#if !WASM_NO_JOIN
            store.Starts();
#endif
            if (start != null)
                start.Call();
#if !WASM_NO_SNAPSHOTS
            Holds();
#endif
        }

        // What the constructor does, and the start function if there is one. Not in the constructor itself: in a try clang gives each check of C# a jump and an entry of its own, 1 KB in this case.
        Function Fill(Module module, Imports imports, Store store, bool begin)
        {
            long lists = Lists(module);
            store.Charge(lists, "an instance");
#if !WASM_NO_JOIN
            store.Making(lists);
#endif
            Types = new FuncType[module.Types.Length];
#if !WASM_NO_FUNCTION_REFERENCES
            Link();
#else
            for (int i = 0; i < Types.Length; i++)
                Types[i] = store.Intern(module.Types[i]);
#endif
            for (int kind = 0; kind < 5; kind++)
                Items[kind] = new Extern[module.Items[kind].Length];
            var here = new int[5];
            mine = new int[module.Imported[0]];
            imports = imports ?? new Imports();
            foreach (Item one in module.Imports)
            {
                int kind = (int)one.Kind,
                    i = here[kind]++;
#if !WASM_NO_FUNCTION_REFERENCES
                Extern found = imports.Find(store, Here(one), module.Imports, out bool made);
#else
                Extern found = imports.Find(store, one, module.Imports, out bool made);
#endif
                Items[kind][i] = found;
                if (made)
                    mine[i] = found.Address;
            }
#if WASM_GUESTS && (!WASM_NO_GUEST_PLUGINS || WASM_COMPILED)
            imports.Looks?.Invoke(module);
#endif
            var r = new Reader(module.Bytes, 0, module.Bytes.Length);
#if !WASM_NO_FUNCTION_REFERENCES
            r.Known = store.List;
            r.Numbers = Numbers;
#endif
            for (int kind = 0; kind < 5; kind++)
            for (int i = here[kind]; i < Items[kind].Length; i++)
                Items[kind][i] = Make(module.Items[kind][i], (ExternKind)kind, (i - here[kind]) * 2, r);
#if WASM_ATOMICS
            for (int i = here[2]; i < Items[2].Length; i++)
                ((Memory)Items[2][i]).Shared = module.Items[2][i].Shared;
#endif
            Main = Memory ?? store.NoMemory;
            Keeps();
#if WASM_COMPILED
            if (module.Native != null)
                module.Native(this);
#endif
            DataLengths = new int[module.Data.Length];
            Elements = new int[module.Elements.Length][];
#if !WASM_NO_GC
            for (int i = 0; i < Elements.Length; i++)
                Elements[i] = new int[0];
            store.Add(this);
#endif
            for (int i = 0; i < Elements.Length; i++)
            {
                store.Charge(module.Elements[i].Length * 4L, "elements");
#if !WASM_NO_JOIN
                store.Making(module.Elements[i].Length * 4L);
#endif
                Elements[i] = Segment(module.Elements[i]);
            }
            for (int i = 0; i < Elements.Length; i++)
            {
                Segment one = module.Elements[i];
                if (!one.Active || With.Snapshots && !begin)
                    continue;
                int[] table = Table(one.Target).Items;
                long at = Constant(r, one.Offset);
#if !WASM_NO_MEMORIES
                at = Table(one.Target).Wide ? Store.Narrow(at) : (uint)at;
#else
                at = (uint)at;
#endif
                store.Within(at, one.Length, table.Length, "out of bounds table access");
                Array.Copy(Elements[i], 0, table, (int)at, one.Length);
                Elements[i] = new int[0];
            }
            for (int i = 0; i < DataLengths.Length; i++)
            {
                Segment one = module.Data[i];
                DataLengths[i] = one.Length;
                if (!one.Active || With.Snapshots && !begin)
                    continue;
                long to = Constant(r, one.Offset);
#if !WASM_NO_MEMORIES
                var memory = (Memory)Items[2][one.Target];
                to = memory.Wide ? Store.Narrow(to) : (uint)to;
#else
                Memory memory = Main;
                to = (uint)to;
#endif
                store.Within(to, one.Length, memory.Size, "out of bounds memory access");
                memory.Copy(new ReadOnlySpan<byte>(module.Bytes, one.Start, one.Length), to);
                DataLengths[i] = 0;
            }
            Moves(begin);
            // Without the validator it can be anything.
            Function start = (!With.Snapshots || begin) && module.Start >= 0 ? (Function)Items[0][module.Start] : null;
            if (start != null && start.Type.Key != ":")
                Fail.Trap("the start function has parameters or results");
            return start;
        }

        // The lists of an instance, and about 500 bytes for itself. What they name counts where it is made.
        static long Lists(Module module)
        {
            long lists = 500 + module.Types.Length * 20L + module.Data.Length * 4L + module.Elements.Length * 32L;
            foreach (Item[] one in module.Items)
                lists += one.Length * 8L;
            return lists + (module.Items[2].Length - module.Imported[2]) * 128L + module.Imported[0] * 4L;
        }

        // With WASM_BROWSER in a browser: gives the instance to the browser's own engine, when the module is one for it. Otherwise the compiler leaves out the calls of both.
        partial void Moves(bool begin);

        // An error when the instance is there: C# cannot do this with it.
        partial void Here(string what);

        Extern Make(Item one, ExternKind kind, int body, Reader r)
        {
            // In the types of the store. Not with Here: a copy of each item was a sixth of what an instance took.
#if !WASM_NO_FUNCTION_REFERENCES
            FuncType function = one.Function == null ? null : Store.List.All[places[one.Function.Id]];
            ValType type = TypeList.Place(one.Type, Module.List.All, places);
#else
            FuncType function = one.Function == null ? null : Store.Intern(one.Function);
            ValType type = one.Type;
#endif
            switch (kind)
            {
                case ExternKind.Function:
                    return new Function(Store, function, this, null)
                    {
                        Start = Module.Bodies[body],
                        End = Module.Bodies[body + 1],
                        Number = body >> 1,
                    };
#if !WASM_NO_FUNCTION_REFERENCES
                case ExternKind.Table:
                {
#if !WASM_NO_MEMORIES
                    var table = new Table(Store, type, 0, one.Max, one.Wide);
#else
                    var table = new Table(Store, type, 0, one.Max);
#endif
                    if (table.Grow(one.Min, one.At > 0 ? (int)Constant(r, one.At) : 0) < 0)
                        Fail.Limit("table too large");
                    table.Least = one.Min;
                    return table;
                }
#else
#if !WASM_NO_MEMORIES
                case ExternKind.Table:
                    return new Table(Store, type, one.Min, one.Max, one.Wide);
#else
                case ExternKind.Table:
                    return new Table(Store, type, one.Min, one.Max);
#endif
#endif
#if !WASM_NO_MEMORIES
                case ExternKind.Memory:
                    return new Memory(Store, one.Min, one.Max, one.Wide, one.PageLog);
#else
                case ExternKind.Memory:
                    return new Memory(Store, one.Min, one.Max);
#endif
#if !WASM_NO_EXCEPTIONS
                case ExternKind.Tag:
                    return new Tag(Store, function);
#endif
                default:
                {
                    var global = new Global(Store, type, one.Mutable, Constant(r, one.At));
#if !WASM_NO_SIMD
                    Store.GlobalsHigh[global.Address] = r.High;
#endif
                    return global;
                }
            }
        }

        int[] Segment(Segment one)
        {
            var items = new int[one.Declared ? 0 : one.Length];
            var r = new Reader(Module.Bytes, one.Start, Module.Bytes.Length);
#if !WASM_NO_FUNCTION_REFERENCES
            r.Known = Store.List;
            r.Numbers = Numbers;
#endif
            for (int i = 0; i < items.Length; i++)
                items[i] = one.Constants ? (int)Module.Constant(r, this) : Items[0][r.U()].Address;
            return items;
        }

        internal Table Table(int i)
        {
            return (Table)Items[1][i];
        }

        long Constant(Reader r, int at)
        {
            r.P = at;
            return Module.Constant(r, this);
        }

        // The value of a global for a constant.
        internal long Global(int i, Reader r)
        {
            int at = Items[3][i].Address;
#if !WASM_NO_SIMD
            r.High = Store.GlobalsHigh[at];
#endif
            return Store.Globals[at];
        }

        /// <summary>An export by its name, or null.</summary>
        public Extern Export(string name)
        {
            return Module.ExportsByName.TryGetValue(name, out Item one) ? Items[(int)one.Kind][one.At] : null;
        }

        /// <summary>A function that the module exports. Keep it when you call it often.</summary>
        public Function Function(string name)
        {
            var f = Export(name) as Function;
            if (f == null)
                Fail.Unlinkable("the module exports no function " + name + ". See Module.ExportNames");
            return f;
        }

        /// <summary>Calls an exported function, for example <c>Call("add", 2, 3)</c>.</summary>
        public long Call(string name, params long[] arguments)
        {
            return Function(name).Call(arguments);
        }

        // Runs a program of WASI. What it exports as _start is up to the program, so another function of this name is no error of the game.
        internal int Run()
        {
            Function start = Function("_start");
            if (start.Type.Params.Length != 0)
                Fail.Unlinkable("_start takes no arguments");
            int code = 0;
            try
            {
                start.Call();
            }
            catch (WasmTrap e) when (e.Kind == TrapKind.Exit)
            {
                code = e.Code;
            }
#if !WASM_NO_SERVICES
            catch
            {
                Store.End(false);
                throw;
            }
            Store.End(true);
#endif
            return code;
        }

#if !WASM_NO_PAUSE
        /// <summary>A call of an exported function that can stop in the middle, such as at the end of a frame. Nothing runs before <see cref="Execution.Run"/>, and until then nobody sees references among the arguments: let no other call run before it.</summary>
        public Execution Begin(string name, params long[] arguments)
        {
            return Function(name).Begin(arguments);
        }
#endif

        // The first function that Prepare has not looked at.
        int prepared;

        /// <summary>Translates functions before their first call, for some milliseconds, and says whether all are done. Without it each function is translated when it is called first, which can make a frame late: the largest one of QuickJS takes some milliseconds on a phone. Call it while the game loads.
        /// It takes memory for functions that are never called too, about four times as much as the file has of them.</summary>
        public bool WarmUp(double milliseconds = double.MaxValue)
        {
            Store.Idle();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            prepared = Ints.Max(prepared, Module.Imported[0]);
            while (prepared < Items[0].Length)
            {
                if (watch.Elapsed.TotalMilliseconds >= milliseconds)
                    return false;
                // One that cannot be translated throws here, and the next call goes on behind it.
                Store.Prepare((Function)Items[0][prepared++]);
            }
            return true;
        }

        /// <summary>
        /// Gives this instance functions of another one that was made after it, such as one that needs the memory of this one. It takes the place of each function that this instance imports from the module of that name.
        /// Make this instance with <see cref="Imports.MissingFunctionsTrap"/>, so that they may be missing until then. Both are in the same store. Other instances that import the same functions keep the old ones.
        /// </summary>
        /// <exception cref="WasmTrap">The other one does not export a function that is needed, or one of another type.</exception>
        public void Link(string module, Instance other)
        {
            Store.Idle();
            if (other.Store != Store)
                Fail.Unlinkable("the import is of another store: " + module);
#if WASM_SWITCHING
            // As for stacks. The code would go and come back with other cells, and the place where a continuation goes on says nothing in those.
            Store.Collect();
            Store.Refuel();
            if (Store.Stands(this))
                Fail.State("a continuation stands in the module");
#endif
            bool again = false;
            for (int pass = 0; pass < 2; pass++)
            {
                int i = 0;
                foreach (Item one in Module.Imports)
                {
                    if (one.Kind != ExternKind.Function)
                        continue;
                    int at = i++;
                    if (one.Module != module)
                        continue;
                    var f = other.Export(one.Name) as Function;
                    var here = (Function)Items[0][at];
                    if (f == null)
                        Fail.Unlinkable("unknown import: " + module + "." + one.Name);
                    if (!f.Fits(new Item { Function = here.Type }))
                        Fail.Unlinkable("incompatible import type: " + module + "." + one.Name);
                    // Nothing changes unless all of them fit. References that somebody has to a function which was made for this instance lead to the new one. A function that others use too stays, and they go on calling it.
                    if (pass == 0)
                        continue;
                    if (mine[at] != 0)
                        Store.Functions[mine[at]] = f;
                    again |= here.Address != mine[at];
                    Items[0][at] = f;
                    // Also when nothing has code yet: what is made from now on has the number of f.
                    Kept = null;
                }
            }
            // Code that was made before has the numbers of the old ones.
            if (again)
            {
                prepared = 0;
                for (int i = Module.Imported[0]; i < Items[0].Length; i++)
                    Store.Charge(-Store.Drop((Function)Items[0][i]));
            }
#if WASM_COMPILED
            if (Module.Native != null)
                Module.Native(this);
#endif
        }

        /// <summary>The memory of the module, or null. When it has several, the first one; <see cref="Export"/> gives those that have a name.</summary>
        public Memory Memory
        {
            get { return Items[2].Length > 0 ? (Memory)Items[2][0] : null; }
        }
    }
}
