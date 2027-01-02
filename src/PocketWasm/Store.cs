using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace PocketWasm
{
    /// <summary>Where instances live: they share the limits and the stack, and can import from each other. For one thread at a time. What was made in a store lives as long as the store.</summary>
    public sealed partial class Store
    {
        readonly Limits limits;
#if WASM_NO_FUNCTION_REFERENCES
        readonly Dictionary<string, FuncType> types = new Dictionary<string, FuncType>(NameHash.Compare);
#endif

        // The first one stays empty: 0 is null.
        internal Function[] Functions = new Function[16];
        internal long[] Globals = new long[16];
#if !WASM_NO_SIMD
        internal long[] GlobalsHigh = new long[16];
#endif
        Table[] tables = new Table[4];
        int functionCount = 1,
            globalCount,
            tableCount;
        long taken;
        internal readonly Memory NoMemory;

        // How many calls from C# are open, whether C# code of the user runs, the first register that nobody uses.
        int nesting,
            top,
            depth;
        bool inHost;

        // Whether this call asked for memory that Limits.Bytes did not allow. Rust and others end themselves then, and say no more than "unreachable".
        internal bool Refused;

        string Dead()
        {
            return Refused ? "unreachable, after Limits.Bytes allowed no more memory" : "unreachable";
        }

        // Registers of all running functions, and where to go on after a call. The main loop looks at 4096 of them at once, so there are as many more than the limit allows: it is limits.Registers that everybody compares with.
        // It begins small and grows in Need: whoever writes behind the registers of the last function asks there first, and has to look at this field again afterwards.
        internal long[] Stack;

        // From here on they hold what other calls left there. Where stacks of a module take turns that would keep objects, and the stacks that these know, for good: so a function that needs more of them clears them first. The end where nobody asks for that.
        int clean
        {
            get { return Stack.Length - unclean; }
            set { unclean = Stack.Length - value; }
        }

        // How many there are, with the window behind the last register, because the main loop compares with the end of the array.
        int unclean = Cell.Window;

        // Three for each call: the function, its next instruction, its first register.
        int[] frames;

        // For how many calls it has places. It grows in Reach.
        int deep;

        // The number of cells of the longest function.
        internal int Longest;

        public Store(Limits limits = null)
        {
            this.limits = limits = limits ?? new Limits();
            me = new WeakReference(this);
            Fuel = limits.Fuel;
#if WASM_COMPILED || WASM_SWITCHING
            // Code that was compiled with the game keeps the array while it runs, and a switch goes on in the main loop.
            Stack = new long[limits.Registers + Cell.Window];
#else
            Stack = new long[Ints.Min(limits.Registers, 1024) + Cell.Window];
#endif
            deep = Ints.Min(limits.Depth, 256);
            frames = new int[deep * 3 + 3];
            NoMemory = new Memory(this, 0L, 0L);
#if !WASM_NO_FUNCTION_REFERENCES
            List.Store = this;
#endif
        }

        /// <summary>The steps that are left. Each call from outside starts with <see cref="Limits.Fuel"/>; a function of C# may add or take some.</summary>
        public long Fuel;

        /// <summary>Whether a module of this store runs now, so that C# works for a call.</summary>
        public bool IsBusy
        {
            get { return nesting > 0; }
        }

        /// <summary>The bytes that count against <see cref="Limits.Bytes"/>.</summary>
        public long BytesUsed
        {
            get { return taken; }
        }

        // So that the place in the code can be added: see Run.
        const long MostFuel = long.MaxValue / 2;

        /// <summary>What <see cref="Limits.Fuel"/> gives to a call from outside.</summary>
        public long MaxSteps
        {
            get { return Ints.Min(limits.Fuel, MostFuel / 2); }
        }

        // What C# starts gets the fuel for a call. What a module starts through C# shares its own, which C# may just have changed.
        internal void Refuel()
        {
            Refused &= nesting > 0;
            Fuel = Ints.Min(nesting == 0 ? limits.Fuel : Fuel, MostFuel);
        }

        // Whether the limit allows so many more. What costs fuel or asks .NET for memory asks this first and takes them when it is done: a call that ends between the two would leave them counted for good.
        internal bool Has(long bytes)
        {
            return taken + bytes <= limits.Bytes;
        }

        // False when the limit does not allow it.
        internal bool Charge(long bytes)
        {
            if (!Has(bytes))
                return false;
            taken += bytes;
            return true;
        }

        // For what is gone again when a call ends, such as a copy for a C# function: it has to fit beside what the store holds, and is not counted.
        internal void Fits(long bytes)
        {
            if (!Has(bytes))
                Fail.Memory("a copy of " + bytes + " bytes");
        }

        /// <summary>Counts bytes that C# keeps for a module against <see cref="Limits.Bytes"/>, or ends in a <see cref="WasmTrap"/> that names <paramref name="what"/>. Less than 0 gives them back.</summary>
        public void Charge(long bytes, string what)
        {
            if (!Charge(bytes))
                Fail.Memory(what);
        }

        // For what is counted when it is there. An array for which the device has no memory would stay counted for good.
        internal void Room(long bytes, string what = "code")
        {
            if (!Has(bytes))
                Fail.Memory(what);
        }

        // Places for so many calls that wait. More than at first counts too.
        void Reach(int calls)
        {
            if (calls > limits.Depth)
                Fail.Limit("call stack exhausted");
            if (calls <= deep)
                return;
            int most = Ints.Min(limits.Depth, Ints.Max(calls, deep * 2));
            long bytes = (most - deep) * 12L;
            Room(bytes, "waiting calls");
            Array.Resize(ref frames, most * 3 + 3);
            Charge(bytes);
            deep = most;
        }

        // f calls the function to, and there was no place for that. The main loop ends, and goes on with it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Deeper(Function f, int pc, int fp, Function to, int at)
        {
            At(f, pc);
            Reach(depth + 1);
            Stay(f, pc, fp);
            depth++;
            Fuel -= pc;
            if (Begin(to, at))
                again = true;
        }

        internal int MostRegisters
        {
            get { return limits.Registers; }
        }

        // Room for registers up to end. More than at first counts against Limits.Bytes.
        internal bool Need(int end)
        {
            if (end > limits.Registers)
                Fail.Limit("call stack exhausted");
            int had = Stack.Length - Cell.Window;
            if (end <= had)
                return false;
            int size = Ints.Min(limits.Registers, Ints.Max(end, had * 2));
#if !WASM_NO_SIMD
            long bytes = (size - had) * (high == null ? 8L : 16L);
            Room(bytes, "registers");
            if (high != null)
                Array.Resize(ref high, size + Cell.Window);
#else
            long bytes = (size - had) * 8L;
            Room(bytes, "registers");
#endif
            Array.Resize(ref Stack, size + Cell.Window);
            Charge(bytes);
            // What is new is clean. Up to the old end nobody knows.
            if (unclean > Cell.Window)
                unclean += size - had;
            return true;
        }

        // The start of a function that has no code yet, or needs registers that hold something: what the main loop does at Enter for the others. It goes on at Resume. False when it is out of fuel.
        [MethodImpl(MethodImplOptions.NoInlining)]
        bool Begin(Function f, int fp)
        {
            At(f, 0);
            if (f.Code == null)
                Compile(f);
            int end = fp + f.Frame,
                variables = fp + f.Given;
            bool grew = Need(end);
            if (end > clean)
            {
                int from = Ints.Max(clean, variables);
                clean = Ints.Min(end + 64, Stack.Length - Cell.Window);
                Array.Clear(Stack, from, clean - from);
            }
            Array.Clear(Stack, variables, f.Locals - f.Given);
            if (f.Constants != null)
                Array.Copy(f.Constants, 0, Stack, fp + f.Locals - Compiler.MostKept, f.Constants.Length);
#if !WASM_NO_SIMD
            if (f.Wide)
                Array.Clear(High(), variables, f.Locals - f.Given);
#endif
            Stay(f, 0, fp);
            if ((Fuel -= f.Cost) >= 0)
            {
                again = grew;
                return !grew;
            }
            Stop(f, 0, fp);
            return false;
        }

        // Lets the code of a function go, and says what it counted. It is made again at the next call.
        internal static long Drop(Function f)
        {
            if (f.Code == null)
                return 0;
            long bytes = f.Code.Length * 8L;
#if !WASM_NO_EXCEPTIONS
            bytes += f.Regions.Length * (long)Region.Bytes;
            f.Regions = null;
#endif
            f.Code = null;
            f.Frame = Function.Unmade;
            return bytes;
        }

#if !WASM_NO_SERVICES
        // The steps that a C# function may use which a module called: those of the next frames too.
        internal long Left
        {
            get {
#if !WASM_NO_PAUSE
                if (CanStop)
                    return Fuel + reserve;
#endif
                return Fuel; }
        }

        // Whom to tell that a program ended: those Services that it used last.
        internal Action Ended;

        // isRight: a program that ended in a trap says that, and not what became of its files.
        internal void End(bool isRight)
        {
            Action all = Ended;
            Ended = null;
            try
            {
                all?.Invoke();
            }
            catch (System.IO.IOException) when (!isRight) { }
        }
#endif

#if !WASM_NO_SNAPSHOTS || WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        // For what was looked at before, or gives back.
        internal void Count(long bytes)
        {
            taken += bytes;
        }
#endif

#if !WASM_NO_SNAPSHOTS
        // Lets go of a function, a global or a table that was the last one made, and that nobody has. Otherwise it stays.
        internal void Forget(Extern one)
        {
            if (one is Function && one.Address == functionCount - 1)
            {
                Functions[--functionCount] = null;
                taken -= 128;
            }
            else if (one is Global && one.Address == globalCount - 1)
            {
                Globals[--globalCount] = 0;
#if !WASM_NO_SIMD
                GlobalsHigh[globalCount] = 0;
#endif
                taken -= 64;
            }
            else if (one is Table && one.Address == tableCount - 1)
            {
                tables[--tableCount] = null;
                taken -= 64;
            }
        }
#endif

        internal void Idle()
        {
            if (nesting > 0)
                Fail.State("a module of the store is running");
#if !WASM_NO_STACKS
            if (stackCount > 0)
                Fail.State("a module of the store has stacks");
#endif
#if !WASM_NO_PAUSE
            if (paused != null || apartCount > 0)
                Fail.State("a call into the store is paused");
#endif
        }

#if WASM_NO_FUNCTION_REFERENCES
        internal FuncType Intern(FuncType type)
        {
            if (!types.TryGetValue(type.Key, out FuncType known))
            {
                Charge(300 + type.Key.Length * 8L, "types");
                known = new FuncType(type.Params, type.Results) { Id = types.Count };
                types.Add(type.Key, known);
            }
            return known;
        }
#endif

        internal void Add(Function f)
        {
#if !WASM_NO_JOIN
            if (joining != null && Replaces(f))
                return;
#endif
            Room(128, "functions");
            if (functionCount == Functions.Length)
                Array.Resize(ref Functions, functionCount * 2);
            Charge(128);
            f.Address = functionCount;
            Functions[functionCount++] = f;
#if !WASM_NO_JOIN
            joining?.Functions.Add(f.Address);
#endif
        }

        internal int AddGlobal(long value)
        {
            Room(64, "globals");
#if !WASM_NO_JOIN
            int at = Again(joining?.Globals, freeGlobals);
            if (at >= 0)
            {
                Charge(64);
                Globals[at] = value;
                return at;
            }
#endif
            if (globalCount == Globals.Length)
            {
                // The one whose length says when, last.
#if !WASM_NO_SIMD
                Array.Resize(ref GlobalsHigh, globalCount * 2);
#endif
                Array.Resize(ref Globals, globalCount * 2);
            }
#if !WASM_NO_JOIN
            joining?.Globals.Add(globalCount);
#endif
            Charge(64);
            Globals[globalCount] = value;
            return globalCount++;
        }

        internal int AddTable(Table table)
        {
            Room(64, "tables");
#if !WASM_NO_JOIN
            int at = Again(joining?.Tables, freeTables);
            if (at >= 0)
            {
                Charge(64);
                tables[at] = table;
                return at;
            }
#endif
            if (tableCount == tables.Length)
                Array.Resize(ref tables, tableCount * 2);
#if !WASM_NO_JOIN
            joining?.Tables.Add(tableCount);
#endif
            Charge(64);
            tables[tableCount] = table;
            return tableCount++;
        }

        // Whether size elements from at are inside length.
        internal void Within(long at, long size, long length, string message)
        {
            if (at + size > length)
                Fail.Trap(message);
        }

        // ---- calls from C#

        internal long Call(Function f, long[] arguments, long[] results)
        {
#if !WASM_NO_PAUSE
            if (nesting == 0 && !IsTurnOf(null))
                Fail.State(
                    "a paused call stands in the middle of its work: run it to its end, or call an instance of another store (Store.AnyOrder)"
                );
            Aside();
#endif
            int at = top,
                was = depth;
            bool host = inHost,
                isLast = nesting == 0;
            Refuel();
#if WASM_COMPILED
            if (nesting == 0)
                room = Room();
            int had = room,
                active = compiled;
#endif
#if WASM_PROFILE
            if (nesting == 0)
                counted = null;
#endif
            OnThread thread = Here();
#if !WASM_NO_PAUSE
            Reach(depth);
#endif
            Arguments(f, arguments, at);
            var visit = new Visit();
            Store from = Come(thread, ref visit, false);
#if !WASM_NO_PAUSE
            // What cannot stop does not end where the steps of a frame do.
            long slice = Fuel,
                all = 0;
            bool inside = CanStop && from == null;
            if (inside)
            {
                all = Fuel = Ints.Min(Fuel + reserve, MostFuel);
                reserve = 0;
            }
#endif
            nesting++;
            inHost = false;
            bool ended = false;
#if !WASM_NO_TRACES
            int hadWhere = where,
                hadPlace = place;
            where = 0;
#endif
            try
            {
                if (f.Host != null)
                    CallHost(f, at, null);
                else
                    Turns(f, at);
                ended = true;
            }
#if !WASM_NO_TRACES
            catch (WasmTrap e) when (Note(e, was, isLast) || Below(hadWhere, hadPlace))
            {
                throw;
            }
#endif
            catch (Exception e) when ((!inHost || e is OutOfMemoryException) && !(e is WasmTrap))
            {
                WasmTrap trap = Converted(e, true);
#if !WASM_NO_TRACES
                Note(trap, was, isLast);
#endif
                throw trap;
            }
            finally
            {
#if !WASM_NO_TRACES
                where = hadWhere;
                place = hadPlace;
#endif
                // Where it stopped, Fuel may have up to one function too much: see Run.
                if (!ended)
                    Fuel -= Longest;
#if WASM_NO_TRACES && !WASM_NO_STACKS
                // Otherwise Note did it.
                if (!ended)
                    Lost(frames, was * 3, depth * 3, Stack, 0);
#endif
                nesting--;
                inHost = host;
                top = at;
                depth = was;
#if WASM_COMPILED
                room = had;
                compiled = active;
#endif
#if !WASM_NO_PAUSE
                if (inside)
                    Keep(slice, all);
#endif
                GoBack(thread, from, ref visit);
                if (!ended)
                    AtRest();
            }
            return Results(f, at, results);
        }

        // A call ended without its last instruction. src/PocketWasm.Guests has a body for it; without that no call of it is compiled.
        partial void AtRest();

        // Puts the arguments into the registers from at on.
        void Arguments(Function f, long[] arguments, int at)
        {
            ValType[] parameters = f.Type.Params;
#if !WASM_NO_JOIN
            if (Functions[f.Address] != f)
                Fail.Trap("the function belongs to a joined module that is gone");
#endif
            Need(at + Ints.Max(parameters.Length, f.Type.Results.Length) + 1);
            int n = 0;
            for (int i = 0; i < parameters.Length; i++)
            {
#if !WASM_NO_FUNCTION_REFERENCES
                if (n < arguments.Length && Type.IsReference(parameters[i]))
                    Admit(arguments[n], parameters[i]);
#elif !WASM_NO_LOWERED && !WASM_NO_PIECES
                // C# got it from a module, which may have named a number as this type: Bridge.cs in plugins/languages.
                if (n < arguments.Length && parameters[i] == Type.Func && (ulong)arguments[n] >= (ulong)functionCount)
                    Fail.Trap("not a reference to a function");
#endif
                if (n < arguments.Length)
                {
                    if (!Bits.Fits(arguments[n], parameters[i]))
                    {
                        // In two steps: from five pieces on C# makes an array for them, which is 150 bytes of a game.
                        string why = "argument " + n + " is " + arguments[n];
                        why += ", and the function takes 32 bits there";
                        // And no mistake of the game: the module says what its exports take, and the number can come from one too.
                        Fail.Trap(why);
                    }
                    Stack[at + i] = arguments[n];
                }
                n++;
#if !WASM_NO_SIMD
                if (parameters[i] == Type.V128)
                {
                    if (n < arguments.Length)
                        High()[at + i] = arguments[n];
                    n++;
                }
#endif
            }
            if (n != arguments.Length)
                Fail.Trap("the function takes " + n + " arguments and got " + arguments.Length);
#if !WASM_NO_GC
            // C# may have given out many references since the last call. Only now those that it passes on have a place where the collector sees them.
            if (crowded && nesting == 0)
                Collect(at + n);
#elif !WASM_NO_LOWERED && !WASM_NO_PIECES
            if (untilSweep < 0 && nesting == 0)
                Sweep(at + n);
#endif
        }

        // Gives the first result, and all of them in a list that may be null.
        long Results(Function f, int at, long[] results)
        {
            ValType[] gives = f.Type.Results;
            if (results != null)
            {
                int n = gives.Length;
#if !WASM_NO_SIMD
                // A vector takes two places.
                foreach (var one in gives)
                    if (one == Type.V128)
                        n++;
#endif
                if (n > results.Length)
                    Fail.Trap("the function gives " + n + " results, and there is room for " + results.Length);
                n = 0;
                for (int i = 0; i < gives.Length; i++)
                {
                    results[n++] = Bits.Clean(Stack[at + i], gives[i]);
#if !WASM_NO_SIMD
                    if (gives[i] == Type.V128)
                        results[n++] = High()[at + i];
#endif
                }
            }
            return gives.Length > 0 ? Bits.Clean(Stack[at], gives[0]) : 0;
        }

        // The arguments stand from at on, and the results go there.
        void CallHost(Function f, int at, Instance caller)
        {
#if WASM_COMPILED
            if (f.Native != null)
            {
                Enter(f, at);
                return;
            }
#endif
            int end = at + Ints.Max(f.Type.Params.Length, f.Type.Results.Length);
            Need(end + 1);
#if !WASM_NO_GC
            if (crowded)
                Collect(end);
#elif !WASM_NO_LOWERED && !WASM_NO_PIECES
            if (untilSweep < 0)
                Sweep(end);
#endif
            // Results that the function does not give are 0, not what another module left in these registers.
            int given = f.Type.Params.Length,
                left = f.Type.Results.Length - given;
            if (left > 0)
                Array.Clear(Stack, at + given, left);
#if !WASM_NO_SIMD
            if (left > 0 && f.Type.Wide)
                Array.Clear(High(), at + given, left);
#endif
            top = end;
            inHost = true;
            long r = f.Host(new Call(this, caller, f.Type, at));
            inHost = false;
            // It may have caught that a call inside ran out of fuel. Without new fuel this call ends too.
            if (Fuel < 0)
                Spend(0);
            Fuel = Ints.Min(Fuel, MostFuel);
#if !WASM_NO_PAUSE
            if (Waits)
            {
                running.Waits.Loose = f.Loose;
                return;
            }
#endif
            if (f.Type.Results.Length > 0)
            {
                if (!Bits.Fits(r, f.Type.Results[0]))
                    Bits.TooLarge(r);
                Stack[at] = r;
            }
            if (f.Loose)
                Strict(f.Type, at);
#if !WASM_NO_FUNCTION_REFERENCES
            Admit(f.Type, at);
#endif
        }

        // A number above 0 is a function of the store or an object of a module, whosever it is: the 58 with which Wasi says "not supported" was one. In a build without objects a reference of C# is any number.
        void Strict(FuncType type, int at)
        {
            for (int i = 0; i < type.Results.Length; i++)
            {
                int r = (int)Stack[at + i];
#if !WASM_NO_GC
                bool good = r <= 0;
#else
                bool good = r == 0 || (type.Results[i] & 0xFF) == Type.Extern;
#endif
                if (!good && Type.IsReference(type.Results[i]))
                    Fail.Trap("a C# function without a signature gave a number where the module wants a reference");
            }
        }

#if !WASM_NO_FUNCTION_REFERENCES
        // The references among the results of a C# function.
        void Admit(FuncType type, int at)
        {
            for (int i = 0; i < type.Results.Length; i++)
                if (Type.IsReference(type.Results[i]))
                    Admit(Stack[at + i], type.Results[i]);
        }
#endif

        // Calls a C# function for function f, which is at pc. False when f does not just go on: a block of the waiting functions caught an exception that came through C#, or the result comes later.
        bool Called(Function to, int at, Function f, int pc, int fp, int bottom)
        {
#if !WASM_NO_TRACES
            // A tail call has no place: its function is over.
            where = With.TailCalls && pc == 0 ? 0 : f.Address;
            place = pc;
#endif
            Fuel -= pc;
            long[] had = Stack;
#if WASM_NO_EXCEPTIONS
            CallHost(to, at, f.Home);
#else
            Thrown x;
            // When a module that C# called throws an exception, and C# lets it through, one of the waiting functions here may catch it.
            try
            {
                CallHost(to, at, f.Home);
                goto Good;
            }
            catch (WasmTrap e) when (e.Thrown != null && e.Thrown.Tag.Store == this)
            {
                x = e.Thrown;
#if !WASM_NO_TRACES
                x.Way = e.Way;
#endif
#if !WASM_NO_GC
                // Without this, many exceptions would fill the store until .NET's collector comes. A module catches one with objects in it once, whatever C# does with it later.
                if (e.Held != null)
                {
                    Forget(e.Held);
                    e.Held = null;
                    e.Thrown = null;
                }
#endif
            }
            inHost = false;
#if !WASM_NO_PAUSE
            if (CanStop)
                running.Waits = null;
#endif
            if (Fuel < 0)
                Spend(0);
            again = had != Stack;
            Fuel = Ints.Min(Fuel, MostFuel) + pc;
            int r = depth * 3;
            frames[r] = f.Address;
            frames[r + 1] = pc;
            frames[r + 2] = fp;
            Unwind(x, bottom);
            return false;
            Good:
#endif
            Fuel += pc;
#if !WASM_NO_PAUSE
            if (!Waits)
                return Same(had, f, pc, fp);
#if !WASM_NO_STACKS
            Parked(f, pc, fp, bottom);
#endif
            again = had != Stack;
            return false;
#else
            return Same(had, f, pc, fp);
#endif
        }

        // False when the registers have grown: the main loop has to begin anew with them. After a tail call it does so in any case.
        bool Same(long[] had, Function f, int pc, int fp)
        {
            if (had == Stack || With.TailCalls && pc == 0)
                return true;
            Stay(f, pc, fp);
            again = true;
            return false;
        }

        // What .NET throws because of what a module does. The checks of arrays are the checks of the memory while a module runs. Nothing else is known to happen, so it is a fault of the core.
        internal static WasmTrap Converted(Exception e, bool runs = false)
        {
            if (runs && e is IndexOutOfRangeException)
                return new WasmTrap(TrapKind.Trap, "out of bounds memory access", e);
            if (e is OutOfMemoryException)
                return new WasmTrap(TrapKind.Limit, "the device has no more memory", e);
            return new WasmTrap(
                TrapKind.Engine,
                "a fault of the core, or a wrong module that was not checked: " + e.GetType().Name + ": " + e.Message,
                e
            );
        }
    }
}
