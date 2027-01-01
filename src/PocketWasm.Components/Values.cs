#if WASM_COMPONENTS
using System;
using System.Collections.Generic;
using System.Text;

namespace PocketWasm
{
    /// <summary>
    /// A value that is one of several cases: a variant, an enum, a result (0 ok, 1 error), and an option inside of another option.
    /// </summary>
    public sealed class Case
    {
        /// <summary>Which case it is, from 0 on, in the order of the interface.</summary>
        public readonly int Index;

        /// <summary>What the case has with it, or null.</summary>
        public readonly object Value;

        /// <summary>The name of the case in the interface. Null for one that C# made by its number.</summary>
        public readonly string Name;

        public Case(int index, object value = null)
        {
            Index = index;
            Value = value;
        }

        /// <summary>A case by its name in the interface.</summary>
        public Case(string name, object value = null)
        {
            Index = -1;
            Name = name;
            Value = value;
        }

        internal Case(int index, object value, string name)
        {
            Index = index;
            Value = value;
            Name = name;
        }

        /// <summary>A result that went well.</summary>
        public static Case Ok(object value = null)
        {
            return new Case(0, value);
        }

        /// <summary>A result that is an error.</summary>
        public static Case Error(object value = null)
        {
            return new Case(1, value);
        }

        public override string ToString()
        {
            return (Name ?? Index.ToString()) + (Value == null ? "" : "(" + Value + ")");
        }
    }

    /// <summary>A resource that a component made, in the hands of C#. Give it back to a function that wants it, or let it go with <see cref="ComponentInstance.Drop"/>.</summary>
    public sealed class ComponentResource
    {
        internal readonly Handle Handle;

        // The call that lent it to C#, or null. Its end is the end of this.
        readonly Subtask by;
        internal bool IsGone;

        /// <summary>Whether it belongs to C# now. A borrowed one is only good until the function returns that got it, or gives the result that comes later.</summary>
        public bool IsOwned
        {
            get { return by == null; }
        }

        internal ComponentResource(Handle handle, Subtask by)
        {
            Handle = handle;
            this.by = by;
        }

        // Why C# cannot use it, or null.
        internal string Problem(bool forGood)
        {
            return IsGone ? "the resource was given away or dropped"
                : by != null && by.IsDelivered ? "the resource was only borrowed for a call that is over"
                : !forGood ? null
                : by != null ? "the resource was only borrowed"
                : Handle.Lends > 0 ? "the resource is lent to a call that runs"
                : null;
        }
    }

    // A handle in the table of an instance. What it stands for is a number of the component that defines the resource, or an object of C#.
    sealed class Handle
    {
        public Resource Type;
        public object Rep;
        public bool IsOwned;

        // The call that was lent it, and how many calls it is lent to.
        public Task Scope;
        public int Lends;
    }

    // What a call has on loan, one after the other. It cannot go away before the call ends. A list can name one handle a million times, and a call can wait for ever.
    sealed class Loan
    {
        const long Bytes = 40;
        readonly Handle what;
        readonly Loan next;

        public Loan(Handle what, Loan next, Store store)
        {
            store.Charge(Bytes, "handles on loan");
            this.what = what;
            this.next = next;
            what.Lends++;
        }

        public static void End(ref Loan all, Store store)
        {
            for (; all != null; all = all.next)
            {
                all.what.Lends--;
                store.Charge(-Bytes);
            }
        }
    }

    // A text on its way from one component to another, with the encoding that it had: 0 UTF-8, 1 UTF-16, 2 Latin-1, 3 UTF-16 where Latin-1 is possible too. The standard says from which one a component is asked for how much memory.
    sealed class TextValue
    {
        public string Value;
        public int Encoding;
        public long Units;
    }

#if !WASM_NO_ASYNC
    sealed class ErrorContext
    {
        public string Message;

        // Each handle counts the text, for nobody knows which one is the last.
        long Bytes
        {
            get { return Message.Length * 2L + 100; }
        }

        public int Into(Inst inst)
        {
            inst.Tasks.Store.Charge(Bytes, "error contexts");
            return inst.Handles.Add(this);
        }

        public static ErrorContext At(Inst inst, int k)
        {
            var one = inst.Handles.Get(k) as ErrorContext;
            if (one == null)
                Slots.Wrong(k);
            return one;
        }

        public static void Drop(Inst inst, int k)
        {
            inst.Tasks.Store.Charge(-At(inst, k).Bytes);
            inst.Handles.Remove(k);
        }
    }
#endif

    // Takes values out of the memory and the registers of a module, and puts them there: the canonical ABI. The same code reads both: at is a place in memory, or i the next register.
    sealed class Abi
    {
        readonly Options options;
        readonly Inst inst;
        readonly Store store;
        readonly bool wide;

        // Whom lent handles belong to. The one that takes them, and the one that gives them.
        public Task Task;
        public Subtask Subtask;

        // C# is on the other side. It gets texts as string, an option as the value or null, and no handles.
        public bool IsForHost;

        long[] flat;
        int i;
        bool inMemory;
        long at;

        // What the values take that are on their way.
        long held;

        public long Held
        {
            get { return held; }
        }

        public bool IsWide
        {
            get { return wide; }
        }

        public Abi(Options options, Inst inst)
        {
            this.options = options;
            this.inst = inst;
            store = inst.Tasks.Store;
            wide = options.IsWide;
        }

        void Hold(long bytes)
        {
            held += bytes;
            if (!store.Has(held))
                Fail.Memory("values of a component");
            store.Spend(bytes >> 4);
        }

        // A range in memory. count: how many of that size.
        long Range(long place, long count, long size, int align, string what)
        {
            if (!wide)
            {
                place = (uint)place;
                count = (uint)count;
            }
            if (count < 0 || count > CType.MaxBytes || count * size > CType.MaxBytes)
                Fail.Trap(what + " is too long");
            if ((place & align - 1) != 0)
                Fail.Trap("unaligned pointer");
            if (
                place < 0
                || options.Memory == null
                || place > options.Memory.Size
                || place + count * size > options.Memory.Size
            )
                Fail.Trap(what + " content out-of-bounds: pointer not in bounds of memory");
            return place;
        }

        // ---- out of a module

        // most: more registers than this and the values stand in memory.
        public object[] Lift(CType[] types, long[] registers, int most)
        {
            flat = registers;
            i = 0;
            inMemory = false;
            var r = new object[types.Length];
            if (Registers(types) > most)
            {
                var all = new CType(Kind.Tuple, types);
                at = Range(flat[0], 1, all.Size(wide), all.Align(wide), "the parameters");
                inMemory = true;
            }
            for (int k = 0; k < r.Length; k++)
                r[k] = Lift(types[k]);
            return r;
        }

        int Registers(CType[] types)
        {
            int n = 0;
            foreach (CType one in types)
                if (n <= CType.MostFlat)
                    n += one.Flat(wide).Length;
            return n;
        }

        // A list of values in memory, whose range was checked.
        public object LiftMany(CType type, long place, int count)
        {
            long wasAt = at;
            bool was = inMemory;
            at = place;
            inMemory = true;
            object r;
            if (CType.IsNumber(type.Kind))
            {
                int size = (int)type.Size(wide);
                Hold((long)count * size);
                var bytes = new byte[count * size];
                options.Memory.Read((int)place, bytes.Length).CopyTo(bytes);
                r = type.Kind == Kind.U8 ? bytes : Numbers(type.Kind, count);
                if (type.Kind != Kind.U8)
                    Buffer.BlockCopy(bytes, 0, (Array)r, 0, bytes.Length);
            }
            else
            {
                Hold(count * 40L);
                var all = new object[count];
                for (int k = 0; k < count; k++)
                    all[k] = Lift(type);
                r = all;
            }
            at = wasAt;
            inMemory = was;
            return r;
        }

        public static Array Numbers(Kind kind, int count)
        {
            switch (kind)
            {
                case Kind.U8:
                    return new byte[count];
                case Kind.S8:
                    return new sbyte[count];
                case Kind.S16:
                    return new short[count];
                case Kind.U16:
                    return new ushort[count];
                case Kind.S32:
                    return new int[count];
                case Kind.U32:
                    return new uint[count];
                case Kind.S64:
                    return new long[count];
                case Kind.U64:
                    return new ulong[count];
                case Kind.F32:
                    return new float[count];
                default:
                    return new double[count];
            }
        }

        // The next value of so many bytes, with anything above them.
        long Next(int bytes)
        {
            if (!inMemory)
                return flat[i++];
            long x = Memory.Get(options.Memory.Words, at, bytes);
            at += bytes;
            return x;
        }

        object Lift(CType type)
        {
            store.Spend(4);
            if (inMemory)
                at = CType.AlignTo(at, type.Align(wide));
            long start = inMemory ? at : i;
            object r;
            switch (type.Kind)
            {
                case Kind.Bool:
                    r = (inMemory ? Next(1) & 0xFF : (uint)Next(1)) != 0 ? Fixed.Yes : Fixed.No;
                    break;
                case Kind.S8:
                    r = (sbyte)Next(1);
                    break;
                case Kind.U8:
                    r = (byte)Next(1);
                    break;
                case Kind.S16:
                    r = (short)Next(2);
                    break;
                case Kind.U16:
                    r = (ushort)Next(2);
                    break;
                case Kind.S32:
                    r = (int)Next(4);
                    break;
                case Kind.U32:
                    r = (uint)Next(4);
                    break;
                case Kind.S64:
                    r = Next(8);
                    break;
                case Kind.U64:
                    r = (ulong)Next(8);
                    break;
                case Kind.F32:
                    r = Bits.Float((int)Next(4));
                    break;
                case Kind.F64:
                    r = Bits.Double(Next(8));
                    break;
                case Kind.Char:
                    {
                        uint c = (uint)Next(4);
                        if (c >= 0x110000 || c >= 0xD800 && c < 0xE000)
                            Fail.Trap("invalid `char` bit pattern");
                        r = (int)c;
                    }
                    break;
                case Kind.String:
                    {
                        long place = Next(wide ? 8 : 4),
                            length = Next(wide ? 8 : 4);
                        r = LiftText(place, length);
                    }
                    break;
                case Kind.List:
                case Kind.Map:
                    {
                        long place = Next(wide ? 8 : 4),
                            count = Next(wide ? 8 : 4);
                        CType one = type.Of[0];
                        place = Range(place, count, one.Size(wide), one.Align(wide), "list");
                        r = LiftMany(one, place, (int)count);
                    }
                    break;
                case Kind.FixedList:
                    if (inMemory)
                    {
                        r = LiftMany(type.Of[0], at, (int)type.Length);
                        break;
                    }

                    {
                        Array all = CType.IsNumber(type.Of[0].Kind)
                            ? Numbers(type.Of[0].Kind, (int)type.Length)
                            : new object[type.Length];
                        for (int k = 0; k < all.Length; k++)
                            all.SetValue(Lift(type.Of[0]), k);
                        r = all;
                    }
                    break;
                case Kind.Record:
                case Kind.Tuple:
                    {
                        Hold(type.Of.Length * 30L);
                        var all = new object[type.Of.Length];
                        for (int k = 0; k < all.Length; k++)
                            all[k] = Lift(type.Of[k]);
                        r = all;
                    }
                    break;
                case Kind.Flags:
                    r = (uint)Next((int)type.Size(wide)) & uint.MaxValue >> 32 - type.Names.Length;
                    break;
                case Kind.Variant:
                case Kind.Enum:
                case Kind.Option:
                case Kind.Result:
                    {
                        int bytes = type.Selector;
                        uint which = (uint)Next(bytes);
                        if (inMemory && bytes < 4)
                            which &= (1u << bytes * 8) - 1;
                        if (which >= (uint)type.Names.Length)
                            Fail.Trap("invalid variant discriminant");
                        CType its = type.Of.Length > 0 ? type.Of[which] : null;
                        if (inMemory)
                            at = start + type.ValueAt(wide);
                        object value = its == null ? null : Lift(its);
                        Hold(40);
                        r = IsShort(type) ? value : new Case((int)which, value, type.Names[which]);
                        if (!inMemory)
                            i = (int)start + type.Flat(wide).Length;
                    }
                    break;
#if !WASM_NO_ASYNC
                case Kind.Own:
                case Kind.Borrow:
                    r = LiftHandle((int)Next(4), type);
                    break;
                case Kind.ErrorContext:
                    {
                        var one = ErrorContext.At(inst, (int)Next(4));
                        r = IsForHost ? one.Message : (object)one;
                    }
                    break;
                default:
                    {
                        int k = (int)Next(4);
                        r = End.Lift(inst, k, type);
                        if (IsForHost)
                            r = new ComponentStream(inst.Tasks, (End)r);
                    }
                    break;
#else
                default:
                    r = LiftHandle((int)Next(4), type);
                    break;
#endif
            }
            if (inMemory)
                at = start + type.Size(wide);
            return r;
        }

        // For C# an option is the value or null, unless that could mean two things.
        bool IsShort(CType type)
        {
            return IsForHost && type.Kind == Kind.Option && type.Of[1].Kind != Kind.Option;
        }

        object LiftText(long place, long length)
        {
            int encoding = options.Encoding;
            if (encoding == 2)
            {
                long tag = wide ? long.MinValue : 1L << 31;
                if ((length & tag) != 0)
                {
                    encoding = 1;
                    length &= ~tag;
                }
            }
            place = Range(place, length, encoding == 1 ? 2 : 1, options.Encoding == 0 ? 1 : 2, "string");
            int count = (int)(wide ? length : (uint)length);
            Hold(count * 2L);
            string s = null;
            if (encoding == 0)
                try
                {
                    s = new UTF8Encoding(false, true).GetString(options.Memory.Read((int)place, count));
                }
                catch (ArgumentException)
                {
                    Fail.Trap("invalid utf-8 sequence");
                }
            else
            {
                var all = new char[count];
                int k = 0;
                foreach (byte one in options.Memory.Read((int)place, count * (3 - encoding)))
                {
                    all[k >> 2 - encoding] |= (char)(one << (encoding == 1 ? (k & 1) * 8 : 0));
                    k++;
                }
                s = new string(all);
                for (int i = 0; i < count; i++)
                    if (Letter(s, ref i) < 0)
                        Fail.Trap("unpaired surrogate found");
            }
            if (IsForHost)
                return s;
            return new TextValue
            {
                Value = s,
                Encoding = options.Encoding == 2 && encoding == 1 ? 3 : encoding,
                Units = count,
            };
        }

        // The letter at a place, which moves to its end. Below 0 for half of one.
        static int Letter(string s, ref int i)
        {
            int c = s[i];
            if ((c & 0xF800) != 0xD800)
                return c;
            if (c >= 0xDC00 || i + 1 == s.Length || (s[i + 1] & 0xFC00) != 0xDC00)
                return -1;
            return (c << 10) + s[++i] - 0x35FDC00;
        }

        // A text as UTF-8 (0), UTF-16 (1) or Latin-1 (2). .NET has this too, and six encodings come into the game with it.
        static byte[] Bytes(string s, int encoding)
        {
            var b = new byte[s.Length * (encoding == 0 ? 3 : 3 - encoding)];
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                int c = Letter(s, ref i);
                if (c < 0)
                    c = 0xFFFD;
                if (encoding == 2 || encoding == 0 && c < 0x80)
                    b[n++] = (byte)c;
                else if (encoding == 1)
                {
                    if (c > 0xFFFF)
                    {
                        int high = (c >> 10) + 0xD7C0;
                        b[n++] = (byte)high;
                        b[n++] = (byte)(high >> 8);
                        c = 0xDC00 | c & 0x3FF;
                    }
                    b[n++] = (byte)c;
                    b[n++] = (byte)(c >> 8);
                }
                else
                {
                    if (c < 0x800)
                        b[n++] = (byte)(0xC0 | c >> 6);
                    else
                    {
                        if (c < 0x10000)
                            b[n++] = (byte)(0xE0 | c >> 12);
                        else
                        {
                            b[n++] = (byte)(0xF0 | c >> 18);
                            b[n++] = (byte)(0x80 | c >> 12 & 63);
                        }
                        b[n++] = (byte)(0x80 | c >> 6 & 63);
                    }
                    b[n++] = (byte)(0x80 | c & 63);
                }
            }
            Array.Resize(ref b, n);
            return b;
        }

        object LiftHandle(int k, CType type)
        {
            var one = inst.Handles.Get(k) as Handle;
            if (one == null || one.Type != type.Of[0].Resource)
                Slots.Wrong(k);
            if (type.Kind == Kind.Own)
            {
                if (one.Lends > 0)
                    Fail.Trap("cannot remove owned resource while borrowed");
                if (!one.IsOwned)
                    Fail.Trap("cannot lift own resource from a borrow");
                inst.Handles.Remove(k);
            }
            else
                Subtask.Lent = new Loan(one, Subtask.Lent, store);
            return !IsForHost || one.Type.Dropped != null
                ? one.Rep
                : new ComponentResource(one, type.Kind == Kind.Own ? null : Subtask);
        }

        // ---- into a module

        // The registers for some values. more: a register behind them. place: where the values go when they take more than most; without it the module is asked for memory.
        public long[] Lower(CType[] types, object[] values, int most, long place = -1)
        {
            if (values == null)
                values = Fixed.NoValues;
            if (values.Length != types.Length)
                throw new ArgumentException("the function takes " + types.Length + " values and got " + values.Length);
            int count = Registers(types);
            i = 0;
            if (count > most)
            {
                var all = new CType(Kind.Tuple, types);
                if (place == -1)
                    place = Allocate(0, 0, all.Align(wide), all.Size(wide));
                else
                    place = Range(place, 1, all.Size(wide), all.Align(wide), "the results");
                at = place;
                inMemory = true;
                flat = new[] { place };
            }
            else
                flat = new long[count];
            for (int k = 0; k < types.Length; k++)
                Lower(types[k], values[k]);
            return flat;
        }

        // A list of values into memory whose range was checked.
        public void LowerMany(CType type, object values, long place)
        {
            long wasAt = at;
            bool was = inMemory;
            at = place;
            inMemory = true;
            var list = (Array)values;
            if (CType.IsNumber(type.Kind) && !(values is object[]))
            {
                int size = Buffer.ByteLength(list);
                if (size != list.Length * type.Size(wide))
                    throw new ArgumentException("a list of " + type.Kind + " got " + values.GetType().Name);
                store.Spend(size >> 4);
                var bytes = values as byte[];
                if (bytes == null)
                {
                    bytes = new byte[size];
                    Buffer.BlockCopy(list, 0, bytes, 0, size);
                }
                options.Memory.Write((int)place, bytes);
            }
            else
            {
                var all = values as object[];
                if (all == null)
                    throw new ArgumentException(
                        "a list of " + type.Kind + " is an object[], not " + values.GetType().Name
                    );
                foreach (object one in all)
                    Lower(type, one);
            }
            at = wasAt;
            inMemory = was;
        }

        public long Allocate(long old, long had, int align, long size)
        {
            if (options.Realloc == null)
                Fail.Trap("canonical option `realloc` is required");
            Thread was = inst.Tasks.Current;
            bool left = inst.MayLeave;
            // It runs in a task of its own that may not call anything.
            inst.MayLeave = false;
            inst.Tasks.Current = new Thread(null, inst);
            long place = store.CallInside(options.Realloc, old, had, align, size);
            inst.Tasks.Current = was;
            inst.MayLeave = left;
            if (!wide)
                place = (uint)place;
            if ((place & align - 1) != 0)
                Fail.Trap("unaligned pointer: realloc return: result not aligned");
            if (place < 0 || place > options.Memory.Size || place + size > options.Memory.Size)
                Fail.Trap("list content out-of-bounds: realloc return: beyond end of memory");
            return place;
        }

        void Put(int bytes, long x)
        {
            if (!inMemory)
            {
                // A register that a variant shares with 64 bits has nothing above.
                flat[i++] = bytes < 8 ? (uint)x : x;
                return;
            }
            Memory.Set(options.Memory.Words, at, bytes, x);
            at += bytes;
        }

        static long Whole(object v)
        {
            switch (v)
            {
                case int x:
                    return x;
                case uint x:
                    return x;
                case byte x:
                    return x;
                case sbyte x:
                    return x;
                case short x:
                    return x;
                case ushort x:
                    return x;
                case long x:
                    return x;
                case ulong x:
                    return (long)x;
                case char x:
                    return x;
                default:
                    throw new ArgumentException("a whole number, not " + (v == null ? "null" : v.GetType().Name));
            }
        }

        // C# gave another type than the interface has.
        static ArgumentException Not(CType type, object v)
        {
            return new ArgumentException(
                "a value of the type " + type.Kind + " cannot be " + (v == null ? "null" : "a " + v.GetType().Name)
            );
        }

        void Lower(CType type, object v)
        {
            store.Spend(4);
            if (inMemory)
                at = CType.AlignTo(at, type.Align(wide));
            long start = inMemory ? at : i;
            switch (type.Kind)
            {
                case Kind.Bool:
                    if (!(v is bool))
                        throw new ArgumentException("a bool");
                    Put(1, (bool)v ? 1 : 0);
                    break;
                case Kind.S8:
                case Kind.U8:
                case Kind.S16:
                case Kind.U16:
                case Kind.S32:
                case Kind.U32:
                case Kind.S64:
                case Kind.U64:
                    {
                        // Each second one has no sign.
                        long x = Whole(v);
                        int bytes = (int)type.Size(false),
                            bits = bytes * 8 - (type.Kind - Kind.S8 & 1 ^ 1);
                        if (bytes < 8 && x >> bits != 0 && (x >> bits != -1 || bits == bytes * 8))
                            throw new ArgumentException(x + " is no number of the type " + type.Kind);
                        Put(bytes, x);
                    }
                    break;
                case Kind.F32:
                    Put(4, (uint)Bits.Of(v is float f ? f : (float)Real(v)));
                    break;
                case Kind.F64:
                    Put(8, Bits.Of(v is float g ? g : Real(v)));
                    break;
                case Kind.Char:
                    {
                        long c = Whole(v);
                        if (c < 0 || c > 0x10FFFF || c >= 0xD800 && c < 0xE000)
                            throw new ArgumentException(c + " is no character");
                        Put(4, c);
                    }
                    break;
                case Kind.String:
                    {
                        TextValue text =
                            v as TextValue
                            ?? new TextValue
                            {
                                Value = (v as string ?? throw Not(type, v)),
                                Encoding = 1,
                                Units = ((string)v).Length,
                            };
                        long place = LowerText(text, out long units);
                        Put(wide ? 8 : 4, place);
                        Put(wide ? 8 : 4, units);
                    }
                    break;
                case Kind.List:
                case Kind.Map:
                    {
                        int count = (v as Array ?? throw Not(type, v)).Length;
                        CType one = type.Of[0];
                        if (count * one.Size(wide) > uint.MaxValue)
                            Fail.Trap("list is too long");
                        long place = Allocate(0, 0, one.Align(wide), count * one.Size(wide));
                        LowerMany(one, v, place);
                        Put(wide ? 8 : 4, place);
                        Put(wide ? 8 : 4, count);
                    }
                    break;
                case Kind.FixedList:
                    {
                        Array all = (v as Array ?? throw Not(type, v));
                        if (all.Length != type.Length)
                            throw new ArgumentException("the list has " + type.Length + " elements, not " + all.Length);
                        if (inMemory)
                            LowerMany(type.Of[0], v, at);
                        else
                            for (int k = 0; k < all.Length; k++)
                                Lower(type.Of[0], all.GetValue(k));
                    }
                    break;
                case Kind.Record:
                case Kind.Tuple:
                    {
                        object[] all = (v as object[] ?? throw Not(type, v));
                        if (all.Length != type.Of.Length)
                            throw new ArgumentException("a value has " + type.Of.Length + " fields, not " + all.Length);
                        for (int k = 0; k < all.Length; k++)
                            Lower(type.Of[k], all[k]);
                    }
                    break;
                case Kind.Flags:
                    {
                        long bits = 0;
                        if (v is string[] names)
                            foreach (string one in names)
                            {
                                int k = Array.IndexOf(type.Names, one);
                                if (k < 0)
                                    throw new ArgumentException("no flag is called " + one);
                                bits |= 1L << k;
                            }
                        else
                            bits = Whole(v);
                        if (bits >> type.Names.Length != 0)
                            throw new ArgumentException("more flags than the type has");
                        Put((int)type.Size(wide), bits);
                    }
                    break;
                case Kind.Variant:
                case Kind.Enum:
                case Kind.Option:
                case Kind.Result:
                    {
                        Case one =
                            IsShort(type) ? new Case(v == null ? 0 : 1, v)
                            : v is int k ? new Case(k)
                            : (v as Case ?? throw Not(type, v));
                        int which = one.Index < 0 && one.Name != null ? Array.IndexOf(type.Names, one.Name) : one.Index;
                        if ((uint)which >= (uint)type.Names.Length)
                            throw new ArgumentException("the type has no case " + one);
                        CType its = type.Of.Length > 0 ? type.Of[which] : null;
                        Put(type.Selector, which);
                        if (inMemory)
                            at = start + type.ValueAt(wide);
                        if (its != null)
                            Lower(its, one.Value);
                        // What the other cases would use is 0.
                        if (!inMemory)
                            i = (int)start + type.Flat(wide).Length;
                    }
                    break;
#if !WASM_NO_ASYNC
                case Kind.Own:
                case Kind.Borrow:
                    LowerHandle(v, type);
                    break;
                case Kind.ErrorContext:
                    Put(
                        4,
                        (v as ErrorContext ?? new ErrorContext { Message = (v as string ?? throw Not(type, v)) }).Into(
                            inst
                        )
                    );
                    break;
                default:
                    Put(
                        4,
                        End.Lower(
                            inst,
                            v is ComponentStream s ? s.Give(type, inst.Tasks) : (v as End ?? throw Not(type, v))
                        )
                    );
                    break;
#else
                default:
                    LowerHandle(v, type);
                    break;
#endif
            }
            if (inMemory)
                at = start + type.Size(wide);
        }

        static double Real(object v)
        {
            return v is double d ? d : Whole(v);
        }

        void LowerHandle(object v, CType type)
        {
            Resource its = type.Of[0].Resource;
            if (IsForHost && its.Dropped == null)
            {
                ComponentResource one = (v as ComponentResource ?? throw Not(type, v));
                string problem =
                    one.Handle.Type != its ? "a resource of another type" : one.Problem(type.Kind == Kind.Own);
                if (problem != null)
                    throw new ArgumentException(problem);
                if (type.Kind == Kind.Own)
                    one.IsGone = true;
                else
                    Task.Lent = new Loan(one.Handle, Task.Lent, store);
                v = one.Handle.Rep;
            }
            // The component that defines it sees its own number, not a handle.
            if (type.Kind == Kind.Borrow && its.Home == inst)
            {
                Put(4, (uint)(int)v);
                return;
            }
            var handle = new Handle
            {
                Type = its,
                Rep = v,
                IsOwned = type.Kind == Kind.Own,
            };
            if (!handle.IsOwned)
            {
                handle.Scope = Task;
                Task.Borrows++;
            }
            Put(4, inst.Handles.Add(handle));
        }

        // The standard says how often a module is asked for memory and for how much, because it can see that.
        long LowerText(TextValue text, out long units)
        {
            string s = text.Value;
            Hold(s.Length);
            units = text.Units;
            if (text.Units * 2 > uint.MaxValue)
                Fail.Trap("string is too long");
            byte[] bytes;
            long place;
            if (options.Encoding == 0)
            {
                bytes = Bytes(s, 0);
                place = Allocate(0, 0, 1, units);
                if (text.Encoding != 0 && bytes.Length > units)
                {
                    long most = units * (text.Encoding == 2 ? 2 : 3);
                    place = Allocate(place, units, 1, most);
                    if (most > bytes.Length)
                        place = Allocate(place, most, 1, bytes.Length);
                }
                units = bytes.Length;
            }
            else if (options.Encoding == 1)
            {
                long most = units * 2;
                bytes = Bytes(s, 1);
                place = Allocate(0, 0, 2, most);
                if (bytes.Length < most)
                    place = Allocate(place, most, 2, bytes.Length);
                units = bytes.Length / 2;
            }
            else
            {
                bool small = true;
                foreach (char c in s)
                    if (c > 0xFF)
                    {
                        small = false;
                        break;
                    }
                bytes = Bytes(s, small ? 2 : 1);
                // One that came as two bytes for each letter is taken for one that needs them.
                bool wasLarge = text.Encoding == 3;
                long first = wasLarge ? units * 2 : units;
                place = Allocate(0, 0, 2, first);
                if (!small && !wasLarge)
                {
                    place = Allocate(place, units, 2, first = units * 2);
                }
                if (bytes.Length < first)
                    place = Allocate(place, first, 2, bytes.Length);
                units = small ? bytes.Length : (uint)(bytes.Length / 2) | (wide ? long.MinValue : 1L << 31);
            }
            options.Memory.Write((int)place, bytes);
            return place;
        }
    }
}
#endif
