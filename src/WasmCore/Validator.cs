#if !WASM_NO_VALIDATOR
using System;
using System.Runtime.CompilerServices;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace WasmCore
{
    // Checks a module as the standard asks, with the algorithm of its appendix: a stack of types, and a stack of blocks.
    sealed partial class Validator : Reader
    {
        sealed class Control
        {
            public int Op,
                Height;

            // After a jump the operands can be of any type, until the block ends.
            public bool Dead;
#if !WASM_NO_FUNCTION_REFERENCES
            public int Writes;
#endif
            public ValType[] In,
                Out;
            public ValType[] Takes
            {
                get { return Op == WasmCore.Op.Loop ? In : Out; }
            }
        }

        const ValType Any = 0;

        readonly Module m;
        ValType[] types = new ValType[64];
        int n,
            cn;
        Control[] controls = new Control[16];

        // The variables of a function: its parameters, and then groups of the same type. until: the number of the first variable after a group.
        ValType[] parameters;
        int[] until = new int[16];
        ValType[] group = new ValType[16];
        int groups;

        // What the lists of types of blocks and calls cost. A small file can name long lists often.
        long work;

        public Validator(Module module, long work)
            : base(module.Bytes, 0, module.Bytes.Length)
        {
            m = module;
#if !WASM_NO_FUNCTION_REFERENCES
            Known = module.List;
            Numbers = module.Numbers;
#endif
            this.work = work + module.Bytes.Length * 16L;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Mismatch()
        {
            Fail.Invalid("type mismatch");
        }

        public void Check()
        {
            Item[] functions = m.Items[0],
                tables = m.Items[1],
                memories = m.Items[2],
                globals = m.Items[3];
            foreach (Item one in tables)
                if (one.Min > one.Max && one.Max != long.MaxValue)
                    Fail.Invalid("size minimum must not be greater than maximum");
            foreach (Item one in memories)
            {
#if !WASM_NO_MEMORIES
                if (one.PageLog != 16 && one.PageLog != 0)
                    Fail.Invalid("invalid custom page size");
                long most = one.Wide
                    ? one.PageLog == 0
                        ? long.MaxValue
                        : 1L << 48
                    : 1L << 32 - one.PageLog;
#else
                const long most = 65536;
#endif
                if (one.Min > most || one.Max > most && one.Max != long.MaxValue)
                    Fail.Invalid("memory size must be at most 65536 pages (4GiB)");
                if (one.Min > one.Max)
                    Fail.Invalid("size minimum must not be greater than maximum");
            }
#if !WASM_SWITCHING
            foreach (Item one in m.Items[4])
                if (one.Function.Results.Length > 0)
                    Fail.Invalid("non-empty tag result type");
#endif
#if !WASM_NO_FUNCTION_REFERENCES
#if !WASM_NO_GC
            m.List.Check();
#endif
            Tables();
#endif
            for (int i = m.Imported[3]; i < globals.Length; i++)
            {
                P = globals[i].At;
                Constant(globals[i].Type, i);
            }
            foreach (Segment one in m.Elements)
            {
                if (one.Active)
                {
#if !WASM_NO_FUNCTION_REFERENCES
                    if (!Fits(one.Type, At(tables, one.Target, "unknown table").Type))
                        Mismatch();
#else
                    if (At(tables, one.Target, "unknown table").Type != one.Type)
                        Mismatch();
#endif
                    P = one.Offset;
                    Constant(Place(tables[one.Target]), globals.Length);
                }
                P = one.Start;
                if (one.Constants)
                    for (int i = 0; i < one.Length; i++)
                        Constant(one.Type, globals.Length);
            }
            foreach (Segment one in m.Data)
            {
                if (!one.Active)
                    continue;
                Item to = At(memories, one.Target, "unknown memory");
                P = one.Offset;
                Constant(Place(to), globals.Length);
            }
            if (m.Start >= 0 && At(functions, m.Start, "unknown function").Function.Key != ":")
                Fail.Invalid("start function");
            for (int i = m.Imported[0], k = 0; i < functions.Length; i++, k += 2)
                Body(functions[i].Function, m.Bodies[k], m.Bodies[k + 1]);
        }

        static Item At(Item[] items, int i, string message)
        {
            if ((uint)i >= (uint)items.Length)
                Fail.Invalid(message);
            return items[i];
        }

        // ---- the stacks

        void Push(ValType t)
        {
            if (n == types.Length)
            {
                // No store has so many registers.
                if (n >= 1 << 20)
                    Fail.Limit("too many operands");
                Array.Resize(ref types, n * 2);
            }
            types[n++] = t;
        }

        void Push(ValType[] ts)
        {
            Work(ts.Length);
            foreach (ValType t in ts)
                Push(t);
        }

        ValType Pop()
        {
            Control c = controls[cn - 1];
            if (n > c.Height)
                return types[--n];
            if (!c.Dead)
                Mismatch();
            return Any;
        }

#if !WASM_NO_FUNCTION_REFERENCES
        void Pop(int want)
        {
            if (!Fits(Pop(), want))
                Mismatch();
        }
#else
        void Pop(byte want)
        {
            byte t = Pop();
            if (t != want && t != Any && want != Any)
                Mismatch();
        }
#endif

        void Pop(ValType[] ts)
        {
            Work(ts.Length);
            for (int i = ts.Length - 1; i >= 0; i--)
                Pop(ts[i]);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Work(int steps)
        {
            if ((work -= steps) < 0)
                Fail.Limit("too much work to check");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Open(int op, ValType[] takes, ValType[] gives)
        {
            if (cn == controls.Length)
                Array.Resize(ref controls, cn * 2);
            Control c = controls[cn] ?? (controls[cn] = new Control());
            cn++;
            c.Op = op;
            c.In = takes;
            c.Out = gives;
            c.Height = n;
            c.Dead = false;
#if !WASM_NO_FUNCTION_REFERENCES
            c.Writes = writes;
#endif
            Push(takes);
        }

        // Takes the results of the innermost block, and nothing may be left.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Finish()
        {
            Control c = controls[cn - 1];
            Pop(c.Out);
            if (n != c.Height)
                Mismatch();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Dead()
        {
            Control c = controls[cn - 1];
            n = c.Height;
            c.Dead = true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        ValType[] LabelAt(int i)
        {
            if ((uint)i >= (uint)cn)
                Fail.Invalid("unknown label");
            return controls[cn - 1 - i].Takes;
        }

#if !WASM_NO_FUNCTION_REFERENCES
        bool Same(int[] x, int[] y)
#else
        static bool Same(byte[] x, byte[] y)
#endif
        {
            if (x.Length != y.Length)
                return false;
#if !WASM_NO_FUNCTION_REFERENCES
            for (int i = 0; i < x.Length; i++)
                if (!Fits(x[i], y[i]))
                    return false;
#else
            for (int i = 0; i < x.Length; i++)
                if (x[i] != y[i])
                    return false;
#endif
            return true;
        }

        // ---- constants. Only globals before the given one may be read.

        void Constant(ValType want, int before)
        {
            n = cn = 0;
            Open(Op.Nop, new ValType[0], new[] { want });
            for (; ; )
            {
                int op = Next(m);
                switch (op)
                {
                    case Op.End:
                        Finish();
                        return;
                    case Op.I32Const:
                    case Op.I64Const:
                    case Op.F32Const:
                    case Op.F64Const:
                        Push((ValType)(Type.I32 - (op - Op.I32Const)));
                        break;
                    case Op.RefNull:
                        Push((ValType)Y);
                        break;
#if !WASM_NO_FUNCTION_REFERENCES
                    case Op.RefFunc:
                        Push(m.Items[0][X].Function.Reference | Type.NotNull);
                        break;
#else
                    case Op.RefFunc:
                        Push(Type.Func);
                        break;
#endif
                    case Op.GlobalGet:
                        {
                            if ((uint)X >= (uint)before)
                                Fail.Invalid("unknown global");
                            Item one = m.Items[3][X];
                            if (one.Mutable)
                                Fail.Invalid("constant expression required");
                            Push(one.Type);
                        }
                        break;
#if !WASM_NO_SIMD
                    case Op.FirstSimd + 12:
                        Push(Type.V128);
                        break;
#endif
#if !WASM_NO_GC
                    case Op.StructNew:
                    case Op.StructNewDefault:
                    case Op.ArrayNew:
                    case Op.ArrayNewDefault:
                    case Op.ArrayNewFixed:
                    case Op.ConvertAny:
                    case Op.ConvertExtern:
                    case Op.RefI31:
                        Objects(op);
                        break;
#endif
                    // The reader refused what else is no constant.
                    default:
                        Plain(Op.Signature(op));
                        break;
                }
            }
        }

        void Plain(int signature)
        {
            ValType takes = (ValType)(Type.I32 - (signature & 3));
            Pop(takes);
            if ((signature & 16) != 0)
                Pop(takes);
            Push((ValType)(Type.I32 - (signature >> 2 & 3)));
        }

        // ---- functions

        ValType Variable(int i)
        {
            if ((uint)i < (uint)parameters.Length)
                return parameters[i];
            int low = 0,
                high = groups;
            while (low < high)
            {
                int middle = low + high >> 1;
                if ((uint)i < (uint)until[middle])
                    high = middle;
                else
                    low = middle + 1;
            }
            if (low == groups)
                Fail.Invalid("unknown local");
            return group[low];
        }

        // The type of an address in it.
#if !WASM_NO_MEMORIES
        static ValType Place(Item one)
        {
            return one.Wide ? Type.I64 : Type.I32;
        }

        ValType Address()
        {
            return Memory(M);
        }
#else
        static ValType Place(Item one)
        {
            return Type.I32;
        }

        ValType Address()
        {
            return Memory(0);
        }
#endif

        ValType Memory(int i)
        {
            return Place(At(m.Items[2], i, "unknown memory"));
        }

        // Of the shorter of two ranges.
        static ValType Lower(ValType x, ValType y)
        {
            return x == y ? x : (ValType)Type.I32;
        }

        ValType Table(int i)
        {
            return At(m.Items[1], i, "unknown table").Type;
        }

        ValType Elements(int i)
        {
            if ((uint)i >= (uint)m.Elements.Length)
                Fail.Invalid("unknown elem segment");
            return m.Elements[i].Type;
        }

        void DataSegment(int i)
        {
            if (m.DataCount < 0)
                Fail.Malformed("data count section required");
            if ((uint)i >= (uint)m.DataCount)
                Fail.Invalid("unknown data segment");
        }

        FuncType Indirect()
        {
#if !WASM_NO_FUNCTION_REFERENCES
            if (!Fits(Table(Y), Type.Func))
                Mismatch();
#else
            if (Table(Y) != Type.Func)
                Mismatch();
#endif
            if ((uint)X >= (uint)m.Types.Length)
                Fail.Invalid("unknown type");
            Pop(Place(m.Items[1][Y]));
#if !WASM_NO_FUNCTION_REFERENCES
            return FunctionType(X);
#else
            return m.Types[X];
#endif
        }

        void Body(FuncType type, int start, int end)
        {
            P = start;
            End = end;
            parameters = type.Params;
            long all = parameters.Length;
            groups = 0;
            for (int i = Count(); i > 0; i--)
            {
                if (groups == until.Length)
                {
                    Array.Resize(ref until, groups * 2);
                    Array.Resize(ref group, groups * 2);
                }
                all += (uint)U();
                if (all > uint.MaxValue)
                    Fail.Malformed("too many locals");
                until[groups] = (int)all;
                group[groups++] = ValueType();
            }
            if (all > 50000)
                Fail.Limit("more than 50,000 variables");
            n = cn = 0;
            Open(Op.Nop, new ValType[0], type.Results);
            while (cn > 0)
                One(Next(m));
            if (P != End)
                Fail.Malformed("unexpected content after the end of a function");
        }

        void One(int op)
        {
            switch (op)
            {
                case Op.Nop:
                    break;
                case Op.Unreachable:
                    Dead();
                    break;
#if WASM_SWITCHING
                case Op.ContNew:
                case Op.ContBind:
                case Op.Suspend:
                case Op.Resume:
                case Op.ResumeThrow:
                case Op.ResumeThrowRef:
                case Op.Switch:
                    Switching(op);
                    break;
#endif
                case Op.Block:
                case Op.Loop:
                    Pop(Block.Params);
                    Open(op, Block.Params, Block.Results);
                    break;
                case Op.If:
                    Pop(Type.I32);
                    Pop(Block.Params);
                    Open(op, Block.Params, Block.Results);
                    break;
                case Op.Else:
                    {
                        if (controls[cn - 1].Op != Op.If)
                            Fail.Malformed("else without if");
                        Finish();
                        Control c = controls[--cn];
#if !WASM_NO_FUNCTION_REFERENCES
                        Forget(c);
#endif
                        Open(op, c.In, c.Out);
                    }
                    break;
                case Op.End:
                    {
                        Finish();
                        Control c = controls[--cn];
#if !WASM_NO_FUNCTION_REFERENCES
                        Forget(c);
#endif
                        if (c.Op == Op.If && !Same(c.In, c.Out))
                            Mismatch();
                        if (cn > 0)
                            Push(c.Out);
                    }
                    break;
                case Op.Br:
                    Pop(LabelAt(X));
                    Dead();
                    break;
                case Op.BrIf:
                    {
                        ValType[] takes = LabelAt(X);
                        Pop(Type.I32);
                        Pop(takes);
                        Push(takes);
                    }
                    break;
                case Op.BrTable:
                    {
                        int count = Y,
                            after = P;
                        Pop(Type.I32);
                        P = X;
                        for (int i = 0; i < count; i++)
                            U();
                        int arity = LabelAt(U()).Length;
                        P = X;
                        for (int i = 0; i <= count; i++)
                        {
                            ValType[] takes = LabelAt(U());
                            if (takes.Length != arity)
                                Mismatch();
                            Work(arity);
                            Control c = controls[cn - 1];
                            for (int k = 0; k < arity; k++)
                            {
                                int at = n - arity + k;
                                if (at < c.Height)
                                {
                                    if (!c.Dead)
                                        Mismatch();
                                }
#if !WASM_NO_FUNCTION_REFERENCES
                                else if (!Fits(types[at], takes[k]))
                                    Mismatch();
#else
                                else if (types[at] != takes[k] && types[at] != Any)
                                    Mismatch();
#endif
                            }
                        }
                        P = after;
                        Dead();
                    }
                    break;
                case Op.Return:
                    Pop(controls[0].Out);
                    Dead();
                    break;
                case Op.Call:
                    {
                        FuncType f = At(m.Items[0], X, "unknown function").Function;
                        Pop(f.Params);
                        Push(f.Results);
                    }
                    break;
                case Op.CallIndirect:
                    {
                        FuncType f = Indirect();
                        Pop(f.Params);
                        Push(f.Results);
                    }
                    break;
#if !WASM_NO_TAIL_CALLS
                case Op.ReturnCall:
                case Op.ReturnCallIndirect:
                    {
                        FuncType f = op == Op.ReturnCall ? At(m.Items[0], X, "unknown function").Function : Indirect();
                        Work(f.Results.Length);
                        if (!Same(f.Results, controls[0].Out))
                            Mismatch();
                        Pop(f.Params);
                        Dead();
                    }
                    break;
#endif
#if !WASM_NO_EXCEPTIONS
                case Op.Throw:
#if WASM_SWITCHING
                    if (At(m.Items[4], X, "unknown tag").Function.Results.Length > 0)
                        Mismatch();
#endif
                    Pop(At(m.Items[4], X, "unknown tag").Function.Params);
                    Dead();
                    break;
                case Op.ThrowRef:
                    Pop(Type.Exn);
                    Dead();
                    break;
                case Op.TryTable:
                    {
                        int count = Y,
                            after = P;
                        P = X;
                        Pop(Block.Params);
                        for (int i = 0; i < count; i++)
                        {
                            int kind = Byte();
                            ValType[] gives = kind < 2
                                    ? At(m.Items[4], U(), "unknown tag").Function.Params
                                    : new ValType[0],
                                takes = LabelAt(U());
                            int extra = kind & 1;
#if !WASM_NO_FUNCTION_REFERENCES
                            if (
                                takes.Length != gives.Length + extra
                                || extra == 1 && !Fits(Caught, takes[gives.Length])
                            )
                                Mismatch();
#else
                            if (takes.Length != gives.Length + extra || extra == 1 && takes[gives.Length] != Type.Exn)
                                Mismatch();
#endif
                            Work(gives.Length);
#if !WASM_NO_FUNCTION_REFERENCES
                            for (int k = 0; k < gives.Length; k++)
                                if (!Fits(gives[k], takes[k]))
                                    Mismatch();
#else
                            for (int k = 0; k < gives.Length; k++)
                                if (gives[k] != takes[k])
                                    Mismatch();
#endif
                        }
                        P = after;
                        Open(op, Block.Params, Block.Results);
                    }
                    break;
#endif
                case Op.Drop:
                    Pop();
                    break;
                case Op.Select:
                    {
                        Pop(Type.I32);
                        ValType x = Pop(),
                            y = Pop();
                        if (
                            x != Any && Type.IsReference(x)
                            || y != Any && Type.IsReference(y)
                            || x != y && x != Any && y != Any
                        )
                            Mismatch();
                        Push(x == Any ? y : x);
                    }
                    break;
                case Op.SelectTyped:
                    {
                        ValType t = (ValType)Y;
                        Pop(Type.I32);
                        Pop(t);
                        Pop(t);
                        Push(t);
                    }
                    break;
#if !WASM_NO_FUNCTION_REFERENCES
                case Op.LocalGet:
                    Push(Read(X));
                    break;
                case Op.LocalSet:
                    Pop(Write(X));
                    break;
                case Op.LocalTee:
                    {
                        int t = Write(X);
                        Pop(t);
                        Push(t);
                    }
                    break;
                case Op.CallRef:
                case Op.ReturnCallRef:
                case Op.RefAsNonNull:
                case Op.BrOnNull:
                case Op.BrOnNonNull:
                    References(op);
                    break;
#else
                case Op.LocalGet:
                    Push(Variable(X));
                    break;
                case Op.LocalSet:
                    Pop(Variable(X));
                    break;
                case Op.LocalTee:
                    {
                        ValType t = Variable(X);
                        Pop(t);
                        Push(t);
                    }
                    break;
#endif
                case Op.GlobalGet:
                    Push(At(m.Items[3], X, "unknown global").Type);
                    break;
                case Op.GlobalSet:
                    {
                        Item one = At(m.Items[3], X, "unknown global");
                        if (!one.Mutable)
                            Fail.Invalid("immutable global");
                        Pop(one.Type);
                    }
                    break;
                case Op.TableGet:
                    {
                        ValType t = Table(X);
                        Pop(Place(m.Items[1][X]));
                        Push(t);
                    }
                    break;
                case Op.TableSet:
                    {
                        ValType t = Table(X);
                        Pop(t);
                        Pop(Place(m.Items[1][X]));
                    }
                    break;
                case Op.TableSize:
                    Table(X);
                    Push(Place(m.Items[1][X]));
                    break;
                case Op.TableGrow:
                    {
                        ValType t = Table(X),
                            at = Place(m.Items[1][X]);
                        Pop(at);
                        Pop(t);
                        Push(at);
                    }
                    break;
                case Op.TableFill:
                    {
                        ValType t = Table(X),
                            at = Place(m.Items[1][X]);
                        Pop(at);
                        Pop(t);
                        Pop(at);
                    }
                    break;
#if !WASM_NO_FUNCTION_REFERENCES
                case Op.TableInit:
                    {
                        int t = Table(Y);
                        if (!Fits(Elements(X), t))
                            Mismatch();
                        Three(Place(m.Items[1][Y]), Type.I32, Type.I32);
                    }
                    break;
                case Op.TableCopy:
                    if (!Fits(Table(Y), Table(X)))
                        Mismatch();
                    Copies(Place(m.Items[1][X]), Place(m.Items[1][Y]));
                    break;
#else
                case Op.TableInit:
                    if (Table(Y) != Elements(X))
                        Mismatch();
                    Three(Place(m.Items[1][Y]), Type.I32, Type.I32);
                    break;
                case Op.TableCopy:
                    if (Table(X) != Table(Y))
                        Mismatch();
                    Copies(Place(m.Items[1][X]), Place(m.Items[1][Y]));
                    break;
#endif
                case Op.ElemDrop:
                    Elements(X);
                    break;
                case Op.MemorySize:
                    Push(Memory(X));
                    break;
                case Op.MemoryGrow:
                    Pop(Memory(X));
                    Push(Memory(X));
                    break;
                case Op.MemoryInit:
                    {
                        ValType at = Memory(Y);
                        DataSegment(X);
                        Three(at, Type.I32, Type.I32);
                    }
                    break;
                case Op.DataDrop:
                    DataSegment(X);
                    break;
                case Op.MemoryCopy:
                    Copies(Memory(X), Memory(Y));
                    break;
                case Op.MemoryFill:
                    Three(Memory(X), Type.I32, Memory(X));
                    break;
#if WASM_PROPOSALS
                case Op.Add128:
                case Op.Sub128:
                    Pop(Type.I64);
                    Pop(Type.I64);
                    goto case Op.MulWideS;
                case Op.MulWideS:
                case Op.MulWideU:
                    Pop(Type.I64);
                    Pop(Type.I64);
                    Push(Type.I64);
                    Push(Type.I64);
                    break;
#endif
#if !WASM_NO_MEMORIES
                case Op.MemoryDiscard:
                    Pop(Memory(X));
                    Pop(Memory(X));
                    break;
#endif
                case Op.I32Const:
                case Op.I64Const:
                case Op.F32Const:
                case Op.F64Const:
                    Push((ValType)(Type.I32 - (op - Op.I32Const)));
                    break;
                case Op.RefNull:
                    Push((ValType)Y);
                    break;
                case Op.RefIsNull:
                    {
                        ValType t = Pop();
                        if (t != Any && !Type.IsReference(t))
                            Mismatch();
                        Push(Type.I32);
                    }
                    break;
                case Op.RefFunc:
                    if (!At(m.Items[0], X, "unknown function").Named)
                        Fail.Invalid("undeclared function reference");
#if !WASM_NO_FUNCTION_REFERENCES
                    Push(m.Items[0][X].Function.Reference | Type.NotNull);
#else
                    Push(Type.Func);
#endif
                    break;
                default:
#if WASM_ATOMICS
                    if (op >= Op.Atomic && op < Op.AtomicEnd)
                    {
                        Atomic(op);
                        break;
                    }
#endif
#if !WASM_NO_SIMD
                    if (op >= Op.FirstSimd)
                    {
                        Simd(op);
                        break;
                    }
#endif
#if !WASM_NO_GC
                    if (op == Op.RefEq || op >= Op.StructNew)
                    {
                        Objects(op);
                        break;
                    }
#endif
                    if (op >= Op.FirstLoad && op <= Op.LastStore)
                    {
                        int access = Op.Access(op);
                        ValType t = (ValType)(Type.I32 - (access & 3));
                        ValType at = Address();
                        if (Y > access >> 2)
                            Fail.Invalid("alignment must not be larger than natural");
                        if (op >= Op.FirstStore)
                            Pop(t);
                        Pop(at);
                        if (op < Op.FirstStore)
                            Push(t);
                    }
                    else
                        Plain(Op.Signature(op));
                    break;
            }
        }

        void Three(ValType x, ValType y, ValType z)
        {
            Pop(z);
            Pop(y);
            Pop(x);
        }

        void Copies(ValType to, ValType from)
        {
            Three(to, from, Lower(to, from));
        }
    }
}
#endif
