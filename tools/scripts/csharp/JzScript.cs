using System;
using System.Collections.Generic;
using PocketWasm;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Scripts
{
    /// <summary>A script that JZ 1.0.3 compiled. JZ says that its form of values can change with each version, so module and class belong together.</summary>
    public sealed class JzScript : Script
    {
        // A value is a double, or a NaN that says in its upper half what it is: 0x7FF8, 4 bits for the type, 15 for details, and a place in the memory.
        const long Box = 0x7FF8L << 48,
            Mask = 0xFFF8L << 48;
        const int Atom = 0,
            Typed = 3,
            Text = 4;
        const long Null = Box | 1L << 32,
            Missing = Box | 2L << 32,
            False = Box | 4L << 32,
            True = Box | 5L << 32;

        // Details of a text: its characters are in the value itself; it is a part of another one.
        const int Short = 0x4000,
            Part = 0x2000;

        // Details of a typed array: one byte for each element, one that shows a part of another one; and all bits that say the type.
        const int Byte = 1,
            View = 8,
            Kind = 0x37;

        readonly Instance wasm;
        readonly Limits limits;
        readonly Function allocate,
            drain,
            compact,
            mark,
            top,
            where;
        readonly Global heap,
            cost;
        long bottom;
        int depth,
            calls;
        long live;

        /// <param name="game">What the script can call: the functions of game.d.ts. Each gets its arguments and gives a value; an exception in it is an Error of the script.</param>
        /// <param name="limits">Without it, a call may take 100 million steps, some tenths of a second on a phone, and the script 32 MB.</param>
        public JzScript(Module module, Dictionary<string, Func<object[], object>> game, Limits limits = null)
            : base(game)
        {
            var imports = new Imports();
            string[] names = module.ImportNames;
            for (int i = 0; i < names.Length; i += 2)
            {
                string from = names[i],
                    name = names[i + 1];
                if (from == "host")
                {
                    string function = Check(name, '$', out int count);
                    // For none, JZ gives one that means nothing.
                    imports.Add(from, name, new string('l', Math.Max(count, 1)) + ":l", c =>
                        Called(function, count, c)
                    );
                }
                else
                    imports.Add(from, name, null, Runtime(name));
            }
            this.limits = limits = limits ?? new Limits { Fuel = 100000000, Bytes = 32 << 20 };
            wasm = new Instance(module, imports, new Store(limits));
            allocate = Own("__jz_alloc", 1);
            drain = Own("__jz_mt_drain", 0);
            compact = Own("__jz_compact", 1);
            mark = Own("__jz_base", 1);
            heap = wasm.Export("__jz_heap") as Global;
            cost = wasm.Export("__jz_g_cost") as Global;
            top = Own("_initialize", 0);
            where = Own("$where", 0);
        }

        // The code at the top of the script.
        protected override void RunTop()
        {
            bool ended = false;
            // A function of the game may call the script already.
            depth++;
            try
            {
                if (top != null)
                    Paid(top.Call());
                if (drain != null)
                    Paid(drain.Call());
                ended = true;
            }
            finally
            {
                depth--;
                IsBroken |= !ended;
            }
            bottom = Top();
        }

        // A function of JZ itself, or null.
        Function Own(string name, int count)
        {
            var f = wasm.Export(name) as Function;
            if (f != null && (f.Signature.IndexOf(':') != count || f.Signature.IndexOfAny(vectors) >= 0))
                throw Strange(name + " is " + f.Signature);
            return f;
        }

        static readonly char[] vectors = { 'v', 'r', 'e' };

        public override long MaxSteps
        {
            get { return limits.Fuel; }
        }

        public override bool WarmUp(double milliseconds = double.MaxValue)
        {
            return wasm.WarmUp(milliseconds);
        }

        // Each call from C# has all the steps again.
        long Paid(long result)
        {
            Steps += limits.Fuel - wasm.Store.Fuel;
            return result;
        }

        Memory Memory
        {
            get { return wasm.Memory ?? throw Strange("it has no memory"); }
        }

        long Top()
        {
            return heap == null ? 0 : (uint)heap.Value;
        }

        public override string Place
        {
            get
            {
                if (!IsBroken || where == null)
                    return null;
                // It has all its steps again, and touches nothing but a number.
                try
                {
                    return PlaceOf(Bits.Double(where.Call()));
                }
                catch (WasmTrap)
                {
                    return null;
                }
            }
        }

        public override bool Has(string name)
        {
            return wasm.Export(name) is Function;
        }

        public override int Takes(string name)
        {
            return wasm.Export(name) is Function f ? f.Signature.IndexOf(':') : 0;
        }

        protected override object Run(string name, object[] arguments)
        {
            if (IsBroken)
                throw new InvalidOperationException("the script reached a limit or broke before: take a new one");
            var f = wasm.Export(name) as Function;
            if (f == null)
                throw new ArgumentException("the script exports no function " + name);
            string signature = f.Signature;
            if (signature.IndexOfAny(vectors) >= 0)
                throw Strange(name + " is " + signature);
            int count = signature.IndexOf(':');
            if (arguments.Length > count)
                throw new ArgumentException(name + " takes " + count + " arguments and got " + arguments.Length);
            bool ended = false;
            if (depth++ == 0 && mark != null)
                Paid(mark.Call(-1));
            try
            {
                var a = new long[count];
                for (int i = 0; i < count; i++)
                {
                    a[i] = i < arguments.Length ? Give(arguments[i]) : Null;
                    if (signature[i] == 'd' && (a[i] & Mask) == Box && a[i] != Box)
                        throw new ArgumentException("argument " + i + " of " + name + " is a number");
                }
                object r;
#if !WASM_NO_PAUSE
                if (MayWait && depth == 1)
                    r = Go(f.Begin(a), false);
                else
#endif
                r = Take(Paid(f.Call(a)));
                if (depth == 1 && !MayWait)
                {
                    if (drain != null)
                        Paid(drain.Call());
                    Compact();
                }
                ended = true;
                return r;
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                ended = true;
                throw;
            }
            finally
            {
                Leave(ended);
            }
        }

        void Leave(bool ended)
        {
            IsBroken |= !ended;
#if !WASM_NO_PAUSE
            // One that waits is still open: what runs meanwhile is a call inside of it.
            if (depth == 1 && stands != null)
                return;
#endif
            depth--;
        }

#if !WASM_NO_PAUSE
        /// <summary>Whether functions of the game may use <see cref="Script.Wait"/>.</summary>
        public bool MayWait;

        // The call that stands still, whether it is the one for promises that comes after each other, and where its answer goes.
        Execution stands;
        bool last;
        Pending pending;

        protected override bool CanWait
        {
            get { return MayWait && depth == 1 && begun; }
        }
        bool begun;

        // Runs a call and then what promises wait for. Both can stand still.
        object Go(Execution x, bool promises)
        {
            object r = null;
            for (; ; )
            {
                begun = true;
                bool done;
                try
                {
                    done = x.Run(limits.Fuel);
                }
                finally
                {
                    begun = false;
                }
                Steps += Math.Max(0, limits.Fuel - wasm.Store.Fuel);
                if (!done && !x.IsWaiting)
                {
                    x.Stop();
                    throw new WasmTrap(TrapKind.Limit, "out of fuel: the script took too many steps");
                }
                if (!done)
                {
                    stands = x;
                    last = promises;
                    return r;
                }
                if (promises)
                {
                    Compact();
                    return r;
                }
                r = Take(x.Result);
                if (drain == null)
                {
                    Compact();
                    return r;
                }
                x = drain.Begin();
                promises = true;
            }
        }

        protected override void Resume(object value)
        {
            if (IsBroken)
                throw new InvalidOperationException("the script reached a limit or broke before: take a new one");
            if (depth != 1)
                throw new InvalidOperationException("the script is running");
            long given = Give(value);
            Execution x = stands;
            Asked = null;
            stands = null;
            pending.Done(given);
            bool ended = false;
            try
            {
                Go(x, last);
                ended = true;
            }
            finally
            {
                Leave(ended);
            }
        }
#else
        const bool MayWait = false;
#endif

        // JZ frees nothing of what calls keep or leave behind until somebody asks: as its own bridge for JavaScript does, after each 16th call, when there is twice as much as was alive the last time.
        // C# holds no place in the memory between two calls, so everything above the start may move.
        void Compact()
        {
            if (compact == null || (++calls & 15) != 0 || Top() - bottom <= 2 * live + 65536)
                return;
            long to = (uint)Paid(compact.Call(bottom));
            live = Math.Max(to - bottom, cost == null ? 0 : (uint)cost.Value);
        }

        long Called(string name, int count, Call c)
        {
            var a = new object[count];
            for (int i = 0; i < count; i++)
            {
                a[i] = Take(c.Long(i));
                c.Spend(
                    a[i] is string s ? s.Length
                    : a[i] is byte[] b ? b.Length
                    : 1
                );
            }
            object r = Host(name, a);
            c.Spend((r is string text ? text.Length : 1) + Work);
            Work = 0;
#if !WASM_NO_PAUSE
            if (r != null && r == Asked)
            {
                pending = c.Later();
                return 0;
            }
#endif
            return Give(r);
        }

        // What JZ expects of a browser. All but the clock is for objects of a browser, which no script gets: JZ asks for it where it cannot see what a value is.
        HostFunction Runtime(string name)
        {
            switch (name)
            {
                case "now":
                    return c => Bits.Of(c.Int(0) == 1 ? Time : Now());
                case "rngSeed":
                    return c => Seed ?? Guid.NewGuid().GetHashCode();
                // JZ asks for a plain number too when some bits of it are those of such an object: 43 is one. No script has something that the host can call.
                case "__ext_callable":
                    return c => 0;
                case "__ext_method":
                case "__ext_get":
                    return c =>
                    {
                        throw new WasmTrap(
                            TrapKind.Trap,
                            "JZ knows no method or property '" + Take(c.Long(1)) + "' for this value"
                        );
                    };
                default:
                    return c =>
                    {
                        throw new WasmTrap(TrapKind.Trap, "JZ cannot do this without a browser: " + name);
                    };
            }
        }

        long Give(object value)
        {
            switch (value)
            {
                case null:
                    return Null;
                case bool b:
                    return b ? True : False;
                case string s:
                    return GiveText(s);
                case byte[] b:
                {
                    int at = Allocate(16 + b.Length) + 16;
                    Put(at - 16, 0);
                    Put(at - 12, 0);
                    Put(at - 8, b.Length);
                    Put(at - 4, b.Length);
                    Memory.Write(at, b);
                    return Box | (long)Typed << 47 | (long)Byte << 32 | (uint)at;
                }
                default:
                    if (value == Undefined)
                        return Missing;
                    double d = Number(value);
                    return double.IsNaN(d) ? Box : Bits.Of(d);
            }
        }

        long GiveText(string s)
        {
            bool small = s.Length <= 6;
            for (int i = 0; small && i < s.Length; i++)
                small = s[i] < 128;
            if (small)
            {
                long r = (long)s.Length << 42;
                for (int i = 0; i < s.Length; i++)
                    r |= (long)s[i] << i * 7;
                return Box | (long)Text << 47 | (long)Short << 32 | r;
            }
            int at = Allocate(4 + s.Length * 2) + 4;
            Put(at - 4, s.Length);
            var to = new byte[s.Length * 2];
            for (int i = 0; i < s.Length; i++)
            {
                to[2 * i] = (byte)s[i];
                to[2 * i + 1] = (byte)(s[i] >> 8);
            }
            Memory.Write(at, to);
            return Box | (long)Text << 47 | (uint)at;
        }

        object Take(long value)
        {
            if ((value & Mask) != Box)
                return Bits.Double(value);
            int type = (int)(value >> 47) & 15,
                details = (int)(value >> 32) & 0x7FFF,
                at = (int)value;
            if (type == Atom)
                switch (value)
                {
                    case Null:
                        return null;
                    case Missing:
                        return Undefined;
                    case False:
                        return false;
                    case True:
                        return true;
                    case Box:
                        return double.NaN;
                }
            if (type == Text)
            {
                if ((details & Short) != 0)
                {
                    var few = new char[(details >> 10) & 7];
                    for (int i = 0; i < few.Length; i++)
                        few[i] = (char)(value >> i * 7 & 127);
                    return new string(few);
                }
                int length = (details & Part) != 0 ? details & 0x1FFF : Get(at - 4);
                if ((uint)length > 1 << 29)
                    throw new WasmTrap(TrapKind.Trap, "a text without an end");
                byte[] from = Memory.Read(at, length * 2).ToArray(); // the Mono of Linux has no index for a span of these
                var r = new char[length];
                for (int i = 0; i < length; i++)
                    r[i] = (char)(from[2 * i] | from[2 * i + 1] << 8);
                return new string(r);
            }
            if (type == Typed && (details & Kind) == Byte)
                return (details & View) != 0
                    ? Memory.Read(Get(at + 4), Get(at)).ToArray()
                    : Memory.Read(at, Get(at - 8)).ToArray();
            throw new WasmTrap(
                TrapKind.Trap,
                "a value came from the script that is no number, text, boolean, null or Uint8Array: give its type in the script, then it comes as JSON"
            );
        }

        int Allocate(int size)
        {
            if (allocate == null)
                throw new ArgumentException("the script has no memory for a text or bytes");
            return (int)allocate.Call(size);
        }

        int Get(int at)
        {
            return Memory.ReadInt(at);
        }

        void Put(int at, int value)
        {
            Memory.WriteInt(at, value);
        }
    }
}
