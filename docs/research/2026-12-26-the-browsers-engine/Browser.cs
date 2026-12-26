// The C# side of browser.jslib, a trial: a module that runs in the browser's own engine stands where a module that was made C# stands (Compiled), so Module, Instance, Imports, Call, Memory and Store stay as they are.
// patch.py puts it into a copy of the core and gives Memory a second place to be. With WASM_COMPILED and UNITY_WEBGL.
#if WASM_COMPILED && UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace AOT
{
    // il2cpp looks for this name when C# gives a function to JavaScript. UnityEngine has it too, but the core does not know UnityEngine.
    [AttributeUsage(AttributeTargets.Method)]
    sealed class MonoPInvokeCallbackAttribute : Attribute
    {
        public MonoPInvokeCallbackAttribute(System.Type type) { }
    }
}

namespace WasmCore
{
    /// <summary>Lets the browser run a module.</summary>
    public sealed class Browser : Compiled
    {
        delegate int BackFunction(int instance, int function);

        [DllImport("__Internal")]
        static extern int WasmWebOpen(int id, string signatures, int pages, int fuel, int room, BackFunction back);

        [DllImport("__Internal")]
        static extern int WasmWebTake(int id, ref byte bytes, int length, int fuel);

        [DllImport("__Internal")]
        static extern int WasmWebCall(int handle, int function, ref long registers, ref long fuel, ref long free);

        [DllImport("__Internal")]
        static extern void WasmWebClose(int handle);

        [DllImport("__Internal")]
        static extern void WasmWebForget(int id);

        [DllImport("__Internal")]
        static extern void WasmWebSaid(ref byte to, int most);

        [DllImport("__Internal")]
        static extern double WasmWebTime(int handle, int i);

        [DllImport("__Internal")]
        static extern int WasmWebSize(int handle);

        [DllImport("__Internal")]
        static extern void WasmWebRead(int handle, int at, ref byte to, int length);

        [DllImport("__Internal")]
        static extern void WasmWebWrite(int handle, int at, ref byte from, int length);

        // JavaScript knows an instance by its number only. Weak, so that an instance that the game forgets goes.
        static readonly List<WeakReference<Browser>> open = new List<WeakReference<Browser>>();

        readonly int handle;
        readonly Function[] wanted;
        Exception error;
        int left;

        /// <summary>For trials: whether loops and functions of a module count their steps, and whether the stack is looked at before a function of C# runs.</summary>
        public static bool Counts = true,
            Looks = true;

        /// <summary>For the official tests: leaves a module with an exported table or a global that changes to the interpreter.</summary>
        public static bool Strict;

        /// <summary>For the official tests: how many modules the browser took, and how many it left to the interpreter.</summary>
        public static int Took,
            Left;

        /// <summary>From now on the browser runs instances of the module. False when it cannot take it; the reason is in <paramref name="why"/>, and the module is interpreted.</summary>
        public static bool Use(Module module, out string why)
        {
            why = null;
            foreach (Item one in module.Imports)
                if (one.Kind != ExternKind.Function)
                    why = "it imports a " + one.Kind;
            // Programs of clang export their table and nobody asks for it. The trial does not stop a game that does ask: it gets what stands in C#.
            foreach (Item one in module.Exports)
                if (Strict && (one.Kind == ExternKind.Table || one.Kind == ExternKind.Tag || one.Kind == ExternKind.Global && module.Items[3][one.At].Mutable))
                    why = "C# could not follow what it exports: a " + one.Kind;
            int most = 1;
            foreach (Item[] list in new[] { module.Imports, module.Exports })
            foreach (Item one in list)
                if (one.Kind == ExternKind.Function)
                {
                    FuncType f = one.Function ?? module.Items[0][one.At].Function;
                    most = Math.Max(most, f.Results.Length);
                    foreach (var types in new[] { f.Params, f.Results })
                    foreach (int t in types)
                        if (t < Type.F64 || t > Type.I32)
                            why = "a function takes or gives a reference or a vector";
                }
            if (why != null)
                return false;
            var kept = new Kept();
            if (WasmWebTake(kept.Id, ref module.Bytes[0], module.Bytes.Length, Counts ? 1 : 0) != 0)
            {
                why = Said();
                return false;
            }
            module.Native = i => new Browser(i, kept, most);
            return true;
        }

        static string Shapes(Module m, List<string> names)
        {
            // Every function gets a number that Enter knows: its place among the exports.
            var shapes = new char[m.Items[0].Length - m.Imported[0]];
            foreach (Item one in m.Exports)
                if (one.Kind == ExternKind.Function && one.At >= m.Imported[0] && shapes[one.At - m.Imported[0]] == 0)
                {
                    names.Add(one.Name);
                    numbers.Add(Array.IndexOf(m.Exports, one).ToString());
                    shapes[one.At - m.Imported[0]] = (char)names.Count;
                }
            if (m.Start >= m.Imported[0] && shapes[m.Start - m.Imported[0]] == 0)
            {
                names.Add("\u0001start");
                numbers.Add("-1");
                shapes[m.Start - m.Imported[0]] = (char)names.Count;
            }
            return new string(shapes);
        }

        static readonly List<string> names = new List<string>();

        // Their places among the exports: a name may have any letter in it. -1: the start function.
        static readonly List<string> numbers = new List<string>();

        static string Begin(Instance i)
        {
            names.Clear();
            numbers.Clear();
            return Shapes(i.Module, names);
        }

        // What JavaScript keeps for a module goes with the module.
        sealed class Kept
        {
            static int last;
            public readonly int Id = ++last;

            ~Kept()
            {
                WasmWebForget(Id);
            }
        }

        readonly Kept kept;

        Browser(Instance i, Kept kept, int most)
            : base(i, Begin(i), most)
        {
            this.kept = kept;
            Module m = i.Module;
            var text = new StringBuilder();
            wanted = new Function[m.Imported[0]];
            for (int k = 0; k < wanted.Length; k++)
            {
                wanted[k] = (Function)i.Items[0][k];
                text.Append(k > 0 ? "\u0002" : "").Append(wanted[k].Signature);
            }
            text.Append('\u0003');
            for (int k = 0; k < names.Count; k++)
                text.Append(k > 0 ? "\u0002" : "").Append(numbers[k]).Append('=').Append((names[k] == "\u0001start" ? (Function)i.Items[0][m.Start] : i.Function(names[k])).Signature);
            BackFunction back = Back;
            handle = WasmWebOpen(kept.Id, text.ToString(), (int)Math.Min(65535, S.BytesLeft >> 16), Counts ? 1 : 0, Looks ? 1 : 0, back);
            if (handle < 0)
                throw new WasmTrap((TrapKind)(-handle - 1), "the browser: " + Said());
            while (open.Count <= handle)
                open.Add(null);
            open[handle] = new WeakReference<Browser>(this);
            i.Main.Away = this;
        }

        ~Browser()
        {
            if (handle > 0)
                WasmWebClose(handle);
        }

        static string Said()
        {
            var text = new byte[400];
            WasmWebSaid(ref text[0], text.Length);
            return Encoding.UTF8.GetString(text, 0, Array.IndexOf(text, (byte)0));
        }

        /// <summary>Milliseconds for the counter, for the browser's reading of the module, and for the instance.</summary>
        public static string Times(Instance i)
        {
            int h = i.Main.Away.handle;
            return WasmWebTime(h, 0).ToString("F1") + " + " + WasmWebTime(h, 1).ToString("F1") + " + " + WasmWebTime(h, 2).ToString("F1");
        }

        internal override void Enter(int shape, int address, int at, int o)
        {
            // Behind the registers for the results the fuel goes to the module and comes back.
            int free = S.Top + Most;
            if (free + 2 >= S.Stack.Length)
                S.Deep();
            S.Stack[free] = S.Fuel;
            // Below C# there is room. Below a module nobody knows, so a number far away asks for a look.
            S.Stack[free + 1] = S.IsFirst ? S.Fuel : long.MaxValue;
            int was = left;
            left = o;
            int code = WasmWebCall(handle, shape, ref S.Stack[at], ref S.Stack[free], ref S.Stack[S.Top]);
            left = was;
            S.Fuel = S.Stack[free];
            if (code == 0)
                return;
            Exception e = error;
            error = null;
            if (e != null)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e).Throw();
            throw new WasmTrap((TrapKind)(code - 1), Said());
        }

        // The module calls function k that it imports. Its arguments stand in the free registers, and behind them its fuel. No exception may leave: JavaScript and the module lie between.
        [AOT.MonoPInvokeCallback(typeof(BackFunction))]
        static int Back(int instance, int k)
        {
            open[instance].TryGetTarget(out Browser b);
            Store s = b.S;
            Function f = b.wanted[k];
            int fuel = s.Top + Math.Max(f.Type.Params.Length, f.Type.Results.Length);
            try
            {
                s.Fuel = s.Stack[fuel];
                s.Out(f, b.left, b.I);
                s.Stack[fuel] = s.Fuel;
                return 0;
            }
            catch (Exception e)
            {
                s.Stack[fuel] = s.Fuel;
                b.error = e;
                return 1;
            }
        }

        // ---- the memory

        internal long Pages()
        {
            return WasmWebSize(handle);
        }

        internal void Read(long at, Span<byte> to)
        {
            if (to.Length > 0)
                WasmWebRead(handle, (int)at, ref MemoryMarshal.GetReference(to), to.Length);
        }

        internal void Write(long at, ReadOnlySpan<byte> from)
        {
            if (from.Length > 0)
                WasmWebWrite(handle, (int)at, ref MemoryMarshal.GetReference(from), from.Length);
        }
    }
}
#endif
