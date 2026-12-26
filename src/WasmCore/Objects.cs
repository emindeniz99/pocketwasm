#if !WASM_NO_GC
using System;
using System.Text;

namespace WasmCore
{
    // Garbage collection: structures, arrays and small whole numbers as references, types that are part of others, casts. Heap.cs has the memory that they live in. docs/objects.md says why it is made so.
    static partial class Type
    {
        // What a field or an element can be besides a type of a value.
        public const int I8 = 0x78,
            I16 = 0x77;

        public static bool Packed(int t)
        {
            return t == I8 || t == I16;
        }

        // The logarithm of its bytes.
        public static int Size(int t)
        {
            return t == I8 ? 0
                : t == I16 ? 1
                : t == I64 || t == F64 ? 3
                : t == V128 ? 4
                : 2;
        }

        // Whether the collector has to follow it.
        public static bool Followed(int t)
        {
            return IsReference(t) && Family(t) != Func;
        }
    }

    // A structure has its fields in Params, an array its element.
    partial class FuncType
    {
        // Type.Func, Type.Struct or Type.Array.
        public int Form = Type.Func;
        public bool Final = true;
        public bool[] Mutable;

        // The number of the type that this one is part of, or -1.
        public int Super = -1;

        // How many types its group has.
        public int Group = 1;

        // The types that it is part of, the most general one first, and itself at the end.
        public FuncType[] Line;

        // A structure: the place of each field behind the start of the object, and of those to follow; its size. All in words of 4 bytes.
        public int[] Places,
            Followed;
        public int Words;

        // The logarithm of the bytes of an element.
        public int Log
        {
            get { return Type.Size(Params[0]); }
        }

        // What a list adds to its copy of a type.
        public void Take(FuncType from, TypeList list, int[] numbers)
        {
            Form = from.Form;
            Final = from.Final;
            Mutable = from.Mutable;
            Group = from.Group;
            if (from.Super >= 0)
            {
                Super = numbers[from.Super];
                FuncType[] above = list.All[Super].Line;
                if (above.Length > 63)
                    Fail.Limit("too many types that are part of each other");
                Array.Resize(ref above, above.Length + 1);
                Line = above;
            }
            else
                Line = new FuncType[1];
            Line[Line.Length - 1] = this;
            if (Form != Type.Struct)
                return;
            Places = new int[Params.Length];
            Words = 1;
            int n = 0;
            for (int i = 0; i < Params.Length; i++)
            {
                Places[i] = Words;
                Words += Type.Size(Params[i]) < 3 ? 1 : Type.Size(Params[i]) * 2 - 4;
                if (Type.Followed(Params[i]))
                    n++;
            }
            Followed = new int[n];
            for (int i = Params.Length - 1; i >= 0; i--)
                if (Type.Followed(Params[i]))
                    Followed[--n] = Places[i];
        }
    }

    partial class TypeList
    {
        static void Describe(StringBuilder key, FuncType t, FuncType[] from, int start, int end, int[] numbers)
        {
            key.Append((char)(t.Form | (t.Final ? 0x100 : 0) | (t.Super >= 0 ? 0x200 : 0)));
            if (t.Super >= 0)
                Describe(key, t.Super + 1 << 9, start, end, numbers);
            for (int i = 0; t.Mutable != null && i < t.Mutable.Length; i++)
                key.Append(t.Mutable[i] ? '1' : '0');
        }

        public static bool Is(FuncType t, FuncType want)
        {
            int depth = want.Line.Length;
            return t == want || t.Line.Length > depth && t.Line[depth - 1] == want;
        }

        // Whether each type is what it says to be a part of.
        public void Check()
        {
            for (int i = 0; i < count; i++)
            {
                FuncType t = All[i];
#if WASM_SWITCHING
                if (t.Form == Type.Cont && (t.Params[0] & 0xFF) != Type.Func)
                    Fail.Invalid("non-function type");
#endif
                if (t.Super >= 0 && !PartOf(t, All[t.Super]))
                    Fail.Invalid("sub type does not match super type");
            }
        }

        bool PartOf(FuncType t, FuncType super)
        {
            if (
                super.Final
                || t.Form != super.Form
                || t.Results.Length != super.Results.Length
                || t.Params.Length < super.Params.Length
                || t.Form != Type.Struct && t.Params.Length > super.Params.Length
            )
                return false;
            for (int i = 0; i < super.Params.Length; i++)
            {
                int x = t.Params[i],
                    y = super.Params[i];
                if (
                    t.Form == Type.Func
                        ? !Fits(y, x)
                        : t.Mutable[i] != super.Mutable[i] || !(t.Mutable[i] ? x == y : Fits(x, y))
                )
                    return false;
            }
            for (int i = 0; i < super.Results.Length; i++)
                if (!Fits(t.Results[i], super.Results[i]))
                    return false;
            return true;
        }
    }

    partial class Reader
    {
        // For each operation how many numbers follow it, t: a type of a reference, b: a jump with two such types.
        const string Behind = "1122221122211110" + "1222ttttbb00000";

        // Y: the type of a test or cast, or what a jump asks for; W: what the operand of the jump is.
        int Object()
        {
            int op = U();
            if (op == 39)
            {
#if WASM_PROPOSALS
                NewFunction();
                return Op.FuncNew;
#else
                Proposal();
#endif
            }
            if ((uint)op >= (uint)Behind.Length)
                Fail.Malformed("illegal opcode");
            char what = Behind[op];
            if (what == 't')
                Y = HeapType() | ((op & 1) == 0 ? Type.NotNull : 0);
            else if (what == 'b')
            {
                int flags = Byte();
                if (flags > 3)
                    Fail.Malformed("malformed br_on_cast flags");
                X = U();
                W = HeapType() | ((flags & 1) == 0 ? Type.NotNull : 0);
                Y = HeapType() | ((flags & 2) == 0 ? Type.NotNull : 0);
            }
            else if (what != '0')
            {
                X = U();
                if (what == '2')
                    Y = U();
            }
            return op + Op.StructNew;
        }

        // A type of the module by its number in the file, which has to be of this form.
        protected FuncType TypeAt(int n, int form)
        {
            if ((TypeAt(n) & 0xFF) != form)
                Fail.Invalid("type mismatch: another form of type");
            return Known.All[Numbers[n]];
        }

        // An operation that makes an object, in a constant: the values that it takes are the last ones of the n in v. Returns how many there are then. Without an instance it only finds its end.
        public int Object(Instance instance, long[] v, long[] high, int n)
        {
            X = Y = 0;
            int op = Object();
            FuncType t = null;
            int k = 0;
            switch (op)
            {
                case Op.StructNew:
                    t = TypeAt(X, Type.Struct);
                    k = t.Params.Length;
                    break;
                case Op.StructNewDefault:
                    t = TypeAt(X, Type.Struct);
                    break;
                case Op.ArrayNew:
                    t = TypeAt(X, Type.Array);
                    k = 2;
                    break;
                case Op.ArrayNewDefault:
                    t = TypeAt(X, Type.Array);
                    k = 1;
                    break;
                case Op.ArrayNewFixed:
                    t = TypeAt(X, Type.Array);
                    k = Y;
                    break;
                case Op.ConvertAny:
                case Op.ConvertExtern:
                    return n;
                case Op.RefI31:
                    if (n < 1)
                        Fail.Invalid("type mismatch");
                    v[n - 1] = (int)v[n - 1] << 1 | 1;
                    return n;
                default:
                    Fail.Invalid("constant expression required");
                    break;
            }
            if ((uint)k > (uint)n)
                Fail.Invalid("type mismatch");
            n -= k;
            if (instance != null)
                v[n] = instance.Store.Constant(op, t, v, high, n, k);
            return n + 1;
        }
    }

    partial class Module
    {
        void ReadGroup(Reader r, ref FuncType[] all, ref int n)
        {
            int k = 1;
            if (r.Peek() == 0x4E)
            {
                r.Byte();
                k = r.Count();
                if ((left -= k * 400L) < 0)
                    Fail.Limit("the module has too many parts");
            }
            if (n + k > all.Length)
            {
                Array.Resize(ref all, Math.Max(n + k, all.Length * 2));
                Array.Resize(ref Numbers, all.Length);
            }
            for (int i = 0; i < k; i++)
            {
                int form = r.Byte(),
                    super = -1;
                bool final = form != 0x50;
                if (form == 0x50 || form == 0x4F)
                {
                    int supers = r.Count();
                    if (supers > 1)
                        Fail.Invalid("multiple supertypes");
                    if (supers == 1 && (super = r.U()) < 0 | super >= n)
                        Fail.Invalid("unknown type");
                    form = r.Byte();
                }
                FuncType t;
                if (form == 0x60)
                {
                    r.P--;
                    t = ReadType(r);
                }
#if WASM_SWITCHING
                else if (form == 0x5D)
                {
                    int of = r.HeapType();
                    if (of < 0x200)
                        Fail.Invalid("non-function type");
                    t = new FuncType(new[] { of }, new int[0]) { Form = Type.Cont, Mutable = new bool[1] };
                }
#endif
                else if (form == 0x5F || form == 0x5E)
                {
                    int fields = form == 0x5F ? r.Count() : 1;
                    if (fields > 10000)
                        Fail.Limit("more than 10,000 fields");
                    var types = new int[fields];
                    var mutable = new bool[fields];
                    for (int f = 0; f < fields; f++)
                    {
                        types[f] = Type.Packed(r.Peek()) ? r.Byte() : r.ValueType();
                        int m = r.Byte();
                        if (m > 1)
                            Fail.Malformed("malformed mutability");
                        mutable[f] = m == 1;
                    }
                    t = new FuncType(types, new int[0])
                    {
                        Form = form == 0x5F ? Type.Struct : Type.Array,
                        Mutable = mutable,
                    };
                }
                else
                {
                    Fail.Malformed("malformed type");
                    return;
                }
                t.Final = final;
                t.Super = super;
                t.Group = k;
                all[n++] = t;
            }
        }
    }

#if !WASM_NO_VALIDATOR
    partial class Validator
    {
        static int Unpacked(int t)
        {
            return Type.Packed(t) ? Type.I32 : t;
        }

        FuncType ArrayType(int i, bool written)
        {
            FuncType t = TypeAt(i, Type.Array);
            if (written && !t.Mutable[0])
                Fail.Invalid("immutable array");
            return t;
        }

        void Defaults(FuncType t)
        {
            Work(t.Params.Length);
            foreach (int p in t.Params)
                if (Type.IsReference(p) && (p & Type.NotNull) != 0)
                    Mismatch();
        }

        // A field or element of type t, read by an operation that is so many behind the one for whole ones: 0, 1 with sign, 2 without.
        void Read(int t, int kind)
        {
            if (Type.Packed(t) != kind > 0)
                Mismatch();
            Push(Unpacked(t));
        }

        void Objects(int op)
        {
            FuncType t;
            switch (op)
            {
                case Op.RefEq:
                    Pop(Type.Eq);
                    Pop(Type.Eq);
                    Push(Type.I32);
                    break;
                case Op.StructNew:
                    t = TypeAt(X, Type.Struct);
                    Work(t.Params.Length);
                    for (int i = t.Params.Length - 1; i >= 0; i--)
                        Pop(Unpacked(t.Params[i]));
                    Push(t.Reference | Type.NotNull);
                    break;
                case Op.StructNewDefault:
                    t = TypeAt(X, Type.Struct);
                    Defaults(t);
                    Push(t.Reference | Type.NotNull);
                    break;
                case Op.StructGet:
                case Op.StructGet + 1:
                case Op.StructGet + 2:
                case Op.StructSet:
                    t = TypeAt(X, Type.Struct);
                    if ((uint)Y >= (uint)t.Params.Length)
                        Fail.Invalid("unknown field");
                    if (op == Op.StructSet)
                    {
                        if (!t.Mutable[Y])
                            Fail.Invalid("immutable field");
                        Pop(Unpacked(t.Params[Y]));
                        Pop(t.Reference);
                    }
                    else
                    {
                        Pop(t.Reference);
                        Read(t.Params[Y], op - Op.StructGet);
                    }
                    break;
                case Op.ArrayNew:
                    t = ArrayType(X, false);
                    Pop(Type.I32);
                    Pop(Unpacked(t.Params[0]));
                    Push(t.Reference | Type.NotNull);
                    break;
                case Op.ArrayNewDefault:
                    t = ArrayType(X, false);
                    Defaults(t);
                    Pop(Type.I32);
                    Push(t.Reference | Type.NotNull);
                    break;
                case Op.ArrayNewFixed:
                    t = ArrayType(X, false);
                    Work(Y < 0 ? int.MaxValue : Y);
                    for (int i = Y; i != 0; i--)
                        Pop(Unpacked(t.Params[0]));
                    Push(t.Reference | Type.NotNull);
                    break;
                case Op.ArrayNewData:
                case Op.ArrayInitData:
                case Op.ArrayNewElem:
                case Op.ArrayInitElem:
                    {
                        bool makes = op == Op.ArrayNewData || op == Op.ArrayNewElem;
                        t = ArrayType(X, !makes);
                        if (op == Op.ArrayNewElem || op == Op.ArrayInitElem)
                        {
                            if (!Fits(Elements(Y), t.Params[0]))
                                Mismatch();
                        }
                        else
                        {
                            if (Type.IsReference(t.Params[0]))
                                Fail.Invalid("array type is not numeric or vector");
                            DataSegment(Y);
                        }
                        Pop(Type.I32);
                        Pop(Type.I32);
                        if (makes)
                            Push(t.Reference | Type.NotNull);
                        else
                        {
                            Pop(Type.I32);
                            Pop(t.Reference);
                        }
                    }
                    break;
                case Op.ArrayGet:
                case Op.ArrayGet + 1:
                case Op.ArrayGet + 2:
                    t = ArrayType(X, false);
                    Pop(Type.I32);
                    Pop(t.Reference);
                    Read(t.Params[0], op - Op.ArrayGet);
                    break;
                case Op.ArraySet:
                    t = ArrayType(X, true);
                    Pop(Unpacked(t.Params[0]));
                    Pop(Type.I32);
                    Pop(t.Reference);
                    break;
                case Op.ArrayLen:
                    Pop(Type.Array);
                    Push(Type.I32);
                    break;
                case Op.ArrayFill:
                    t = ArrayType(X, true);
                    Pop(Type.I32);
                    Pop(Unpacked(t.Params[0]));
                    Pop(Type.I32);
                    Pop(t.Reference);
                    break;
                case Op.ArrayCopy:
                    {
                        t = ArrayType(X, true);
                        FuncType from = ArrayType(Y, false);
                        if (!Fits(from.Params[0], t.Params[0]))
                            Fail.Invalid("array types do not match");
                        Pop(Type.I32);
                        Pop(Type.I32);
                        Pop(from.Reference);
                        Pop(Type.I32);
                        Pop(t.Reference);
                    }
                    break;
                case Op.RefTest:
                case Op.RefTest + 1:
                case Op.RefCast:
                case Op.RefCast + 1:
#if WASM_SWITCHING
                    if (Type.Family(Y) == Type.Cont)
                        Fail.Invalid("no cast to a continuation");
#endif
                    Pop(Type.Family(Y));
                    Push(op < Op.RefCast ? Type.I32 : Y);
                    break;
                case Op.BrOnCast:
                case Op.BrOnCastFail:
                    {
                        // What is left when the operand is not what the jump asks for.
                        int from = (int)W,
                            other = (Y & Type.NotNull) == 0 ? from | Type.NotNull : from;
#if WASM_SWITCHING
                        if (Type.Family(Y) == Type.Cont)
                            Fail.Invalid("no cast to a continuation");
#endif
                        if (!Fits(Y, from))
                            Mismatch();
                        Pop(from);
                        Push(op == Op.BrOnCast ? Y : other);
                        int[] takes = LabelAt(X);
                        Pop(takes);
                        Push(takes);
                        if (takes.Length == 0)
                            Mismatch();
                        Pop();
                        Push(op == Op.BrOnCast ? other : Y);
                    }
                    break;
                case Op.ConvertExtern:
                case Op.ConvertAny:
                    {
                        int from = PopReference();
                        if (!Fits(from, op == Op.ConvertExtern ? Type.Extern : Type.Any))
                            Mismatch();
                        Push((op == Op.ConvertExtern ? Type.Any : Type.Extern) | from & Type.NotNull);
                    }
                    break;
                case Op.RefI31:
                    Pop(Type.I32);
                    Push(Type.I31 | Type.NotNull);
                    break;
#if WASM_PROPOSALS
                case Op.FuncNew:
                    NewFunction();
                    break;
#endif
                default:
                    Pop(Type.I31);
                    Push(Type.I32);
                    break;
            }
        }
    }
#endif

    partial class Compiler
    {
        // Which of the operations for a size reads a field or element: with sign, without, for 8 and 16 bits, then 32 bits, 64, a vector. kind: how it is read, see Validator.Read.
        int Sized(int first, int type, int kind)
        {
            int size = Type.Size(type);
#if !WASM_NO_SIMD
            wide |= size == 4;
#endif
            return first + (size < 2 ? size * 2 + (kind >> 1) : size + 2);
        }

        void Objects(int op)
        {
            FuncType t = op < Op.RefTest && op != Op.ArrayLen ? home.Types[X] : null;
#if !WASM_NO_SIMD
            wide |= t != null && t.Wide;
#endif
            switch (op)
            {
                case Op.StructNew:
                    Take(t.Params.Length);
                    Give(op, L + n, t.Id);
                    break;
                case Op.StructNewDefault:
                    Give(op, 0, t.Id);
                    break;
                case Op.StructGet:
                case Op.StructGet + 1:
                case Op.StructGet + 2:
                    Give(Sized(Op.FieldGet, t.Params[Y], op - Op.StructGet), Pop(), t.Places[Y]);
                    break;
                case Op.StructSet:
                    {
                        int value = Pop();
                        Emit(Op.FieldSet + Math.Max(Type.Size(t.Params[Y]) - 2, 0), t.Places[Y], Pop(), value);
                    }
                    break;
                case Op.ArrayNew:
                    Take(2);
                    Give(op, L + n, t.Id);
                    break;
                case Op.ArrayNewDefault:
                    Give(op, Pop(), t.Id);
                    break;
                // The last number stands in the next instruction.
                case Op.ArrayNewFixed:
                    if (Y < 0)
                        Fail.Invalid("type mismatch");
                    Take(Y);
                    Give(op, L + n, t.Id);
                    Emit(Op.Nop, 0, Y, 0);
                    last = cn - 2;
                    break;
                case Op.ArrayNewData:
                case Op.ArrayNewElem:
                    Take(2);
                    Give(op, L + n, t.Id);
                    Emit(Op.Nop, 0, Y, 0);
                    last = cn - 2;
                    break;
                case Op.ArrayGet:
                case Op.ArrayGet + 1:
                case Op.ArrayGet + 2:
                    {
                        int i = Pop();
                        Give(Sized(Op.ElementGet, t.Params[0], op - Op.ArrayGet), Pop(), i);
                    }
                    break;
                case Op.ArraySet:
                    {
                        int value = Pop(),
                            i = Pop();
                        Emit(Op.ElementSet + t.Log, Pop(), i, value);
                    }
                    break;
                case Op.ArrayLen:
                    Give(op, Pop(), 0);
                    break;
                case Op.ArrayFill:
                    Take(4);
                    Emit(op, t.Id, L + n, 0);
                    break;
                case Op.ArrayCopy:
                    Take(5);
                    Emit(op, t.Id, L + n, 0);
                    break;
                case Op.ArrayInitData:
                case Op.ArrayInitElem:
                    Take(4);
                    Emit(op, t.Id, L + n, Y);
                    break;
                case Op.RefTest:
                case Op.RefTest + 1:
                    Give(Op.RefTest, Pop(), Y);
                    break;
                case Op.RefCast:
                case Op.RefCast + 1:
                    {
                        // Compilers like to cast again what a jump just found to be of the type. That counts only when no other jump comes here: one that does has tested nothing.
                        int r = Top();
                        if (
                            cn == 0
                            || target == cn
                            || code[cn - 1].Op != Op.BrOnCastFail
                            || code[cn - 1].A != r
                            || code[cn - 1].B != Y
                        )
                            Emit(Op.RefCast, 0, r, Y);
                    }
                    break;
                case Op.BrOnCast:
                case Op.BrOnCastFail:
                    {
                        Label l = labels[ln - 1 - X];
                        Ready(l);
                        jump = op;
                        jumpA = Top();
                        jumpB = Y;
                        Leave(l);
                    }
                    break;
                // A reference is the same number on both sides.
                case Op.ConvertAny:
                case Op.ConvertExtern:
                    break;
#if WASM_PROPOSALS
                case Op.FuncNew:
                    Take(2);
#if !WASM_NO_MEMORIES
                    Narrow(op);
#endif
                    Give(op, L + n, NewAt);
                    break;
#endif
                default:
                    Give(op, Pop(), 0);
                    break;
            }
        }
    }
}
#endif
