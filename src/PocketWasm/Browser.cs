#if WASM_BROWSER
using System;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
#endif

#if UNITY_WEBGL && !UNITY_EDITOR
namespace AOT
{
    // il2cpp looks for this name when C# gives a function to JavaScript. UnityEngine has it too, but the core does not know UnityEngine.
    [AttributeUsage(AttributeTargets.Method)]
    sealed class MonoPInvokeCallbackAttribute : Attribute
    {
        public MonoPInvokeCallbackAttribute(System.Type type) { }
    }
}
#endif

namespace PocketWasm
{
    /// <summary>
    /// The browser's own WebAssembly for modules of a WebGL game, 14 to 19 times as fast as the interpreter. On all other platforms, and for modules that it does not take, <see cref="TryUse"/> says false and all stays as it is.
    /// The browser cannot stop a module. So the core writes a counter into it first, and no module runs there without one.
    /// </summary>
    public static class Browser
    {
        /// <summary>How many instances with a memory may be there at once. Chrome keeps a large range of addresses free for each, and gave a page 124 on a computer.</summary>
        public const int MaxInstances = 100;

#if UNITY_WEBGL && !UNITY_EDITOR
        /// <summary>From now on the browser runs the instances that you make of the module. False when it cannot, and then the module is interpreted.
        /// It reads the whole module here, some 20 ms for a file of 700 KB. An instance needs an <see cref="Instance.Dispose"/>, for the browser does not know when C# forgets it.</summary>
        /// <param name="why">For the log: why not.</param>
        public static bool TryUse(Module module, out string why)
        {
            why = module.Made == null ? Refusal(module) : null;
            return why == null;
        }

        static string Refusal(Module module)
        {
            if (IntPtr.Size != 4)
                return "this build of Unity has addresses of 64 bits";
            if (module.Items[2].Length > 0 && Guest.Memories >= MaxInstances)
                return Guest.Memories + " instances are in the browser already. Dispose those that are over";
            byte[] bytes = Counter.Write(module, out string why);
            if (bytes == null)
                return why;
            var made = new InBrowser();
            why = made.Take(module, bytes);
            if (why == null)
                module.Made = made;
            return why;
        }

        /// <summary>Whether the browser runs this instance.</summary>
        public static bool Runs(Instance instance)
        {
            return instance.Guest != null;
        }
#else
        /// <summary>From now on the browser runs the instances that you make of the module. False when it cannot, and then the module is interpreted. Always false outside of a browser.</summary>
        /// <param name="why">For the log: why not.</param>
        public static bool TryUse(Module module, out string why)
        {
            why = "this is no browser";
            return false;
        }

        /// <summary>Whether the browser runs this instance.</summary>
        public static bool Runs(Instance instance)
        {
            return false;
        }
#endif
    }

    partial class Instance : IDisposable
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        internal Guest Guest;

        partial void Moves(bool begin)
        {
            // One that goes on from a saved state stays here.
            if (begin && Module.Made != null)
                Guest = new Guest(this);
        }

        partial void Here(string what)
        {
            if (Guest != null)
                Fail.State("an instance in the browser cannot be " + what);
        }

        /// <summary>Gives back what the browser keeps for the instance, when it is there: at once, and not when the collector of C# finds it. It cannot run after this. An instance that is interpreted needs no such call, and it changes nothing.</summary>
        public void Dispose()
        {
            if (Guest == null)
                return;
            Store.Idle();
            Guest.Close(true);
        }
#else
        /// <summary>Gives back what the browser keeps for the instance, when it is there. Here it is not, and nothing changes.</summary>
        public void Dispose() { }
#endif
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    partial class Module
    {
        // What the browser made of it, or null.
        internal InBrowser Made;
    }

    // A module that the browser read. It keeps it until the module of C# is gone.
    sealed class InBrowser
    {
        [DllImport("__Internal")]
        static extern int WasmBrowserTake(
            int id,
            ref byte module,
            int length,
            ref byte inward,
            int inwardLength,
            ref byte outward,
            int outwardLength,
            ref byte look,
            int lookLength
        );

        [DllImport("__Internal")]
        static extern void WasmBrowserForget(int id);

        [DllImport("__Internal")]
        static extern int WasmBrowserIsShared();

        [DllImport("__Internal")]
        static extern void WasmBrowserSaid(ref byte to, int most);

        static int last;
        internal readonly int Id = ++last;

        // By the numbers of the module: functions that C# may call, and variables that it may read.
        internal int[] Functions,
            Globals;

        // Registers that a function which it imports needs at most.
        internal int Widest;

        internal string Take(Module m, byte[] bytes)
        {
            Functions = Counter.Named(m, ExternKind.Function);
            Globals = Counter.Named(m, ExternKind.Global);
            foreach (Item one in m.Imports)
                Widest = Ints.Max(Widest, Ints.Max(one.Function.Params.Length, one.Function.Results.Length));
            var glue = new Glue(WasmBrowserIsShared() != 0);
            byte[] inward = glue.Inward(m),
                outward = glue.Outward(m),
                look = glue.Look();
            return
                WasmBrowserTake(
                    Id,
                    ref bytes[0],
                    bytes.Length,
                    ref inward[0],
                    inward.Length,
                    ref outward[0],
                    outward.Length,
                    ref look[0],
                    look.Length
                ) == 0
                ? null
                : Said();
        }

        internal static string Said()
        {
            var text = new byte[400];
            WasmBrowserSaid(ref text[0], text.Length);
            return Encoding.UTF8.GetString(text, 0, Array.IndexOf(text, (byte)0));
        }

        ~InBrowser()
        {
            WasmBrowserForget(Id);
        }
    }

    // An instance in the browser.
    sealed class Guest
    {
        delegate int BackFunction(int instance, int function);

        [DllImport("__Internal")]
        static extern int WasmBrowserOpen(int id, IntPtr slots, BackFunction back);

        [DllImport("__Internal")]
        static extern int WasmBrowserCall(int handle, int function, IntPtr registers);

        [DllImport("__Internal")]
        static extern void WasmBrowserClose(int handle);

        [DllImport("__Internal")]
        static extern int WasmBrowserPages(int handle);

        [DllImport("__Internal")]
        static extern int WasmBrowserGrow(int handle, int pages);

        [DllImport("__Internal")]
        static extern void WasmBrowserRead(int handle, int at, ref byte to, int length);

        [DllImport("__Internal")]
        static extern void WasmBrowserWrite(int handle, int at, ref byte from, int length);

        [DllImport("__Internal")]
        static extern int WasmBrowserGet(int handle, int at, int bytes);

        [DllImport("__Internal")]
        static extern void WasmBrowserSet(int handle, int at, int bytes, int value);

        // JavaScript knows an instance by its number only. Weak, so that one that the game forgets goes.
        static readonly List<WeakReference<Guest>> open = new List<WeakReference<Guest>>();

        /// <summary>How many of them have a memory.</summary>
        internal static int Memories;

        // What the browser needs for a call of C#, in steps: some 300 ns.
        const int CallOfHost = 100;

        readonly Instance home;
        readonly Store store;
        readonly InBrowser made;
        readonly int handle;
        readonly bool hasMemory;

        // Glue says what stands where. Pinned, because the glue knows the address.
        readonly long[] slots;
        GCHandle pin;
        bool isClosed;

        // The registers of the store, whose address the glue has too. The store takes a larger array when a call needs more, each twice as large as the one before. That one stays pinned until the instance goes: a call of it that waits below still writes its results there.
        sealed class Pinned
        {
            public long[] Array;
            public GCHandle Handle;
            public Pinned Before;
        }

        Pinned registers;

        // The address of a register in the array that the store has now.
        IntPtr Register(int i)
        {
            if (registers == null || registers.Array != store.Stack)
                registers = new Pinned
                {
                    Array = store.Stack,
                    Handle = GCHandle.Alloc(store.Stack, GCHandleType.Pinned),
                    Before = registers,
                };
            return registers.Handle.AddrOfPinnedObject() + i * 8;
        }

        // The bytes that the module was given and may still take, and the exception of a C# function that it called.
        long given;
        Exception error;

        internal Guest(Instance home)
        {
            this.home = home;
            store = home.Store;
            made = home.Module.Made;
            slots = new long[Glue.Variables + made.Globals.Length];
            pin = GCHandle.Alloc(slots, GCHandleType.Pinned);
            hasMemory = home.Memory != null;
            handle = WasmBrowserOpen(made.Id, pin.AddrOfPinnedObject(), Back);
            if (handle <= 0)
            {
                Free();
                GC.SuppressFinalize(this);
                string said = InBrowser.Said();
                throw new WasmTrap(
                    (TrapKind)(-handle - 1),
                    handle == -5 && hasMemory
                        ? "the browser gives no more memory: "
                            + Memories
                            + " instances are there. Dispose those that are over. "
                            + said
                        : said
                );
            }
            while (open.Count <= handle)
                open.Add(null);
            open[handle] = new WeakReference<Guest>(this);
            if (hasMemory)
            {
                Memories++;
                home.Memory.Leaves(this);
            }
            for (int i = home.Module.Imported[1]; i < home.Items[1].Length; i++)
                home.Table(i).IsAway = true;
            HostFunction inside = call =>
            {
                Fail.Trap("C# can call only what the module exports, while it runs in the browser");
                return 0;
            };
            for (int i = home.Module.Imported[0]; i < home.Items[0].Length; i++)
                ((Function)home.Items[0][i]).Host = inside;
            for (int k = 0; k < made.Functions.Length; k++)
                if (made.Functions[k] >= home.Module.Imported[0])
                {
                    var f = (Function)home.Items[0][made.Functions[k]];
                    int number = k;
                    f.Host = call => Run(number, f);
                }
        }

        ~Guest()
        {
            Close(false);
        }

        internal void Close(bool now)
        {
            if (isClosed)
                return;
            isClosed = true;
            WasmBrowserClose(handle);
            if (hasMemory)
            {
                Memories--;
                if (now)
                    home.Memory.IsGone();
            }
            Free();
            GC.SuppressFinalize(this);
        }

        void Free()
        {
            pin.Free();
            for (; registers != null; registers = registers.Before)
                registers.Handle.Free();
        }

        // ---- calls

        // Calls export k, whose arguments stand below the free registers. Its results go there.
        long Run(int k, Function f)
        {
            if (isClosed)
                Fail.Trap("the instance was disposed");
            Store s = store;
            int at = s.TopFor(f, made.Widest);
            long slice = s.Begins(out long all, out bool first),
                wasTop = slots[Glue.Top],
                wasSeen = slots[Glue.Seen];
            // Below C# there is room. Below a module nobody knows, so a number far away asks for a look.
            slots[Glue.Seen] = first ? s.Fuel : long.MaxValue;
            slots[Glue.Top] = (int)Register(s.FreeFrom);
            long[] stack = s.Stack;
            In();
            int code = WasmBrowserCall(handle, k, Register(at));
            Out();
            // A function of C# that it called may have brought a larger array.
            if (stack != s.Stack)
                Array.Copy(stack, at, s.Stack, at, f.Type.Results.Length);
            slots[Glue.Top] = wasTop;
            slots[Glue.Seen] = wasSeen;
            s.Ends(slice, all);
            if (code != 0)
            {
                Exception e = error;
                error = null;
                if (e != null)
                    ExceptionDispatchInfo.Capture(e).Throw();
                string said = InBrowser.Said();
                if (s.Fuel < 0)
                    Fail.Limit(Fail.NoFuel);
                throw new WasmTrap((TrapKind)(code - 1), said);
            }
            // The glue wrote 4 bytes of a result of 32 bits. The others are of what stood there.
            return f.Type.Results.Length > 0 ? Bits.Clean(s.Stack[at], f.Type.Results[0]) : 0;
        }

        // What C# knows goes to the slots, and the glue brings it to the module.
        void In()
        {
            slots[Glue.Steps] = store.Fuel;
            slots[Glue.Left] = given = store.Rests;
            for (int i = 0; i < made.Globals.Length; i++)
                slots[Glue.Variables + i] = store.Globals[home.Items[3][made.Globals[i]].Address];
        }

        void Out()
        {
            store.Fuel = slots[Glue.Steps];
            long took = given - slots[Glue.Left];
            if (took != 0)
            {
                store.Took(took);
                if (hasMemory)
                    home.Memory.Grew(WasmBrowserPages(handle));
            }
            for (int i = 0; i < made.Globals.Length; i++)
                store.Globals[home.Items[3][made.Globals[i]].Address] = slots[Glue.Variables + i];
        }

        // The module calls function k that it imports. Its arguments stand in the free registers, and the results go there. No exception may leave: the module lies between.
        [AOT.MonoPInvokeCallback(typeof(BackFunction))]
        static int Back(int instance, int k)
        {
            open[instance].TryGetTarget(out Guest g);
            // When C# itself comes to the end of the browser's stack, nothing below runs, and this stays one too high. The JavaScript sees it.
            g.slots[Glue.Inside]++;
            g.Out();
            long before = g.store.Fuel;
            try
            {
                g.store.Fuel -= CallOfHost;
                g.store.Spend(0);
                g.store.FromBrowser((Function)g.home.Items[0][k], g.home);
                g.slots[Glue.Top] = (int)g.Register(g.store.FreeFrom);
                return 0;
            }
            catch (Exception e)
            {
                g.error = e;
                return 1;
            }
            finally
            {
                // What C# spent says nothing about the depth.
                g.slots[Glue.Seen] += g.store.Fuel - before;
                g.In();
                g.slots[Glue.Inside]--;
            }
        }

        // ---- the memory

        internal bool Grow(Memory memory, long pages)
        {
            if (WasmBrowserGrow(handle, (int)pages) == 0)
                return false;
            store.Took(pages << 16);
            memory.Grew(WasmBrowserPages(handle));
            return true;
        }

        internal byte[] Read(long at, int length)
        {
            store.Fits(length);
            store.Drops(length);
            var r = new byte[length];
            WasmBrowserRead(handle, (int)at, ref r[0], length);
            return r;
        }

        internal void Write(ReadOnlySpan<byte> from, long at)
        {
            if (from.Length > 0)
                WasmBrowserWrite(handle, (int)at, ref MemoryMarshal.GetReference(from), from.Length);
        }

        internal int Get(long at, int bytes)
        {
            return WasmBrowserGet(handle, (int)at, bytes);
        }

        internal void Set(long at, int bytes, int value)
        {
            WasmBrowserSet(handle, (int)at, bytes, value);
        }
    }

    partial class Memory
    {
        // Where it is, when it is not here. Then Words is empty, and Size is what the browser says.
        internal Guest Away;

        // The browser filled its own from the file.
        internal void Leaves(Guest to)
        {
            Away = to;
            Words = NoWords.List;
        }

        internal void Grew(int pages)
        {
            size = (long)(uint)pages << 16;
        }

        internal void IsGone()
        {
            Store.Took(-Size);
            size = 0;
        }

        partial void Stays()
        {
            if (Away != null)
                Fail.Unlinkable("another module cannot take a memory that is in the browser");
        }
    }

    partial class Table
    {
        // The browser has one of its own, and this one is as it was at the start.
        internal bool IsAway;

        partial void Stays()
        {
            if (IsAway)
                Fail.Unlinkable("nobody else can see a table that is in the browser");
        }
    }

    partial class Store
    {
        // The first register that nobody uses.
        internal int FreeFrom
        {
            get { return top; }
        }

        internal long Rests
        {
            get { return Ints.Max(0, limits.Bytes - taken); }
        }

        internal void Took(long bytes)
        {
            taken += bytes;
        }

        // Where the arguments of f are, which CallHost calls now. wide: so many registers have to be free behind them.
        internal int TopFor(Function f, int wide)
        {
            if (top + wide >= Stack.Length)
                Fail.Limit("call stack exhausted");
            return top - Ints.Max(f.Type.Params.Length, f.Type.Results.Length);
        }

        // As compiled functions, it cannot stop where the steps of a frame end. So it gets those of a whole call.
        // first: nothing but the interpreter is below it.
        internal long Begins(out long all, out bool first)
        {
            long slice = Fuel;
            all = -1;
#if WASM_COMPILED
            first = nesting == 1 && compiled == 0;
#else
            first = nesting == 1;
#endif
#if !WASM_NO_PAUSE
            if (CanStop)
            {
                all = Fuel = Ints.Min(Fuel + reserve, MostFuel);
                reserve = 0;
            }
#endif
            return slice;
        }

        internal void Ends(long slice, long all)
        {
#if !WASM_NO_PAUSE
            if (all >= 0 && Fuel > 0)
                Keep(slice, all);
#endif
        }

        // A module in the browser calls f. A function of another module counts as if C# had called it, because it takes as much of the stack. A function of C# does not, but it cannot wait here: the module cannot stop.
        internal void FromBrowser(Function f, Instance home)
        {
            int at = top,
                was = depth;
            bool host = inHost,
                ended = false,
                counts = f.Home != null;
            OnThread thread = here;
            if (counts && thread.Level > thread.Most)
                Fail.Limit(TooDeep);
            if (counts)
            {
                nesting++;
                level = ++thread.Level;
            }
#if !WASM_NO_PAUSE
            Execution runs = running;
            running = null;
#endif
            inHost = false;
#if !WASM_NO_TRACES
            int hadWhere = where,
                hadPlace = place;
            where = 0;
#endif
            try
            {
                if (f.Host != null)
                    CallHost(f, at, home);
                else
                    Turns(f, at);
                ended = true;
            }
            finally
            {
#if !WASM_NO_TRACES
                where = hadWhere;
                place = hadPlace;
#endif
                // As in Call: an interpreted function may have stopped with too much.
                if (!ended && f.Host == null)
                    Fuel -= Longest;
#if !WASM_NO_STACKS
                // The error goes on through the browser, and nobody above sees these functions.
                if (!ended)
                    Lost(frames, was * 3, depth * 3, Stack, 0);
#endif
                if (counts)
                {
                    nesting--;
                    level = --thread.Level;
                }
#if !WASM_NO_PAUSE
                running = runs;
#endif
                inHost = host;
                top = at;
                depth = was;
            }
        }
    }
#endif
}
#endif
