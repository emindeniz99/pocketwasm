using System;
using System.Runtime.CompilerServices;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace WasmCore
{
    // Makes register code of a function, at its first call. The operand stack becomes registers: operand i has register L + i, after the L parameters and variables.
    // An operand that is only a copy of a variable, or a constant, gets no instruction until something needs it in its place.
    // All work is in proportion to the length of the function: a hostile module must not make a call slow in a way that fuel does not see.
    sealed partial class Compiler : Reader
    {
        sealed class Label
        {
            // Op.Block, Op.Loop, Op.If, Op.TryTable; Op.Nop is the function itself.
            public int Kind;

            // How many operands stand below its own, how many it starts with, how many it leaves.
            public int Height,
                Params,
                Results;

            // Jumps to its end, and the one to its else: the last one, whose D is the one before. -1: none.
            public int Chain,
                Else;

            // A loop: its first instruction.
            public int Start;
            public int Takes
            {
                get { return Kind == Op.Loop ? Params : Results; }
            }
#if !WASM_NO_EXCEPTIONS
            public Region[] Regions;
#endif
        }

        const int Constant = -1;

        readonly Store store;
        Instance home;
        Module module;

        Ins[] code = new Ins[256];

        // How many instructions; the last one if it gives a value and nothing jumps behind it, or -1; the instructions that one round of the current loop runs at most.
        int cn,
            last;

        // The last place that a jump comes to.
        int target;

        // The operands: the register of each, or Constant. next: the operand below that is a copy of the same variable.
        int[] v = new int[64],
            next = new int[64];
        long[] constants = new long[64];

        // How many operands, the most there were, how many at the bottom are in their own registers for sure, how many belong to the blocks around this one.
        int n,
            max,
            clean,
            floor;

        // The number of parameters and variables, and for each the highest operand that is a copy of it, or -1.
        int L;
        int[] copies = new int[64];

        Label[] labels = new Label[16];
        int ln;

        public Compiler(Store store)
            : base(null, 0, 0)
        {
            this.store = store;
        }

#if !WASM_NO_EXCEPTIONS
        public bool IsLarge
        {
            get { return code.Length > 1 << 16 || labels.Length > 1 << 12 || regions.Length > 1 << 12; }
        }
#else
        public bool IsLarge
        {
            get { return code.Length > 1 << 16 || labels.Length > 1 << 12; }
        }
#endif

        public void Compile(Function f)
        {
            home = f.Home;
            module = home.Module;
            b = module.Bytes;
            P = f.Start;
            End = f.End;
#if !WASM_NO_FUNCTION_REFERENCES
            Known = store.List;
            Numbers = home.Numbers;
#endif
            store.Spend(End - P);
            long all = f.Type.Params.Length;
#if !WASM_NO_SIMD
            wide = f.Type.Wide;
#endif
            for (int i = U(); i > 0; i--)
            {
                all += (uint)U();
                ValType t = ValueType();
#if !WASM_NO_SIMD
                wide |= t == Type.V128;
#endif
                if (all > 50000)
                    break;
            }
            if (all > 50000)
                Fail.Limit("more than 50,000 variables");
            L = (int)all;
            store.Spend(L);
            if (copies.Length < L)
                copies = new int[L];
            for (int i = 0; i < L; i++)
                copies[i] = -1;
            cn = n = max = clean = floor = ln = 0;
            last = target = -1;
#if !WASM_NO_EXCEPTIONS
            regionCount = clauseCount = 0;
#endif
            Open(Op.Nop, new FuncType(new ValType[0], f.Type.Results));
            int dead = 0;
            bool skip = false;
            while (ln > 0)
            {
#if !WASM_NO_TRACES
                here = P;
#endif
                int op = Next(module);
                if (skip && !(dead == 0 && (op == Op.End || op == Op.Else)))
                {
                    if (op >= Op.Block && op <= Op.If || op == Op.TryTable)
                        dead++;
                    else if (op == Op.End)
                        dead--;
                    continue;
                }
                switch (op)
                {
                    case Op.Unreachable:
                        Emit(Op.Unreachable, 0, 0, 0);
                        skip = true;
                        break;
                    case Op.Nop:
                        break;
                    case Op.Block:
                        Flush(n);
                        Open(op, Block);
                        last = -1;
                        break;
                    case Op.Loop:
                        {
                            Flush(n);
                            Label l = Open(op, Block);
                            l.Start = cn;
                            Emit(Op.Loop, 0, 0, 0);
                        }
                        break;
                    case Op.If:
                        {
                            Condition(false);
                            Flush(n);
                            Label l = Open(op, Block);
                            l.Else = cn;
                            Emit(jump, -1, jumpA, jumpB);
                        }
                        break;
                    case Op.Else:
                        {
                            Label l = labels[ln - 1];
                            if (!skip)
                            {
                                Want(l.Results);
                                Flush(l.Results);
                                Jump(Op.Br, 0, 0, l);
                            }
                            Patch(ref l.Else);
                            skip = false;
                            Reset(l.Height, l.Params);
                        }
                        break;
                    case Op.End:
                        {
                            Label l = labels[--ln];
                            if (ln == 0)
                            {
                                if (!skip)
                                {
                                    Ready(l);
                                    Go(l);
                                }
                                break;
                            }
                            if (!skip)
                            {
                                Want(l.Results);
                                Flush(l.Results);
                            }
                            floor = labels[ln - 1].Height;
#if !WASM_NO_EXCEPTIONS
                            if (l.Kind == Op.TryTable)
                                Close(l);
#endif
                            Patch(ref l.Else);
                            Patch(ref l.Chain);
                            skip = false;
                            Reset(l.Height, l.Results);
                        }
                        break;
                    case Op.Br:
                        {
                            Label l = labels[ln - 1 - X];
                            Ready(l);
                            Go(l);
                            skip = true;
                        }
                        break;
                    case Op.BrIf:
                        BranchIf(labels[ln - 1 - X]);
                        break;
                    case Op.BrTable:
                        BranchTable();
                        skip = true;
                        break;
                    case Op.Return:
                        Ready(labels[0]);
                        Go(labels[0]);
                        skip = true;
                        break;
                    case Op.Call:
                        {
                            Function g = (Function)home.Items[0][X];
                            CallTo(op, g.Address, g.Type, 0);
                        }
                        break;
                    case Op.CallIndirect:
                        {
                            int i = Pop();
                            i = Index(Y, i);
                            FuncType t = home.Types[X];
                            CallTo(op, store.Target(t, home.Table(Y)), t, i);
                        }
                        break;
#if !WASM_NO_TAIL_CALLS
                    case Op.ReturnCall:
                        {
                            Function g = (Function)home.Items[0][X];
                            TailCall(op, g.Address, g.Type, 0);
                            skip = true;
                        }
                        break;
                    case Op.ReturnCallIndirect:
                        {
                            int i = Pop();
                            i = Index(Y, i);
                            FuncType t = home.Types[X];
                            TailCall(op, store.Target(t, home.Table(Y)), t, i);
                            skip = true;
                        }
                        break;
#endif
#if !WASM_NO_EXCEPTIONS
                    case Op.Throw:
                        Take(((Tag)home.Items[4][X]).Type.Params.Length);
                        Emit(op, X, L + n, 0);
                        skip = true;
                        break;
                    case Op.ThrowRef:
                        Emit(op, 0, Pop(), 0);
                        skip = true;
                        break;
                    case Op.TryTable:
                        Try();
                        break;
#endif
#if !WASM_NO_FUNCTION_REFERENCES
                    case Op.CallRef:
                        {
                            int r = Pop();
                            CallTo(op, 0, home.Types[X], r);
                        }
                        break;
#if !WASM_NO_TAIL_CALLS
                    case Op.ReturnCallRef:
                        {
                            int r = Pop();
                            TailCall(op, 0, home.Types[X], r);
                            skip = true;
                        }
                        break;
#endif
                    case Op.RefAsNonNull:
                        Emit(op, 0, Top(), 0);
                        break;
                    case Op.BrOnNull:
                        BranchOnNull(labels[ln - 1 - X]);
                        break;
                    case Op.BrOnNonNull:
                        BranchOnNonNull(labels[ln - 1 - X]);
                        break;
#endif
                    case Op.Drop:
                        Want(1);
                        Drop();
                        break;
                    case Op.Select:
                    case Op.SelectTyped:
                        {
                            int condition = Pop(),
                                no = Pop(),
                                yes = Pop();
#if !WASM_NO_SIMD
                            if (wide)
                            {
                                Give(Op.SelectWide | Op.TwoInstructions, yes, no);
                                Emit(Op.Nop, 0, condition, 0);
                                last = cn - 2;
                                break;
                            }
#endif
                            Give(Op.Select, yes, no);
                            Emit(Op.Nop, 0, condition, 0);
                            last = cn - 2;
                        }
                        break;
                    case Op.LocalGet:
                    case Op.LocalSet:
                    case Op.LocalTee:
                        if ((uint)X >= (uint)L)
                            Fail.Invalid("unknown local");
                        if (op == Op.LocalGet)
                            Variable(X);
                        else
                            Set(X, op == Op.LocalTee);
                        break;
                    case Op.GlobalGet:
#if !WASM_NO_SIMD
                        if (((Global)home.Items[3][X]).Type == Type.V128)
                        {
                            wide = true;
                            Give(Op.GlobalGetWide, home.Items[3][X].Address, 0);
                            break;
                        }
#endif
                        Give(op, home.Items[3][X].Address, 0);
                        break;
                    case Op.GlobalSet:
#if !WASM_NO_SIMD
                        if (((Global)home.Items[3][X]).Type == Type.V128)
                        {
                            Emit(Op.GlobalSetWide, home.Items[3][X].Address, Pop(), 0);
                            break;
                        }
#endif
                        Emit(op, home.Items[3][X].Address, Pop(), 0);
                        break;
                    case Op.TableGet:
                        Give(op, Index(X, Pop()), home.Items[1][X].Address);
                        break;
                    case Op.TableSet:
                        {
                            int value = Pop();
                            Emit(op, home.Items[1][X].Address, Index(X, Pop()), value);
                        }
                        break;
                    case Op.I32Const:
                    case Op.I64Const:
                    case Op.F32Const:
                    case Op.F64Const:
                        Fixed(W, true);
                        break;
                    case Op.RefNull:
                        Fixed(0, true);
                        break;
                    case Op.RefFunc:
                        Fixed(home.Items[0][X].Address, true);
                        break;
                    case Op.MemorySize:
                        Give(op, X, 0);
                        break;
                    case Op.MemoryGrow:
                        Give(op, Pop(), X);
                        break;
                    // Null is 0.
                    case Op.RefIsNull:
                        Give(Op.I32Eqz, Pop(), 0);
                        break;
                    case Op.DataDrop:
                    case Op.ElemDrop:
                        Emit(op, X, 0, 0);
                        break;
                    case Op.TableSize:
                        Give(op, home.Items[1][X].Address, 0);
                        break;
                    // The same bits: a register of 32 bits may have anything in its upper half.
                    case 0xA7:
                    case 0xBC:
                    case 0xBD:
                    case 0xBE:
                    case 0xBF:
                        break;
                    default:
                        if (op >= Op.FirstLoad && op <= Op.LastStore)
                        {
                            int value = op >= Op.FirstStore ? Pop() : 0,
                                at = Pop();
#if !WASM_NO_MEMORIES
                            at = Reach(at, 1 << (Op.Access(op) >> 2));
#endif
                            if (op >= Op.FirstStore)
                                Emit(op, X, at, value);
                            else
                                Give(op, at, X);
#if !WASM_NO_MEMORIES
                            Reached();
#endif
                        }
#if WASM_ATOMICS
                        else if (op >= Op.Atomic && op < Op.AtomicEnd)
                            Atomic(op);
#endif
#if !WASM_NO_SIMD
                        else if (op >= Op.FirstSimd)
                            Simd(op);
#endif
#if WASM_SWITCHING
                        else if (op >= Op.ContNew && op <= Op.Switch)
                            Switching(op);
#endif
#if !WASM_NO_GC
                        else if (op >= Op.StructNew)
                            Objects(op);
                        // References to the same thing are the same number.
                        else if (op == Op.RefEq)
                            Binary(Op.I32Eq);
#endif
#if WASM_PROPOSALS
                        else if (op >= Op.Add128 && op <= Op.MulWideU)
                        {
                            Take(op <= Op.Sub128 ? 4 : 2);
                            Emit(op, 0, L + n, 0);
                            Push(L + n, 0);
                            Push(L + n, 0);
                        }
#endif
                        else if (op >= Op.MemoryInit)
                        {
                            Take(op == Op.TableGrow || op == Op.MemoryDiscard ? 2 : 3);
#if !WASM_NO_MEMORIES
                            Narrow(op);
#endif
                            Emit(op, X, L + n, Y);
                            if (op == Op.TableGrow)
                                Push(L + n, 0);
                        }
                        else if ((Op.Signature(op) & 16) != 0)
                            Binary(op);
                        else
                            Give(op, Pop(), 0);
                        break;
                }
            }
#if !WASM_NO_TRACES
            if (places != null)
                return;
#endif
            long bytes = cn * 16L;
#if !WASM_NO_EXCEPTIONS
            bytes += regionCount * (long)Region.Bytes;
#endif
            store.Take(bytes, "code");
            var made = new Ins[cn];
            Array.Copy(code, made, cn);
            f.Locals = L;
            f.Frame = Math.Max(L + max, f.Type.Results.Length) + 1;
            f.Cost = 1 + (L >> 3);
            store.Longest = Math.Max(store.Longest, cn);
#if !WASM_NO_EXCEPTIONS
            f.Regions = new Region[regionCount];
            Array.Copy(regions, f.Regions, regionCount);
#endif
#if !WASM_NO_SIMD
            f.Wide = wide;
#endif
            f.Code = made;
        }

        // ---- instructions

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Emit(int op, int d, int x, int y)
        {
            if (cn == code.Length)
            {
                store.Room(cn * 32L);
                Array.Resize(ref code, cn * 2);
#if !WASM_NO_TRACES
                if (places != null)
                    Array.Resize(ref places, cn * 2);
#endif
            }
#if !WASM_NO_TRACES
            if (places != null)
                places[cn] = here;
#endif
            ref Ins i = ref code[cn++];
            i.Op = op;
            i.D = d;
            i.A = x;
            i.B = y;
            last = -1;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Copy(int to, int from)
        {
#if !WASM_NO_SIMD
            if (wide)
            {
                Emit(Op.CopyWide, to, from, 0);
                return;
            }
#endif
            Emit(Op.Copy, to, from, 0);
        }

        void Fixed(int to, long value)
        {
            Emit(Op.Const, to, (int)value, (int)(value >> 32));
        }

        // An instruction whose result is a new operand.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Give(int op, int x, int y)
        {
            int d = L + n;
            Push(d, 0);
            Emit(op, d, x, y);
            last = cn - 1;
        }

        // Gives the jumps of a chain the place after the last instruction.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Patch(ref int chain)
        {
            if (chain < 0)
                return;
            while (chain >= 0)
            {
                int before = code[chain].D;
                code[chain].D = cn;
                chain = before;
            }
            last = -1;
            target = cn;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Jump(int op, int x, int y, Label l)
        {
            if (l.Kind == Op.Loop)
            {
                Emit(op, l.Start, x, y);
                return;
            }
            Emit(op, l.Chain, x, y);
            l.Chain = cn - 1;
        }

        // With a constant on the right the common ones are one instruction instead of two.
        void Binary(int op)
        {
            Want(2);
            if (v[n - 1] == Constant)
            {
                int value = (int)constants[n - 1],
                    joined = 0;
                switch (op)
                {
                    case 0x6A:
                        joined = Op.AddConst;
                        break;
                    case 0x6B:
                        joined = Op.AddConst;
                        value = -value;
                        break;
                    case 0x74:
                        joined = Op.ShlConst;
                        break;
                    case 0x75:
                        joined = Op.ShrSConst;
                        break;
                    case 0x76:
                        joined = Op.ShrUConst;
                        break;
                    case 0x71:
                        joined = Op.AndConst;
                        break;
                }
                if (joined != 0)
                {
                    Drop();
                    Give(joined, Pop(), value);
                    return;
                }
            }
            int y = Pop();
            Give(op, Pop(), y);
        }

        // ---- operands

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Push(int register, long constant)
        {
            if (n == v.Length)
            {
                if (n > store.Stack.Length)
                    Fail.Limit("a function needs too many registers");
                Array.Resize(ref v, n * 2);
                Array.Resize(ref next, n * 2);
                Array.Resize(ref constants, n * 2);
            }
            v[n] = register;
            constants[n] = constant;
            if (++n > max)
                max = n;
        }

        void Variable(int x)
        {
            Push(x, 0);
            next[n - 1] = copies[x];
            copies[x] = n - 1;
        }

        void Fixed(long value, bool push)
        {
            Push(Constant, value);
        }

        // After operands went.
        void Lower()
        {
            if (clean > n)
                clean = n;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Drop()
        {
            int r = v[--n];
            if (r != Constant && r < L)
                copies[r] = next[n];
            Lower();
        }

        // The register of the topmost operand, which goes.
#if WASM_NO_MEMORIES
        int Index(int table, int a)
        {
            return a;
        }
#endif

        [MethodImpl(MethodImplOptions.NoInlining)]
        int Pop()
        {
            Want(1);
            int i = --n,
                r = v[i];
            Lower();
            if (r == Constant)
            {
                Fixed(L + i, constants[i]);
                return L + i;
            }
            if (r < L)
                copies[r] = next[i];
            return r;
        }

        // Without the validator a function can have too few operands. Then nothing below may be true any more, so it ends here.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Want(int k)
        {
            if (n - k < floor)
                Fail.Invalid("type mismatch");
        }

        // Brings the topmost k operands into their own registers.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Flush(int k)
        {
            int from = n - k;
            for (int i = n - 1; i >= from && i >= clean; i--)
            {
                int r = v[i];
                if (r == L + i)
                    continue;
                if (r == Constant)
                    Fixed(L + i, constants[i]);
                else
                {
                    copies[r] = next[i];
                    Copy(L + i, r);
                }
                v[i] = L + i;
            }
            if (from <= clean)
                clean = n;
        }

        // The same, and they go.
        void Take(int k)
        {
            Want(k);
            Flush(k);
            n -= k;
            Lower();
        }

        // After a label: so many operands, all in their own registers.
        void Reset(int height, int k)
        {
            store.Spend(k);
            // Behind a jump some may be left.
            while (n > height)
                Drop();
            n = clean = height;
            for (int i = 0; i < k; i++)
                Push(L + n, 0);
            clean = n;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Set(int x, bool keep)
        {
            Want(1);
            int i = --n,
                r = v[i];
            if (r != Constant && r < L)
                copies[r] = next[i];
            // Operands that are copies of the old value.
            for (int k = copies[x]; k >= 0; k = next[k])
            {
                Copy(L + k, x);
                v[k] = L + k;
            }
            copies[x] = -1;
            if (r == Constant)
                Fixed(x, constants[i]);
            else if (r >= L && last >= 0 && code[last].D == r)
            {
                code[last].D = x;
                last = -1;
            }
            else if (r != x)
                Copy(x, r);
            Lower();
            if (keep)
            {
                if (r == Constant)
                    n++;
                else
                    Variable(x);
            }
        }

        // ---- labels and jumps

        // The operands that it takes are on the stack.
        [MethodImpl(MethodImplOptions.NoInlining)]
        Label Open(int kind, FuncType type)
        {
            if (ln == labels.Length)
                Array.Resize(ref labels, ln * 2);
            Label l = labels[ln] ?? (labels[ln] = new Label());
            ln++;
            Want(type.Params.Length);
            l.Kind = kind;
            l.Params = type.Params.Length;
            l.Results = type.Results.Length;
            l.Height = n - l.Params;
            l.Chain = l.Else = -1;
            floor = l.Height;
            return l;
        }

        // The jump that Condition found: an operation and its registers.
        int jump,
            jumpA,
            jumpB;

        // Takes the topmost operand as the condition of a jump, which is made when it is not 0, or when it is. A comparison just before becomes part of the jump.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Condition(bool when)
        {
            Want(1);
            int i = n - 1,
                op = last >= 0 && v[i] == L + i && code[last].D == L + i ? code[last].Op : 0;
            jump = when ? Op.BrIf : Op.BrIfNot;
            jumpB = 0;
#if !WASM_NO_GC
            if (op == Op.RefTest)
            {
                jump = when ? Op.BrOnCast : Op.BrOnCastFail;
                jumpA = code[last].A;
                jumpB = code[last].B;
                cn = last;
                last = -1;
                n = i;
                Lower();
                return;
            }
#endif
            if (op < Op.I32Eqz || op > Op.I32GeU)
            {
                jumpA = Pop();
                return;
            }
            jumpA = code[last].A;
            jumpB = code[last].B;
            if (op == Op.I32Eqz)
                jump = when ? Op.BrIfNot : Op.BrIf;
            else
            {
                op -= Op.I32Eq;
                // The opposite of eq ne lt_s lt_u gt_s gt_u le_s le_u ge_s ge_u.
                if (!when)
                    op =
                        op < 2 ? op ^ 1
                        : op < 4 ? op + 6
                        : op < 6 ? op + 2
                        : op < 8 ? op - 2
                        : op - 6;
                jump = Op.BrIfCompare + op;
                // Its second operand is a constant that the instruction before put into a register for it, and no jump comes to the comparison with another one.
                if (
                    jumpB >= L
                    && last > 0
                    && target != last
                    && code[last - 1].Op == Op.Const
                    && code[last - 1].D == jumpB
                )
                {
                    jump += Op.BrIfCompareConst - Op.BrIfCompare;
                    jumpB = code[--last].A;
                }
            }
            cn = last;
            last = -1;
            n = i;
            Lower();
        }

        // Whether the operands that a label takes are where it wants them. More than one: after Flush.
        [MethodImpl(MethodImplOptions.NoInlining)]
        bool Still(Label l)
        {
            int k = l.Takes;
            return l.Kind != Op.Nop && (k == 0 || v[n - 1] == L + l.Height + k - 1);
        }

        // Before a jump to a label: the operands that it takes are there, and in a row when they are several.
        void Ready(Label l)
        {
            Want(l.Takes);
            if (l.Takes > 1)
                Flush(l.Takes);
        }

        // Brings the operands that a label takes to it, and jumps.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Go(Label l)
        {
            int k = l.Takes,
                to = l.Kind == Op.Nop ? 0 : L + l.Height,
                from = L + n - k,
                at = 0;
            if (k > 1)
            {
                if (from != to)
                {
                    int op = Op.CopyRange;
#if !WASM_NO_SIMD
                    if (wide)
                        op = Op.CopyRangeWide;
#endif
                    Emit(op, to, from, k);
                }
            }
            else if (k == 1)
            {
                int r = v[n - 1];
                if (r == Constant)
                    Fixed(to, constants[n - 1]);
#if !WASM_NO_SIMD
                else if (wide && l.Kind == Op.Nop)
                    Copy(0, r);
#endif
                else if (l.Kind == Op.Nop)
                    at = r;
                else if (r != to)
                    Copy(to, r);
            }
            if (l.Kind == Op.Nop)
                Emit(Op.Return, 0, at, 0);
            else
                Jump(Op.Br, 0, 0, l);
        }

        void BranchIf(Label l)
        {
            // The operands below the condition have to be in place before the jump, but the comparison stands last.
            if (l.Takes > 1)
            {
                int condition = Pop();
                Ready(l);
                jump = Op.BrIf;
                jumpA = condition;
                jumpB = 0;
            }
            else
            {
                Condition(true);
                Ready(l);
            }
            if (Still(l))
            {
                Jump(jump, jumpA, jumpB, l);
                return;
            }
            int over = cn;
            Emit(Opposite(jump), -1, jumpA, jumpB);
            Go(l);
            Patch(ref over);
        }

        static int Opposite(int jump)
        {
            if (jump == Op.BrIf)
                return Op.BrIfNot;
            if (jump == Op.BrIfNot)
                return Op.BrIf;
#if !WASM_NO_GC
            if (jump == Op.BrOnCast)
                return Op.BrOnCastFail;
            if (jump == Op.BrOnCastFail)
                return Op.BrOnCast;
#endif
            int first = jump < Op.BrIfCompareConst ? Op.BrIfCompare : Op.BrIfCompareConst,
                op = jump - first;
            return first
                + (
                    op < 2 ? op ^ 1
                    : op < 4 ? op + 6
                    : op < 6 ? op + 2
                    : op < 8 ? op - 2
                    : op - 6
                );
        }

        // The instruction, then a jump for each target. A target whose operand has to move jumps to a few instructions behind them.
        void BranchTable()
        {
            int register = Pop(),
                count = Y,
                after = P;
            P = X;
            int takes = labels[ln - 1 - U()].Takes;
            Want(takes);
            if (takes > 1)
                Flush(takes);
            Emit(Op.BrTable, 0, register, count);
            int first = cn;
            for (int pass = 0; pass < 2; pass++)
            {
                P = X;
                for (int i = 0; i <= count; i++)
                {
                    Label l = labels[ln - 1 - U()];
                    if (l.Takes != takes)
                        Fail.Invalid("type mismatch");
                    if (pass == 0)
                    {
                        if (Still(l))
                            Jump(Op.Br, 0, 0, l);
                        else
                            Emit(Op.Br, -1, 0, 0);
                    }
                    else if (!Still(l))
                    {
                        code[first + i].D = cn;
                        Go(l);
                    }
                }
            }
            P = after;
        }

#if !WASM_NO_TAIL_CALLS
        // The arguments go to the first registers of this function, which ends. Then it is a call from the same place.
        void TailCall(int op, int target, FuncType type, int register)
        {
            Take(type.Params.Length);
            Emit(op, target, L + n, register);
        }
#endif

        // The arguments become the first registers of the function, so they stay where they are.
        void CallTo(int op, int target, FuncType type, int register)
        {
#if !WASM_NO_SIMD
            wide |= type.Wide;
#endif
            Take(type.Params.Length);
            Emit(op, target, L + n, register);
            store.Spend(type.Results.Length);
            for (int i = type.Results.Length; i > 0; i--)
                Push(L + n, 0);
        }
    }
}
