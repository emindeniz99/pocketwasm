// In Unity only for a browser. Outside of it for the tests.
#if WASM_BROWSER && (!UNITY_5_3_OR_NEWER || UNITY_WEBGL && !UNITY_EDITOR)
using System;
using System.Runtime.CompilerServices;

namespace PocketWasm
{
    // Bytes of a module that this makes. Its methods are called from hundreds of places, and each copy of one that clang puts there weighs more than the call.
    sealed class Made
    {
        public byte[] B;
        public int N;

        public Made(int size)
        {
            B = new byte[size];
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public Made Byte(int x)
        {
            if (N == B.Length)
                Array.Resize(ref B, N * 2 + 16);
            B[N++] = (byte)x;
            return this;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public Made U(long x)
        {
            for (; x > 127; x >>= 7)
                Byte((int)x & 127 | 128);
            return Byte((int)x);
        }

        // A number with a sign, as the constants of instructions are.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public Made S(long x)
        {
            for (; x > 63 || x < -64; x >>= 7)
                Byte((int)x & 127 | 128);
            return Byte((int)x & 127);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public Made Bytes(byte[] from, int at, int length)
        {
            if (B.Length - N < length)
                Array.Resize(ref B, Ints.Max(N * 2, N + length));
            Buffer.BlockCopy(from, at, B, N, length);
            N += length;
            return this;
        }

        // Instructions, written as the letters of their bytes.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public Made Code(string bytes)
        {
            foreach (char c in bytes)
                Byte(c);
            return this;
        }

        // An instruction with one number behind it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public Made At(int op, int number)
        {
            return Byte(op).U(number);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public Made Name(string name)
        {
            return U(name.Length).Code(name);
        }

        // What another one holds, with its length before it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public Made Part(Made x)
        {
            return U(x.N).Bytes(x.B, 0, x.N);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public Made Section(int id, Made x)
        {
            return Byte(id).Part(x);
        }

        public byte[] Whole()
        {
            Array.Resize(ref B, N);
            return B;
        }
    }

    /// <summary>
    /// Writes a counter into a module, for an engine that cannot stop one: a browser. The module ends itself with <c>unreachable</c> when its steps are used up.
    /// The rule: each loop, and each function that calls something, begins with a payment that looks whether steps are left. So no way through the code goes on without one, and each instruction is paid for before it runs.
    /// What takes long for its length pays for the length. And what takes memory of the browser asks a second counter, of bytes.
    /// It also gives the exports short names of its own, and leaves out the start function and all sections without a meaning, so that nobody outside sees a name that the module chose.
    /// What it does not know it refuses: an instruction whose length it got wrong could hide a loop.
    /// </summary>
    sealed class Counter
    {
        // Steps for what takes longer than its one instruction. Measured in V8 and JavaScriptCore on 2026-12-26, so that none takes much more than 3 ns, which is what a step of the interpreter takes.
        const int Throw = 300, // 440 to 1040 ns
            GrowMemory = 1000, // 2950 to 5450 ns
            SetElement = 8; // 24 to 35 ns

        readonly Module m;
        readonly byte[] b;
        readonly Made o;
        int p,
            end;

        // The numbers of the two counters among the globals: steps and bytes.
        readonly int steps,
            left;

        // Three for each place where something is written: where, what, and the cost.
        int[] cuts = new int[96];
        int cutCount;
        const int Pay = 0, // cost
            Look = 1, // pays, and ends the module when nothing is left
            Fill = 2, // a sixteenth of the length on the stack
            Elements = 3, // cost: the logarithm of what each element costs
            Memory = 4,
            Table = 5; // cost: the number of the table

        // For each open block: the cut of the loop that it is, or -1.
        int[] open = new int[32];

        Counter(Module m)
        {
            this.m = m;
            b = m.Bytes;
            o = new Made(b.Length + (b.Length >> 1) + 200);
            steps = m.Items[3].Length;
            left = steps + 1;
        }

        /// <summary>The module with the counters, or null and why not.</summary>
        internal static byte[] Write(Module m, out string why)
        {
            try
            {
                why = null;
                return new Counter(m).All();
            }
            catch (WasmTrap e)
            {
                why = e.Message;
                return null;
            }
        }

        static void No(string why)
        {
            Fail.Invalid(why);
        }

        int Next()
        {
            if (p >= end)
                No("a module that ends in the middle");
            return b[p++];
        }

        int U()
        {
            long r = 0;
            for (int s = 0; ; s += 7)
            {
                int x = Next();
                r |= (long)(x & 127) << s;
                if (x < 128)
                {
                    if (r > int.MaxValue)
                        No("a number that is too large");
                    return (int)r;
                }
                if (s > 27)
                    No("a number that is too long");
            }
        }

        // A number of whatever kind, which stays as it is.
        void Skip()
        {
            for (int i = 0; Next() > 127; i++)
                if (i > 9)
                    No("a number that is too long");
        }

        // The number of something of which there are so many.
        int Known(int count)
        {
            int i = U();
            if (i >= count)
                No("a number of something that is not there");
            return i;
        }

        void Skip(int bytes)
        {
            if (end - p < bytes)
                No("a module that ends in the middle");
            p += bytes;
        }

        // A type of a value, or of a block: a letter, a reference to a type, or the number of a type.
        void SkipType()
        {
            int t = Next();
            if (t == 0x63 || t == 0x64)
                Skip();
            else if (t > 127)
            {
                p--;
                Skip();
            }
        }

        byte[] All()
        {
            Check();
            o.Code("\0asm\u0001\0\0\0");
            var at = new int[14];
            for (int i = 0; i < at.Length; i++)
                at[i] = -1;
            for (p = 8, end = b.Length; p < b.Length; )
            {
                int id = Next(),
                    size = U(),
                    from = p;
                Skip(size);
                if (id >= at.Length)
                    No("a section that is not known");
                if (id > 0)
                    at[id] = from;
            }
            // In the order that the standard wants. The section before gives the end.
            foreach (int id in new[] { 1, 2, 3, 4, 5, 13, 6, 7, 9, 12, 10, 11 })
            {
                if (id == 7)
                {
                    Exports();
                    continue;
                }
                if (at[id] < 0 && id != 6)
                    continue;
                end = b.Length;
                p = at[id];
                if (id == 6)
                    Globals();
                else if (id == 2)
                    ImportNames();
                else if (id == 10)
                    Functions();
                else
                {
                    int size = Size(p);
                    o.Byte(id).U(size).Bytes(b, p, size);
                }
            }
            return o.Whole();
        }

        // How long the section is that begins here.
        int Size(int at)
        {
            int start = 8;
            for (p = 8; ; p = start)
            {
                p++;
                int size = U();
                if (p == at)
                    return size;
                start = p + size;
            }
        }

        // What nobody outside of the browser could limit or see.
        void Check()
        {
            foreach (Item one in m.Imports)
                if (one.Module == "wasm" && one.Name == "join")
                    No("it joins other modules");
                else if (one.Module == "lower")
                    No("its collector asks C# what the functions hold, and only the interpreter knows");
                else if (one.Module.StartsWith("stacks-", StringComparison.Ordinal))
                    No("it uses stacks, and the browser cannot let a function stand still");
            // The reader looks at the exports. Without the validator nobody looked at this one.
            if (m.Start >= m.Items[0].Length)
                No("its start function is not there");
            foreach (Item one in m.Imports)
                if (one.Kind != ExternKind.Function)
                    No("it imports a " + one.Kind.ToString().ToLowerInvariant());
            if (m.Items[2].Length > 1)
                No("it has several memories");
#if !WASM_NO_MEMORIES
            foreach (Item one in m.Items[2])
                if (one.Wide || one.PageLog != 16)
                    No("its memory has addresses of 64 bits or small pages");
            foreach (Item one in m.Items[1])
                if (one.Wide)
                    No("a table has places of 64 bits");
#endif
#if WASM_ATOMICS
            foreach (Item one in m.Items[2])
                if (one.Shared)
                    No("its memory is shared");
#endif
#if !WASM_NO_GC
            if (m.MakesObjects)
                No(MakesObjects);
#endif
            // An exception that is kept takes some hundred bytes or more in the browser, which nobody counts. The variables of functions can keep as many as the browser's stack has room for, some 120,000 of 88 to 185 bytes in V8. So none may keep another one, and none may be larger: 16 vectors in each were 122 MB. C++, Rust and jz write one number.
            foreach (Item one in m.Items[1])
                if (!IsHarmless(one.Type))
                    No("it has a table of exceptions or objects");
#if !WASM_NO_EXCEPTIONS
            foreach (Item one in m.Items[3])
                if (IsException(one.Type))
                    No("it has a variable with an exception");
            foreach (Item one in m.Items[4])
            {
                if (one.Function.Params.Length > 4)
                    No("an exception has more than 4 values");
                foreach (var t in one.Function.Params)
                    if (IsException(t) || t == Type.V128)
                        No("an exception holds another one or a vector");
            }
#endif
            foreach (Item one in m.Imports)
                Numbers(one.Function);
            foreach (Item one in m.Exports)
                if (one.Kind == ExternKind.Function)
                    Numbers(m.Items[0][one.At].Function);
                else if (
                    one.Kind == ExternKind.Global
                    && m.Items[3][one.At].Mutable
                    && !IsNumber(m.Items[3][one.At].Type)
                )
                    No("it exports a variable that is a reference or a vector");
        }

        // What a table may hold: functions, and numbers of C#.
#if !WASM_NO_FUNCTION_REFERENCES
        static bool IsHarmless(int t)
        {
            return Type.Family(t) == Type.Func || Type.Family(t) == Type.Extern;
        }

        static bool IsException(int t)
        {
            return Type.IsReference(t) && Type.Family(t) == Type.Exn;
        }
#else
        static bool IsHarmless(int t)
        {
            return t == Type.Func || t == Type.Extern;
        }

        static bool IsException(int t)
        {
            return t == Type.Exn;
        }
#endif

        internal static bool IsNumber(int t)
        {
            return t >= Type.F64 && t <= Type.I32;
        }

        static void Numbers(FuncType f)
        {
#if !WASM_NO_GC
            // The glue names types without a group. To a browser such a one is another type, though it looks the same.
            if (f.Group > 1 || f.Super >= 0 || !f.Final)
                No("the type of a function belongs to a group or a family of types");
#endif
            foreach (var t in f.Params)
                if (!IsNumber(t))
                    No("a function takes a reference or a vector");
            foreach (var t in f.Results)
                if (!IsNumber(t))
                    No("a function gives a reference or a vector");
        }

        // e.0, e.1 and so on.
        void ImportNames()
        {
            var s = new Made(m.Imports.Length * 8 + 8);
            int size = Size(p),
                stop = p + size,
                n = U();
            s.U(n);
            for (int i = 0; i < n; i++)
            {
                Skip(U());
                Skip(U());
                if (Next() != 0)
                    No("it imports something else than functions");
                s.Name("e").Name(i.ToString()).Byte(0).U(U());
            }
            if (p != stop)
                No("imports of another form");
            o.Section(2, s);
        }

        void Globals()
        {
            var s = new Made(64);
            if (p < 0)
                s.U(2);
            else
            {
                int size = Size(p),
                    stop = p + size,
                    n = U();
                s.U(n + 2).Bytes(b, p, stop - p);
            }
            // Two numbers of 64 bits that change and begin with 0: whoever makes an instance has to give it steps.
            s.Code("~\u0001B\0\u000B~\u0001B\0\u000B");
            o.Section(6, s);
        }

        // The functions that something outside may call, and the variables that change and have a name: by the numbers of the module, each once.
        internal static int[] Named(Module m, ExternKind kind)
        {
            Item[] all = m.Items[(int)kind];
            var isThere = new bool[all.Length];
            var list = new int[m.Exports.Length + 1];
            int n = 0;
            foreach (Item one in m.Exports)
                if (one.Kind == kind && !isThere[one.At] && (kind != ExternKind.Global || all[one.At].Mutable))
                {
                    isThere[one.At] = true;
                    list[n++] = one.At;
                }
            if (kind == ExternKind.Function && m.Start >= 0 && !isThere[m.Start])
                list[n++] = m.Start;
            Array.Resize(ref list, n);
            return list;
        }

        // f0, f1...: functions. g0...: variables. s: steps, l: bytes that are left, m: the memory.
        void Exports()
        {
            var s = new Made(256);
            int[] functions = Named(m, ExternKind.Function),
                globals = Named(m, ExternKind.Global);
            s.U(functions.Length + globals.Length + 2 + m.Items[2].Length);
            for (int i = 0; i < functions.Length; i++)
                s.Name("f" + i).Byte(0).U(functions[i]);
            for (int i = 0; i < globals.Length; i++)
                s.Name("g" + i).Byte(3).U(globals[i]);
            s.Name("s").Byte(3).U(steps).Name("l").Byte(3).U(left);
            if (m.Items[2].Length > 0)
                s.Name("m").Byte(2).U(0);
            o.Section(7, s);
        }

        void Functions()
        {
            int n = U();
            if (n != m.Items[0].Length - m.Imported[0])
                No("another number of functions");
            var s = new Made(b.Length + (b.Length >> 1));
            s.U(n);
            for (int i = 0; i < n; i++)
            {
                int size = U();
                if (size > b.Length - p)
                    No("a module that ends in the middle");
                finish = end = p + size;
                One(m.Items[0][m.Imported[0] + i].Function.Params.Length, s);
                p = finish;
                end = b.Length;
            }
            o.Section(10, s);
        }

        // ---- one function

        Made body;

        // Behind its last byte, and how many blocks are open.
        int finish,
            depth;

        // The payment that a small piece goes to: that of the loop or function around it.
        int payer;

        // The piece that is read: its cut, and its instructions so far.
        int now,
            count;

        // The most that a small piece has, and what all small ones of a loop have together: as in tools/to-csharp, whose Writer says why.
        const int Small = 12,
            Together = 24;

        // What the small pieces of a payment have together, in the place of its cut.
        int[] small = new int[32];

        void Cut(int what, int cost)
        {
            if (cutCount * 3 == cuts.Length)
                Array.Resize(ref cuts, cuts.Length * 2);
            cuts[cutCount * 3] = p;
            cuts[cutCount * 3 + 1] = what;
            cuts[cutCount * 3 + 2] = cost;
            cutCount++;
        }

        // A piece runs as a whole or, when a call in it does not come back, less.
        void Begins(int what)
        {
            now = cutCount;
            count = 0;
            Cut(what, 0);
            if (what != Look)
                return;
            payer = now;
            if (small.Length <= now)
                Array.Resize(ref small, Ints.Max(now + 1, small.Length * 2));
            small[now] = 0;
        }

        void Ends()
        {
            ref int cost = ref cuts[now * 3 + 2];
            if (cuts[now * 3 + 1] == Look)
                cost += count;
            else if (count <= Small && small[payer] + count <= Together)
            {
                small[payer] += count;
                cuts[payer * 3 + 2] += count;
            }
            else
                cost = count;
        }

        void Opens(int loop)
        {
            if (depth == open.Length)
                Array.Resize(ref open, depth * 2);
            open[depth++] = loop;
        }

        // The block that ends may be the loop that paid. Then what follows is paid by the one around it.
        void Closes()
        {
            if (depth == 0)
                No("an end too many");
            if (open[--depth] < 0)
                return;
            payer = 0;
            for (int i = depth - 1; i >= 0 && payer == 0; i--)
                payer = Ints.Max(open[i], 0);
        }

        void One(int parameters, Made s)
        {
            int from = p,
                groups = U(),
                afterGroups = p;
            long wide = parameters;
            for (int i = 0; i < groups; i++)
            {
                wide += U();
                SkipType();
            }
            if (wide > 50000)
                No("too many variables");
            int first = p,
                all = 0,
                variables = (int)wide;
            // .NET sets all variables to 0 at each call, and so does a browser with those that it keeps.
            int frame = variables >> 2;
            bool plain = true;
            cutCount = depth = 0;
            Begins(Look);
            cuts[2] = frame;
            while (p < end)
            {
                int start = p,
                    op = b[p++];
                count++;
                all++;
                // Operations on numbers and references without anything behind them.
                if (
                    op >= 0x45 && op <= 0xC4
                    || op <= 1
                    || op == 0x0F
                    || op == 0x1A
                    || op == 0x1B
                    || op == 0xD1
                    || op == 0xD3
                    || op == 0xD4
                )
                    continue;
                switch (op)
                {
                    case 0x02: // block
                    case 0x04: // if
                    case 0x1F: // try_table
                        SkipType();
                        if (op == 0x1F)
                            for (int i = U(); i > 0; i--)
                            {
                                int kind = Next();
                                if (kind > 3)
                                    No("a clause of try_table that is not known");
                                if (kind < 2)
                                    Skip();
                                Skip();
                            }
                        Opens(-1);
                        if (op != 0x04)
                            continue;
                        break;
                    case 0x03: // loop
                        SkipType();
                        Ends();
                        Begins(Look);
                        Opens(now);
                        plain = false;
                        continue;
                    case 0x05: // else
                        break;
                    case 0x0B: // end
                        if (depth == 0)
                        {
                            if (p != end)
                                No("a function that ends before its last byte");
                            continue;
                        }
                        // The piece that ends here belongs to the loop, and what follows does not.
                        Ends();
                        Closes();
                        Begins(Pay);
                        continue;
                    case 0x0D: // br_if
                    case 0xD5: // br_on_null
                    case 0xD6: // br_on_non_null
                        Skip();
                        break;
                    case 0x08: // throw
                        Skip();
                        goto case 0x0A;
                    case 0x0A: // throw_ref
                        count += Throw;
                        plain = false;
                        continue;
                    case 0x0E: // br_table
                        for (int i = U(); i >= 0; i--)
                            Skip();
                        continue;
                    case 0x10: // call
                    case 0x12: // return_call
                    case 0x14: // call_ref
                    case 0x15: // return_call_ref
                        Skip();
                        plain = false;
                        continue;
                    case 0x11: // call_indirect
                    case 0x13: // return_call_indirect
                        Skip();
                        Skip();
                        plain = false;
                        continue;
                    case 0x1C: // select with types
                        for (int i = U(); i > 0; i--)
                            SkipType();
                        continue;
                    case 0x20: // local.get, set, tee: the variables behind these are ours
                    case 0x21:
                    case 0x22:
                        Known(variables);
                        continue;
                    case 0x23: // global.get, set: the counters are behind these
                    case 0x24:
                        Known(steps);
                        continue;
                    case 0x26: // table.set
                        count += SetElement;
                        plain = false;
                        Skip();
                        continue;
                    case 0x0C: // br
                    case 0x25: // table.get
                    case 0x3F: // memory.size
                    case 0x41: // constants
                    case 0x42:
                    case 0xD0: // ref.null
                    case 0xD2: // ref.func
                        Skip();
                        continue;
                    case 0x40: // memory.grow
                        p = start;
                        Cut(Memory, 0);
                        p++;
                        if (Next() != 0)
                            No("another memory");
                        count += GrowMemory;
                        plain = false;
                        continue;
                    case 0x43:
                        Skip(4);
                        continue;
                    case 0x44:
                        Skip(8);
                        continue;
                    case 0xFB:
                        Objects();
                        continue;
                    case 0xFC:
                        plain &= !Rare(start);
                        continue;
                    case 0xFD:
                        Vectors();
                        continue;
                    default:
                        if (op < 0x28 || op > 0x3E)
                            No("an instruction that is not known: 0x" + op.ToString("x"));
                        Place();
                        continue;
                }
                // What stands behind this runs in some cases only.
                Ends();
                Begins(Pay);
            }
            if (depth != 0)
                No("a function without an end");
            Ends();
            // One that calls nothing and has no loop is free up to so many instructions: whoever calls it pays.
            if (plain && all + frame <= Together)
                cutCount = 0;
            Write(s, afterGroups, first, groups, variables);
        }

        // Where a load or store goes.
        void Place()
        {
            int flags = U();
            if (flags >= 64)
                No("another memory");
            Skip();
        }

        const string MakesObjects = "it makes objects, whose memory no browser lets anybody limit";

        void Objects()
        {
            int op = U();
            // struct.new, array.new and their kinds. And array.fill, copy and init, which take as long as the array is long: where nobody makes one they have nothing to do.
            if (op <= 1 || op >= 6 && op <= 10 || op >= 16 && op <= 19)
                No(MakesObjects);
            if (op <= 5)
            {
                Skip();
                Skip();
            }
            else if (op >= 11 && op <= 14 || op >= 20 && op <= 23)
                Skip();
            else if (op == 24 || op == 25)
            {
                // br_on_cast and br_on_cast_fail: what follows runs in some cases only.
                Skip(1);
                Skip();
                Skip();
                Skip();
                Ends();
                Begins(Pay);
            }
            else if (op != 15 && op > 30)
                No("an instruction that is not known: 0xfb " + op);
        }

        // True when it is one that nobody may run for nothing.
        bool Rare(int start)
        {
            int op = U(),
                here = p;
            if (op < 8)
                return false;
            int what = -1,
                cost = 0;
            switch (op)
            {
                case 8: // memory.init
                case 10: // memory.copy
                case 11: // memory.fill
                    what = Fill;
                    break;
                case 12: // table.init: 15 to 230 ns for an element
                    what = Elements;
                    cost = 6;
                    break;
                case 14: // table.copy: 6 to 25 ns
                case 17: // table.fill: 18 to 30 ns
                    what = Elements;
                    cost = 3;
                    break;
                case 15:
                    if (here != start + 2)
                        No("a number that is too long");
                    what = Table;
                    cost = U();
                    break;
                case 9: // data.drop
                case 13: // elem.drop
                case 16: // table.size
                    break;
                default:
                    No("an instruction that is not known: 0xfc " + op);
                    break;
            }
            p = here;
            if (what >= 0)
            {
                p = start;
                Cut(what, cost);
                p = here;
            }
            Skip();
            if (op == 8 || op == 10 || op == 12 || op == 14)
                Skip();
            return what >= 0;
        }

        void Vectors()
        {
            int op = U();
            if (op <= 11 || op == 92 || op == 93)
                Place();
            else if (op == 12 || op == 13)
                Skip(16);
            else if (op >= 21 && op <= 34)
                Skip(1);
            else if (op >= 84 && op <= 91)
            {
                Place();
                Skip(1);
            }
            else if (op > 0x113)
                No("an instruction that is not known: 0xfd " + op);
        }

        // ---- and written again

        void Write(Made all, int afterGroups, int first, int groups, int variables)
        {
            var s = body ?? (body = new Made(4096));
            s.N = 0;
            // Three variables of our own: a number of 64 bits, the length that an instruction takes, and what it gave.
            int wide = variables,
                length = variables + 1,
                gave = variables + 2;
            if (cutCount == 0)
                s.U(groups);
            else
                s.U(groups + 2);
            s.Bytes(b, afterGroups, first - afterGroups);
            if (cutCount > 0)
                s.Code("\u0001~\u0002\u007F");
            int last = first;
            for (int i = 0; i < cutCount; i++)
            {
                int at = cuts[i * 3],
                    what = cuts[i * 3 + 1],
                    cost = cuts[i * 3 + 2];
                if (what == Pay && cost == 0)
                    continue;
                s.Bytes(b, last, at - last);
                last = at;
                switch (what)
                {
                    case Pay:
                        s.At(0x23, steps).Byte(0x42).S(cost).Byte(0x7D).At(0x24, steps);
                        break;
                    case Look:
                        s.At(0x23, steps).Byte(0x42).S(cost);
                        Less(s, wide);
                        break;
                    case Fill:
                        s.At(0x22, length).At(0x23, steps).At(0x20, length).Code("\u00ADB\u0004\u0088");
                        Less(s, wide);
                        break;
                    case Elements:
                        s.At(0x22, length).At(0x23, steps).At(0x20, length).Code("\u00ADB").S(cost).Byte(0x86);
                        Less(s, wide);
                        break;
                    case Table:
                        // JavaScriptCore copies the table each time.
                        s.At(0x22, length)
                            .At(0x23, steps)
                            .At(0x20, length)
                            .Byte(0xAD)
                            .Code("\u00FC\u0010")
                            .U(cost)
                            .Code("\u00AD|B\u0002\u0088");
                        Less(s, wide);
                        Grow(s, length, gave, 3, cost);
                        last = at + 2;
                        // Its number may be longer in the file than here.
                        while (b[last++] > 127) { }
                        break;
                    case Memory:
                        s.At(0x22, length);
                        Grow(s, length, gave, 16, -1);
                        last = at + 2;
                        break;
                }
            }
            s.Bytes(b, last, finish - last);
            all.Part(s);
        }

        // steps - what stands on the stack, and the end when that is below 0.
        void Less(Made s, int wide)
        {
            s.Byte(0x7D).At(0x22, wide).At(0x24, steps).At(0x20, wide).Code("B\0S\u0004@\0\u000B");
        }

        // The number of new pages or elements is on the stack and in length. When there are not so many bytes left it becomes the largest number, with which both instructions always give -1.
        void Grow(Made s, int length, int gave, int log, int table)
        {
            s.Code("A\u007F").At(0x20, length).Code("\u00ADB").S(log).Byte(0x86).At(0x23, left).Code("X\u001B");
            if (table < 0)
                s.Code("@\0");
            else
                s.Code("\u00FC\u000F").U(table);
            s.At(0x22, gave)
                .Code("A\u007FG\u0004@")
                .At(0x23, left)
                .At(0x20, length)
                .Code("\u00ADB")
                .S(log)
                .Byte(0x86)
                .Byte(0x7D)
                .At(0x24, left)
                .Byte(0x0B)
                .At(0x20, gave);
        }
    }
}
#endif
