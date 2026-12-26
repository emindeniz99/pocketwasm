using System;
using System.Runtime.CompilerServices;

namespace WasmCore
{
    // Runs register code. The registers of a function start at fp: its parameters, its variables, its operands.
    // Fuel counts instructions that ran. Nobody counts them one by one: while Run works, Fuel is what is left plus pc, so pc++ pays for an instruction, and only a jump has to change Fuel, by its length.
    // What charged a whole loop at its head was simpler, but the main loop of an interpreter has 20,000 instructions and runs 20 of them in a round.
    public sealed partial class Store
    {
        Compiler compiler;

        /// <summary>Takes fuel for work of C# whose size a module chose, as <see cref="Call.Spend"/> does. At the end of a slice it takes from the next one, which changing <see cref="Fuel"/> does not.</summary>
        public void Spend(long steps)
        {
            if ((Fuel -= steps) < 0)
                Empty();
        }

        void Empty()
        {
#if !WASM_NO_PAUSE
            // It may be in the middle of something, and stops at the next loop or call.
            if (CanStop)
            {
                long left = reserve + Fuel;
                reserve = Math.Max(left, 0);
                if (left >= 0)
                {
                    Fuel = 0;
                    return;
                }
            }
#endif
            // How much is missing says nothing. C# may catch this and go on, and a module that asks for 2^63 again and again must not come out above 0.
            Fuel = -1;
            Fail.Limit(Fail.NoFuel);
        }

        // At a loop or a call without fuel. Run returns behind it, and does not ask whether it has to: a call here from which the loop goes on would cost each instruction a sixth of its speed.
        void Stop(Function f, int pc, int fp)
        {
#if !WASM_NO_PAUSE
            if (CanStop)
            {
                Pause(f, pc, fp);
                return;
            }
#endif
            At(f, pc);
            Fail.Limit(Fail.NoFuel);
        }

        // The type and the table of an indirect call in one number.
        internal int Target(FuncType type, Table table)
        {
            if (type.Id >= 1 << 20 || table.Address >= 1 << 11)
                Fail.Limit("too many types or tables");
            return table.Address << 20 | type.Id;
        }

        Function Indirect(int target, long at, Function caller, int pc)
        {
            int[] items = tables[target >> 20].Items;
            if ((uint)at >= (uint)items.Length)
                Trap(caller, pc, "undefined element");
            Function f = Functions[items[(int)at]];
            if (f == null)
            {
                Trap(caller, pc, "uninitialized element");
                return null;
            }
#if !WASM_NO_GC
            if (f.TypeId != (target & 0xFFFFF) && !TypeList.Is(f.Type, List.All[target & 0xFFFFF]))
                Trap(caller, pc, "indirect call type mismatch");
#else
            if (f.TypeId != (target & 0xFFFFF))
                Trap(caller, pc, "indirect call type mismatch");
#endif
            return f;
        }

        void Compile(Function f)
        {
            // One that needed much, or that failed, is not kept.
            Compiler c = compiler ?? new Compiler(this);
            compiler = null;
            try
            {
                c.Compile(f);
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                throw Converted(e);
            }
            if (!c.IsLarge)
                compiler = c;
        }

        internal void Prepare(Function f)
        {
            Refuel();
            if (f.Code == null && f.Host == null)
                Compile(f);
        }

#if WASM_PROPOSALS
        // Numbers of 128 bits as two registers, the lower half first: wide arithmetic.
        static void Wide(long[] s, int op, int at)
        {
            ulong a = (ulong)s[at],
                b = (ulong)s[at + 1];
            if (op <= Op.Sub128)
            {
                ulong c = (ulong)s[at + 2],
                    d = (ulong)s[at + 3],
                    low = op == Op.Add128 ? a + c : a - c;
                s[at] = (long)low;
                s[at + 1] = (long)(op == Op.Add128 ? b + d + (low < a ? 1UL : 0) : b - d - (a < c ? 1UL : 0));
                return;
            }
            ulong al = (uint)a,
                ah = a >> 32,
                bl = (uint)b,
                bh = b >> 32,
                x = al * bl,
                y = ah * bl + (x >> 32),
                z = al * bh + (uint)y,
                high = ah * bh + (y >> 32) + (z >> 32);
            // A negative number is 2^64 more without its sign.
            if (op == Op.MulWideS)
                high -= ((long)a < 0 ? b : 0) + ((long)b < 0 ? a : 0);
            s[at] = (long)(a * b);
            s[at + 1] = (long)high;
        }
#endif

        static int Element(long at, int[] items)
        {
            if ((uint)at >= (uint)items.Length)
                Fail.Trap("out of bounds table access");
            return (int)at;
        }

        long Grow(Instance home, int memory, long by)
        {
            var one = (Memory)home.Items[2][memory];
#if !WASM_NO_MEMORIES
            return one.Grow(one.Wide ? by : (uint)by, true);
#else
            return one.Grow((uint)by, true);
#endif
        }

        // The operations on whole ranges. Their operands start at register at.
        void Range(int op, int x, int at, int y, Instance home)
        {
            long[] s = Stack;
            long to = (uint)s[at],
                from = (uint)s[at + 1],
                size = op == Op.TableGrow || op == Op.MemoryDiscard ? from : (uint)s[at + 2];
            const string memory = "out of bounds memory access",
                table = "out of bounds table access";
#if !WASM_NO_MEMORIES
            Memory main =
                op == Op.MemoryInit ? (Memory)home.Items[2][y]
                : op == Op.MemoryCopy || op == Op.MemoryFill || op == Op.MemoryDiscard ? (Memory)home.Items[2][x]
                : null;
#else
            Memory main = home.Main;
#endif
            long bytes = main != null ? main.Size : 0;
            switch (op)
            {
                case Op.MemoryInit:
                    Within(from, size, home.DataLengths[x], memory);
                    Within(to, size, bytes, memory);
                    Spend(size >> 4);
                    main.Copy(
                        new ReadOnlySpan<byte>(home.Module.Bytes, home.Module.Data[x].Start + (int)from, (int)size),
                        to
                    );
                    break;
                case Op.MemoryCopy:
#if !WASM_NO_MEMORIES
                    var source = (Memory)home.Items[2][y];
#else
                    Memory source = main;
#endif
                    Within(from, size, source.Size, memory);
                    Within(to, size, bytes, memory);
                    Spend(size >> 4);
                    main.Copy(source, from, to, size);
                    break;
                case Op.MemoryFill:
                    Within(to, size, bytes, memory);
                    Spend(size >> 4);
                    main.Fill(to, size, (byte)from);
                    break;
#if !WASM_NO_MEMORIES
                case Op.MemoryDiscard:
                    // Whole pages: the first one from its start, the last one to its end.
                    size = to + size + (1L << main.PageLog) - 1 >> main.PageLog << main.PageLog;
                    to = to >> main.PageLog << main.PageLog;
                    size -= to;
                    Within(to, size, bytes, memory);
                    Spend(size >> 4);
                    main.Fill(to, size, 0);
                    break;
#endif
                case Op.TableGrow:
                    s[at] = home.Table(x).Grow(size, (int)to, true);
                    break;
                case Op.TableFill:
                    {
                        int[] target = home.Table(x).Items;
                        size = (uint)s[at + 2];
                        Within(to, size, target.Length, table);
                        Spend(size >> 2);
                        for (int i = 0; i < (int)size; i++)
                            target[(int)to + i] = (int)from;
                    }
                    break;
                default:
                    {
                        int[] items = op == Op.TableInit ? home.Elements[x] : home.Table(y).Items,
                            target = home.Table(op == Op.TableInit ? y : x).Items;
                        Within(from, size, items.Length, table);
                        Within(to, size, target.Length, table);
                        Spend(size >> 2);
                        Array.Copy(items, (int)from, target, (int)to, (int)size);
                    }
                    break;
            }
        }

#if !WASM_NO_TAIL_CALLS
        void MoveArguments(int count, int from, int to)
        {
            Array.Copy(Stack, from, Stack, to, count);
#if !WASM_NO_SIMD
            if (high != null)
                Array.Copy(high, from, high, to, count);
#endif
        }
#endif

        // So many times a module and C# may call each other before the main loop leaves the thread's stack for a function of C#. In a debug build its variables take 19 KB there, and entering it again costs time.
        const int Near = 4;

        // What the main loop left for Turns: a function of C#, and where its arguments are.
        Function handed;
        int handedAt;

        // The first waiting function of a loop that goes on.
        int floor;

        // pc: 0 for a tail call, whose function is over.
        void Hand(Function to, int at, Function f, int pc, int fp)
        {
            handed = to;
            handedAt = at;
            Stay(f, pc, fp);
        }

        void Stay(Function f, int pc, int fp)
        {
            int r = depth * 3;
            frames[r] = f.Address;
            frames[r + 1] = pc;
            frames[r + 2] = fp;
        }

        // Runs a function, and calls those of C# that the main loop leaves.
        void Turns(Function f, int at)
        {
            int bottom = depth;
            Run(f, at);
            while (handed != null)
            {
                Function to = handed;
                handed = null;
                int pc = frames[depth * 3 + 1],
                    fp = frames[depth * 3 + 2];
                f = Functions[frames[depth * 3]];
                if (Called(to, handedAt, f, pc, fp, bottom))
                {
                    if (pc > 0)
                        Stay(f, pc, fp);
                    else if (depth == bottom)
                        return;
                    else
                        depth--;
                }
                Fuel += 1 - pc;
                GoOn(f, at, bottom);
            }
        }

        // f: any function of a module.
        void GoOn(Function f, int at, int bottom)
        {
            floor = bottom;
            Run(f.Home.On = f.Home.On ?? new Function(this, f.Home, f.Type), at);
        }

        void Run(Function to, int at)
        {
            int bottom = depth,
                pc = 0,
                fp;
            long[] s = Stack;
            Function f;
            Ins[] c;
            // The words of memory 0.
            var m = NoWords.List;

            Enter:
            f = to;
            fp = at;
            Fuel -= pc;
            pc = 0;
            if (f.Code == null)
            {
                At(f, 0);
                Compile(f);
            }
#if WASM_PROFILE
            Count(f, Fuel);
#endif
            c = f.Code;
            if (fp + f.Frame > clean)
                Clean(f, fp);
            for (int k = f.Type.Params.Length; k < f.Locals; k++)
                s[fp + k] = 0;
#if !WASM_NO_SIMD
            if (f.Wide)
                Array.Clear(High(), fp + f.Type.Params.Length, f.Locals - f.Type.Params.Length);
#endif
            m = f.Home.Main.Words;
            if ((Fuel -= f.Cost) < 0)
            {
                Stop(f, 0, fp);
                return;
            }

            for (; ; )
            {
                ref Ins i = ref c[pc++];
                switch (i.Op)
                {
                    case Op.Unreachable:
                        Trap(f, pc, "unreachable");
                        return;
                    case Op.Nop:
                        break;
                    case Op.Loop:
                        if (Fuel < pc)
                        {
                            Stop(f, pc, fp);
                            return;
                        }
                        break;
                    case Op.Br:
                        Fuel += i.D - pc;
                        pc = i.D;
                        break;
                    case Op.BrIf:
                        if ((int)s[fp + i.A] != 0)
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfNot:
                        if ((int)s[fp + i.A] == 0)
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrTable:
                        {
                            uint k = (uint)s[fp + i.A];
                            int go = c[pc + (int)(k < (uint)i.B ? k : (uint)i.B)].D;
                            Fuel += go - pc;
                            pc = go;
                        }
                        break;
                    case Op.Return:
                        s[fp] = s[fp + i.A];
                        if (depth == bottom)
                        {
                            Fuel -= pc;
#if WASM_PROFILE
                            Count(null, Fuel);
#endif
                            return;
                        }
                        depth--;
                        goto Resume;
                        Resume:
                        {
                            int r = depth * 3;
                            f = Functions[frames[r]];
                            Fuel += frames[r + 1] - pc;
                            pc = frames[r + 1];
                            fp = frames[r + 2];
                            c = f.Code;
                            m = f.Home.Main.Words;
#if WASM_PROFILE
                            Count(f, Fuel - pc);
#endif
                        }
                        break;
                    case Op.GoOn:
                        bottom = floor;
                        goto Resume;
                    case Op.CallIndirect:
                        to = Indirect(i.D, s[fp + i.B], f, pc);
                        goto Call;
                    case Op.Call:
                        to = Functions[i.D];
                        Call:
                        at = fp + i.A;
                        if (to.Host != null)
                        {
                            if (nesting > Near)
                            {
                                Hand(to, at, f, pc, fp);
                                return;
                            }
                            if (!Called(to, at, f, pc, fp, bottom))
                            {
#if !WASM_NO_PAUSE
                                if (Waits)
                                {
                                    Pause(f, pc, fp);
                                    return;
                                }
#endif
                                goto Resume;
                            }
                            // It may have called a module that made its memory grow, or made another instance.
                            m = f.Home.Main.Words;
                            break;
                        }

                        {
                            if (depth == limits.Depth)
                            {
                                At(f, pc);
                                Fail.Limit("call stack exhausted");
                            }
                            int r = depth++ * 3;
                            frames[r] = f.Address;
                            frames[r + 1] = pc;
                            frames[r + 2] = fp;
                        }
                        goto Enter;
#if !WASM_NO_FUNCTION_REFERENCES
                    case Op.CallRef:
                        to = Referred(s[fp + i.B], f, pc);
                        goto Call;
#if !WASM_NO_TAIL_CALLS
                    case Op.ReturnCallRef:
                        to = Referred(s[fp + i.B], f, pc);
                        goto TailCall;
#endif
#endif
#if !WASM_NO_TAIL_CALLS
                    case Op.ReturnCallIndirect:
                        to = Indirect(i.D, s[fp + i.B], f, pc);
                        goto TailCall;
                    case Op.ReturnCall:
                        to = Functions[i.D];
                        TailCall:
                        MoveArguments(to.Type.Params.Length, fp + i.A, fp);
                        at = fp;
                        if (to.Host == null)
                            goto Enter;
                        Fuel -= pc;
                        if (nesting > Near)
                        {
                            Hand(to, at, f, 0, fp);
                            return;
                        }
                        // This function is over, so none of its blocks catches, and when the result comes later, its caller goes on.
                        if (!Called(to, at, f, 0, fp, bottom))
                        {
#if !WASM_NO_PAUSE
                            if (Waits)
                                return;
#endif
                            Fuel += pc;
                            goto Resume;
                        }
                        if (depth == bottom)
                            return;
                        Fuel += pc;
                        depth--;
                        goto Resume;
#endif
#if !WASM_NO_STACKS
                    case Op.StackResume:
                    case Op.StackSuspend:
                        to = Turn(i.Op, f, pc, fp, bottom);
                        if (to == null)
                            goto Resume;
                        at = entry;
                        goto Enter;
#endif
#if WASM_SWITCHING
                    case Op.Suspend:
                    case Op.Resume:
                    case Op.ResumeThrow:
                    case Op.ResumeThrowRef:
                    case Op.Switch:
                        to = Switching(ref i, f, pc, fp, bottom);
                        if (to == null)
                            goto Resume;
                        if (i.Op == Op.Resume)
                            goto Call;
                        at = entry;
                        if (to.Host != null)
                            Fail.Trap("a switch to a function of C#");
                        goto Enter;
#endif
#if !WASM_NO_EXCEPTIONS
                    case Op.Throw:
                    case Op.ThrowRef:
                        {
                            int r = depth * 3;
                            frames[r] = f.Address;
                            frames[r + 1] = pc;
                            frames[r + 2] = fp;
                            At(f, pc);
                            Unwind(
                                i.Op == Op.Throw ? Throw((Tag)f.Home.Items[4][i.D], fp + i.A) : Again((int)s[fp + i.A]),
                                bottom
                            );
                        }
                        goto Resume;
#endif
                    case Op.Select:
                        s[fp + i.D] = (int)s[fp + c[pc].A] != 0 ? s[fp + i.A] : s[fp + i.B];
                        pc++;
                        break;
                    case Op.Copy:
                        s[fp + i.D] = s[fp + i.A];
                        break;
                    case Op.CopyRange:
                        Array.Copy(s, fp + i.A, s, fp + i.D, i.B);
                        Fuel -= i.B >> 2;
                        break;
                    case Op.Const:
                        s[fp + i.D] = (long)i.B << 32 | (uint)i.A;
                        break;
                    case Op.GlobalGet:
                        s[fp + i.D] = Globals[i.A];
                        break;
                    case Op.GlobalSet:
                        Globals[i.D] = s[fp + i.A];
                        break;
                    case Op.TableGet:
                        {
                            At(f, pc);
                            int[] items = tables[i.B].Items;
                            s[fp + i.D] = items[Element(s[fp + i.A], items)];
                        }
                        break;
                    case Op.TableSet:
                        {
                            At(f, pc);
                            int[] items = tables[i.D].Items;
                            items[Element(s[fp + i.A], items)] = (int)s[fp + i.B];
                        }
                        break;

                    // Memory: the check of the array is the check of the standard, because e is less than 2^33 and a word has 4 bytes.
                    case 0x28:
                    case 0x2A:
                    case 0x34:
                        {
                            long e = (uint)s[fp + i.A] + (long)(uint)i.B;
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if ((e & 3) != 0)
                                At(f, pc);
                            s[fp + i.D] = (e & 3) == 0 ? Memory.At(m, e) : (int)Memory.Get(m, e, 4);
                        }
                        break;
                    case 0x35:
                        {
                            long e = (uint)s[fp + i.A] + (long)(uint)i.B;
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if ((e & 3) != 0)
                                At(f, pc);
                            s[fp + i.D] = (uint)((e & 3) == 0 ? Memory.At(m, e) : (int)Memory.Get(m, e, 4));
                        }
                        break;
                    case 0x29:
                    case 0x2B:
                        {
                            long e = (uint)s[fp + i.A] + (long)(uint)i.B;
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if (Memory.IsSplit(e))
                                At(f, pc);
                            s[fp + i.D] = Memory.AtLong(m, e);
                        }
                        break;
                    case 0x2C:
                    case 0x30:
                        {
                            long e = (uint)s[fp + i.A] + (long)(uint)i.B;
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            s[fp + i.D] = (sbyte)(Memory.At(m, e) >> ((int)e << 3));
                        }
                        break;
                    case 0x2D:
                    case 0x31:
                        {
                            long e = (uint)s[fp + i.A] + (long)(uint)i.B;
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            s[fp + i.D] = (byte)(Memory.At(m, e) >> ((int)e << 3));
                        }
                        break;
                    case 0x2E:
                    case 0x32:
                        {
                            long e = (uint)s[fp + i.A] + (long)(uint)i.B;
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if ((e & 3) == 3)
                                At(f, pc);
                            s[fp + i.D] = (short)(
                                (e & 3) == 3 ? (int)Memory.Get(m, e, 2) : Memory.At(m, e) >> ((int)e << 3)
                            );
                        }
                        break;
                    case 0x2F:
                    case 0x33:
                        {
                            long e = (uint)s[fp + i.A] + (long)(uint)i.B;
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if ((e & 3) == 3)
                                At(f, pc);
                            s[fp + i.D] = (ushort)(
                                (e & 3) == 3 ? (int)Memory.Get(m, e, 2) : Memory.At(m, e) >> ((int)e << 3)
                            );
                        }
                        break;
                    case 0x36:
                    case 0x38:
                    case 0x3E:
                        {
                            long e = (uint)s[fp + i.A] + (long)(uint)i.D;
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            int x = (int)s[fp + i.B];
                            if ((e & 3) == 0)
                                Memory.To(m, e) = x;
                            else
                            {
                                At(f, pc);
                                Memory.Set(m, e, 4, x);
                            }
                        }
                        break;
                    case 0x37:
                    case 0x39:
                        {
                            long e = (uint)s[fp + i.A] + (long)(uint)i.D;
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if (Memory.IsSplit(e))
                                At(f, pc);
                            Memory.ToLong(m, e, s[fp + i.B]);
                        }
                        break;
                    case 0x3A:
                    case 0x3C:
                        {
                            long e = (uint)s[fp + i.A] + (long)(uint)i.D;
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            int k = (int)e << 3 & 31;
                            ref int w = ref Memory.To(m, e);
                            w = w & ~(0xFF << k) | ((int)s[fp + i.B] & 0xFF) << k;
                        }
                        break;
                    case 0x3B:
                    case 0x3D:
                        {
                            long e = (uint)s[fp + i.A] + (long)(uint)i.D;
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            int k = (int)e << 3 & 31,
                                x = (int)s[fp + i.B];
                            if (k == 24)
                            {
                                At(f, pc);
                                Memory.Set(m, e, 2, x);
                                break;
                            }
                            ref int w = ref Memory.To(m, e);
                            w = w & ~(0xFFFF << k) | (x & 0xFFFF) << k;
                        }
                        break;
#if !WASM_NO_MEMORIES
                    case Op.UseMemory:
                        m = ((Memory)f.Home.Items[2][i.D]).Words;
                        break;
                    case Op.MemorySize:
                        s[fp + i.D] = ((Memory)f.Home.Items[2][i.A]).Pages;
                        break;
#else
                    case Op.MemorySize:
                        s[fp + i.D] = f.Home.Main.Pages;
                        break;
#endif
                    case Op.MemoryGrow:
                        At(f, pc);
                        s[fp + i.D] = Grow(f.Home, i.B, s[fp + i.A]);
                        m = f.Home.Main.Words;
                        break;

                    case 0x45:
                        s[fp + i.D] = (int)s[fp + i.A] == 0 ? 1 : 0;
                        break;
                    case 0x46:
                        s[fp + i.D] = (int)s[fp + i.A] == (int)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x47:
                        s[fp + i.D] = (int)s[fp + i.A] != (int)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x48:
                        s[fp + i.D] = (int)s[fp + i.A] < (int)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x49:
                        s[fp + i.D] = (uint)s[fp + i.A] < (uint)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x4A:
                        s[fp + i.D] = (int)s[fp + i.A] > (int)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x4B:
                        s[fp + i.D] = (uint)s[fp + i.A] > (uint)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x4C:
                        s[fp + i.D] = (int)s[fp + i.A] <= (int)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x4D:
                        s[fp + i.D] = (uint)s[fp + i.A] <= (uint)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x4E:
                        s[fp + i.D] = (int)s[fp + i.A] >= (int)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x4F:
                        s[fp + i.D] = (uint)s[fp + i.A] >= (uint)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x50:
                        s[fp + i.D] = s[fp + i.A] == 0 ? 1 : 0;
                        break;
                    case 0x51:
                        s[fp + i.D] = s[fp + i.A] == s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x52:
                        s[fp + i.D] = s[fp + i.A] != s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x53:
                        s[fp + i.D] = s[fp + i.A] < s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x54:
                        s[fp + i.D] = (ulong)s[fp + i.A] < (ulong)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x55:
                        s[fp + i.D] = s[fp + i.A] > s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x56:
                        s[fp + i.D] = (ulong)s[fp + i.A] > (ulong)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x57:
                        s[fp + i.D] = s[fp + i.A] <= s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x58:
                        s[fp + i.D] = (ulong)s[fp + i.A] <= (ulong)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x59:
                        s[fp + i.D] = s[fp + i.A] >= s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x5A:
                        s[fp + i.D] = (ulong)s[fp + i.A] >= (ulong)s[fp + i.B] ? 1 : 0;
                        break;
                    case 0x5B:
                        s[fp + i.D] = Bits.Float(s[fp + i.A]) == Bits.Float(s[fp + i.B]) ? 1 : 0;
                        break;
                    case 0x5C:
                        s[fp + i.D] = Bits.Float(s[fp + i.A]) != Bits.Float(s[fp + i.B]) ? 1 : 0;
                        break;
                    case 0x5D:
                        s[fp + i.D] = Bits.Float(s[fp + i.A]) < Bits.Float(s[fp + i.B]) ? 1 : 0;
                        break;
                    case 0x5E:
                        s[fp + i.D] = Bits.Float(s[fp + i.A]) > Bits.Float(s[fp + i.B]) ? 1 : 0;
                        break;
                    case 0x5F:
                        s[fp + i.D] = Bits.Float(s[fp + i.A]) <= Bits.Float(s[fp + i.B]) ? 1 : 0;
                        break;
                    case 0x60:
                        s[fp + i.D] = Bits.Float(s[fp + i.A]) >= Bits.Float(s[fp + i.B]) ? 1 : 0;
                        break;
                    case 0x61:
                        s[fp + i.D] = Bits.Double(s[fp + i.A]) == Bits.Double(s[fp + i.B]) ? 1 : 0;
                        break;
                    case 0x62:
                        s[fp + i.D] = Bits.Double(s[fp + i.A]) != Bits.Double(s[fp + i.B]) ? 1 : 0;
                        break;
                    case 0x63:
                        s[fp + i.D] = Bits.Double(s[fp + i.A]) < Bits.Double(s[fp + i.B]) ? 1 : 0;
                        break;
                    case 0x64:
                        s[fp + i.D] = Bits.Double(s[fp + i.A]) > Bits.Double(s[fp + i.B]) ? 1 : 0;
                        break;
                    case 0x65:
                        s[fp + i.D] = Bits.Double(s[fp + i.A]) <= Bits.Double(s[fp + i.B]) ? 1 : 0;
                        break;
                    case 0x66:
                        s[fp + i.D] = Bits.Double(s[fp + i.A]) >= Bits.Double(s[fp + i.B]) ? 1 : 0;
                        break;
                    // Rare ones, together to save space.
                    case 0x67:
                    case 0x68:
                    case 0x69:
                    case 0x6D:
                    case 0x6E:
                    case 0x6F:
                    case 0x70:
                    case 0x7F:
                    case 0x80:
                    case 0x81:
                    case 0x82:
                    case 0x78:
                    case 0x79:
                    case 0x7A:
                    case 0x7B:
                    case 0x8A:
                    case 0x8D:
                    case 0x8E:
                    case 0x8F:
                    case 0x90:
                    case 0x96:
                    case 0x97:
                    case 0x98:
                    case 0x9B:
                    case 0x9C:
                    case 0x9D:
                    case 0x9E:
                    case 0xA4:
                    case 0xA5:
                    case 0xA6:
                    case 0xA8:
                    case 0xA9:
                    case 0xAA:
                    case 0xAB:
                    case 0xAE:
                    case 0xAF:
                    case 0xB0:
                    case 0xB1:
                    case 0xB4:
                    case 0xB5:
                    case 0xB9:
                    case 0xBA:
                    case 0x100:
                    case 0x101:
                    case 0x104:
                    case 0x105:
                    case 0x102:
                    case 0x103:
                    case 0x106:
                    case 0x107:
                        At(f, pc);
                        s[fp + i.D] = Numerics.Rare(i.Op, s[fp + i.A], s[fp + i.B]);
                        break;
                    case 0x6A:
                        s[fp + i.D] = (int)s[fp + i.A] + (int)s[fp + i.B];
                        break;
                    case 0x6B:
                        s[fp + i.D] = (int)s[fp + i.A] - (int)s[fp + i.B];
                        break;
                    case 0x6C:
                        s[fp + i.D] = (int)s[fp + i.A] * (int)s[fp + i.B];
                        break;
                    case 0x71:
                    case 0x83:
                        s[fp + i.D] = s[fp + i.A] & s[fp + i.B];
                        break;
                    case 0x72:
                    case 0x84:
                        s[fp + i.D] = s[fp + i.A] | s[fp + i.B];
                        break;
                    case 0x73:
                    case 0x85:
                        s[fp + i.D] = s[fp + i.A] ^ s[fp + i.B];
                        break;
                    case 0x74:
                        s[fp + i.D] = (int)s[fp + i.A] << (int)s[fp + i.B];
                        break;
                    case 0x75:
                        s[fp + i.D] = (int)s[fp + i.A] >> (int)s[fp + i.B];
                        break;
                    case 0x76:
                        s[fp + i.D] = (int)((uint)s[fp + i.A] >> (int)s[fp + i.B]);
                        break;
                    case 0x77:
                        {
                            uint x = (uint)s[fp + i.A];
                            int k = (int)s[fp + i.B] & 31;
                            s[fp + i.D] = (int)(x << k | x >> (32 - k & 31));
                        }
                        break;
                    case 0x7C:
                        s[fp + i.D] = s[fp + i.A] + s[fp + i.B];
                        break;
                    case 0x7D:
                        s[fp + i.D] = s[fp + i.A] - s[fp + i.B];
                        break;
                    case 0x7E:
                        s[fp + i.D] = s[fp + i.A] * s[fp + i.B];
                        break;
                    case 0x86:
                        s[fp + i.D] = s[fp + i.A] << (int)s[fp + i.B];
                        break;
                    case 0x87:
                        s[fp + i.D] = s[fp + i.A] >> (int)s[fp + i.B];
                        break;
                    case 0x88:
                        s[fp + i.D] = (long)((ulong)s[fp + i.A] >> (int)s[fp + i.B]);
                        break;
                    case 0x89:
                        {
                            ulong x = (ulong)s[fp + i.A];
                            int k = (int)s[fp + i.B] & 63;
                            s[fp + i.D] = (long)(x << k | x >> (64 - k & 63));
                        }
                        break;
                    case 0x8B:
                        s[fp + i.D] = (int)s[fp + i.A] & 0x7FFFFFFF;
                        break;
                    case 0x8C:
                        s[fp + i.D] = (int)s[fp + i.A] ^ int.MinValue;
                        break;
                    case 0x91:
                        s[fp + i.D] = Bits.Of((float)Math.Sqrt(Bits.Float(s[fp + i.A])));
                        break;
                    case 0x92:
                        s[fp + i.D] = Bits.Of((float)(Bits.Float(s[fp + i.A]) + Bits.Float(s[fp + i.B])));
                        break;
                    case 0x93:
                        s[fp + i.D] = Bits.Of((float)(Bits.Float(s[fp + i.A]) - Bits.Float(s[fp + i.B])));
                        break;
                    case 0x94:
                        s[fp + i.D] = Bits.Of((float)(Bits.Float(s[fp + i.A]) * Bits.Float(s[fp + i.B])));
                        break;
                    case 0x95:
                        s[fp + i.D] = Bits.Of((float)(Bits.Float(s[fp + i.A]) / Bits.Float(s[fp + i.B])));
                        break;
                    case 0x99:
                        s[fp + i.D] = s[fp + i.A] & long.MaxValue;
                        break;
                    case 0x9A:
                        s[fp + i.D] = s[fp + i.A] ^ long.MinValue;
                        break;
                    case 0x9F:
                        s[fp + i.D] = Bits.Of(Math.Sqrt(Bits.Double(s[fp + i.A])));
                        break;
                    case 0xA0:
                        s[fp + i.D] = Bits.Of(Bits.Double(s[fp + i.A]) + Bits.Double(s[fp + i.B]));
                        break;
                    case 0xA1:
                        s[fp + i.D] = Bits.Of(Bits.Double(s[fp + i.A]) - Bits.Double(s[fp + i.B]));
                        break;
                    case 0xA2:
                        s[fp + i.D] = Bits.Of(Bits.Double(s[fp + i.A]) * Bits.Double(s[fp + i.B]));
                        break;
                    case 0xA3:
                        s[fp + i.D] = Bits.Of(Bits.Double(s[fp + i.A]) / Bits.Double(s[fp + i.B]));
                        break;
                    case 0xAC:
                    case 0xC4:
                        s[fp + i.D] = (int)s[fp + i.A];
                        break;
                    case 0xAD:
                        s[fp + i.D] = (uint)s[fp + i.A];
                        break;
                    case 0xB2:
                        s[fp + i.D] = Bits.Of((float)(int)s[fp + i.A]);
                        break;
                    case 0xB3:
                        s[fp + i.D] = Bits.Of((float)(long)(uint)s[fp + i.A]);
                        break;
                    case 0xB6:
                        s[fp + i.D] = Bits.Of((float)Bits.Double(s[fp + i.A]));
                        break;
                    case 0xB7:
                        s[fp + i.D] = Bits.Of((double)(int)s[fp + i.A]);
                        break;
                    case 0xB8:
                        s[fp + i.D] = Bits.Of((double)(uint)s[fp + i.A]);
                        break;
                    case 0xBB:
                        s[fp + i.D] = Bits.Of((double)Bits.Float(s[fp + i.A]));
                        break;
                    case 0xC0:
                    case 0xC2:
                        s[fp + i.D] = (sbyte)s[fp + i.A];
                        break;
                    case 0xC1:
                    case 0xC3:
                        s[fp + i.D] = (short)s[fp + i.A];
                        break;

                    case Op.DataDrop:
                        f.Home.DataLengths[i.D] = 0;
                        break;
                    case Op.ElemDrop:
                        f.Home.Elements[i.D] = new int[0];
                        break;
                    case Op.TableSize:
                        s[fp + i.D] = tables[i.A].Items.Length;
                        break;
#if WASM_PROPOSALS
                    case Op.Add128:
                    case Op.Sub128:
                    case Op.MulWideS:
                    case Op.MulWideU:
                        Wide(s, i.Op, fp + i.A);
                        break;
#endif
#if !WASM_NO_MEMORIES
                    case Op.MemoryDiscard:
#endif
                    case Op.MemoryInit:
                    case Op.MemoryCopy:
                    case Op.MemoryFill:
                    case Op.TableInit:
                    case Op.TableCopy:
                    case Op.TableGrow:
                    case Op.TableFill:
                        At(f, pc);
                        Range(i.Op, i.D, fp + i.A, i.B, f.Home);
                        break;

                    case Op.BrIfCompare + 0:
                        if ((int)s[fp + i.A] == (int)s[fp + i.B])
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompare + 1:
                        if ((int)s[fp + i.A] != (int)s[fp + i.B])
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompare + 2:
                        if ((int)s[fp + i.A] < (int)s[fp + i.B])
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompare + 3:
                        if ((uint)s[fp + i.A] < (uint)s[fp + i.B])
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompare + 4:
                        if ((int)s[fp + i.A] > (int)s[fp + i.B])
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompare + 5:
                        if ((uint)s[fp + i.A] > (uint)s[fp + i.B])
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompare + 6:
                        if ((int)s[fp + i.A] <= (int)s[fp + i.B])
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompare + 7:
                        if ((uint)s[fp + i.A] <= (uint)s[fp + i.B])
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompare + 8:
                        if ((int)s[fp + i.A] >= (int)s[fp + i.B])
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompare + 9:
                        if ((uint)s[fp + i.A] >= (uint)s[fp + i.B])
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompareConst + 0:
                        if ((int)s[fp + i.A] == i.B)
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompareConst + 1:
                        if ((int)s[fp + i.A] != i.B)
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompareConst + 2:
                        if ((int)s[fp + i.A] < i.B)
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompareConst + 3:
                        if ((uint)s[fp + i.A] < (uint)i.B)
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompareConst + 4:
                        if ((int)s[fp + i.A] > i.B)
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompareConst + 5:
                        if ((uint)s[fp + i.A] > (uint)i.B)
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompareConst + 6:
                        if ((int)s[fp + i.A] <= i.B)
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompareConst + 7:
                        if ((uint)s[fp + i.A] <= (uint)i.B)
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompareConst + 8:
                        if ((int)s[fp + i.A] >= i.B)
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.BrIfCompareConst + 9:
                        if ((uint)s[fp + i.A] >= (uint)i.B)
                        {
                            Fuel += i.D - pc;
                            pc = i.D;
                        }
                        break;
                    case Op.AddConst:
                        s[fp + i.D] = (int)s[fp + i.A] + i.B;
                        break;
                    case Op.ShlConst:
                        s[fp + i.D] = (int)s[fp + i.A] << i.B;
                        break;
                    case Op.ShrSConst:
                        s[fp + i.D] = (int)s[fp + i.A] >> i.B;
                        break;
                    case Op.ShrUConst:
                        s[fp + i.D] = (int)((uint)s[fp + i.A] >> i.B);
                        break;
                    case Op.AndConst:
                        s[fp + i.D] = (int)s[fp + i.A] & i.B;
                        break;
                    default:
                        pc = Rare(pc, fp, f, m);
                        break;
                }
            }
            Outside:
            Trap(f, pc, "out of bounds memory access");
        }

        // The operations of the parts, all behind one call: each further place in the loop that calls something, a register more there or the address of i costs each instruction of each module. Gives the next place.
        [MethodImpl(MethodImplOptions.NoInlining)]
#if !WASM_NO_PIECES
        int Rare(int pc, int fp, Function f, int[][] m)
#else
        int Rare(int pc, int fp, Function f, int[] m)
#endif
        {
            Ins[] c = f.Code;
            ref Ins i = ref c[pc - 1];
            long[] s = Stack;
            At(f, pc);
            switch (i.Op)
            {
#if !WASM_NO_GC
                case Op.BrOnCast:
                    if (Is((int)s[fp + i.A], i.B))
                    {
                        Fuel += i.D - pc;
                        pc = i.D;
                    }
                    break;
                case Op.BrOnCastFail:
                    if (!Is((int)s[fp + i.A], i.B))
                    {
                        Fuel += i.D - pc;
                        pc = i.D;
                    }
                    break;
                // The most common ones of Heap.cs.
                case Op.RefTest:
                    s[fp + i.D] = Is((int)s[fp + i.A], i.B) ? 1 : 0;
                    break;
                case Op.RefCast:
                    if (!Is((int)s[fp + i.A], i.B))
                        Fail.Trap("cast failure");
                    break;
                case Op.FieldGet + 4:
                    s[fp + i.D] = heap[NotNull(s[fp + i.A]) + i.B];
                    break;
                case Op.FieldSet:
                    heap[NotNull(s[fp + i.A]) + i.D] = (int)s[fp + i.B];
                    break;
                case Op.ElementGet + 3:
                    {
                        int[] h = heap;
                        int k = (int)s[fp + i.B];
                        s[fp + i.D] = (ushort)(h[Array_(s[fp + i.A], k, h) + 2 + (k >> 1)] >> (k << 4));
                    }
                    break;
                case Op.ElementGet + 4:
                    {
                        int[] h = heap;
                        int k = (int)s[fp + i.B];
                        s[fp + i.D] = h[Array_(s[fp + i.A], k, h) + 2 + k];
                    }
                    break;
#endif
#if !WASM_NO_FUNCTION_REFERENCES
                case Op.RefAsNonNull:
                    if ((int)s[fp + i.A] == 0)
                        Fail.Trap("null reference");
                    break;
#endif
#if !WASM_NO_MEMORIES
                case Op.Narrow:
                    s[fp + i.D] = Narrow(s[fp + i.A], i.B);
                    break;
                case Op.CheckPlace:
                    CheckPlace(ref i, fp, f.Home);
                    break;
#endif
#if !WASM_NO_STACKS
                case Op.StackEnd:
                    {
                        Stacks group = f.Home.Group;
                        group.Remove(group.Find((int)s[fp]));
                        s[fp] = 1;
                    }
                    break;
#endif
                default:
#if WASM_ATOMICS
                    if (i.Op >= Op.Atomic && i.Op < Op.AtomicEnd)
                    {
                        Atomic(ref i, fp, f.Home, m);
                        break;
                    }
#endif
#if !WASM_NO_GC
                    if (i.Op >= Op.StructNew && i.Op < Op.FirstSimd)
                        return pc + Objects(c, pc, fp, f);
#endif
#if !WASM_NO_SIMD
                    if (i.Op >= Op.FirstSimd)
                    {
                        Simd(ref i, fp, m, ref c[pc]);
                        return i.Op >= Op.TwoInstructions ? pc + 1 : pc;
                    }
#endif
                    Fail.Invalid("an operation that is not known");
                    break;
            }
            return pc;
        }
    }
}
