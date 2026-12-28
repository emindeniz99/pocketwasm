#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
// The Component Model has a class Task of its own in this namespace.
using AnyTask = System.Threading.Tasks.Task;

namespace WasmCore.Generated
{
    /// <summary>
    /// Values as script engines and C# hand them to each other: a byte for the kind, then the content, the lowest byte first. docs/another-engine.md has the list.
    /// <para>One object reads what came and writes what goes. A copy of what came is taken first, so nothing that the guest does later changes it.</para>
    /// </summary>
    public sealed class Packed
    {
        internal const byte Null = 0,
            False = 1,
            True = 2,
            Whole = 3,
            Long_ = 4,
            Float = 5,
            Text_ = 6,
            Bytes_ = 7,
            List_ = 8,
            Record_ = 9,
            Shape = 10,
            Object_ = 11;

        // How an answer begins.
        internal const byte Good = 0,
            Bad = 1,
            Later_ = 2,
            Wrong_ = 3;

        const string Kinds =
            "null,false,true,a whole number,a whole number,a number,a text,bytes,a list,an object,an object,an object of the game";

        readonly ScriptHost scripts;

        // What came.
        byte[] came = new byte[256];
        int at,
            end;
        long taken;

        // For messages: which argument is read, and in which field of it.
        int argument;
        string names;
        int name;

        // What goes. It begins with Good, whenever nobody writes.
        internal byte[] Goes = new byte[256];
        internal int Length = 1;

        // The objects in it.
        int[] sent = new int[4];
        int objects;

        internal Packed(ScriptHost scripts)
        {
            this.scripts = scripts;
        }

        internal void Load(ReadOnlySpan<byte> bytes)
        {
            if (came.Length < bytes.Length || (came.Length > 1 << 16 && bytes.Length < 1 << 14))
                came = new byte[Ints.Max(bytes.Length, 256)];
            bytes.CopyTo(came);
            at = 0;
            end = bytes.Length;
            taken = 0;
            argument = 0;
            name = -1;
        }

        // ---- reading, for generated code: an argument or a field of one

        sealed class WrongValue : Exception
        {
            public WrongValue(string message)
                : base(message) { }
        }

        internal static bool IsWrong(Exception e)
        {
            return e is WrongValue;
        }

        // Only a bridge that is damaged or made to do harm sends this.
        WasmTrap Broken()
        {
            return scripts.Break("the engine sends values that are none");
        }

        static string Part(string list, char between, int i)
        {
            int from = 0;
            for (; i > 0; i--)
                from = list.IndexOf(between, from) + 1;
            int to = list.IndexOf(between, from);
            return to < 0 ? list.Substring(from) : list.Substring(from, to - from);
        }

        string Where()
        {
            return "argument " + argument + (name < 0 ? "" : ", " + Part(names, ' ', name) + ",");
        }

        Exception Wrong(string want)
        {
            bool gone = at >= end;
            byte kind = gone ? Null : came[at];
            return new WrongValue(
                Where()
                    + (gone ? " is missing, it should be " : " should be ")
                    + want
                    + (gone ? "" : " and is " + Part(Kinds, ',', Ints.Min((int)kind, 11)))
            );
        }

        /// <summary>What a value of the guest takes in C#.</summary>
        void Take(long bytes)
        {
            if ((taken += bytes) > scripts.MostBytes)
                throw new WrongValue("the arguments take more than " + scripts.MostBytes + " bytes");
        }

        /// <summary>The next argument begins.</summary>
        public Packed Next()
        {
            argument++;
            name = -1;
            return this;
        }

        /// <summary>Whether the script left the value out. null is one that it gave.</summary>
        public bool IsMissing()
        {
            return at >= end;
        }

        /// <summary>Whether the value is null or missing. Then it is read.</summary>
        public bool IsNull()
        {
            if (at >= end)
                return true;
            if (came[at] != Null)
                return false;
            at++;
            return true;
        }

        byte Kind()
        {
            return at < end ? came[at] : Null;
        }

        int Four(int from)
        {
            if (from < 0 || from > end - 4)
                throw Broken();
            return came[from] | came[from + 1] << 8 | came[from + 2] << 16 | came[from + 3] << 24;
        }

        long Eight(int from)
        {
            return (uint)Four(from) | (long)Four(from + 4) << 32;
        }

        // The length of what stands behind it, all of which is there.
        int Size()
        {
            int size = Four(at + 1);
            if (size < 0 || size > end - at - 5)
                throw Broken();
            return size;
        }

        public bool Bool()
        {
            byte kind = Kind();
            if (kind != False && kind != True)
                throw Wrong("true or false");
            at++;
            return kind == True;
        }

        public double Double()
        {
            double r;
            switch (Kind())
            {
                case Float:
                    r = BitConverter.Int64BitsToDouble(Eight(at + 1));
                    at += 9;
                    return r;
                case Whole:
                    r = Four(at + 1);
                    at += 5;
                    return r;
                case Long_:
                    r = Eight(at + 1);
                    at += 9;
                    return r;
                default:
                    throw Wrong("a number");
            }
        }

        /// <summary>A whole number in these limits. 3.0 is one, 3.5 is not.</summary>
        public long Long(long least, long most)
        {
            byte kind = Kind();
            long r = 0;
            bool fits = true;
            if (kind == Whole)
                r = Four(at + 1);
            else if (kind == Long_)
                r = Eight(at + 1);
            else if (kind == Float)
            {
                double x = BitConverter.Int64BitsToDouble(Eight(at + 1));
                // Both ends are exact as double. 2^63 itself is no long.
                fits = x >= -9223372036854775808.0 && x < 9223372036854775808.0 && Math.Floor(x) == x;
                r = fits ? (long)x : 0;
            }
            if (kind < Whole || kind > Float || !fits || r < least || r > most)
                throw Wrong("a whole number" + (least == long.MinValue ? "" : " from " + least + " to " + most));
            at += kind == Whole ? 5 : 9;
            return r;
        }

        public string Text()
        {
            if (Kind() != Text_)
                throw Wrong("a text");
            int size = Size();
            Take(size * 2L);
            Whole_(at + 5, size);
            string r = Encoding.UTF8.GetString(came, at + 5, size);
            at += 5 + size;
            return r;
        }

        // JavaScript can cut a letter of two parts in half, and QuickJS writes each half in 3 bytes: ED A0 80 to ED BF BF. C# would make three signs of them.
        void Whole_(int from, int size)
        {
            for (int end = from + size; ; from += 3)
            {
                int i = new ReadOnlySpan<byte>(came, from, Ints.Max(0, end - from - 2)).IndexOf((byte)0xED);
                if (i < 0)
                    return;
                from += i;
                if (came[from + 1] < 0xA0)
                    continue;
                came[from] = 0xEF;
                came[from + 1] = 0xBF;
                came[from + 2] = 0xBD;
            }
        }

        /// <summary>Bytes. A text of Lua is one too.</summary>
        public byte[] Bytes()
        {
            byte kind = Kind();
            if (kind != Bytes_ && kind != Text_)
                throw Wrong("bytes");
            int size = Size();
            Take(size);
            var r = new byte[size];
            Array.Copy(came, at + 5, r, 0, size);
            at += 5 + size;
            return r;
        }

        /// <summary>A list begins: how many elements. inCSharp: about what one takes here. An empty table of Lua can be a list or an object, so it is both.</summary>
        public int List(int inCSharp)
        {
            byte kind = Kind();
            int count = kind == List_ || kind == Record_ ? Four(at + 1) : 0;
            if (kind != List_ && (kind != Record_ || count != 0))
                throw Wrong("a list");
            // Each element has a byte at least.
            if ((uint)count > (uint)(end - at - 5))
                throw Broken();
            Take((long)count * inCSharp);
            at += 5;
            return count;
        }

        /// <summary>An object with fields begins: how many it has.</summary>
        public int Record()
        {
            byte kind = Kind();
            int count = kind == List_ || kind == Record_ ? Four(at + 1) : 0;
            if (kind != Record_ && (kind != List_ || count != 0))
                throw Wrong("an object");
            if ((uint)count > (uint)(end - at - 5) / 6)
                throw Broken();
            at += 5;
            return count;
        }

        /// <summary>The name of the next field: its place in the list "name price", or -1 for one that is not in it.</summary>
        public int Key(string names)
        {
            if (Kind() != Text_)
                throw Broken();
            this.names = names;
            int size = Size();
            name = Place(names, at + 5, size);
            at += 5 + size;
            return name;
        }

        int Place(string names, int from, int size)
        {
            for (int start = 0, i = 0; start <= names.Length; i++)
            {
                int k = 0;
                while (k < size && start + k < names.Length && names[start + k] == came[from + k])
                    k++;
                int stop = start + k;
                // A name has no blank: "easy hard" is none, though it stands there.
                for (int j = 0; j < k; j++)
                    if (names[start + j] == ' ')
                        return -1;
                if (k == size && (stop == names.Length || names[stop] == ' '))
                    return i;
                int next = names.IndexOf(' ', start);
                if (next < 0)
                    break;
                start = next + 1;
            }
            return -1;
        }

        /// <summary>One of these names, "common rare", by its place.</summary>
        public int Case(string names)
        {
            if (Kind() == Text_)
            {
                int size = Size(),
                    r = Place(names, at + 5, size);
                if (r >= 0)
                {
                    at += 5 + size;
                    return r;
                }
            }
            throw Wrong("one of: " + names.Replace(" ", ", "));
        }

        /// <summary>The fields that a script left out. seen: a bit for each that was there, needed: for each that has to be.</summary>
        public void Fields(string names, ulong seen, ulong needed)
        {
            name = -1;
            for (int i = 0; i < 64; i++)
                if ((needed & ~seen & 1UL << i) != 0)
                    throw new WrongValue(Where() + " has no " + Part(names, ' ', i));
        }

        /// <summary>An object of the game, or an error. Generated code looks at its type and calls <see cref="NotA"/>.</summary>
        public object Object()
        {
            if (Kind() != Object_)
                return null;
            object r = scripts.Find(Four(at + 1));
            if (r == null)
                throw new WrongValue(Where() + " is an object that the game has let go of");
            at += 5;
            return r;
        }

        public Exception NotA(string type)
        {
            // Object read it when it was one.
            return new WrongValue(Where() + " should be a " + type);
        }

        /// <summary>Goes on behind the value, whatever it is.</summary>
        public void Skip()
        {
            for (long left = 1; left > 0; left--)
            {
                byte kind = at < end ? came[at] : throw Broken();
                int size = 1;
                if (kind == Whole || kind == Object_)
                    size = 5;
                else if (kind == Long_ || kind == Float)
                    size = 9;
                else if (kind == Text_ || kind == Bytes_)
                    size = 5 + Size();
                else if (kind == List_ || kind == Record_)
                {
                    size = 5;
                    left += (uint)Four(at + 1) * (kind == Record_ ? 2L : 1L);
                }
                else if (kind > True)
                    throw Broken();
                if (size > end - at)
                    throw Broken();
                at += size;
            }
        }

        /// <summary>Any value, for who calls scripts by hand: null, bool, long for a whole number of Lua or Python and for a BigInt, double for any other number, string, byte[], object[], a dictionary, or an object of the game.</summary>
        public object Any(int deep = 0)
        {
            if (deep > 100)
                throw new WrongValue("a value is nested more than 100 deep");
            switch (Kind())
            {
                case Null:
                    at++;
                    return null;
                case False:
                case True:
                    return Bool();
                // JavaScript has one kind of number, and its engine sends each as Float.
                case Whole:
                case Long_:
                    return Long(long.MinValue, long.MaxValue);
                case Float:
                    return Double();
                case Text_:
                    return Text();
                case Bytes_:
                    return Bytes();
                case List_:
                    var list = new object[List(16)];
                    for (int i = 0; i < list.Length; i++)
                        list[i] = Any(deep + 1);
                    return list;
                case Record_:
                    int count = Record();
                    Take(80 + count * 40L);
                    var fields = new Dictionary<string, object>();
                    for (; count > 0; count--)
                    {
                        string key = Text();
                        fields[key] = Any(deep + 1);
                    }
                    return fields;
                case Object_:
                    return Object();
                default:
                    throw Broken();
            }
        }

        /// <summary>All arguments that are still there.</summary>
        public object[] Rest()
        {
            var all = new List<object>();
            for (Next(); !IsMissing(); Next())
            {
                Take(16);
                all.Add(Any());
            }
            return all.ToArray();
        }

        // The first byte of an answer.
        internal byte Status()
        {
            return at < end ? came[at++] : throw Broken();
        }

        // ---- writing

        void Room(int bytes)
        {
            if (Length > int.MaxValue / 2 - bytes)
                WasmCore.Fail.State("the values for a script are too large");
            if (Length + bytes > Goes.Length)
                Array.Resize(ref Goes, Ints.Max(Goes.Length * 2, Length + bytes));
        }

        // Back to an answer without a value, and small.
        internal void Clear()
        {
            if (Goes.Length > 1 << 16)
                Goes = new byte[256];
            Goes[0] = Good;
            Length = 1;
            objects = 0;
        }

        /// <summary>The engine never gets what stands here, so it cannot let go of the objects in it.</summary>
        internal void Discard()
        {
            while (objects > 0)
                scripts.Drop(sent[--objects], 1);
            Clear();
        }

        void Head(byte kind, int x)
        {
            Room(5);
            Goes[Length] = kind;
            Four(Length + 1, x);
            Length += 5;
        }

        void Four(int to, int x)
        {
            byte[] b = Goes;
            b[to + 3] = (byte)(x >> 24);
            b[to] = (byte)x;
            b[to + 1] = (byte)(x >> 8);
            b[to + 2] = (byte)(x >> 16);
        }

        void Head(byte kind, long x)
        {
            Room(9);
            Goes[Length] = kind;
            Four(Length + 1, (int)x);
            Four(Length + 5, (int)(x >> 32));
            Length += 9;
        }

        public void GiveNull()
        {
            Room(1);
            Goes[Length++] = Null;
        }

        public void Give(bool x)
        {
            Room(1);
            Goes[Length++] = x ? True : False;
        }

        public void Give(double x)
        {
            Head(Float, BitConverter.DoubleToInt64Bits(x));
        }

        public void Give(long x)
        {
            if (x == (int)x)
                Head(Whole, (int)x);
            else
                Head(Long_, x);
        }

        /// <summary>A ulong above the largest long is an error, and no negative number.</summary>
        public void Give(ulong x)
        {
            Give(checked((long)x));
        }

        public void Give(string x)
        {
            if (x == null)
            {
                GiveNull();
                return;
            }
            // A letter has at most 3 bytes. The second count is only for long ones.
            int most = x.Length <= 1000 ? x.Length * 3 : Encoding.UTF8.GetByteCount(x);
            Room(5 + most);
            int size = Encoding.UTF8.GetBytes(x, 0, x.Length, Goes, Length + 5);
            Head(Text_, size);
            Length += size;
        }

        public void Give(byte[] x)
        {
            if (x == null)
            {
                GiveNull();
                return;
            }
            Room(5 + x.Length);
            Head(Bytes_, x.Length);
            x.CopyTo(Goes, Length);
            Length += x.Length;
        }

        /// <summary>So many elements follow.</summary>
        public void GiveList(int count)
        {
            Head(List_, count);
        }

        /// <summary>The fields of the type follow, in its order. The engine knows their names.</summary>
        public void GiveFields(GuestType type)
        {
            Head(Shape, scripts.NumberOf(type));
        }

        /// <summary>An object of the game, by its number.</summary>
        public void Give(IGuest x)
        {
            if (x == null)
            {
                GiveNull();
                return;
            }
            int type = scripts.NumberOf(x.Type),
                number = scripts.Send(x);
            if (objects == sent.Length)
                Array.Resize(ref sent, objects * 2);
            sent[objects++] = number;
            Head(Object_, number);
            Room(4);
            Four(Length, type);
            Length += 4;
        }

        /// <summary>One of these names, by its place.</summary>
        public void GiveCase(string names, int i)
        {
            // Letter by letter, for a text of its own would be garbage each time. Names have no others than those of ASCII.
            int from = 0;
            for (; i > 0; i--)
                from = names.IndexOf(' ', from) + 1;
            int to = names.IndexOf(' ', from),
                size = (to < 0 ? names.Length : to) - from;
            Room(5 + size);
            for (int k = 0; k < size; k++)
                Goes[Length + 5 + k] = (byte)names[from + k];
            Head(Text_, size);
            Length += size;
        }

        /// <summary>Any value: what <see cref="Any"/> gives, a number of another type, and a list or a dictionary of these.</summary>
        public void GiveAny(object x, int deep = 0)
        {
            if (deep > 100)
                WasmCore.Fail.Argument("a value for a script is nested more than 100 deep");
            if (x == null)
                GiveNull();
            else if (x is bool b)
                Give(b);
            else if (x is string s)
                Give(s);
            else if (x is double d)
                Give(d);
            else if (x is int i)
                Give((long)i);
            else if (x is IGuestCopy copy)
                copy.Give(this);
            else if (x is IGuest guest)
                Give(guest);
            else if (x is byte[] bytes)
                Give(bytes);
            else if (x is IList list && !(x is Array a && a.Rank > 1))
            {
                GiveList(list.Count);
                for (int k = 0; k < list.Count; k++)
                    GiveAny(list[k], deep + 1);
            }
            else if (x is Dictionary<string, object> fields)
            {
                Head(Record_, fields.Count);
                foreach (KeyValuePair<string, object> one in fields)
                {
                    Give(one.Key);
                    GiveAny(one.Value, deep + 1);
                }
            }
            else if (x is ulong)
                Give((ulong)x);
            else if (x is float f)
                Give((double)f);
            else if (x is IConvertible number && !(x is Enum) && !(x is char) && !(x is DateTime) && !(x is decimal))
                Give(number.ToInt64(null));
            else
                WasmCore.Fail.Argument(
                    x is Enum
                        ? "an enum for a script: give its name as a text, because C# does not know here how guests write it"
                        : "scripts cannot have a "
                            + x.GetType()
                            + ": give a type with [Guest], a list or a Dictionary<string, object>"
                );
        }

        /// <summary>An exception of C# as an answer.</summary>
        internal void Fail(Exception e, string before = "")
        {
            Discard();
            Goes[0] = IsWrong(e) ? Wrong_ : Bad;
            Give(before + e.Message);
        }

        /// <summary>What a task ends with. end writes it.</summary>
        public void Later(AnyTask task, Action<Packed, AnyTask> end)
        {
            if (task == null)
                WasmCore.Fail.State("the method gave no Task");
            if (task.IsCompleted)
            {
                end(this, task);
                return;
            }
            int number = scripts.Await(task, end);
            Clear();
            Goes[0] = Later_;
            Four(1, number);
            Length = 5;
        }
    }

    /// <summary>What the generator writes for a struct with [Guest].</summary>
    public interface IGuestCopy
    {
        void Give(Packed p);
    }
}
#endif
