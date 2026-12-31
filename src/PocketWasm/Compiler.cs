using System;
using System.Runtime.CompilerServices;
using System.Threading;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace PocketWasm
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

            // Jumps to its end, and the one to its else: the last one, see links. -1: none.
            public int Chain,
                Else;

            // A loop: its first cell.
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

        // Behind the variables: registers for constants that a loop uses, which the function gets when it starts. How many there is room for this time, and how many there are.
        internal const int MostKept = 8;
        readonly long[] kept = new long[MostKept];
        int room,
            keptCount,
            loops;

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

        // What the last function cost, and whether its code has something of the store that no list of its instance has.
        long steps;
        bool alone;

        void Spend(long k)
        {
            steps += k;
            store.Spend(k);
        }

        public void Compile(Function f)
        {
            far = distant = alone = false;
            room = 0;
            steps = 0;
            // Paid once: it begins again three times at most, for room, far and distant, and mostly at the first loop.
            Spend(f.End - f.Start);
            do Translate(f);
            while (again);
#if !WASM_NO_TRACES
            if (places != null)
                return;
#endif
            // The last cell is 0, Unreachable, whatever stands before it: from there nothing runs on behind the array. Cell.At relies on that.
            long bytes = (cn + 1) * 8L;
#if !WASM_NO_EXCEPTIONS
            bytes += regionCount * (long)Region.Bytes;
            // They have tags of the store.
            alone |= regionCount > 0;
#endif
            store.Room(bytes);
            var made = new FunctionCode
            {
                Code = new long[cn + 1],
                Locals = L,
                Frame = Ints.Max(L + max, f.Type.Results.Length) + 1,
                Steps = steps,
            };
            Array.Copy(code, made.Code, cn);
            if (keptCount > 0)
                Array.Copy(kept, made.Constants = new long[keptCount], keptCount);
#if !WASM_NO_EXCEPTIONS
            made.Regions = new Region[regionCount];
            Array.Copy(regions, made.Regions, regionCount);
#endif
#if !WASM_NO_SIMD
            made.Wide = wide;
#endif
            store.Charge(bytes);
            if (home.Kept != null && !alone)
                Volatile.Write(ref home.Kept.All[f.Number], made);
            f.Take(made);
        }

        void Translate(Function f)
        {
            again = false;
            home = f.Home;
            module = home.Module;
            b = module.Bytes;
            P = f.Start;
            End = f.End;
#if !WASM_NO_FUNCTION_REFERENCES
            Known = store.List;
            Numbers = home.Numbers;
#endif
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
                // Before the next group, which can be wrong when nobody asked the validator.
                if (all > 50000)
                    break;
            }
            if (all > 50000)
                Fail.Limit("more than 50,000 variables");
            int count = (int)all;
            keptCount = loops = 0;
            L = far ? Ints.Max(count + 4, Cell.FarEnd) : count + room;
            Spend(L);
            if (copies.Length < L)
                copies = new int[L];
            for (int i = 0; i < L; i++)
                copies[i] = -1;
            cn = n = max = clean = floor = ln = 0;
            last = target = -1;
            // Never near cn.
            constantAt = copyAt = sumAt = movedAt = -3;
#if !WASM_NO_GC
            leaped = -3;
#endif
#if !WASM_NO_EXCEPTIONS
            regionCount = clauseCount = 0;
#endif
            Open(Op.Nop, f.Type);
            int dead = 0;
            bool skip = false;
            while (ln > 0 && !again)
            {
#if !WASM_NO_TRACES
                here = P;
#endif
                int op = Next(module);
                if (skip && !(dead == 0 && (op == Op.End || op == Op.Else)))
                {
                    if (op >= Op.Block && op <= Op.If || With.Exceptions && op == Op.TryTable)
                        dead++;
                    else if (op == Op.End)
                        dead--;
                    continue;
                }
                switch (op)
                {
                    case Op.Unreachable:
                        Put(op, 0, 0, 0);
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
                            loops++;
                            Flush(n);
                            Label l = Open(op, Block);
                            l.Start = target = cn;
                            last = -1;
                        }
                        break;
                    case Op.If:
                        {
                            Condition(false);
                            Flush(n);
                            Label l = Open(op, Block);
                            l.Else = Leap(jump, jumpA, jumpB);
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
                            if (l.Kind == Op.Loop)
                                loops--;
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
                        Row(op, X);
                        skip = true;
                        break;
                    case Op.ThrowRef:
                        Put(op, 0, In(Pop(), 0), 0);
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
                        Emit(Op.NotNull, 0, Top(), 0);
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
                                More(0, 0, condition, 0);
                                break;
                            }
#endif
                            Give(Op.Select, yes, In(no, 1) | In(condition, 2) << 12);
                        }
                        break;
                    case Op.LocalGet:
                    case Op.LocalSet:
                    case Op.LocalTee:
                        if ((uint)X >= (uint)count)
                            Fail.Invalid("unknown local");
                        // Not in the attempt that finds out that there are so many: its lists end before.
                        if (far && X >= Cell.Far)
                            X += 4;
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
                        {
                            var g = (Global)home.Items[3][X];
                            // One that never changes is a constant. A reference stays where the collector finds it.
                            if (g.Mutable || Type.IsReference(g.Type))
                                Give(op, 0, g.Address);
                            else
                                Fixed(store.Globals[g.Address], true);
                        }
                        break;
                    case Op.GlobalSet:
#if !WASM_NO_SIMD
                        if (((Global)home.Items[3][X]).Type == Type.V128)
                        {
                            Emit(Op.GlobalSetWide, home.Items[3][X].Address, Pop(), 0);
                            break;
                        }

#endif
                        {
                            int address = home.Items[3][X].Address,
                                value = Sum(address < Cell.Window ? 32 : 0);
                            if (plus != 0)
                            {
                                Put(Op.GlobalSetAdd, address, value, plus);
                                if ((short)plus == plus)
                                    movedAt = cn - 1;
                            }
                            // The sum of this global and a constant, which was just made: its cell writes both.
                            else if (
                                IsMoved(Op.GlobalGetAdd)
                                && Cell.D(code[movedAt]) == value
                                && Cell.A(code[movedAt]) == address
                            )
                                code[movedAt] ^= Op.GlobalGetAdd ^ Op.GlobalMove;
                            else
                                Put(op, 0, In(value, 0), address);
                        }
                        break;
                    case Op.TableGet:
                        Give(op, Index(X, Pop()), home.Items[1][X].Address);
                        break;
                    case Op.TableSet:
                        {
                            int value = Pop();
                            int at = Index(X, Pop());
                            Put(op, In(value, 1), In(at, 0), home.Items[1][X].Address);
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
                        Give(op, 0, X);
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
                        // The smaller ones have cases above, or the reader refused them.
                        if (op <= Op.LastStore)
                        {
                            int value = op >= Op.FirstStore ? Pop() : 0,
                                at = Pop();
#if !WASM_NO_MEMORIES
                            at = Reach(at, 1 << (Op.Access(op) >> 2));
#endif
                            if (op >= Op.FirstStore)
                                Put(op, In(value, 1), In(at, 0), X);
                            else
                                Load(op, at);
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
                            Take(op == Op.TableGrow || With.Memories && op == Op.MemoryDiscard ? 2 : 3);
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
                            Give(op < Op.Saturate ? op : op - Op.Saturate + Op.Saturated, Pop(), 0);
                        break;
                }
            }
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
                    int d = L + n - 1;
                    if (
                        joined == Op.AddConst
                        && last >= 0
                        && gives == v[n - 1]
                        && (byte)code[last] == Op.GlobalGet
                        && code[last] >> 32 < Cell.Window
                    )
                    {
                        // The number of the global goes to A.
                        code[last] = (uint)(Op.GlobalGetAdd | d << 8) | code[last] >> 32 << 20 | (long)value << 32;
                        movedAt = last;
                        return;
                    }
                    Give(joined, Pop(), value);
                    return;
                }
            }
            if (op == 0x6A && last >= 0 && (byte)code[last] == Op.ShlConst && v[n - 2] != Constant)
            {
                // The shift just before becomes part of the addition: the place in an array.
                int of = gives == v[n - 1] ? n - 1 : n - 2;
                if (gives == v[of])
                {
                    long shift = code[last];
                    cn = last;
                    last = -1;
                    int second = Pop(),
                        first = Pop();
                    Give(Op.AddShifted, of == n ? second : first, Cell.A(shift) | (int)(shift >> 32) << 12);
                    return;
                }
            }
            compares = op <= Op.I32GeU;
            int y = Pop(),
                x = Pop();
            compares = false;
            // a > b is b < a, and a >= b is b <= a, also for what is not a number. So the main loop knows only one of the two.
            switch (op)
            {
                case 0x4A:
                case 0x4B:
                case 0x4E:
                case 0x4F:
                case 0x55:
                case 0x56:
                case 0x59:
                case 0x5A:
                    Give(op - 2, y, In(x, 1));
                    break;
                case 0x5E:
                case 0x60:
                case 0x64:
                case 0x66:
                    Give(op - 1, y, In(x, 1));
                    break;
                default:
                    Give(op, x, In(y, 1));
                    break;
            }
        }

        // A load from the address in a register, with the offset X. If the instruction before made the address, that becomes part of the load. Such a sum has 32 bits, and an offset behind it more: so only without an offset, but for a shift, which is no sum.
        void Load(int op, int at)
        {
            int joined = 0;
            if (last >= 0 && gives == at)
            {
                long sum = code[last];
                int by = (int)(sum >> 32);
                // A number of 32 bits is loaded as one without a type.
                bool word = op == 0x28 || op == 0x2A,
                    isLong = op == 0x29 || op == 0x2B;
                if ((byte)sum == Op.ShlConst && by == 2 && word)
                {
                    joined = Op.LoadWord;
                    by = X;
                }
                else if (X != 0)
                    joined = 0;
                else if ((byte)sum == Op.AddConst)
                    joined =
                        word ? Op.LoadSum
                        : isLong ? Op.LoadSumLong
                        : op == 0x2D || op == 0x31 ? Op.LoadSumByte
                        : 0;
                else if ((byte)sum == Op.AddShifted)
                    joined =
                        word ? Op.LoadShifted
                        : isLong ? Op.LoadShiftedLong
                        : op == 0x2F || op == 0x33 ? Op.LoadShiftedShort
                        : 0;
                if (joined != 0)
                {
                    cn = last;
                    last = -1;
                    Give(joined, Cell.A(sum), by);
                    return;
                }
            }
            Give(op, at, X);
        }

        // Pops an operand. If the instruction before added a constant of so many bits to a register for it, that goes and gives the register, and plus is the constant.
        int Sum(int bits)
        {
            Want(1);
            plus = 0;
            if (last < 0 || gives != v[n - 1] || (byte)code[last] != Op.AddConst || bits == 0)
                return Pop();
            int c = (int)(code[last] >> 32),
                from = Cell.A(code[last]);
            if (c << 32 - bits >> 32 - bits != c)
                return Pop();
            plus = c;
            cn = last;
            last = -1;
            Pop();
            return from;
        }

        int plus;

        // ---- operands

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Push(int register, long constant)
        {
            if (n == v.Length)
            {
                if (n > store.MostRegisters)
                    Fail.Limit("a function needs too many registers");
                Array.Resize(ref v, n * 2);
                Array.Resize(ref next, n * 2);
                Array.Resize(ref constants, n * 2);
            }
            v[n] = register;
            constants[n] = constant;
            if (++n > max)
            {
                max = n;
                if (!far && L + n > Cell.Far - 2)
                    far = again = true;
            }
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

        // The register of a constant in a loop, or -1.
        int Kept(long value)
        {
            // A comparison just before a jump holds a small one itself.
            if (
                far
                || loops == 0
                || compares && (short)value == value && !distant && P < End && (b[P] == Op.BrIf || b[P] == Op.If)
            )
                return -1;
            if (room == 0)
            {
                // Most functions need no room, so the compiler begins again at the first constant that does.
                room = MostKept;
                again = true;
                return -1;
            }
            for (int i = 0; i < keptCount; i++)
                if (kept[i] == value)
                    return L - room + i;
            if (keptCount == room)
                return -1;
            kept[keptCount] = value;
            return L - room + keptCount++;
        }

        // Whether Pop takes the operands of a comparison of 32 bits.
        bool compares;

        [MethodImpl(MethodImplOptions.NoInlining)]
        int Pop()
        {
            Want(1);
            int i = --n,
                r = v[i];
            Lower();
            if (r == Constant)
            {
                r = Kept(constants[i]);
                if (r >= 0)
                    return r;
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
            Spend(k);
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
            else if (last >= 0 && gives == r)
                Retarget(x);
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
            l.Kind = kind;
            // Those of the function itself are variables.
            l.Params = kind == Op.Nop ? 0 : type.Params.Length;
            Want(l.Params);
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
            int i = n - 1;
            bool isHere = last >= 0 && gives == v[i];
            long cell = isHere ? code[last] : 0;
            int op = (byte)cell;
            // Whether what the instruction before gives is 0: the jump asks that instruction, the other way round.
            while (op == Op.I32Eqz && row > 0 && Cell.A(cell) == gives && Cell.D(code[last - 1]) == gives)
            {
                cn = last--;
                row--;
                when = !when;
                cell = code[last];
                op = (byte)cell;
            }
            jump = when ? Op.BrIf : Op.BrIfNot;
            jumpB = 0;
#if !WASM_NO_GC
            if (op == Op.Rare && ((int)(cell >> 8) & Cell.Most) == Op.RefTest)
            {
                jump = when ? Op.BrOnCast : Op.BrOnCastFail;
                jumpA = (int)code[last + 1];
                jumpB = (int)(code[last + 1] >> 32);
            }
            else
#endif
            {
                jumpA = Cell.A(cell);
                jumpB = Cell.B(cell);
                int not = when ? 0 : 1;
                if (op == Op.AndConst && !distant && (short)(cell >> 32) == cell >> 32)
                {
                    jump = Op.BrIfAndConst + not;
                    jumpB = (int)(cell >> 32);
                }
                else if (op == 0x71)
                    jump = Op.BrIfAnd + not;
                else if (op == Op.I64Eqz)
                {
                    jump = Op.BrIfLong + 1 - not;
                    // The number that is compared with 0 is what two registers have in common, and nothing else reads it.
                    if (row > 0 && (byte)code[last - 1] == 0x83 && jumpA == gives && Cell.D(code[last - 1]) == gives)
                    {
                        cell = code[--last];
                        jump = Op.BrIfAndLong + 1 - not;
                        jumpA = Cell.A(cell);
                        jumpB = Cell.B(cell);
                    }
                }
                else if (op > Op.I64Eqz && op <= 0x58)
                {
                    jump = Op.BrIfCompareLong + op - (op < 0x55 ? 0x51 : 0x53);
                    if (!when)
                        Turn();
                }
                else if (op < Op.I32Eqz || op > Op.I32GeU)
                {
                    jumpA = Pop();
                    jumpB = 0;
                    return;
                }
                else if (op == Op.I32Eqz)
                    jump = when ? Op.BrIfNot : Op.BrIf;
                else
                {
                    // Binary leaves eq ne lt_s lt_u and le_s le_u.
                    jump = Op.BrIfCompare + op - (op < 0x4A ? Op.I32Eq : Op.I32Eq + 2);
                    // One operand is a constant that the instruction before put into a register for it, and not into a variable, and no jump comes to the comparison with another one.
                    if (constantAt == last - 1 && constantIn >= L && target != last)
                        WithConstant();
                    if (!when)
                        Turn();
                }
            }
            cn = last;
            last = -1;
            n = i;
            Lower();
        }

        // The jump compares with the constant, if that fits in 16 bits. Then the instruction that put it into a register is not needed.
        void WithConstant()
        {
            int value = (int)(code[constantAt] >> 32),
                op = jump - Op.BrIfCompare,
                other = jumpA;
            if (constantIn != jumpB)
            {
                // c < x is x >= c + 1, c <= x is x >= c. Only for the largest number without a sign is there no c + 1 that would be right; the one with a sign is too large for a jump.
                if (constantIn != jumpA)
                    return;
                other = jumpB;
                if (op == 2 || op == 3)
                {
                    if (++value == 0 && op == 3)
                        return;
                    op += 2;
                }
            }
            else if (op > 3)
            {
                // x <= c is x < c + 1.
                if (++value == 0 && op == 5)
                    return;
                op -= 2;
            }
            if (distant || (short)value != value)
                return;
            jump = Op.BrIfCompareConst + op;
            jumpA = other;
            jumpB = value;
            last--;
        }

        // Makes the opposite of the jump.
        void Turn()
        {
            if (jump == Op.BrIf || jump == Op.BrIfNot)
            {
                jump = Op.BrIf + Op.BrIfNot - jump;
                return;
            }
#if !WASM_NO_GC
            if (jump > 255)
            {
                jump = Op.BrOnCast + Op.BrOnCastFail - jump;
                return;
            }
#endif
            if (jump >= Op.BrIfAnd)
            {
                jump ^= 1;
                return;
            }
            int first = jump >= Op.BrIfCompareLong ? Op.BrIfCompareLong
                : jump < Op.BrIfCompareConst ? Op.BrIfCompare
                : Op.BrIfCompareConst,
                op = jump - first;
            jump = first + (op < 2 ? op ^ 1 : op ^ 6);
            // With registers: a < b is not b <= a. With a constant: x < c is not x >= c.
            if (op > 1 && first != Op.BrIfCompareConst)
            {
                int a = jumpA;
                jumpA = jumpB;
                jumpB = a;
            }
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
#if !WASM_NO_SIMD
                    if (wide)
                        Emit(Op.CopyRangeWide, to, from, k);
                    else
#endif
                    if (!far)
                        Put(Op.CopyRange, to, from, k);
                    else
                        Emit(Op.CopyRange, to, from, k);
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
            {
                if (IsMoved(Op.GlobalSetAdd))
                    code[movedAt] =
                        code[movedAt] & 0xFFFFFFFFFFFF ^ Op.GlobalSetAdd ^ Op.GlobalSetReturn | (long)at << 48;
                else
                    Put(Op.Return, 0, In(at, 0), 0);
            }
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
            Turn();
            int over = Leap(jump, jumpA, jumpB);
            Go(l);
            Patch(ref over);
        }

        // The instruction, then a jump for each target. A target whose operand has to move jumps to a few instructions behind them.
        void BranchTable()
        {
            int register = Sum(12),
                count = Y,
                after = P;
            P = X;
            int takes = labels[ln - 1 - U()].Takes;
            Want(takes);
            if (takes > 1)
                Flush(takes);
            Put(Op.BrTable, plus & Cell.Most, In(register, 0), count);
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
                            Leap(Op.Br, 0, 0);
                    }
                    else if (!Still(l))
                    {
                        Aim(first + i, cn);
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
            Invoke(op, target, register);
        }
#endif

        // The registers of a call begin at L + n, which can be behind the window. An indirect one also reads the number of the function in a register.
        void Invoke(int op, int target, int register)
        {
            if (op == Op.Call || With.TailCalls && op == Op.ReturnCall)
            {
                Row(op, target);
                return;
            }
            register = In(register, 0);
#if !WASM_NO_FUNCTION_REFERENCES
            if (op == Op.CallRef || op == Op.ReturnCallRef)
            {
                Put(op, 0, register, L + n);
                return;
            }
#endif
            Put(op, 0, register, target);
            Put((long)(L + n) << 32);
        }

        void Row(int op, int c)
        {
            if (L + n >= 1 << 24)
                Fail.Limit("a function needs too many registers");
            // The last argument was just copied: the call does that, if the number of the function leaves room for the register.
            if (
                (!With.TailCalls && !With.Exceptions || op == Op.Call)
                && copyAt == cn - 1
                && target != cn
                && !far
                && c < 1 << 20
            )
            {
                long copy = code[--cn];
                c |= Cell.D(copy) << 20;
                op = Op.CallCopy | Cell.A(copy) << 20;
                // The call stands there now, and the next copy must not join it.
                copyAt = -3;
            }
            Put((uint)(op | L + n << 8) | (long)c << 32);
            last = -1;
        }

        // The arguments become the first registers of the function, so they stay where they are.
        void CallTo(int op, int target, FuncType type, int register)
        {
#if !WASM_NO_SIMD
            wide |= type.Wide;
#endif
            Take(type.Params.Length);
            Invoke(op, target, register);
            Spend(type.Results.Length);
            for (int i = type.Results.Length; i > 0; i--)
                Push(L + n, 0);
        }
    }
}
