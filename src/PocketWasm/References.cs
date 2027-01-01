#if !WASM_NO_FUNCTION_REFERENCES
using System;
using System.Collections.Generic;
using System.Text;

namespace PocketWasm
{
    // Typed references to functions: a type can say which function a reference is for, and that it is never null. A type of a value is a whole number here, not a byte.
    static partial class Type
    {
        // The other kinds of references. NotNull is added to one that cannot be null. A reference to a type of the module has the number of the type, plus 1, from bit 9 on,
        // and in its lower byte Func, Struct or Array. NotNull alone is a reference of which nothing else is known, after a jump.
        public const int NoExn = 0x74,
            NoFunc = 0x73,
            NoExtern = 0x72,
            None = 0x71,
            Any = 0x6E,
            Eq = 0x6D,
            I31 = 0x6C,
            Struct = 0x6B,
            Array = 0x6A,
            NotNull = 0x100;

        // The most general type of its kind.
        public static int Family(int t)
        {
            t &= 0xFF;
            return t == NoFunc ? Func
                : t == NoExtern ? Extern
                : t == NoExn ? Exn
#if WASM_SWITCHING
                : t == NoCont ? Cont
#endif
                : t == None || t <= Any && t >= Array ? Any
                : t;
        }
    }

    partial class FuncType
    {
        // The type of a reference to it.
        public int Reference
        {
            get { return Id + 1 << 9 | Form; }
        }
#if WASM_NO_GC
        const int Form = Type.Func;
#endif
    }

    // Types with numbers, of a module or of a store. The same type has one number. Types come in groups that may name each other; two groups are the same when they look the same, as the standard says.
    sealed partial class TypeList
    {
        public FuncType[] All = new FuncType[8];

        // Whose limit the types count against. Null for the list of a module, which has a limit of its own.
        public Store Store;
        int count;
        readonly Dictionary<string, FuncType> groups = new Dictionary<string, FuncType>(NameHash.Compare);

        // Takes a group from another list, whose types have the numbers here that numbers says; the group gets them too. Gives how many bytes it keeps: none when it is there already.
        public long Add(FuncType[] from, int start, int end, int[] numbers)
        {
            if (start == end)
                return 0;
            var key = new StringBuilder();
            long bytes = (end - start) * 300L;
            for (int i = start; i < end; i++)
            {
                FuncType t = from[i];
#if !WASM_NO_GC
                if (t.Line != null)
                    bytes += t.Line.Length * 8;
                Describe(key, t, from, start, end, numbers);
#endif
                foreach (int p in t.Params)
                    Describe(key, p, start, end, numbers);
                key.Append('\0');
                foreach (int p in t.Results)
                    Describe(key, p, start, end, numbers);
                key.Append('\0');
            }
            string text = key.ToString();
            if (groups.TryGetValue(text, out FuncType first))
            {
                for (int i = start; i < end; i++)
                    numbers[i] = first.Id + i - start;
                return 0;
            }
            int at = count,
                most = at + end - start;
            if (most > Reader.Most)
                Fail.Limit("too many types");
            bytes += text.Length * 8L;
            if (Store != null)
                Store.Room(bytes, "types");
            if (most > All.Length)
                Array.Resize(ref All, Ints.Max(most, All.Length * 2));
            for (int i = start; i < end; i++)
                numbers[i] = at + i - start;
            for (int i = start; i < end; i++)
            {
                var t = new FuncType(Place(from[i].Params, from, numbers), Place(from[i].Results, from, numbers))
                {
                    Id = numbers[i],
                };
#if !WASM_NO_GC
                t.Take(from[i], this, numbers);
#endif
                All[t.Id] = t;
            }
            groups.Add(text, All[at]);
            // Only a whole group is there and counts: after a device without memory the next try writes over what this one left.
            count = most;
            if (Store != null)
                Store.Charge(bytes);
            return bytes;
        }

        // A type outside of the group by its number here (kind 1), one inside by its place in the group (kind 2). The other kinds are higher. No part is 0.
        static void Describe(StringBuilder key, int t, int start, int end, int[] numbers)
        {
            int n = (t >> 9) - 1,
                kind = t & 0x1FF,
                place = 0;
            if (n >= end)
                Fail.Invalid("unknown type");
            if (n >= 0)
            {
                kind = t & Type.NotNull | (n < start ? 1 : 2);
                place = n < start ? numbers[n] : n - start;
            }
            key.Append((char)(kind | 0x8000))
                .Append((char)(place & 0x7FFF | 0x8000))
                .Append((char)(place >> 15 | 0x8000));
        }

        static int[] Place(int[] types, FuncType[] from, int[] numbers)
        {
            var r = new int[types.Length];
            for (int i = 0; i < r.Length; i++)
                r[i] = Place(types[i], from, numbers);
            return r;
        }

        public static int Place(int t, FuncType[] from, int[] numbers)
        {
            int n = (t >> 9) - 1;
            return n < 0 ? t : numbers[n] + 1 << 9 | from[n].Reference & 0xFF | t & Type.NotNull;
        }

        // Whether a value of type t can stand where want is asked. 0: any type, after a jump.
        public bool Fits(int t, int want)
        {
            if (t == want || t == 0 || want == 0)
                return true;
            if (!Type.IsReference(t) || !Type.IsReference(want) || (want & ~t & Type.NotNull) != 0)
                return false;
            int x = t >> 9,
                y = want >> 9;
            t &= 0xFF;
            want &= 0xFF;
            if (t == 0)
                return true;
#if WASM_SWITCHING
            if (y > 0 && want == Type.Cont && x == 0)
                return t == Type.NoCont;
#endif
            if (y > 0)
                return x > 0 ? Is(All[x - 1], All[y - 1]) : t == (want == Type.Func ? Type.NoFunc : Type.None);
            if (
                t == want
                || t == Type.NoFunc && want == Type.Func
                || t == Type.NoExtern && want == Type.Extern
                || t == Type.NoExn && want == Type.Exn
#if WASM_SWITCHING
                || t == Type.NoCont && want == Type.Cont
#endif
            )
                return true;
            return want == Type.Any && Type.Family(t) == Type.Any
                || want == Type.Eq && t < Type.Eq && t >= Type.Array
                || t == Type.None && want < Type.Any && want >= Type.Array;
        }

#if WASM_NO_GC
        public static bool Is(FuncType t, FuncType want)
        {
            return t == want;
        }
#endif
    }

    partial class Store
    {
        // A reference that C# gives to a module, or a saved state: a number that stands for something of the type that the module wants. The code of the module does not look again, and the module chose the type.
        internal void Admit(long reference, int want)
        {
            int r = (int)reference;
            bool good = r == 0 && (want & Type.NotNull) == 0;
            if (r != 0 && Type.Family(want) == Type.Func)
                good =
                    (uint)r < (uint)functionCount
                    && (
                        want > 0x1FF
                            ? TypeList.Is(Functions[r].Type, List.All[(want >> 9) - 1])
                            : (want & 0xFF) == Type.Func
                    );
#if WASM_SWITCHING
            else if (r != 0 && Type.Family(want) == Type.Cont)
                good = r < 0 && Known(r) && outside[(r & int.MaxValue) >> 1] is Suspended;
#endif
#if !WASM_NO_GC
            else if (r != 0)
                good =
                    Known(r)
                    && Is(r, want)
#if !WASM_NO_EXCEPTIONS
                    && (Type.Family(want) != Type.Exn || r < 0 && outside[(r & int.MaxValue) >> 1] is Thrown)
#endif
                ;
#else
            else if (r != 0)
                good = true;
#endif
            if (!good)
                Fail.Trap(
                    "not a reference of the type that the module wants; Store.Reference gives one for an object of C#"
                );
        }
    }

    partial class Reader
    {
        // What the numbers of types in the file mean: the list, and the number there for each. Null while the types themselves are read.
        public TypeList Known;
        public int[] Numbers = new int[0];

        // More types have no room in the number of a type.
        public const int Most = 1 << 21;

        // The type of a reference, whose first byte is t.
        int Reference(int t)
        {
            if (t == 0x63)
                return HeapType();
            if (t == 0x64)
                return HeapType() | Type.NotNull;
            P--;
            int r = HeapType();
            if (r >= 0x200)
                Fail.Malformed("malformed value type");
            return r;
        }

        public int HeapType()
        {
            long n = S(33);
            if (n >= Most)
                Fail.Invalid("unknown type");
            if (n >= 0)
                return Numbers == null ? (int)n + 1 << 9 : TypeAt((int)n);
            int t = (int)n & 0x7F;
            bool good = n >= -64 && (t == Type.Func || t == Type.Extern || t == Type.NoFunc || t == Type.NoExtern);
#if !WASM_NO_EXCEPTIONS
            good |= n >= -64 && (t == Type.Exn || t == Type.NoExn);
#endif
#if !WASM_NO_GC
            good |= n >= -64 && (t >= Type.Array && t <= Type.Any || t == Type.None);
#if WASM_SWITCHING
            good |= n >= -64 && (t == Type.Cont || t == Type.NoCont);
#endif
#endif
#if WASM_NO_EXCEPTIONS
            if (t == 0x69 || t == 0x74)
                Without("WASM_NO_EXCEPTIONS");
#endif
#if WASM_NO_GC
            if (!good && t >= 0x6A && t <= 0x71)
                Without("WASM_NO_GC");
#endif
            if (!good)
                Fail.Malformed("malformed heap type");
            return t;
        }

        // A reference to a type of the module, by its number in the file.
        protected int TypeAt(int n)
        {
            if ((uint)n >= (uint)Numbers.Length)
                Fail.Invalid("unknown type");
            return Known.All[Numbers[n]].Reference;
        }
    }

    partial class Module
    {
        internal readonly TypeList List = new TypeList();
        internal int[] Numbers = new int[0];

        void ReadTypes(Reader r, int groups)
        {
            var all = new FuncType[groups];
            Numbers = new int[groups];
            r.Numbers = null;
            int n = 0;
            for (int i = 0; i < groups; i++)
            {
                int start = n;
#if !WASM_NO_GC
                ReadGroup(r, ref all, ref n);
#else
                all[n++] = ReadType(r);
#endif
                // A type can have thousands of parameters or fields.
                Takes(List.Add(all, start, n, Numbers));
            }
            Array.Resize(ref Numbers, n);
            Types = new FuncType[n];
            for (int i = 0; i < n; i++)
                Types[i] = List.All[Numbers[i]];
            r.Numbers = Numbers;
            r.Known = List;
        }
    }

    partial class Store
    {
        internal readonly TypeList List = new TypeList();

        // The type of the store that is the same. One that C# made names no other types.
        internal FuncType Intern(FuncType type)
        {
            if (List.All[type.Id] == type)
                return type;
            var number = new int[1];
            List.Add(new[] { type }, 0, 1, number);
            return List.All[number[0]];
        }

        Function Referred(long reference, Function caller, int pc)
        {
            Function f = Functions[(int)reference];
            if (f == null)
                Trap(caller, pc, "null function reference");
            return f;
        }
    }

    partial class Instance
    {
        // The number in the store for each type in the file, and for each number that the module has for one.
        internal int[] Numbers;
        int[] places;

        void Link()
        {
            FuncType[] own = Module.List.All;
            places = new int[own.Length];
            for (int i = 0; i < own.Length && own[i] != null; )
            {
                int end = i + 1;
#if !WASM_NO_GC
                end = i + own[i].Group;
#endif
                Store.List.Add(own, i, end, places);
                i = end;
            }
            Store.Spend(own.Length * 100L);
            Numbers = new int[Types.Length];
            for (int i = 0; i < Types.Length; i++)
                Types[i] = Store.List.All[Numbers[i] = places[Module.Types[i].Id]];
        }

        // What the module says of an item, in the types of the store.
        Item Here(Item one)
        {
            return new Item
            {
                Kind = one.Kind,
                Module = one.Module,
                Name = one.Name,
                Mutable = one.Mutable,
                Min = one.Min,
                Max = one.Max,
                At = one.At,
#if !WASM_NO_MEMORIES
                Wide = one.Wide,
                PageLog = one.PageLog,
#endif
#if WASM_ATOMICS
                Shared = one.Shared,
#endif
                Function = one.Function == null ? null : Store.List.All[places[one.Function.Id]],
                Type = TypeList.Place(one.Type, Module.List.All, places),
            };
        }
    }

#if !WASM_NO_VALIDATOR
    partial class Validator
    {
        const int Caught = Type.Exn | Type.NotNull;

        // Variables that cannot be null have to be written before they are read, in the same block or one around it: which were, and in what order.
        bool[] written;
        int[] order = new int[8];
        int writes;

        bool Fits(int t, int want)
        {
            return m.List.Fits(t, want);
        }

        int Read(int variable)
        {
            int t = Variable(variable);
            if ((t & Type.NotNull) != 0 && variable >= parameters.Length && (written == null || !written[variable]))
                Fail.Invalid("uninitialized local");
            return t;
        }

        int Write(int variable)
        {
            int t = Variable(variable);
            if ((t & Type.NotNull) == 0 || variable < parameters.Length)
                return t;
            if (written == null)
                written = new bool[50000];
            if (written[variable])
                return t;
            written[variable] = true;
            if (writes == order.Length)
                Array.Resize(ref order, writes * 2);
            order[writes++] = variable;
            return t;
        }

        // At the end of a block: what was written in it counts no more.
        void Forget(Control c)
        {
            while (writes > c.Writes)
                written[order[--writes]] = false;
        }

        int PopReference()
        {
            int t = Pop();
            if (t == Any)
                return Type.NotNull;
            if (!Type.IsReference(t))
                Mismatch();
            return t;
        }

        FuncType FunctionType(int i)
        {
            if ((TypeAt(i) & 0xFF) != Type.Func)
                Mismatch();
            return m.Types[i];
        }

        void Tables()
        {
            for (int i = m.Imported[1]; i < m.Items[1].Length; i++)
            {
                Item one = m.Items[1][i];
                if (one.At > 0)
                {
                    P = one.At;
                    Constant(one.Type, m.Imported[3]);
                }
                else if ((one.Type & Type.NotNull) != 0)
                    Mismatch();
            }
        }

        void References(int op)
        {
            switch (op)
            {
                case Op.CallRef:
                    {
                        FuncType f = FunctionType(X);
                        Pop(f.Reference);
                        Pop(f.Params);
                        Push(f.Results);
                    }
                    break;
#if !WASM_NO_TAIL_CALLS
                case Op.ReturnCallRef:
                    {
                        FuncType f = FunctionType(X);
                        Pop(f.Reference);
                        Work(f.Results.Length);
                        if (!Same(f.Results, controls[0].Out))
                            Mismatch();
                        Pop(f.Params);
                        Dead();
                    }
                    break;
#endif
                case Op.RefAsNonNull:
                    Push(PopReference() | Type.NotNull);
                    break;
                case Op.BrOnNull:
                    {
                        int t = PopReference();
                        int[] takes = LabelAt(X);
                        Pop(takes);
                        Push(takes);
                        Push(t | Type.NotNull);
                    }
                    break;
                case Op.BrOnNonNull:
                    {
                        Push(PopReference() | Type.NotNull);
                        int[] takes = LabelAt(X);
                        Pop(takes);
                        Push(takes);
                        if (takes.Length == 0)
                            Fail.Invalid("type mismatch: the label takes no reference");
                        Pop();
                    }
                    break;
            }
        }
    }
#endif

    partial class Compiler
    {
        // The register of the topmost operand, which stays.
        int Top()
        {
            Want(1);
            if (v[n - 1] == Constant)
                Flush(1);
            return v[n - 1];
        }

        // Makes the jump that stands in jump, jumpA and jumpB, as BranchIf does. The operands that the label takes are the topmost ones, and they stay.
        void Leave(Label l)
        {
            if (Still(l))
            {
                Jump(jump, jumpA, jumpB, l);
                return;
            }
            Turn();
            int over = Leap(jump, jumpA, jumpB);
            Go(l);
            Patch(ref over);
        }

        void BranchOnNull(Label l)
        {
            int r = Pop();
            Ready(l);
            jump = Op.BrIfNot;
            jumpA = r;
            jumpB = 0;
            Leave(l);
            if (r < L)
                Variable(r);
            else
                Push(r, 0);
        }

        void BranchOnNonNull(Label l)
        {
            Ready(l);
            jump = Op.BrIf;
            jumpA = Top();
            jumpB = 0;
            Leave(l);
            Drop();
        }
    }
}
#endif
