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

        internal void Spend(long steps)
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
            Fail.Limit("out of fuel");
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
            Fail.Limit("out of fuel");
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

        void Run(Function to, int at)
        {
            int bottom = depth,
                pc = 0,
                fp;
            long[] s = Stack;
            Function f;
            long[] c;
            Span<long> r = default;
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
            if (fp + f.Frame > s.Length - Cell.Window)
            {
                At(f, 0);
                Fail.Limit("call stack exhausted");
            }
            for (int k = f.Type.Params.Length; k < f.Locals; k++)
                s[fp + k] = 0;
#if !WASM_NO_SIMD
            if (f.Wide)
                Array.Clear(High(), fp + f.Type.Params.Length, f.Locals - f.Type.Params.Length);
#endif
            r = new Span<long>(s, fp, Cell.Window);
            m = f.Home.Main.Words;
            if ((Fuel -= f.Cost) < 0)
            {
                Stop(f, 0, fp);
                return;
            }

            for (; ; )
            {
                long i = Cell.At(c, pc++);
                int d = (int)(i >> 8) & Cell.Most,
                    a = (int)(i >> 20) & Cell.Most;
                // The first and the last number of 8 bits have cases of their own, so clang needs no comparison before the jump. And no case is empty: then clang writes the way to the next cell behind each case for x64, and the processor can guess each of these jumps by itself.
                switch ((byte)i)
                {
                    case Op.Unreachable:
                        Trap(f, pc, "unreachable");
                        return;
                    case Op.Br:
                        a = (int)(i >> 32);
                        Taken:
                        Fuel += a;
                        pc += a;
                        // Each loop goes through here, through a table of jumps or through Rare.
                        if (Fuel < pc)
                        {
                            Stop(f, pc, fp);
                            return;
                        }
                        break;
                    case Op.BrIf:
                        if ((int)r[a] != 0)
                        {
                            a = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfNot:
                        if ((int)r[a] == 0)
                        {
                            a = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrTable:
                        {
                            uint k = (uint)r[a];
                            a = (int)(k < (uint)(i >> 32) ? k : (uint)(i >> 32));
                            a += 1 + (int)(c[pc + a] >> 32);
                        }
                        goto Taken;
                    case Op.Return:
                        r[0] = r[a];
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
                            int k = depth * 3;
                            f = Functions[frames[k]];
                            Fuel += frames[k + 1] - pc;
                            pc = frames[k + 1];
                            fp = frames[k + 2];
                            c = f.Code;
                            r = new Span<long>(s, fp, Cell.Window);
                            m = f.Home.Main.Words;
#if WASM_PROFILE
                            Count(f, Fuel - pc);
#endif
                        }
                        break;
#if !WASM_NO_PAUSE
                    case Op.GoOn:
                        bottom = running.Bottom;
                        goto Resume;
#endif
                    case Op.CallIndirect:
                        at = fp + (int)(c[pc++] >> 32);
                        to = Indirect((int)(i >> 32), r[a], f, pc);
                        goto Call;
                    case Op.Call:
                        at = fp + (int)((uint)i >> 8);
                        to = Functions[(int)(i >> 32)];
                        Call:
                        if (to.Host != null)
                        {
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
                            int k = depth++ * 3;
                            frames[k] = f.Address;
                            frames[k + 1] = pc;
                            frames[k + 2] = fp;
                        }
                        goto Enter;
#if !WASM_NO_FUNCTION_REFERENCES
                    case Op.CallRef:
                        at = fp + (int)(i >> 32);
                        to = Referred(r[a], f, pc);
                        goto Call;
#if !WASM_NO_TAIL_CALLS
                    case Op.ReturnCallRef:
                        at = fp + (int)(i >> 32);
                        to = Referred(r[a], f, pc);
                        goto TailCall;
#endif
#endif
#if !WASM_NO_TAIL_CALLS
                    case Op.ReturnCallIndirect:
                        at = fp + (int)(c[pc++] >> 32);
                        to = Indirect((int)(i >> 32), r[a], f, pc);
                        goto TailCall;
                    case Op.ReturnCall:
                        at = fp + (int)((uint)i >> 8);
                        to = Functions[(int)(i >> 32)];
                        TailCall:
                        MoveArguments(to.Type.Params.Length, at, fp);
                        at = fp;
                        if (to.Host == null)
                            goto Enter;
                        Fuel -= pc;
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
#if !WASM_NO_EXCEPTIONS
                    case Op.Throw:
                    case Op.ThrowRef:
                        {
                            int k = depth * 3;
                            frames[k] = f.Address;
                            frames[k + 1] = pc;
                            frames[k + 2] = fp;
                            At(f, pc);
                            Unwind(
                                (byte)i == Op.Throw
                                    ? Throw((Tag)f.Home.Items[4][(int)(i >> 32)], fp + (int)((uint)i >> 8))
                                    : Again((int)r[a]),
                                bottom
                            );
                        }
                        goto Resume;
#endif
                    case Op.Select:
                        r[d] = (int)r[(int)(i >> 44) & Cell.Most] != 0 ? r[a] : r[(int)(i >> 32) & Cell.Most];
                        break;
                    case Op.Copy:
                        r[d] = r[a];
                        break;
                    case Op.CopyRange:
                        Array.Copy(s, fp + a, s, fp + d, (int)(i >> 32));
                        Fuel -= (int)(i >> 32) >> 2;
                        break;
                    case Op.Const:
                        r[d] = (int)(i >> 32);
                        break;
                    case Op.ConstHigh:
                        r[d] = i >> 32 << 32;
                        break;
                    case Op.ConstLong:
                        r[d] = c[pc++];
                        break;
                    case Op.CopyIn:
                        r[d] = s[fp + (int)(i >> 32)];
                        break;
                    case Op.CopyOut:
                        s[fp + (int)(i >> 32)] = r[a];
                        break;
                    case Op.GlobalGet:
                        r[d] = Globals[(int)(i >> 32)];
                        break;
                    case Op.GlobalSet:
                        Globals[(int)(i >> 32)] = r[a];
                        break;
                    case Op.TableGet:
                        {
                            At(f, pc);
                            int[] items = tables[(int)(i >> 32)].Items;
                            r[d] = items[Element(r[a], items)];
                        }
                        break;
                    case Op.TableSet:
                        {
                            At(f, pc);
                            int[] items = tables[(int)(i >> 32)].Items;
                            items[Element(r[a], items)] = (int)r[d];
                        }
                        break;

                    // Memory: the check of the array is the check of the standard, because e is less than 2^33 and a word has 4 bytes.
                    case 0x28:
                    case 0x2A:
                    case 0x34:
                        {
                            long e = (uint)r[a] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if ((e & 3) != 0)
                                At(f, pc);
                            r[d] = (e & 3) == 0 ? Memory.At(m, e) : (int)Memory.Get(m, e, 4);
                        }
                        break;
                    case 0x35:
                        {
                            long e = (uint)r[a] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if ((e & 3) != 0)
                                At(f, pc);
                            r[d] = (uint)((e & 3) == 0 ? Memory.At(m, e) : (int)Memory.Get(m, e, 4));
                        }
                        break;
                    case 0x29:
                    case 0x2B:
                        {
                            long e = (uint)r[a] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if (Memory.IsSplit(e))
                                At(f, pc);
                            r[d] = Memory.AtLong(m, e);
                        }
                        break;
                    case 0x2C:
                    case 0x30:
                        {
                            long e = (uint)r[a] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            r[d] = (sbyte)(Memory.At(m, e) >> ((int)e << 3));
                        }
                        break;
                    case 0x2D:
                    case 0x31:
                        {
                            long e = (uint)r[a] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            r[d] = (byte)(Memory.At(m, e) >> ((int)e << 3));
                        }
                        break;
                    case 0x2E:
                    case 0x32:
                        {
                            long e = (uint)r[a] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if ((e & 3) == 3)
                                At(f, pc);
                            r[d] = (short)((e & 3) == 3 ? (int)Memory.Get(m, e, 2) : Memory.At(m, e) >> ((int)e << 3));
                        }
                        break;
                    case 0x2F:
                    case 0x33:
                        {
                            long e = (uint)r[a] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if ((e & 3) == 3)
                                At(f, pc);
                            r[d] = (ushort)((e & 3) == 3 ? (int)Memory.Get(m, e, 2) : Memory.At(m, e) >> ((int)e << 3));
                        }
                        break;
                    case 0x36:
                    case 0x38:
                    case 0x3E:
                        {
                            long e = (uint)r[a] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            int x = (int)r[d];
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
                            long e = (uint)r[a] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if (Memory.IsSplit(e))
                                At(f, pc);
                            Memory.ToLong(m, e, r[d]);
                        }
                        break;
                    case 0x3A:
                    case 0x3C:
                        {
                            long e = (uint)r[a] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            int k = (int)e << 3 & 31;
                            ref int w = ref Memory.To(m, e);
                            w = w & ~(0xFF << k) | ((int)r[d] & 0xFF) << k;
                        }
                        break;
                    case 0x3B:
                    case 0x3D:
                        {
                            long e = (uint)r[a] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            int k = (int)e << 3 & 31,
                                x = (int)r[d];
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
                        m = ((Memory)f.Home.Items[2][(int)(i >> 32)]).Words;
                        break;
                    case Op.MemorySize:
                        r[d] = ((Memory)f.Home.Items[2][(int)(i >> 32)]).Pages;
                        break;
#else
                    case Op.MemorySize:
                        r[d] = f.Home.Main.Pages;
                        break;
#endif
                    case Op.MemoryGrow:
                        At(f, pc);
                        r[d] = Grow(f.Home, (int)(i >> 32), r[a]);
                        m = f.Home.Main.Words;
                        break;

                    case 0x45:
                        r[d] = (int)r[a] == 0 ? 1 : 0;
                        break;
                    case 0x46:
                        r[d] = (int)r[a] == (int)r[(int)(i >> 32) & Cell.Most] ? 1 : 0;
                        break;
                    case 0x47:
                        r[d] = (int)r[a] != (int)r[(int)(i >> 32) & Cell.Most] ? 1 : 0;
                        break;
                    case 0x48:
                        r[d] = (int)r[a] < (int)r[(int)(i >> 32) & Cell.Most] ? 1 : 0;
                        break;
                    case 0x49:
                        r[d] = (uint)r[a] < (uint)r[(int)(i >> 32) & Cell.Most] ? 1 : 0;
                        break;
                    case 0x4C:
                        r[d] = (int)r[a] <= (int)r[(int)(i >> 32) & Cell.Most] ? 1 : 0;
                        break;
                    case 0x4D:
                        r[d] = (uint)r[a] <= (uint)r[(int)(i >> 32) & Cell.Most] ? 1 : 0;
                        break;
                    case 0x50:
                        r[d] = r[a] == 0 ? 1 : 0;
                        break;
                    case 0x51:
                        r[d] = r[a] == r[(int)(i >> 32) & Cell.Most] ? 1 : 0;
                        break;
                    case 0x52:
                        r[d] = r[a] != r[(int)(i >> 32) & Cell.Most] ? 1 : 0;
                        break;
                    case 0x53:
                        r[d] = r[a] < r[(int)(i >> 32) & Cell.Most] ? 1 : 0;
                        break;
                    case 0x54:
                        r[d] = (ulong)r[a] < (ulong)r[(int)(i >> 32) & Cell.Most] ? 1 : 0;
                        break;
                    case 0x57:
                        r[d] = r[a] <= r[(int)(i >> 32) & Cell.Most] ? 1 : 0;
                        break;
                    case 0x58:
                        r[d] = (ulong)r[a] <= (ulong)r[(int)(i >> 32) & Cell.Most] ? 1 : 0;
                        break;
                    case 0x5B:
                        r[d] = Bits.Float(r[a]) == Bits.Float(r[(int)(i >> 32) & Cell.Most]) ? 1 : 0;
                        break;
                    case 0x5C:
                        r[d] = Bits.Float(r[a]) != Bits.Float(r[(int)(i >> 32) & Cell.Most]) ? 1 : 0;
                        break;
                    case 0x5D:
                        r[d] = Bits.Float(r[a]) < Bits.Float(r[(int)(i >> 32) & Cell.Most]) ? 1 : 0;
                        break;
                    case 0x5F:
                        r[d] = Bits.Float(r[a]) <= Bits.Float(r[(int)(i >> 32) & Cell.Most]) ? 1 : 0;
                        break;
                    case 0x61:
                        r[d] = Bits.Double(r[a]) == Bits.Double(r[(int)(i >> 32) & Cell.Most]) ? 1 : 0;
                        break;
                    case 0x62:
                        r[d] = Bits.Double(r[a]) != Bits.Double(r[(int)(i >> 32) & Cell.Most]) ? 1 : 0;
                        break;
                    case 0x63:
                        r[d] = Bits.Double(r[a]) < Bits.Double(r[(int)(i >> 32) & Cell.Most]) ? 1 : 0;
                        break;
                    case 0x65:
                        r[d] = Bits.Double(r[a]) <= Bits.Double(r[(int)(i >> 32) & Cell.Most]) ? 1 : 0;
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
                    case Op.Saturated + 0:
                    case Op.Saturated + 1:
                    case Op.Saturated + 2:
                    case Op.Saturated + 3:
                    case Op.Saturated + 4:
                    case Op.Saturated + 5:
                    case Op.Saturated + 6:
                    case Op.Saturated + 7:
                        At(f, pc);
                        r[d] = Numerics.Rare(i, r[a], r[(int)(i >> 32) & Cell.Most]);
                        break;
                    case 0x6A:
                        r[d] = (int)r[a] + (int)r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x6B:
                        r[d] = (int)r[a] - (int)r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x6C:
                        r[d] = (int)r[a] * (int)r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x71:
                    case 0x83:
                        r[d] = r[a] & r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x72:
                    case 0x84:
                        r[d] = r[a] | r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x73:
                    case 0x85:
                        r[d] = r[a] ^ r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x74:
                        r[d] = (int)r[a] << (int)r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x75:
                        r[d] = (int)r[a] >> (int)r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x76:
                        r[d] = (int)((uint)r[a] >> (int)r[(int)(i >> 32) & Cell.Most]);
                        break;
                    case 0x77:
                        {
                            uint x = (uint)r[a];
                            int k = (int)r[(int)(i >> 32) & Cell.Most] & 31;
                            r[d] = (int)(x << k | x >> (32 - k & 31));
                        }
                        break;
                    case 0x7C:
                        r[d] = r[a] + r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x7D:
                        r[d] = r[a] - r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x7E:
                        r[d] = r[a] * r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x86:
                        r[d] = r[a] << (int)r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x87:
                        r[d] = r[a] >> (int)r[(int)(i >> 32) & Cell.Most];
                        break;
                    case 0x88:
                        r[d] = (long)((ulong)r[a] >> (int)r[(int)(i >> 32) & Cell.Most]);
                        break;
                    case 0x89:
                        {
                            ulong x = (ulong)r[a];
                            int k = (int)r[(int)(i >> 32) & Cell.Most] & 63;
                            r[d] = (long)(x << k | x >> (64 - k & 63));
                        }
                        break;
                    case 0x8B:
                        r[d] = (int)r[a] & 0x7FFFFFFF;
                        break;
                    case 0x8C:
                        r[d] = (int)r[a] ^ int.MinValue;
                        break;
                    case 0x91:
                        r[d] = Bits.Of((float)Math.Sqrt(Bits.Float(r[a])));
                        break;
                    case 0x92:
                        r[d] = Bits.Of((float)(Bits.Float(r[a]) + Bits.Float(r[(int)(i >> 32) & Cell.Most])));
                        break;
                    case 0x93:
                        r[d] = Bits.Of((float)(Bits.Float(r[a]) - Bits.Float(r[(int)(i >> 32) & Cell.Most])));
                        break;
                    case 0x94:
                        r[d] = Bits.Of((float)(Bits.Float(r[a]) * Bits.Float(r[(int)(i >> 32) & Cell.Most])));
                        break;
                    case 0x95:
                        r[d] = Bits.Of((float)(Bits.Float(r[a]) / Bits.Float(r[(int)(i >> 32) & Cell.Most])));
                        break;
                    case 0x99:
                        r[d] = r[a] & long.MaxValue;
                        break;
                    case 0x9A:
                        r[d] = r[a] ^ long.MinValue;
                        break;
                    case 0x9F:
                        r[d] = Bits.Of(Math.Sqrt(Bits.Double(r[a])));
                        break;
                    case 0xA0:
                        r[d] = Bits.Of(Bits.Double(r[a]) + Bits.Double(r[(int)(i >> 32) & Cell.Most]));
                        break;
                    case 0xA1:
                        r[d] = Bits.Of(Bits.Double(r[a]) - Bits.Double(r[(int)(i >> 32) & Cell.Most]));
                        break;
                    case 0xA2:
                        r[d] = Bits.Of(Bits.Double(r[a]) * Bits.Double(r[(int)(i >> 32) & Cell.Most]));
                        break;
                    case 0xA3:
                        r[d] = Bits.Of(Bits.Double(r[a]) / Bits.Double(r[(int)(i >> 32) & Cell.Most]));
                        break;
                    case 0xAC:
                    case 0xC4:
                        r[d] = (int)r[a];
                        break;
                    case 0xAD:
                        r[d] = (uint)r[a];
                        break;
                    case 0xB2:
                        r[d] = Bits.Of((float)(int)r[a]);
                        break;
                    case 0xB3:
                        r[d] = Bits.Of((float)(long)(uint)r[a]);
                        break;
                    case 0xB6:
                        r[d] = Bits.Of((float)Bits.Double(r[a]));
                        break;
                    case 0xB7:
                        r[d] = Bits.Of((double)(int)r[a]);
                        break;
                    case 0xB8:
                        r[d] = Bits.Of((double)(uint)r[a]);
                        break;
                    case 0xBB:
                        r[d] = Bits.Of((double)Bits.Float(r[a]));
                        break;
                    case 0xC0:
                    case 0xC2:
                        r[d] = (sbyte)r[a];
                        break;
                    case 0xC1:
                    case 0xC3:
                        r[d] = (short)r[a];
                        break;

                    case Op.BrIfCompare + 0:
                        if ((int)r[d] == (int)r[a])
                        {
                            a = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 1:
                        if ((int)r[d] != (int)r[a])
                        {
                            a = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 2:
                        if ((int)r[d] < (int)r[a])
                        {
                            a = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 3:
                        if ((uint)r[d] < (uint)r[a])
                        {
                            a = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 4:
                        if ((int)r[d] <= (int)r[a])
                        {
                            a = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 5:
                        if ((uint)r[d] <= (uint)r[a])
                        {
                            a = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 0:
                        if ((int)r[a] == (short)(i >> 32))
                        {
                            a = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 1:
                        if ((int)r[a] != (short)(i >> 32))
                        {
                            a = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 2:
                        if ((int)r[a] < (short)(i >> 32))
                        {
                            a = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 3:
                        if ((uint)r[a] < (uint)(short)(i >> 32))
                        {
                            a = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 4:
                        if ((int)r[a] >= (short)(i >> 32))
                        {
                            a = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 5:
                        if ((uint)r[a] >= (uint)(short)(i >> 32))
                        {
                            a = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.AddConst:
                        r[d] = (int)r[a] + (int)(i >> 32);
                        break;
                    case Op.ShlConst:
                        r[d] = (int)r[a] << (int)(i >> 32);
                        break;
                    case Op.ShrSConst:
                        r[d] = (int)r[a] >> (int)(i >> 32);
                        break;
                    case Op.ShrUConst:
                        r[d] = (int)((uint)r[a] >> (int)(i >> 32));
                        break;
                    case Op.AndConst:
                        r[d] = (int)r[a] & (int)(i >> 32);
                        break;
                    default:
                        pc = Rare(pc, fp, f, m);
                        a = 0;
                        goto Taken;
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
            Ins i = Cell.Read(f.Code, pc),
                more = Cell.More(f.Code, pc + 1);
            long[] s = Stack;
            At(f, pc++);
            switch (i.Op)
            {
                // Of a function with more registers than the window.
                case Op.CopyRange:
                    Array.Copy(s, fp + i.A, s, fp + i.D, i.B);
                    Fuel -= i.B >> 2;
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

#if !WASM_NO_GC
                case Op.BrOnCast:
                    if (Is((int)s[fp + i.A], i.B))
                    {
                        // The length counts from the second cell.
                        Fuel += i.D - 1;
                        pc += i.D - 1;
                    }
                    break;
                case Op.BrOnCastFail:
                    if (!Is((int)s[fp + i.A], i.B))
                    {
                        // The length counts from the second cell.
                        Fuel += i.D - 1;
                        pc += i.D - 1;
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
                case Op.NotNull:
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
                default:
#if WASM_ATOMICS
                    if (i.Op >= Op.Atomic && i.Op < Op.AtomicEnd)
                    {
                        Atomic(ref i, fp, f.Home, m);
                        break;
                    }
#endif
                    if (i.Op >= Op.MemoryInit && i.Op <= Op.MemoryDiscard)
                    {
                        Range(i.Op, i.D, fp + i.A, i.B, f.Home);
                        break;
                    }
#if !WASM_NO_GC
                    if (i.Op >= Op.StructNew && i.Op < Op.FirstSimd)
                        return Objects(ref i, ref more, fp, f) ? pc + 2 : pc;
#endif
#if !WASM_NO_SIMD
                    if (i.Op >= Op.FirstSimd)
                    {
                        Simd(ref i, fp, m, ref more);
                        return i.Op >= Op.TwoInstructions ? pc + 2 : pc;
                    }
#endif
                    Fail.Invalid("an operation that is not known");
                    break;
            }
            return pc;
        }
    }
}
