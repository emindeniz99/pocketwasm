using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace PocketWasm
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
            if (!Pay(steps))
                Fail.Limit(Fail.NoFuel);
        }

        // At a loop or a call without fuel. Run returns behind it, and does not ask whether it has to: a call here from which the loop goes on would cost each instruction a sixth of its speed.
        void Stop(Function f, int pc, int fp)
        {
            if ((uint)pc >= (uint)f.Code.Length)
                Fail.Trap("a jump out of the code");
#if !WASM_NO_PAUSE
            if (CanStop)
            {
                Pause(f, pc, fp);
                return;
            }
#endif
            // The place in a loop is its first instruction. The one before it is not in the loop.
            At(f, pc + 1);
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
            KeptCode kept = f.Home.Kept;
            FunctionCode made = kept == null ? null : Volatile.Read(ref kept.All[f.Number]);
            if (made != null)
            {
                Spend(made.Steps);
                Charge(made.Code.Length * 8L, "code");
                f.Take(made);
                return;
            }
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
#if WASM_COMPILED || WASM_BROWSER
            // One that runs as C#, or in the browser, needs no cells.
            if (f.Code == null && f.Host == null)
#else
            if (f.Code == null)
#endif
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
                size = op == Op.TableGrow || With.Memories && op == Op.MemoryDiscard ? from : (uint)s[at + 2];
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

        // The main loop ended because the registers have another place now, and has to go on with the function at depth.
        bool again;

        // Runs a function.
        void Turns(Function f, int at)
        {
            int bottom = depth;
            Run(f, at);
            Further(at, bottom);
        }

        // What the main loop leaves to others, for a comparison there costs each instruction: a function of C#, and registers that grew.
        void Further(int at, int bottom)
        {
            while (again || handed != null)
            {
                Function f = Functions[frames[depth * 3]];
                if (handed != null)
                {
                    Function to = handed;
                    handed = null;
                    int pc = frames[depth * 3 + 1],
                        fp = frames[depth * 3 + 2];
                    if (Called(to, handedAt, f, pc, fp, bottom))
                    {
#if !WASM_NO_TAIL_CALLS
                        // Its function is over.
                        if (pc == 0)
                        {
                            if (depth == bottom)
                                return;
                            depth--;
                        }
                        else
#endif
                            Stay(f, pc, fp);
                    }
#if !WASM_NO_PAUSE
                    else if (Waits)
                    {
                        again = false;
                        // After a tail call the function is over, so its caller goes on when the result is there.
                        if (!With.TailCalls || pc > 0)
                            Pause(f, pc, fp);
                        return;
                    }
#endif
                    Fuel -= pc;
                }
                again = false;
                Fuel++;
                // No steps below 0 come here, or Enter would stop behind a call: CallHost and Begin see to that.
                GoOn(f, at, bottom);
            }
        }

        // Whether the main loop ends after a function of C# that did not just return: it waits, or the registers grew.
        [MethodImpl(MethodImplOptions.NoInlining)]
        bool Leaves(Function f, int pc, int fp)
        {
#if !WASM_NO_PAUSE
            if (Waits)
            {
                again = false;
                Pause(f, pc, fp);
                return true;
            }
#endif
            if (again)
                Fuel -= pc;
            return again;
        }

        // f: any function of a module.
        void GoOn(Function f, int at, int bottom)
        {
            floor = bottom;
            Run(f.Home.On = f.Home.On ?? new Function(this, f.Home, f.Type), at);
        }

        // The main loop. Phones have LoopTwice.cs in its place, which tools/twice.py makes from this one: run it after each change here. WASM_SECOND_SWITCH gives that one to every build, for tests, and WASM_NO_SECOND_SWITCH to none.
#if !WASM_NO_SECOND_SWITCH && (WASM_SECOND_SWITCH || (UNITY_ANDROID || UNITY_IOS || UNITY_TVOS || UNITY_VISIONOS) && !UNITY_EDITOR)
#else
        void Run(Function to, int at)
        {
            int bottom = depth,
                pc = 0,
                fp;
            long[] s = Stack;
            Function f;
            long[] c;
            Span<long> r = default;
            // How far a jump goes.
            int go;
            // Where a load of 32 bits reads.
            long place;
            // The words of memory 0.
            var m = NoWords.List;

            goto Enter;

            // The function at depth goes on.
            Resume:
            {
                var frame = new Span<int>(frames, depth * 3, 3);
                f = Functions[frame[0]];
                Fuel += frame[1] - pc;
                pc = frame[1];
                fp = frame[2];
                c = f.Code;
                r = new Span<long>(s, fp, Cell.Window);
                m = f.Main.Words;
#if WASM_PROFILE
                Count(f, Fuel - pc);
#endif
            }
            goto Go;

            Enter:
            f = to;
            fp = at;
            Fuel -= pc;
            pc = 0;
            // Rare, also for a function without code: from here on registers are not clean. The loop must not go on behind a call here, so what Begin did comes back over the frame. Against a field alone, and not the length of the array, clang gives the memory no register of the processor, and each instruction takes a quarter longer.
            if (fp + f.Frame > s.Length - unclean)
            {
                if (!Begin(f, fp))
                    return;
                goto Resume;
            }
#if WASM_PROFILE
            Count(f, Fuel);
#endif
            c = f.Code;
            for (int k = f.Given; k < f.Locals; k++)
                s[fp + k] = 0;
            long[] constants = f.Constants;
            if (constants != null)
                for (int k = 0; k < constants.Length; k++)
                    s[fp + f.Locals - Compiler.MostKept + k] = constants[k];
#if !WASM_NO_SIMD
            if (f.Wide)
                Array.Clear(High(), fp + f.Type.Params.Length, f.Locals - f.Type.Params.Length);
#endif
            r = new Span<long>(s, fp, Cell.Window);
            m = f.Main.Words;
            if ((Fuel -= f.Cost) < 0)
            {
                Stop(f, 0, fp);
                return;
            }

            Go:
            // Cell.At needs it, also that c is not null.
            if ((uint)pc >= (uint)c.Length)
            {
                Stop(f, pc, fp);
                return;
            }
            for (; ; )
            {
                long i = Cell.At(c, pc++);
                // The first and the last number of 8 bits have cases of their own, so clang needs no comparison before the jump. And no case is empty: then clang writes the way to the next cell behind each case for x64, and the processor can guess each of these jumps by itself.
                switch ((byte)i)
                {
                    case Op.Unreachable:
                        Trap(f, pc, Dead());
                        return;
                    case Op.Br:
                        go = (int)(i >> 32);
                        Taken:
                        Fuel += go;
                        pc += go;
                        // Each loop goes through here, through a table of jumps or through Rare. Cell.At needs the second comparison.
                        if (Fuel < pc || (uint)pc >= (uint)c.Length)
                        {
                            // A jump forward is no loop. See Look. A wrong length can bring pc below 0, so without a sign here too.
                            if (go >= 0 && (uint)pc < (uint)c.Length)
                                break;
                            Stop(f, pc, fp);
                            return;
                        }
                        break;
                    case Op.BrIf:
                        if ((int)r[Cell.A(i)] != 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfNot:
                        if ((int)r[Cell.A(i)] == 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrTable:
                        {
                            uint k = (uint)((int)r[Cell.A(i)] + ((int)i << 12 >> 20));
                            go = (int)(k < (uint)(i >> 32) ? k : (uint)(i >> 32));
                            go += 1 + (int)(c[pc + go] >> 32);
                        }
                        goto Taken;
                    case Op.GlobalSetReturn:
                        Globals[Cell.D(i)] = (int)r[Cell.A(i)] + (short)(i >> 32);
                        r[0] = r[(int)(i >> 48) & Cell.Most];
                        goto Return;
                    case Op.Return:
                        r[0] = r[Cell.A(i)];
                        Return:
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
                    case Op.GoOn:
                        bottom = floor;
                        goto Resume;
                    case Op.CallIndirect:
                        at = fp + (int)(c[pc++] >> 32);
                        to = Indirect((int)(i >> 32), r[Cell.A(i)], f, pc);
                        goto Call;
                    case Op.CallCopy:
                        r[(int)(i >> 52) & Cell.Most] = r[Cell.A(i)];
                        at = fp + Cell.D(i);
                        to = Functions[(int)(i >> 32) & 0xFFFFF];
                        goto Call;
                    case Op.Call:
                        at = fp + (int)((uint)i >> 8);
                        to = Functions[(int)(i >> 32)];
                        Call:
                        if (to.Host != null)
                        {
                            if (level > Near)
                            {
                                Hand(to, at, f, pc, fp);
                                return;
                            }
                            if (!Called(to, at, f, pc, fp, bottom))
                            {
                                if (Leaves(f, pc, fp))
                                    return;
                                goto Resume;
                            }
                            // It may have called a module that made its memory grow, or made another instance.
                            m = f.Main.Words;
                            goto Look;
                        }

                        {
                            if (depth == deep)
                            {
                                Deeper(f, pc, fp, to, at);
                                return;
                            }
                            var frame = new Span<int>(frames, depth++ * 3, 3);
                            frame[0] = f.Address;
                            frame[1] = pc;
                            frame[2] = fp;
                        }
                        goto Enter;
#if !WASM_NO_FUNCTION_REFERENCES
                    case Op.CallRef:
                        at = fp + (int)(i >> 32);
                        to = Referred(r[Cell.A(i)], f, pc);
                        goto Call;
#if !WASM_NO_TAIL_CALLS
                    case Op.ReturnCallRef:
                        at = fp + (int)(i >> 32);
                        to = Referred(r[Cell.A(i)], f, pc);
                        goto TailCall;
#endif
#endif
#if !WASM_NO_TAIL_CALLS
                    case Op.ReturnCallIndirect:
                        at = fp + (int)(c[pc++] >> 32);
                        to = Indirect((int)(i >> 32), r[Cell.A(i)], f, pc);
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
                        Hand(to, at, f, 0, fp);
                        return;
#endif
#if !WASM_NO_STACKS
                    case Op.StackResume:
                    case Op.StackSuspend:
                        if (!Turn((byte)i, f, pc, fp, bottom))
                            return;
                        goto Resume;
#endif
#if WASM_SWITCHING
                    case Op.Switching:
                        to = Switching(f, ++pc, fp, bottom);
                        // Put of the resumed values may have grown the registers.
                        s = Stack;
                        if (to == null)
                            goto Resume;
                        at = entry;
                        if ((uint)i >> 8 == Op.Resume)
                            goto Call;
                        if (to.Host != null)
                            Fail.Trap("a switch to a function of C#");
                        goto Enter;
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
                                    : Again((int)r[Cell.A(i)]),
                                bottom
                            );
                        }
                        goto Resume;
#endif
                    case Op.Select:
                        r[Cell.D(i)] = (int)r[Cell.E(i)] != 0 ? r[Cell.A(i)] : r[Cell.B(i)];
                        break;
                    case Op.Copy:
                        r[Cell.D(i)] = r[Cell.A(i)];
                        break;
                    case Op.CopyTwo:
                        r[Cell.D(i)] = r[Cell.A(i)];
                        r[Cell.E(i)] = r[Cell.B(i)];
                        break;
                    case Op.CopyRange:
                        Array.Copy(s, fp + Cell.A(i), s, fp + Cell.D(i), (int)(i >> 32));
                        Fuel -= (int)(i >> 32) >> 2;
                        break;
                    case Op.Const:
                        r[Cell.D(i)] = (int)(i >> 32);
                        break;
                    case Op.ConstHigh:
                        r[Cell.D(i)] = i >> 32 << 32;
                        break;
                    case Op.ConstLong:
                        r[Cell.D(i)] = c[pc++];
                        goto Look;
                    case Op.CopyIn:
                        r[Cell.D(i)] = s[fp + (int)(i >> 32)];
                        break;
                    case Op.CopyOut:
                        s[fp + (int)(i >> 32)] = r[Cell.A(i)];
                        break;
                    case Op.GlobalGet:
                        r[Cell.D(i)] = Globals[(int)(i >> 32)];
                        break;
                    case Op.GlobalGetAdd:
                        r[Cell.D(i)] = (int)Globals[Cell.A(i)] + (int)(i >> 32);
                        break;
                    case Op.GlobalMove:
                        r[Cell.D(i)] = Globals[Cell.A(i)] = (int)Globals[Cell.A(i)] + (int)(i >> 32);
                        break;
                    case Op.GlobalSetAdd:
                        Globals[Cell.D(i)] = (int)r[Cell.A(i)] + (int)(i >> 32);
                        break;
                    case Op.GlobalSet:
                        Globals[(int)(i >> 32)] = r[Cell.A(i)];
                        break;
                    case Op.TableGet:
                        {
                            At(f, pc);
                            int[] items = tables[(int)(i >> 32)].Items;
                            r[Cell.D(i)] = items[Element(r[Cell.A(i)], items)];
                        }
                        break;
                    case Op.TableSet:
                        {
                            At(f, pc);
                            int[] items = tables[(int)(i >> 32)].Items;
                            items[Element(r[Cell.A(i)], items)] = (int)r[Cell.D(i)];
                        }
                        break;

                    // Memory: the check of the array is the check of the standard, because e is less than 2^33 and a word has 4 bytes.
                    case 0x28:
                    case 0x2A:
                    case 0x34:
                        place = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                        if (Memory.IsOutside(m, place))
                            goto Outside;
                        if ((place & 3) != 0)
                            goto Apart;
                        r[Cell.D(i)] = Memory.At(m, place);
                        break;
                    // Joined with the sum before them. It has 32 bits, and no offset can come to it.
                    case Op.LoadSum:
                        place = (uint)((int)r[Cell.A(i)] + (int)(i >> 32));
                        if (Memory.IsOutside(m, place))
                            goto Outside;
                        if ((place & 3) != 0)
                            goto Apart;
                        r[Cell.D(i)] = Memory.At(m, place);
                        break;
                    case Op.LoadSumLong:
                        {
                            long e = (uint)((int)r[Cell.A(i)] + (int)(i >> 32));
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if (Memory.IsSplit(e))
                                At(f, pc);
                            r[Cell.D(i)] = Memory.AtLong(m, e);
                        }
                        break;
                    case Op.LoadSumByte:
                        {
                            long e = (uint)((int)r[Cell.A(i)] + (int)(i >> 32));
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            r[Cell.D(i)] = (byte)(Memory.At(m, e) >> ((int)e << 3));
                        }
                        break;
                    case Op.LoadShifted:
                        place = (uint)((int)r[Cell.A(i)] + ((int)r[Cell.B(i)] << Cell.E(i)));
                        if (Memory.IsOutside(m, place))
                            goto Outside;
                        if ((place & 3) != 0)
                            goto Apart;
                        r[Cell.D(i)] = Memory.At(m, place);
                        break;
                    case Op.LoadShiftedLong:
                        {
                            long e = (uint)((int)r[Cell.A(i)] + ((int)r[Cell.B(i)] << Cell.E(i)));
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if (Memory.IsSplit(e))
                                At(f, pc);
                            r[Cell.D(i)] = Memory.AtLong(m, e);
                        }
                        break;
                    case Op.LoadShiftedShort:
                        {
                            long e = (uint)((int)r[Cell.A(i)] + ((int)r[Cell.B(i)] << Cell.E(i)));
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if ((e & 3) == 3)
                                At(f, pc);
                            r[Cell.D(i)] = (ushort)(
                                (e & 3) == 3 ? (int)Memory.Get(m, e, 2) : Memory.At(m, e) >> ((int)e << 3)
                            );
                        }
                        break;
                    // From a table of words: the register is the number in it.
                    case Op.LoadWord:
                        place = (uint)((int)r[Cell.A(i)] << 2) + (long)(uint)(i >> 32);
                        if (Memory.IsOutside(m, place))
                            goto Outside;
                        if ((place & 3) != 0)
                            goto Apart;
                        r[Cell.D(i)] = Memory.At(m, place);
                        break;
                        // The number stands in two words. Not in the cases above: then clang jumps twice in each of them.
                        Apart:
                        At(f, pc);
                        r[Cell.D(i)] = (int)Memory.Get(m, place, 4);
                        break;
                    case 0x35:
                        {
                            long e = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if ((e & 3) != 0)
                                At(f, pc);
                            r[Cell.D(i)] = (uint)((e & 3) == 0 ? Memory.At(m, e) : (int)Memory.Get(m, e, 4));
                        }
                        break;
                    case 0x29:
                    case 0x2B:
                        {
                            long e = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if (Memory.IsSplit(e))
                                At(f, pc);
                            r[Cell.D(i)] = Memory.AtLong(m, e);
                        }
                        break;
                    case 0x2C:
                    case 0x30:
                        {
                            long e = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            r[Cell.D(i)] = (sbyte)(Memory.At(m, e) >> ((int)e << 3));
                        }
                        break;
                    case 0x2D:
                    case 0x31:
                        {
                            long e = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            r[Cell.D(i)] = (byte)(Memory.At(m, e) >> ((int)e << 3));
                        }
                        break;
                    case 0x2E:
                    case 0x32:
                        {
                            long e = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if ((e & 3) == 3)
                                At(f, pc);
                            r[Cell.D(i)] = (short)(
                                (e & 3) == 3 ? (int)Memory.Get(m, e, 2) : Memory.At(m, e) >> ((int)e << 3)
                            );
                        }
                        break;
                    case 0x2F:
                    case 0x33:
                        {
                            long e = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if ((e & 3) == 3)
                                At(f, pc);
                            r[Cell.D(i)] = (ushort)(
                                (e & 3) == 3 ? (int)Memory.Get(m, e, 2) : Memory.At(m, e) >> ((int)e << 3)
                            );
                        }
                        break;
                    case 0x36:
                    case 0x38:
                    case 0x3E:
                        {
                            long e = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            int x = (int)r[Cell.D(i)];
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
                            long e = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            if (Memory.IsSplit(e))
                                At(f, pc);
                            Memory.ToLong(m, e, r[Cell.D(i)]);
                        }
                        break;
                    case 0x3A:
                    case 0x3C:
                        {
                            long e = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            int k = (int)e << 3 & 31;
                            ref int w = ref Memory.To(m, e);
                            w = w & ~(0xFF << k) | ((int)r[Cell.D(i)] & 0xFF) << k;
                        }
                        break;
                    case 0x3B:
                    case 0x3D:
                        {
                            long e = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            int k = (int)e << 3 & 31,
                                x = (int)r[Cell.D(i)];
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
                        r[Cell.D(i)] = ((Memory)f.Home.Items[2][(int)(i >> 32)]).Pages;
                        break;
#else
                    case Op.MemorySize:
                        r[Cell.D(i)] = f.Home.Main.Pages;
                        break;
#endif
                    case Op.MemoryGrow:
                        At(f, pc);
                        r[Cell.D(i)] = Grow(f.Home, (int)(i >> 32), r[Cell.A(i)]);
                        m = f.Main.Words;
                        break;

                    case 0x45:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] == 0 ? 1 : 0;
                        break;
                    case 0x46:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] == (int)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x47:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] != (int)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x48:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] < (int)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x49:
                        r[Cell.D(i)] = (uint)r[Cell.A(i)] < (uint)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x4C:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] <= (int)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x4D:
                        r[Cell.D(i)] = (uint)r[Cell.A(i)] <= (uint)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x50:
                        r[Cell.D(i)] = r[Cell.A(i)] == 0 ? 1 : 0;
                        break;
                    case 0x51:
                        r[Cell.D(i)] = r[Cell.A(i)] == r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x52:
                        r[Cell.D(i)] = r[Cell.A(i)] != r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x53:
                        r[Cell.D(i)] = r[Cell.A(i)] < r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x54:
                        r[Cell.D(i)] = (ulong)r[Cell.A(i)] < (ulong)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x57:
                        r[Cell.D(i)] = r[Cell.A(i)] <= r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x58:
                        r[Cell.D(i)] = (ulong)r[Cell.A(i)] <= (ulong)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x5B:
                        r[Cell.D(i)] = Bits.Float(r[Cell.A(i)]) == Bits.Float(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x5C:
                        r[Cell.D(i)] = Bits.Float(r[Cell.A(i)]) != Bits.Float(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x5D:
                        r[Cell.D(i)] = Bits.Float(r[Cell.A(i)]) < Bits.Float(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x5F:
                        r[Cell.D(i)] = Bits.Float(r[Cell.A(i)]) <= Bits.Float(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x61:
                        r[Cell.D(i)] = Bits.Double(r[Cell.A(i)]) == Bits.Double(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x62:
                        r[Cell.D(i)] = Bits.Double(r[Cell.A(i)]) != Bits.Double(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x63:
                        r[Cell.D(i)] = Bits.Double(r[Cell.A(i)]) < Bits.Double(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x65:
                        r[Cell.D(i)] = Bits.Double(r[Cell.A(i)]) <= Bits.Double(r[Cell.B(i)]) ? 1 : 0;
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
                        r[Cell.D(i)] = Numerics.Rare(i, r[Cell.A(i)], r[Cell.B(i)]);
                        break;
                    case 0x6A:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] + (int)r[Cell.B(i)];
                        break;
                    case 0x6B:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] - (int)r[Cell.B(i)];
                        break;
                    case 0x6C:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] * (int)r[Cell.B(i)];
                        break;
                    case 0x71:
                    case 0x83:
                        r[Cell.D(i)] = r[Cell.A(i)] & r[Cell.B(i)];
                        break;
                    case 0x72:
                    case 0x84:
                        r[Cell.D(i)] = r[Cell.A(i)] | r[Cell.B(i)];
                        break;
                    case 0x73:
                    case 0x85:
                        r[Cell.D(i)] = r[Cell.A(i)] ^ r[Cell.B(i)];
                        break;
                    case 0x74:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] << (int)r[Cell.B(i)];
                        break;
                    case 0x75:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] >> (int)r[Cell.B(i)];
                        break;
                    case 0x76:
                        r[Cell.D(i)] = (int)((uint)r[Cell.A(i)] >> (int)r[Cell.B(i)]);
                        break;
                    case 0x77:
                        {
                            uint x = (uint)r[Cell.A(i)];
                            int k = (int)r[Cell.B(i)] & 31;
                            r[Cell.D(i)] = (int)(x << k | x >> (32 - k & 31));
                        }
                        break;
                    case 0x7C:
                        r[Cell.D(i)] = r[Cell.A(i)] + r[Cell.B(i)];
                        break;
                    case 0x7D:
                        r[Cell.D(i)] = r[Cell.A(i)] - r[Cell.B(i)];
                        break;
                    case 0x7E:
                        r[Cell.D(i)] = r[Cell.A(i)] * r[Cell.B(i)];
                        break;
                    case 0x86:
                        r[Cell.D(i)] = r[Cell.A(i)] << (int)r[Cell.B(i)];
                        break;
                    case 0x87:
                        r[Cell.D(i)] = r[Cell.A(i)] >> (int)r[Cell.B(i)];
                        break;
                    case 0x88:
                        r[Cell.D(i)] = (long)((ulong)r[Cell.A(i)] >> (int)r[Cell.B(i)]);
                        break;
                    case 0x89:
                        {
                            ulong x = (ulong)r[Cell.A(i)];
                            int k = (int)r[Cell.B(i)] & 63;
                            r[Cell.D(i)] = (long)(x << k | x >> (64 - k & 63));
                        }
                        break;
                    case 0x8B:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] & 0x7FFFFFFF;
                        break;
                    case 0x8C:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] ^ int.MinValue;
                        break;
                    case 0x91:
                        r[Cell.D(i)] = Bits.Of((float)Math.Sqrt(Bits.Float(r[Cell.A(i)])));
                        break;
                    case 0x92:
                        r[Cell.D(i)] = Bits.Of((float)(Bits.Float(r[Cell.A(i)]) + Bits.Float(r[Cell.B(i)])));
                        break;
                    case 0x93:
                        r[Cell.D(i)] = Bits.Of((float)(Bits.Float(r[Cell.A(i)]) - Bits.Float(r[Cell.B(i)])));
                        break;
                    case 0x94:
                        r[Cell.D(i)] = Bits.Of((float)(Bits.Float(r[Cell.A(i)]) * Bits.Float(r[Cell.B(i)])));
                        break;
                    case 0x95:
                        r[Cell.D(i)] = Bits.Of((float)(Bits.Float(r[Cell.A(i)]) / Bits.Float(r[Cell.B(i)])));
                        break;
                    case 0x99:
                        r[Cell.D(i)] = r[Cell.A(i)] & long.MaxValue;
                        break;
                    case 0x9A:
                        r[Cell.D(i)] = r[Cell.A(i)] ^ long.MinValue;
                        break;
                    case 0x9F:
                        r[Cell.D(i)] = Bits.Of(Math.Sqrt(Bits.Double(r[Cell.A(i)])));
                        break;
                    case 0xA0:
                        r[Cell.D(i)] = Bits.Of(Bits.Double(r[Cell.A(i)]) + Bits.Double(r[Cell.B(i)]));
                        break;
                    case 0xA1:
                        r[Cell.D(i)] = Bits.Of(Bits.Double(r[Cell.A(i)]) - Bits.Double(r[Cell.B(i)]));
                        break;
                    case 0xA2:
                        r[Cell.D(i)] = Bits.Of(Bits.Double(r[Cell.A(i)]) * Bits.Double(r[Cell.B(i)]));
                        break;
                    case 0xA3:
                        r[Cell.D(i)] = Bits.Of(Bits.Double(r[Cell.A(i)]) / Bits.Double(r[Cell.B(i)]));
                        break;
                    case 0xAC:
                    case 0xC4:
                        r[Cell.D(i)] = (int)r[Cell.A(i)];
                        break;
                    case 0xAD:
                        r[Cell.D(i)] = (uint)r[Cell.A(i)];
                        break;
                    case 0xB2:
                        r[Cell.D(i)] = Bits.Of((float)(int)r[Cell.A(i)]);
                        break;
                    case 0xB3:
                        r[Cell.D(i)] = Bits.Of((float)(long)(uint)r[Cell.A(i)]);
                        break;
                    case 0xB6:
                        r[Cell.D(i)] = Bits.Of((float)Bits.Double(r[Cell.A(i)]));
                        break;
                    case 0xB7:
                        r[Cell.D(i)] = Bits.Of((double)(int)r[Cell.A(i)]);
                        break;
                    case 0xB8:
                        r[Cell.D(i)] = Bits.Of((double)(uint)r[Cell.A(i)]);
                        break;
                    case 0xBB:
                        r[Cell.D(i)] = Bits.Of((double)Bits.Float(r[Cell.A(i)]));
                        break;
                    case 0xC0:
                    case 0xC2:
                        r[Cell.D(i)] = (sbyte)r[Cell.A(i)];
                        break;
                    case 0xC1:
                    case 0xC3:
                        r[Cell.D(i)] = (short)r[Cell.A(i)];
                        break;

                    case Op.BrIfCompare + 0:
                        if ((int)r[Cell.D(i)] == (int)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 1:
                        if ((int)r[Cell.D(i)] != (int)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 2:
                        if ((int)r[Cell.D(i)] < (int)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 3:
                        if ((uint)r[Cell.D(i)] < (uint)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 4:
                        if ((int)r[Cell.D(i)] <= (int)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 5:
                        if ((uint)r[Cell.D(i)] <= (uint)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 0:
                        if ((int)r[Cell.A(i)] == (short)(i >> 32))
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 1:
                        if ((int)r[Cell.A(i)] != (short)(i >> 32))
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 2:
                        if ((int)r[Cell.A(i)] < (short)(i >> 32))
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 3:
                        if ((uint)r[Cell.A(i)] < (uint)(short)(i >> 32))
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 4:
                        if ((int)r[Cell.A(i)] >= (short)(i >> 32))
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 5:
                        if ((uint)r[Cell.A(i)] >= (uint)(short)(i >> 32))
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareLong + 0:
                        if (r[Cell.D(i)] == r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareLong + 1:
                        if (r[Cell.D(i)] != r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareLong + 2:
                        if (r[Cell.D(i)] < r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareLong + 3:
                        if ((ulong)r[Cell.D(i)] < (ulong)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareLong + 4:
                        if (r[Cell.D(i)] <= r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareLong + 5:
                        if ((ulong)r[Cell.D(i)] <= (ulong)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfAnd:
                        if (((int)r[Cell.D(i)] & (int)r[Cell.A(i)]) != 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfAnd + 1:
                        if (((int)r[Cell.D(i)] & (int)r[Cell.A(i)]) == 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfAndLong:
                        if ((r[Cell.D(i)] & r[Cell.A(i)]) != 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfAndLong + 1:
                        if ((r[Cell.D(i)] & r[Cell.A(i)]) == 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfAndConst:
                        if (((int)r[Cell.A(i)] & (short)(i >> 32)) != 0)
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfAndConst + 1:
                        if (((int)r[Cell.A(i)] & (short)(i >> 32)) == 0)
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfLong:
                        if (r[Cell.A(i)] != 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfLong + 1:
                        if (r[Cell.A(i)] == 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.AddBr:
                        r[Cell.A(i)] = (int)r[Cell.A(i)] + (short)(i >> 32);
                        go = (short)(i >> 48);
                        goto Taken;
                    case Op.AddConst:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] + (int)(i >> 32);
                        break;
                    case Op.AddShifted:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] + ((int)r[Cell.B(i)] << (int)(i >> 44));
                        break;
                    case Op.ShlConst:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] << (int)(i >> 32);
                        break;
                    case Op.ShrSConst:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] >> (int)(i >> 32);
                        break;
                    case Op.ShrUConst:
                        r[Cell.D(i)] = (int)((uint)r[Cell.A(i)] >> (int)(i >> 32));
                        break;
                    case Op.AndConst:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] & (int)(i >> 32);
                        break;
                    default:
                        go = Rare(pc, fp, f, m);
                        if (go < 0)
                        {
                            // A cast that jumps.
                            go = ~go - pc;
                            goto Taken;
                        }
                        pc = go;
                        // Cell.At needs it. Nothing stops here for want of fuel: a module may rely on that a run ends only at a loop or a call, and C# may look at it then.
                        Look:
                        if ((uint)pc >= (uint)c.Length)
                        {
                            Stop(f, pc, fp);
                            return;
                        }
                        break;
                }
            }
            Outside:
            Trap(f, pc, "out of bounds memory access");
        }
#endif

        // The operations of the parts, all behind one call: each further place in the loop that calls something, a register more there or the address of i costs each instruction of each module. Gives the next place, or ~ of it when that is a jump.
        [MethodImpl(MethodImplOptions.NoInlining)]
#if !WASM_NO_PIECES
        int Rare(int pc, int fp, Function f, int[][] m)
#else
        int Rare(int pc, int fp, Function f, int[] m)
#endif
        {
            Ins i = Cell.Read(f.Code, pc);
#if !WASM_NO_SIMD || !WASM_NO_GC
            Ins more = Cell.More(f.Code, pc + 1);
#endif
            long[] s = Stack;
            At(f, pc);
            pc++;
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
                        return ~(pc + i.D - 1);
                    }
                    break;
                case Op.BrOnCastFail:
                    if (!Is((int)s[fp + i.A], i.B))
                    {
                        // The length counts from the second cell.
                        return ~(pc + i.D - 1);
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
