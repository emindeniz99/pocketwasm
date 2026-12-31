// Made by tools/twice.py from Store.Run in Interpreter.cs: the same loop, with the switch once more behind the 8 most common cells. Do not change it here: change Interpreter.cs and run tools/twice.py.
#if !WASM_NO_SECOND_SWITCH && (WASM_SECOND_SWITCH || (UNITY_ANDROID || UNITY_IOS || UNITY_TVOS || UNITY_VISIONOS) && !UNITY_EDITOR)
using System;

namespace PocketWasm
{
    sealed partial class Store
    {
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
            long i;
            for (; ; )
            {
                i = Cell.At(c, pc++);
                // The first and the last number of 8 bits have cases of their own, so clang needs no comparison before the jump. And no case is empty: then clang writes the way to the next cell behind each case for x64, and the processor can guess each of these jumps by itself.
                switch ((byte)i)
                {
                    case Op.Unreachable:
                        LOp_Unreachable:
                        Trap(f, pc, Dead());
                        return;
                    case Op.Br:
                        LOp_Br:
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
                        LOp_BrIf:
                        if ((int)r[Cell.A(i)] != 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfNot:
                        LOp_BrIfNot:
                        if ((int)r[Cell.A(i)] == 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        i = Cell.At(c, pc++);
                        switch ((byte)i)
                        {
                            case Op.Unreachable: goto LOp_Unreachable;
                            case Op.Br: goto LOp_Br;
                            case Op.BrIf: goto LOp_BrIf;
                            case Op.BrIfNot: goto LOp_BrIfNot;
                            case Op.BrTable: goto LOp_BrTable;
                            case Op.GlobalSetReturn: goto LOp_GlobalSetReturn;
                            case Op.Return: goto LOp_Return;
                            case Op.GoOn: goto LOp_GoOn;
                            case Op.CallIndirect: goto LOp_CallIndirect;
                            case Op.CallCopy: goto LOp_CallCopy;
                            case Op.Call: goto LOp_Call;
#if !WASM_NO_FUNCTION_REFERENCES
                            case Op.CallRef: goto LOp_CallRef;
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallRef: goto LOp_ReturnCallRef;
#endif
#endif
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallIndirect: goto LOp_ReturnCallIndirect;
                            case Op.ReturnCall: goto LOp_ReturnCall;
#endif
#if !WASM_NO_STACKS
                            case Op.StackResume: goto LOp_StackResume;
                            case Op.StackSuspend: goto LOp_StackResume;
#endif
#if WASM_SWITCHING
                            case Op.Switching: goto LOp_Switching;
#endif
#if !WASM_NO_EXCEPTIONS
                            case Op.Throw: goto LOp_Throw;
                            case Op.ThrowRef: goto LOp_Throw;
#endif
                            case Op.Select: goto LOp_Select;
                            case Op.Copy: goto LOp_Copy;
                            case Op.CopyTwo: goto LOp_CopyTwo;
                            case Op.CopyRange: goto LOp_CopyRange;
                            case Op.Const: goto LOp_Const;
                            case Op.ConstHigh: goto LOp_ConstHigh;
                            case Op.ConstLong: goto LOp_ConstLong;
                            case Op.CopyIn: goto LOp_CopyIn;
                            case Op.CopyOut: goto LOp_CopyOut;
                            case Op.GlobalGet: goto LOp_GlobalGet;
                            case Op.GlobalGetAdd: goto LOp_GlobalGetAdd;
                            case Op.GlobalMove: goto LOp_GlobalMove;
                            case Op.GlobalSetAdd: goto LOp_GlobalSetAdd;
                            case Op.GlobalSet: goto LOp_GlobalSet;
                            case Op.TableGet: goto LOp_TableGet;
                            case Op.TableSet: goto LOp_TableSet;
                            case 0x28: goto L0x28;
                            case 0x2A: goto L0x28;
                            case 0x34: goto L0x28;
                            case Op.LoadSum: goto LOp_LoadSum;
                            case Op.LoadSumLong: goto LOp_LoadSumLong;
                            case Op.LoadSumByte: goto LOp_LoadSumByte;
                            case Op.LoadShifted: goto LOp_LoadShifted;
                            case Op.LoadShiftedLong: goto LOp_LoadShiftedLong;
                            case Op.LoadShiftedShort: goto LOp_LoadShiftedShort;
                            case Op.LoadWord: goto LOp_LoadWord;
                            case 0x35: goto L0x35;
                            case 0x29: goto L0x29;
                            case 0x2B: goto L0x29;
                            case 0x2C: goto L0x2C;
                            case 0x30: goto L0x2C;
                            case 0x2D: goto L0x2D;
                            case 0x31: goto L0x2D;
                            case 0x2E: goto L0x2E;
                            case 0x32: goto L0x2E;
                            case 0x2F: goto L0x2F;
                            case 0x33: goto L0x2F;
                            case 0x36: goto L0x36;
                            case 0x38: goto L0x36;
                            case 0x3E: goto L0x36;
                            case 0x37: goto L0x37;
                            case 0x39: goto L0x37;
                            case 0x3A: goto L0x3A;
                            case 0x3C: goto L0x3A;
                            case 0x3B: goto L0x3B;
                            case 0x3D: goto L0x3B;
#if !WASM_NO_MEMORIES
                            case Op.UseMemory: goto LOp_UseMemory;
                            case Op.MemorySize: goto LOp_MemorySize;
#else
                            case Op.MemorySize: goto LOp_MemorySize;
#endif
                            case Op.MemoryGrow: goto LOp_MemoryGrow;
                            case 0x45: goto L0x45;
                            case 0x46: goto L0x46;
                            case 0x47: goto L0x47;
                            case 0x48: goto L0x48;
                            case 0x49: goto L0x49;
                            case 0x4C: goto L0x4C;
                            case 0x4D: goto L0x4D;
                            case 0x50: goto L0x50;
                            case 0x51: goto L0x51;
                            case 0x52: goto L0x52;
                            case 0x53: goto L0x53;
                            case 0x54: goto L0x54;
                            case 0x57: goto L0x57;
                            case 0x58: goto L0x58;
                            case 0x5B: goto L0x5B;
                            case 0x5C: goto L0x5C;
                            case 0x5D: goto L0x5D;
                            case 0x5F: goto L0x5F;
                            case 0x61: goto L0x61;
                            case 0x62: goto L0x62;
                            case 0x63: goto L0x63;
                            case 0x65: goto L0x65;
                            case 0x67: goto L0x67;
                            case 0x68: goto L0x67;
                            case 0x69: goto L0x67;
                            case 0x6D: goto L0x67;
                            case 0x6E: goto L0x67;
                            case 0x6F: goto L0x67;
                            case 0x70: goto L0x67;
                            case 0x7F: goto L0x67;
                            case 0x80: goto L0x67;
                            case 0x81: goto L0x67;
                            case 0x82: goto L0x67;
                            case 0x78: goto L0x67;
                            case 0x79: goto L0x67;
                            case 0x7A: goto L0x67;
                            case 0x7B: goto L0x67;
                            case 0x8A: goto L0x67;
                            case 0x8D: goto L0x67;
                            case 0x8E: goto L0x67;
                            case 0x8F: goto L0x67;
                            case 0x90: goto L0x67;
                            case 0x96: goto L0x67;
                            case 0x97: goto L0x67;
                            case 0x98: goto L0x67;
                            case 0x9B: goto L0x67;
                            case 0x9C: goto L0x67;
                            case 0x9D: goto L0x67;
                            case 0x9E: goto L0x67;
                            case 0xA4: goto L0x67;
                            case 0xA5: goto L0x67;
                            case 0xA6: goto L0x67;
                            case 0xA8: goto L0x67;
                            case 0xA9: goto L0x67;
                            case 0xAA: goto L0x67;
                            case 0xAB: goto L0x67;
                            case 0xAE: goto L0x67;
                            case 0xAF: goto L0x67;
                            case 0xB0: goto L0x67;
                            case 0xB1: goto L0x67;
                            case 0xB4: goto L0x67;
                            case 0xB5: goto L0x67;
                            case 0xB9: goto L0x67;
                            case 0xBA: goto L0x67;
                            case Op.Saturated + 0: goto L0x67;
                            case Op.Saturated + 1: goto L0x67;
                            case Op.Saturated + 2: goto L0x67;
                            case Op.Saturated + 3: goto L0x67;
                            case Op.Saturated + 4: goto L0x67;
                            case Op.Saturated + 5: goto L0x67;
                            case Op.Saturated + 6: goto L0x67;
                            case Op.Saturated + 7: goto L0x67;
                            case 0x6A: goto L0x6A;
                            case 0x6B: goto L0x6B;
                            case 0x6C: goto L0x6C;
                            case 0x71: goto L0x71;
                            case 0x83: goto L0x71;
                            case 0x72: goto L0x72;
                            case 0x84: goto L0x72;
                            case 0x73: goto L0x73;
                            case 0x85: goto L0x73;
                            case 0x74: goto L0x74;
                            case 0x75: goto L0x75;
                            case 0x76: goto L0x76;
                            case 0x77: goto L0x77;
                            case 0x7C: goto L0x7C;
                            case 0x7D: goto L0x7D;
                            case 0x7E: goto L0x7E;
                            case 0x86: goto L0x86;
                            case 0x87: goto L0x87;
                            case 0x88: goto L0x88;
                            case 0x89: goto L0x89;
                            case 0x8B: goto L0x8B;
                            case 0x8C: goto L0x8C;
                            case 0x91: goto L0x91;
                            case 0x92: goto L0x92;
                            case 0x93: goto L0x93;
                            case 0x94: goto L0x94;
                            case 0x95: goto L0x95;
                            case 0x99: goto L0x99;
                            case 0x9A: goto L0x9A;
                            case 0x9F: goto L0x9F;
                            case 0xA0: goto L0xA0;
                            case 0xA1: goto L0xA1;
                            case 0xA2: goto L0xA2;
                            case 0xA3: goto L0xA3;
                            case 0xAC: goto L0xAC;
                            case 0xC4: goto L0xAC;
                            case 0xAD: goto L0xAD;
                            case 0xB2: goto L0xB2;
                            case 0xB3: goto L0xB3;
                            case 0xB6: goto L0xB6;
                            case 0xB7: goto L0xB7;
                            case 0xB8: goto L0xB8;
                            case 0xBB: goto L0xBB;
                            case 0xC0: goto L0xC0;
                            case 0xC2: goto L0xC0;
                            case 0xC1: goto L0xC1;
                            case 0xC3: goto L0xC1;
                            case Op.BrIfCompare + 0: goto LOp_BrIfCompare_0;
                            case Op.BrIfCompare + 1: goto LOp_BrIfCompare_1;
                            case Op.BrIfCompare + 2: goto LOp_BrIfCompare_2;
                            case Op.BrIfCompare + 3: goto LOp_BrIfCompare_3;
                            case Op.BrIfCompare + 4: goto LOp_BrIfCompare_4;
                            case Op.BrIfCompare + 5: goto LOp_BrIfCompare_5;
                            case Op.BrIfCompareConst + 0: goto LOp_BrIfCompareConst_0;
                            case Op.BrIfCompareConst + 1: goto LOp_BrIfCompareConst_1;
                            case Op.BrIfCompareConst + 2: goto LOp_BrIfCompareConst_2;
                            case Op.BrIfCompareConst + 3: goto LOp_BrIfCompareConst_3;
                            case Op.BrIfCompareConst + 4: goto LOp_BrIfCompareConst_4;
                            case Op.BrIfCompareConst + 5: goto LOp_BrIfCompareConst_5;
                            case Op.BrIfCompareLong + 0: goto LOp_BrIfCompareLong_0;
                            case Op.BrIfCompareLong + 1: goto LOp_BrIfCompareLong_1;
                            case Op.BrIfCompareLong + 2: goto LOp_BrIfCompareLong_2;
                            case Op.BrIfCompareLong + 3: goto LOp_BrIfCompareLong_3;
                            case Op.BrIfCompareLong + 4: goto LOp_BrIfCompareLong_4;
                            case Op.BrIfCompareLong + 5: goto LOp_BrIfCompareLong_5;
                            case Op.BrIfAnd: goto LOp_BrIfAnd;
                            case Op.BrIfAnd + 1: goto LOp_BrIfAnd_1;
                            case Op.BrIfAndLong: goto LOp_BrIfAndLong;
                            case Op.BrIfAndLong + 1: goto LOp_BrIfAndLong_1;
                            case Op.BrIfAndConst: goto LOp_BrIfAndConst;
                            case Op.BrIfAndConst + 1: goto LOp_BrIfAndConst_1;
                            case Op.BrIfLong: goto LOp_BrIfLong;
                            case Op.BrIfLong + 1: goto LOp_BrIfLong_1;
                            case Op.AddBr: goto LOp_AddBr;
                            case Op.AddConst: goto LOp_AddConst;
                            case Op.AddShifted: goto LOp_AddShifted;
                            case Op.ShlConst: goto LOp_ShlConst;
                            case Op.ShrSConst: goto LOp_ShrSConst;
                            case Op.ShrUConst: goto LOp_ShrUConst;
                            case Op.AndConst: goto LOp_AndConst;
                            default: goto Ldefault;
                        }
                    case Op.BrTable:
                        LOp_BrTable:
                        {
                            uint k = (uint)((int)r[Cell.A(i)] + ((int)i << 12 >> 20));
                            go = (int)(k < (uint)(i >> 32) ? k : (uint)(i >> 32));
                            go += 1 + (int)(c[pc + go] >> 32);
                        }
                        goto Taken;
                    case Op.GlobalSetReturn:
                        LOp_GlobalSetReturn:
                        Globals[Cell.D(i)] = (int)r[Cell.A(i)] + (short)(i >> 32);
                        r[0] = r[(int)(i >> 48) & Cell.Most];
                        goto Return;
                    case Op.Return:
                        LOp_Return:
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
                        LOp_GoOn:
                        bottom = floor;
                        goto Resume;
                    case Op.CallIndirect:
                        LOp_CallIndirect:
                        at = fp + (int)(c[pc++] >> 32);
                        to = Indirect((int)(i >> 32), r[Cell.A(i)], f, pc);
                        goto Call;
                    case Op.CallCopy:
                        LOp_CallCopy:
                        r[(int)(i >> 52) & Cell.Most] = r[Cell.A(i)];
                        at = fp + Cell.D(i);
                        to = Functions[(int)(i >> 32) & 0xFFFFF];
                        goto Call;
                    case Op.Call:
                        LOp_Call:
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
                        LOp_CallRef:
                        at = fp + (int)(i >> 32);
                        to = Referred(r[Cell.A(i)], f, pc);
                        goto Call;
#if !WASM_NO_TAIL_CALLS
                    case Op.ReturnCallRef:
                        LOp_ReturnCallRef:
                        at = fp + (int)(i >> 32);
                        to = Referred(r[Cell.A(i)], f, pc);
                        goto TailCall;
#endif
#endif
#if !WASM_NO_TAIL_CALLS
                    case Op.ReturnCallIndirect:
                        LOp_ReturnCallIndirect:
                        at = fp + (int)(c[pc++] >> 32);
                        to = Indirect((int)(i >> 32), r[Cell.A(i)], f, pc);
                        goto TailCall;
                    case Op.ReturnCall:
                        LOp_ReturnCall:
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
                        LOp_StackResume:
                        if (!Turn((byte)i, f, pc, fp, bottom))
                            return;
                        goto Resume;
#endif
#if WASM_SWITCHING
                    case Op.Switching:
                        LOp_Switching:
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
                        LOp_Throw:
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
                        LOp_Select:
                        r[Cell.D(i)] = (int)r[Cell.E(i)] != 0 ? r[Cell.A(i)] : r[Cell.B(i)];
                        break;
                    case Op.Copy:
                        LOp_Copy:
                        r[Cell.D(i)] = r[Cell.A(i)];
                        i = Cell.At(c, pc++);
                        switch ((byte)i)
                        {
                            case Op.Unreachable: goto LOp_Unreachable;
                            case Op.Br: goto LOp_Br;
                            case Op.BrIf: goto LOp_BrIf;
                            case Op.BrIfNot: goto LOp_BrIfNot;
                            case Op.BrTable: goto LOp_BrTable;
                            case Op.GlobalSetReturn: goto LOp_GlobalSetReturn;
                            case Op.Return: goto LOp_Return;
                            case Op.GoOn: goto LOp_GoOn;
                            case Op.CallIndirect: goto LOp_CallIndirect;
                            case Op.CallCopy: goto LOp_CallCopy;
                            case Op.Call: goto LOp_Call;
#if !WASM_NO_FUNCTION_REFERENCES
                            case Op.CallRef: goto LOp_CallRef;
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallRef: goto LOp_ReturnCallRef;
#endif
#endif
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallIndirect: goto LOp_ReturnCallIndirect;
                            case Op.ReturnCall: goto LOp_ReturnCall;
#endif
#if !WASM_NO_STACKS
                            case Op.StackResume: goto LOp_StackResume;
                            case Op.StackSuspend: goto LOp_StackResume;
#endif
#if WASM_SWITCHING
                            case Op.Switching: goto LOp_Switching;
#endif
#if !WASM_NO_EXCEPTIONS
                            case Op.Throw: goto LOp_Throw;
                            case Op.ThrowRef: goto LOp_Throw;
#endif
                            case Op.Select: goto LOp_Select;
                            case Op.Copy: goto LOp_Copy;
                            case Op.CopyTwo: goto LOp_CopyTwo;
                            case Op.CopyRange: goto LOp_CopyRange;
                            case Op.Const: goto LOp_Const;
                            case Op.ConstHigh: goto LOp_ConstHigh;
                            case Op.ConstLong: goto LOp_ConstLong;
                            case Op.CopyIn: goto LOp_CopyIn;
                            case Op.CopyOut: goto LOp_CopyOut;
                            case Op.GlobalGet: goto LOp_GlobalGet;
                            case Op.GlobalGetAdd: goto LOp_GlobalGetAdd;
                            case Op.GlobalMove: goto LOp_GlobalMove;
                            case Op.GlobalSetAdd: goto LOp_GlobalSetAdd;
                            case Op.GlobalSet: goto LOp_GlobalSet;
                            case Op.TableGet: goto LOp_TableGet;
                            case Op.TableSet: goto LOp_TableSet;
                            case 0x28: goto L0x28;
                            case 0x2A: goto L0x28;
                            case 0x34: goto L0x28;
                            case Op.LoadSum: goto LOp_LoadSum;
                            case Op.LoadSumLong: goto LOp_LoadSumLong;
                            case Op.LoadSumByte: goto LOp_LoadSumByte;
                            case Op.LoadShifted: goto LOp_LoadShifted;
                            case Op.LoadShiftedLong: goto LOp_LoadShiftedLong;
                            case Op.LoadShiftedShort: goto LOp_LoadShiftedShort;
                            case Op.LoadWord: goto LOp_LoadWord;
                            case 0x35: goto L0x35;
                            case 0x29: goto L0x29;
                            case 0x2B: goto L0x29;
                            case 0x2C: goto L0x2C;
                            case 0x30: goto L0x2C;
                            case 0x2D: goto L0x2D;
                            case 0x31: goto L0x2D;
                            case 0x2E: goto L0x2E;
                            case 0x32: goto L0x2E;
                            case 0x2F: goto L0x2F;
                            case 0x33: goto L0x2F;
                            case 0x36: goto L0x36;
                            case 0x38: goto L0x36;
                            case 0x3E: goto L0x36;
                            case 0x37: goto L0x37;
                            case 0x39: goto L0x37;
                            case 0x3A: goto L0x3A;
                            case 0x3C: goto L0x3A;
                            case 0x3B: goto L0x3B;
                            case 0x3D: goto L0x3B;
#if !WASM_NO_MEMORIES
                            case Op.UseMemory: goto LOp_UseMemory;
                            case Op.MemorySize: goto LOp_MemorySize;
#else
                            case Op.MemorySize: goto LOp_MemorySize;
#endif
                            case Op.MemoryGrow: goto LOp_MemoryGrow;
                            case 0x45: goto L0x45;
                            case 0x46: goto L0x46;
                            case 0x47: goto L0x47;
                            case 0x48: goto L0x48;
                            case 0x49: goto L0x49;
                            case 0x4C: goto L0x4C;
                            case 0x4D: goto L0x4D;
                            case 0x50: goto L0x50;
                            case 0x51: goto L0x51;
                            case 0x52: goto L0x52;
                            case 0x53: goto L0x53;
                            case 0x54: goto L0x54;
                            case 0x57: goto L0x57;
                            case 0x58: goto L0x58;
                            case 0x5B: goto L0x5B;
                            case 0x5C: goto L0x5C;
                            case 0x5D: goto L0x5D;
                            case 0x5F: goto L0x5F;
                            case 0x61: goto L0x61;
                            case 0x62: goto L0x62;
                            case 0x63: goto L0x63;
                            case 0x65: goto L0x65;
                            case 0x67: goto L0x67;
                            case 0x68: goto L0x67;
                            case 0x69: goto L0x67;
                            case 0x6D: goto L0x67;
                            case 0x6E: goto L0x67;
                            case 0x6F: goto L0x67;
                            case 0x70: goto L0x67;
                            case 0x7F: goto L0x67;
                            case 0x80: goto L0x67;
                            case 0x81: goto L0x67;
                            case 0x82: goto L0x67;
                            case 0x78: goto L0x67;
                            case 0x79: goto L0x67;
                            case 0x7A: goto L0x67;
                            case 0x7B: goto L0x67;
                            case 0x8A: goto L0x67;
                            case 0x8D: goto L0x67;
                            case 0x8E: goto L0x67;
                            case 0x8F: goto L0x67;
                            case 0x90: goto L0x67;
                            case 0x96: goto L0x67;
                            case 0x97: goto L0x67;
                            case 0x98: goto L0x67;
                            case 0x9B: goto L0x67;
                            case 0x9C: goto L0x67;
                            case 0x9D: goto L0x67;
                            case 0x9E: goto L0x67;
                            case 0xA4: goto L0x67;
                            case 0xA5: goto L0x67;
                            case 0xA6: goto L0x67;
                            case 0xA8: goto L0x67;
                            case 0xA9: goto L0x67;
                            case 0xAA: goto L0x67;
                            case 0xAB: goto L0x67;
                            case 0xAE: goto L0x67;
                            case 0xAF: goto L0x67;
                            case 0xB0: goto L0x67;
                            case 0xB1: goto L0x67;
                            case 0xB4: goto L0x67;
                            case 0xB5: goto L0x67;
                            case 0xB9: goto L0x67;
                            case 0xBA: goto L0x67;
                            case Op.Saturated + 0: goto L0x67;
                            case Op.Saturated + 1: goto L0x67;
                            case Op.Saturated + 2: goto L0x67;
                            case Op.Saturated + 3: goto L0x67;
                            case Op.Saturated + 4: goto L0x67;
                            case Op.Saturated + 5: goto L0x67;
                            case Op.Saturated + 6: goto L0x67;
                            case Op.Saturated + 7: goto L0x67;
                            case 0x6A: goto L0x6A;
                            case 0x6B: goto L0x6B;
                            case 0x6C: goto L0x6C;
                            case 0x71: goto L0x71;
                            case 0x83: goto L0x71;
                            case 0x72: goto L0x72;
                            case 0x84: goto L0x72;
                            case 0x73: goto L0x73;
                            case 0x85: goto L0x73;
                            case 0x74: goto L0x74;
                            case 0x75: goto L0x75;
                            case 0x76: goto L0x76;
                            case 0x77: goto L0x77;
                            case 0x7C: goto L0x7C;
                            case 0x7D: goto L0x7D;
                            case 0x7E: goto L0x7E;
                            case 0x86: goto L0x86;
                            case 0x87: goto L0x87;
                            case 0x88: goto L0x88;
                            case 0x89: goto L0x89;
                            case 0x8B: goto L0x8B;
                            case 0x8C: goto L0x8C;
                            case 0x91: goto L0x91;
                            case 0x92: goto L0x92;
                            case 0x93: goto L0x93;
                            case 0x94: goto L0x94;
                            case 0x95: goto L0x95;
                            case 0x99: goto L0x99;
                            case 0x9A: goto L0x9A;
                            case 0x9F: goto L0x9F;
                            case 0xA0: goto L0xA0;
                            case 0xA1: goto L0xA1;
                            case 0xA2: goto L0xA2;
                            case 0xA3: goto L0xA3;
                            case 0xAC: goto L0xAC;
                            case 0xC4: goto L0xAC;
                            case 0xAD: goto L0xAD;
                            case 0xB2: goto L0xB2;
                            case 0xB3: goto L0xB3;
                            case 0xB6: goto L0xB6;
                            case 0xB7: goto L0xB7;
                            case 0xB8: goto L0xB8;
                            case 0xBB: goto L0xBB;
                            case 0xC0: goto L0xC0;
                            case 0xC2: goto L0xC0;
                            case 0xC1: goto L0xC1;
                            case 0xC3: goto L0xC1;
                            case Op.BrIfCompare + 0: goto LOp_BrIfCompare_0;
                            case Op.BrIfCompare + 1: goto LOp_BrIfCompare_1;
                            case Op.BrIfCompare + 2: goto LOp_BrIfCompare_2;
                            case Op.BrIfCompare + 3: goto LOp_BrIfCompare_3;
                            case Op.BrIfCompare + 4: goto LOp_BrIfCompare_4;
                            case Op.BrIfCompare + 5: goto LOp_BrIfCompare_5;
                            case Op.BrIfCompareConst + 0: goto LOp_BrIfCompareConst_0;
                            case Op.BrIfCompareConst + 1: goto LOp_BrIfCompareConst_1;
                            case Op.BrIfCompareConst + 2: goto LOp_BrIfCompareConst_2;
                            case Op.BrIfCompareConst + 3: goto LOp_BrIfCompareConst_3;
                            case Op.BrIfCompareConst + 4: goto LOp_BrIfCompareConst_4;
                            case Op.BrIfCompareConst + 5: goto LOp_BrIfCompareConst_5;
                            case Op.BrIfCompareLong + 0: goto LOp_BrIfCompareLong_0;
                            case Op.BrIfCompareLong + 1: goto LOp_BrIfCompareLong_1;
                            case Op.BrIfCompareLong + 2: goto LOp_BrIfCompareLong_2;
                            case Op.BrIfCompareLong + 3: goto LOp_BrIfCompareLong_3;
                            case Op.BrIfCompareLong + 4: goto LOp_BrIfCompareLong_4;
                            case Op.BrIfCompareLong + 5: goto LOp_BrIfCompareLong_5;
                            case Op.BrIfAnd: goto LOp_BrIfAnd;
                            case Op.BrIfAnd + 1: goto LOp_BrIfAnd_1;
                            case Op.BrIfAndLong: goto LOp_BrIfAndLong;
                            case Op.BrIfAndLong + 1: goto LOp_BrIfAndLong_1;
                            case Op.BrIfAndConst: goto LOp_BrIfAndConst;
                            case Op.BrIfAndConst + 1: goto LOp_BrIfAndConst_1;
                            case Op.BrIfLong: goto LOp_BrIfLong;
                            case Op.BrIfLong + 1: goto LOp_BrIfLong_1;
                            case Op.AddBr: goto LOp_AddBr;
                            case Op.AddConst: goto LOp_AddConst;
                            case Op.AddShifted: goto LOp_AddShifted;
                            case Op.ShlConst: goto LOp_ShlConst;
                            case Op.ShrSConst: goto LOp_ShrSConst;
                            case Op.ShrUConst: goto LOp_ShrUConst;
                            case Op.AndConst: goto LOp_AndConst;
                            default: goto Ldefault;
                        }
                    case Op.CopyTwo:
                        LOp_CopyTwo:
                        r[Cell.D(i)] = r[Cell.A(i)];
                        r[Cell.E(i)] = r[Cell.B(i)];
                        break;
                    case Op.CopyRange:
                        LOp_CopyRange:
                        Array.Copy(s, fp + Cell.A(i), s, fp + Cell.D(i), (int)(i >> 32));
                        Fuel -= (int)(i >> 32) >> 2;
                        break;
                    case Op.Const:
                        LOp_Const:
                        r[Cell.D(i)] = (int)(i >> 32);
                        i = Cell.At(c, pc++);
                        switch ((byte)i)
                        {
                            case Op.Unreachable: goto LOp_Unreachable;
                            case Op.Br: goto LOp_Br;
                            case Op.BrIf: goto LOp_BrIf;
                            case Op.BrIfNot: goto LOp_BrIfNot;
                            case Op.BrTable: goto LOp_BrTable;
                            case Op.GlobalSetReturn: goto LOp_GlobalSetReturn;
                            case Op.Return: goto LOp_Return;
                            case Op.GoOn: goto LOp_GoOn;
                            case Op.CallIndirect: goto LOp_CallIndirect;
                            case Op.CallCopy: goto LOp_CallCopy;
                            case Op.Call: goto LOp_Call;
#if !WASM_NO_FUNCTION_REFERENCES
                            case Op.CallRef: goto LOp_CallRef;
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallRef: goto LOp_ReturnCallRef;
#endif
#endif
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallIndirect: goto LOp_ReturnCallIndirect;
                            case Op.ReturnCall: goto LOp_ReturnCall;
#endif
#if !WASM_NO_STACKS
                            case Op.StackResume: goto LOp_StackResume;
                            case Op.StackSuspend: goto LOp_StackResume;
#endif
#if WASM_SWITCHING
                            case Op.Switching: goto LOp_Switching;
#endif
#if !WASM_NO_EXCEPTIONS
                            case Op.Throw: goto LOp_Throw;
                            case Op.ThrowRef: goto LOp_Throw;
#endif
                            case Op.Select: goto LOp_Select;
                            case Op.Copy: goto LOp_Copy;
                            case Op.CopyTwo: goto LOp_CopyTwo;
                            case Op.CopyRange: goto LOp_CopyRange;
                            case Op.Const: goto LOp_Const;
                            case Op.ConstHigh: goto LOp_ConstHigh;
                            case Op.ConstLong: goto LOp_ConstLong;
                            case Op.CopyIn: goto LOp_CopyIn;
                            case Op.CopyOut: goto LOp_CopyOut;
                            case Op.GlobalGet: goto LOp_GlobalGet;
                            case Op.GlobalGetAdd: goto LOp_GlobalGetAdd;
                            case Op.GlobalMove: goto LOp_GlobalMove;
                            case Op.GlobalSetAdd: goto LOp_GlobalSetAdd;
                            case Op.GlobalSet: goto LOp_GlobalSet;
                            case Op.TableGet: goto LOp_TableGet;
                            case Op.TableSet: goto LOp_TableSet;
                            case 0x28: goto L0x28;
                            case 0x2A: goto L0x28;
                            case 0x34: goto L0x28;
                            case Op.LoadSum: goto LOp_LoadSum;
                            case Op.LoadSumLong: goto LOp_LoadSumLong;
                            case Op.LoadSumByte: goto LOp_LoadSumByte;
                            case Op.LoadShifted: goto LOp_LoadShifted;
                            case Op.LoadShiftedLong: goto LOp_LoadShiftedLong;
                            case Op.LoadShiftedShort: goto LOp_LoadShiftedShort;
                            case Op.LoadWord: goto LOp_LoadWord;
                            case 0x35: goto L0x35;
                            case 0x29: goto L0x29;
                            case 0x2B: goto L0x29;
                            case 0x2C: goto L0x2C;
                            case 0x30: goto L0x2C;
                            case 0x2D: goto L0x2D;
                            case 0x31: goto L0x2D;
                            case 0x2E: goto L0x2E;
                            case 0x32: goto L0x2E;
                            case 0x2F: goto L0x2F;
                            case 0x33: goto L0x2F;
                            case 0x36: goto L0x36;
                            case 0x38: goto L0x36;
                            case 0x3E: goto L0x36;
                            case 0x37: goto L0x37;
                            case 0x39: goto L0x37;
                            case 0x3A: goto L0x3A;
                            case 0x3C: goto L0x3A;
                            case 0x3B: goto L0x3B;
                            case 0x3D: goto L0x3B;
#if !WASM_NO_MEMORIES
                            case Op.UseMemory: goto LOp_UseMemory;
                            case Op.MemorySize: goto LOp_MemorySize;
#else
                            case Op.MemorySize: goto LOp_MemorySize;
#endif
                            case Op.MemoryGrow: goto LOp_MemoryGrow;
                            case 0x45: goto L0x45;
                            case 0x46: goto L0x46;
                            case 0x47: goto L0x47;
                            case 0x48: goto L0x48;
                            case 0x49: goto L0x49;
                            case 0x4C: goto L0x4C;
                            case 0x4D: goto L0x4D;
                            case 0x50: goto L0x50;
                            case 0x51: goto L0x51;
                            case 0x52: goto L0x52;
                            case 0x53: goto L0x53;
                            case 0x54: goto L0x54;
                            case 0x57: goto L0x57;
                            case 0x58: goto L0x58;
                            case 0x5B: goto L0x5B;
                            case 0x5C: goto L0x5C;
                            case 0x5D: goto L0x5D;
                            case 0x5F: goto L0x5F;
                            case 0x61: goto L0x61;
                            case 0x62: goto L0x62;
                            case 0x63: goto L0x63;
                            case 0x65: goto L0x65;
                            case 0x67: goto L0x67;
                            case 0x68: goto L0x67;
                            case 0x69: goto L0x67;
                            case 0x6D: goto L0x67;
                            case 0x6E: goto L0x67;
                            case 0x6F: goto L0x67;
                            case 0x70: goto L0x67;
                            case 0x7F: goto L0x67;
                            case 0x80: goto L0x67;
                            case 0x81: goto L0x67;
                            case 0x82: goto L0x67;
                            case 0x78: goto L0x67;
                            case 0x79: goto L0x67;
                            case 0x7A: goto L0x67;
                            case 0x7B: goto L0x67;
                            case 0x8A: goto L0x67;
                            case 0x8D: goto L0x67;
                            case 0x8E: goto L0x67;
                            case 0x8F: goto L0x67;
                            case 0x90: goto L0x67;
                            case 0x96: goto L0x67;
                            case 0x97: goto L0x67;
                            case 0x98: goto L0x67;
                            case 0x9B: goto L0x67;
                            case 0x9C: goto L0x67;
                            case 0x9D: goto L0x67;
                            case 0x9E: goto L0x67;
                            case 0xA4: goto L0x67;
                            case 0xA5: goto L0x67;
                            case 0xA6: goto L0x67;
                            case 0xA8: goto L0x67;
                            case 0xA9: goto L0x67;
                            case 0xAA: goto L0x67;
                            case 0xAB: goto L0x67;
                            case 0xAE: goto L0x67;
                            case 0xAF: goto L0x67;
                            case 0xB0: goto L0x67;
                            case 0xB1: goto L0x67;
                            case 0xB4: goto L0x67;
                            case 0xB5: goto L0x67;
                            case 0xB9: goto L0x67;
                            case 0xBA: goto L0x67;
                            case Op.Saturated + 0: goto L0x67;
                            case Op.Saturated + 1: goto L0x67;
                            case Op.Saturated + 2: goto L0x67;
                            case Op.Saturated + 3: goto L0x67;
                            case Op.Saturated + 4: goto L0x67;
                            case Op.Saturated + 5: goto L0x67;
                            case Op.Saturated + 6: goto L0x67;
                            case Op.Saturated + 7: goto L0x67;
                            case 0x6A: goto L0x6A;
                            case 0x6B: goto L0x6B;
                            case 0x6C: goto L0x6C;
                            case 0x71: goto L0x71;
                            case 0x83: goto L0x71;
                            case 0x72: goto L0x72;
                            case 0x84: goto L0x72;
                            case 0x73: goto L0x73;
                            case 0x85: goto L0x73;
                            case 0x74: goto L0x74;
                            case 0x75: goto L0x75;
                            case 0x76: goto L0x76;
                            case 0x77: goto L0x77;
                            case 0x7C: goto L0x7C;
                            case 0x7D: goto L0x7D;
                            case 0x7E: goto L0x7E;
                            case 0x86: goto L0x86;
                            case 0x87: goto L0x87;
                            case 0x88: goto L0x88;
                            case 0x89: goto L0x89;
                            case 0x8B: goto L0x8B;
                            case 0x8C: goto L0x8C;
                            case 0x91: goto L0x91;
                            case 0x92: goto L0x92;
                            case 0x93: goto L0x93;
                            case 0x94: goto L0x94;
                            case 0x95: goto L0x95;
                            case 0x99: goto L0x99;
                            case 0x9A: goto L0x9A;
                            case 0x9F: goto L0x9F;
                            case 0xA0: goto L0xA0;
                            case 0xA1: goto L0xA1;
                            case 0xA2: goto L0xA2;
                            case 0xA3: goto L0xA3;
                            case 0xAC: goto L0xAC;
                            case 0xC4: goto L0xAC;
                            case 0xAD: goto L0xAD;
                            case 0xB2: goto L0xB2;
                            case 0xB3: goto L0xB3;
                            case 0xB6: goto L0xB6;
                            case 0xB7: goto L0xB7;
                            case 0xB8: goto L0xB8;
                            case 0xBB: goto L0xBB;
                            case 0xC0: goto L0xC0;
                            case 0xC2: goto L0xC0;
                            case 0xC1: goto L0xC1;
                            case 0xC3: goto L0xC1;
                            case Op.BrIfCompare + 0: goto LOp_BrIfCompare_0;
                            case Op.BrIfCompare + 1: goto LOp_BrIfCompare_1;
                            case Op.BrIfCompare + 2: goto LOp_BrIfCompare_2;
                            case Op.BrIfCompare + 3: goto LOp_BrIfCompare_3;
                            case Op.BrIfCompare + 4: goto LOp_BrIfCompare_4;
                            case Op.BrIfCompare + 5: goto LOp_BrIfCompare_5;
                            case Op.BrIfCompareConst + 0: goto LOp_BrIfCompareConst_0;
                            case Op.BrIfCompareConst + 1: goto LOp_BrIfCompareConst_1;
                            case Op.BrIfCompareConst + 2: goto LOp_BrIfCompareConst_2;
                            case Op.BrIfCompareConst + 3: goto LOp_BrIfCompareConst_3;
                            case Op.BrIfCompareConst + 4: goto LOp_BrIfCompareConst_4;
                            case Op.BrIfCompareConst + 5: goto LOp_BrIfCompareConst_5;
                            case Op.BrIfCompareLong + 0: goto LOp_BrIfCompareLong_0;
                            case Op.BrIfCompareLong + 1: goto LOp_BrIfCompareLong_1;
                            case Op.BrIfCompareLong + 2: goto LOp_BrIfCompareLong_2;
                            case Op.BrIfCompareLong + 3: goto LOp_BrIfCompareLong_3;
                            case Op.BrIfCompareLong + 4: goto LOp_BrIfCompareLong_4;
                            case Op.BrIfCompareLong + 5: goto LOp_BrIfCompareLong_5;
                            case Op.BrIfAnd: goto LOp_BrIfAnd;
                            case Op.BrIfAnd + 1: goto LOp_BrIfAnd_1;
                            case Op.BrIfAndLong: goto LOp_BrIfAndLong;
                            case Op.BrIfAndLong + 1: goto LOp_BrIfAndLong_1;
                            case Op.BrIfAndConst: goto LOp_BrIfAndConst;
                            case Op.BrIfAndConst + 1: goto LOp_BrIfAndConst_1;
                            case Op.BrIfLong: goto LOp_BrIfLong;
                            case Op.BrIfLong + 1: goto LOp_BrIfLong_1;
                            case Op.AddBr: goto LOp_AddBr;
                            case Op.AddConst: goto LOp_AddConst;
                            case Op.AddShifted: goto LOp_AddShifted;
                            case Op.ShlConst: goto LOp_ShlConst;
                            case Op.ShrSConst: goto LOp_ShrSConst;
                            case Op.ShrUConst: goto LOp_ShrUConst;
                            case Op.AndConst: goto LOp_AndConst;
                            default: goto Ldefault;
                        }
                    case Op.ConstHigh:
                        LOp_ConstHigh:
                        r[Cell.D(i)] = i >> 32 << 32;
                        break;
                    case Op.ConstLong:
                        LOp_ConstLong:
                        r[Cell.D(i)] = c[pc++];
                        goto Look;
                    case Op.CopyIn:
                        LOp_CopyIn:
                        r[Cell.D(i)] = s[fp + (int)(i >> 32)];
                        break;
                    case Op.CopyOut:
                        LOp_CopyOut:
                        s[fp + (int)(i >> 32)] = r[Cell.A(i)];
                        break;
                    case Op.GlobalGet:
                        LOp_GlobalGet:
                        r[Cell.D(i)] = Globals[(int)(i >> 32)];
                        break;
                    case Op.GlobalGetAdd:
                        LOp_GlobalGetAdd:
                        r[Cell.D(i)] = (int)Globals[Cell.A(i)] + (int)(i >> 32);
                        break;
                    case Op.GlobalMove:
                        LOp_GlobalMove:
                        r[Cell.D(i)] = Globals[Cell.A(i)] = (int)Globals[Cell.A(i)] + (int)(i >> 32);
                        break;
                    case Op.GlobalSetAdd:
                        LOp_GlobalSetAdd:
                        Globals[Cell.D(i)] = (int)r[Cell.A(i)] + (int)(i >> 32);
                        break;
                    case Op.GlobalSet:
                        LOp_GlobalSet:
                        Globals[(int)(i >> 32)] = r[Cell.A(i)];
                        break;
                    case Op.TableGet:
                        LOp_TableGet:
                        {
                            At(f, pc);
                            int[] items = tables[(int)(i >> 32)].Items;
                            r[Cell.D(i)] = items[Element(r[Cell.A(i)], items)];
                        }
                        break;
                    case Op.TableSet:
                        LOp_TableSet:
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
                        L0x28:
                        place = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                        if (Memory.IsOutside(m, place))
                            goto Outside;
                        if ((place & 3) != 0)
                            goto Apart;
                        r[Cell.D(i)] = Memory.At(m, place);
                        i = Cell.At(c, pc++);
                        switch ((byte)i)
                        {
                            case Op.Unreachable: goto LOp_Unreachable;
                            case Op.Br: goto LOp_Br;
                            case Op.BrIf: goto LOp_BrIf;
                            case Op.BrIfNot: goto LOp_BrIfNot;
                            case Op.BrTable: goto LOp_BrTable;
                            case Op.GlobalSetReturn: goto LOp_GlobalSetReturn;
                            case Op.Return: goto LOp_Return;
                            case Op.GoOn: goto LOp_GoOn;
                            case Op.CallIndirect: goto LOp_CallIndirect;
                            case Op.CallCopy: goto LOp_CallCopy;
                            case Op.Call: goto LOp_Call;
#if !WASM_NO_FUNCTION_REFERENCES
                            case Op.CallRef: goto LOp_CallRef;
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallRef: goto LOp_ReturnCallRef;
#endif
#endif
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallIndirect: goto LOp_ReturnCallIndirect;
                            case Op.ReturnCall: goto LOp_ReturnCall;
#endif
#if !WASM_NO_STACKS
                            case Op.StackResume: goto LOp_StackResume;
                            case Op.StackSuspend: goto LOp_StackResume;
#endif
#if WASM_SWITCHING
                            case Op.Switching: goto LOp_Switching;
#endif
#if !WASM_NO_EXCEPTIONS
                            case Op.Throw: goto LOp_Throw;
                            case Op.ThrowRef: goto LOp_Throw;
#endif
                            case Op.Select: goto LOp_Select;
                            case Op.Copy: goto LOp_Copy;
                            case Op.CopyTwo: goto LOp_CopyTwo;
                            case Op.CopyRange: goto LOp_CopyRange;
                            case Op.Const: goto LOp_Const;
                            case Op.ConstHigh: goto LOp_ConstHigh;
                            case Op.ConstLong: goto LOp_ConstLong;
                            case Op.CopyIn: goto LOp_CopyIn;
                            case Op.CopyOut: goto LOp_CopyOut;
                            case Op.GlobalGet: goto LOp_GlobalGet;
                            case Op.GlobalGetAdd: goto LOp_GlobalGetAdd;
                            case Op.GlobalMove: goto LOp_GlobalMove;
                            case Op.GlobalSetAdd: goto LOp_GlobalSetAdd;
                            case Op.GlobalSet: goto LOp_GlobalSet;
                            case Op.TableGet: goto LOp_TableGet;
                            case Op.TableSet: goto LOp_TableSet;
                            case 0x28: goto L0x28;
                            case 0x2A: goto L0x28;
                            case 0x34: goto L0x28;
                            case Op.LoadSum: goto LOp_LoadSum;
                            case Op.LoadSumLong: goto LOp_LoadSumLong;
                            case Op.LoadSumByte: goto LOp_LoadSumByte;
                            case Op.LoadShifted: goto LOp_LoadShifted;
                            case Op.LoadShiftedLong: goto LOp_LoadShiftedLong;
                            case Op.LoadShiftedShort: goto LOp_LoadShiftedShort;
                            case Op.LoadWord: goto LOp_LoadWord;
                            case 0x35: goto L0x35;
                            case 0x29: goto L0x29;
                            case 0x2B: goto L0x29;
                            case 0x2C: goto L0x2C;
                            case 0x30: goto L0x2C;
                            case 0x2D: goto L0x2D;
                            case 0x31: goto L0x2D;
                            case 0x2E: goto L0x2E;
                            case 0x32: goto L0x2E;
                            case 0x2F: goto L0x2F;
                            case 0x33: goto L0x2F;
                            case 0x36: goto L0x36;
                            case 0x38: goto L0x36;
                            case 0x3E: goto L0x36;
                            case 0x37: goto L0x37;
                            case 0x39: goto L0x37;
                            case 0x3A: goto L0x3A;
                            case 0x3C: goto L0x3A;
                            case 0x3B: goto L0x3B;
                            case 0x3D: goto L0x3B;
#if !WASM_NO_MEMORIES
                            case Op.UseMemory: goto LOp_UseMemory;
                            case Op.MemorySize: goto LOp_MemorySize;
#else
                            case Op.MemorySize: goto LOp_MemorySize;
#endif
                            case Op.MemoryGrow: goto LOp_MemoryGrow;
                            case 0x45: goto L0x45;
                            case 0x46: goto L0x46;
                            case 0x47: goto L0x47;
                            case 0x48: goto L0x48;
                            case 0x49: goto L0x49;
                            case 0x4C: goto L0x4C;
                            case 0x4D: goto L0x4D;
                            case 0x50: goto L0x50;
                            case 0x51: goto L0x51;
                            case 0x52: goto L0x52;
                            case 0x53: goto L0x53;
                            case 0x54: goto L0x54;
                            case 0x57: goto L0x57;
                            case 0x58: goto L0x58;
                            case 0x5B: goto L0x5B;
                            case 0x5C: goto L0x5C;
                            case 0x5D: goto L0x5D;
                            case 0x5F: goto L0x5F;
                            case 0x61: goto L0x61;
                            case 0x62: goto L0x62;
                            case 0x63: goto L0x63;
                            case 0x65: goto L0x65;
                            case 0x67: goto L0x67;
                            case 0x68: goto L0x67;
                            case 0x69: goto L0x67;
                            case 0x6D: goto L0x67;
                            case 0x6E: goto L0x67;
                            case 0x6F: goto L0x67;
                            case 0x70: goto L0x67;
                            case 0x7F: goto L0x67;
                            case 0x80: goto L0x67;
                            case 0x81: goto L0x67;
                            case 0x82: goto L0x67;
                            case 0x78: goto L0x67;
                            case 0x79: goto L0x67;
                            case 0x7A: goto L0x67;
                            case 0x7B: goto L0x67;
                            case 0x8A: goto L0x67;
                            case 0x8D: goto L0x67;
                            case 0x8E: goto L0x67;
                            case 0x8F: goto L0x67;
                            case 0x90: goto L0x67;
                            case 0x96: goto L0x67;
                            case 0x97: goto L0x67;
                            case 0x98: goto L0x67;
                            case 0x9B: goto L0x67;
                            case 0x9C: goto L0x67;
                            case 0x9D: goto L0x67;
                            case 0x9E: goto L0x67;
                            case 0xA4: goto L0x67;
                            case 0xA5: goto L0x67;
                            case 0xA6: goto L0x67;
                            case 0xA8: goto L0x67;
                            case 0xA9: goto L0x67;
                            case 0xAA: goto L0x67;
                            case 0xAB: goto L0x67;
                            case 0xAE: goto L0x67;
                            case 0xAF: goto L0x67;
                            case 0xB0: goto L0x67;
                            case 0xB1: goto L0x67;
                            case 0xB4: goto L0x67;
                            case 0xB5: goto L0x67;
                            case 0xB9: goto L0x67;
                            case 0xBA: goto L0x67;
                            case Op.Saturated + 0: goto L0x67;
                            case Op.Saturated + 1: goto L0x67;
                            case Op.Saturated + 2: goto L0x67;
                            case Op.Saturated + 3: goto L0x67;
                            case Op.Saturated + 4: goto L0x67;
                            case Op.Saturated + 5: goto L0x67;
                            case Op.Saturated + 6: goto L0x67;
                            case Op.Saturated + 7: goto L0x67;
                            case 0x6A: goto L0x6A;
                            case 0x6B: goto L0x6B;
                            case 0x6C: goto L0x6C;
                            case 0x71: goto L0x71;
                            case 0x83: goto L0x71;
                            case 0x72: goto L0x72;
                            case 0x84: goto L0x72;
                            case 0x73: goto L0x73;
                            case 0x85: goto L0x73;
                            case 0x74: goto L0x74;
                            case 0x75: goto L0x75;
                            case 0x76: goto L0x76;
                            case 0x77: goto L0x77;
                            case 0x7C: goto L0x7C;
                            case 0x7D: goto L0x7D;
                            case 0x7E: goto L0x7E;
                            case 0x86: goto L0x86;
                            case 0x87: goto L0x87;
                            case 0x88: goto L0x88;
                            case 0x89: goto L0x89;
                            case 0x8B: goto L0x8B;
                            case 0x8C: goto L0x8C;
                            case 0x91: goto L0x91;
                            case 0x92: goto L0x92;
                            case 0x93: goto L0x93;
                            case 0x94: goto L0x94;
                            case 0x95: goto L0x95;
                            case 0x99: goto L0x99;
                            case 0x9A: goto L0x9A;
                            case 0x9F: goto L0x9F;
                            case 0xA0: goto L0xA0;
                            case 0xA1: goto L0xA1;
                            case 0xA2: goto L0xA2;
                            case 0xA3: goto L0xA3;
                            case 0xAC: goto L0xAC;
                            case 0xC4: goto L0xAC;
                            case 0xAD: goto L0xAD;
                            case 0xB2: goto L0xB2;
                            case 0xB3: goto L0xB3;
                            case 0xB6: goto L0xB6;
                            case 0xB7: goto L0xB7;
                            case 0xB8: goto L0xB8;
                            case 0xBB: goto L0xBB;
                            case 0xC0: goto L0xC0;
                            case 0xC2: goto L0xC0;
                            case 0xC1: goto L0xC1;
                            case 0xC3: goto L0xC1;
                            case Op.BrIfCompare + 0: goto LOp_BrIfCompare_0;
                            case Op.BrIfCompare + 1: goto LOp_BrIfCompare_1;
                            case Op.BrIfCompare + 2: goto LOp_BrIfCompare_2;
                            case Op.BrIfCompare + 3: goto LOp_BrIfCompare_3;
                            case Op.BrIfCompare + 4: goto LOp_BrIfCompare_4;
                            case Op.BrIfCompare + 5: goto LOp_BrIfCompare_5;
                            case Op.BrIfCompareConst + 0: goto LOp_BrIfCompareConst_0;
                            case Op.BrIfCompareConst + 1: goto LOp_BrIfCompareConst_1;
                            case Op.BrIfCompareConst + 2: goto LOp_BrIfCompareConst_2;
                            case Op.BrIfCompareConst + 3: goto LOp_BrIfCompareConst_3;
                            case Op.BrIfCompareConst + 4: goto LOp_BrIfCompareConst_4;
                            case Op.BrIfCompareConst + 5: goto LOp_BrIfCompareConst_5;
                            case Op.BrIfCompareLong + 0: goto LOp_BrIfCompareLong_0;
                            case Op.BrIfCompareLong + 1: goto LOp_BrIfCompareLong_1;
                            case Op.BrIfCompareLong + 2: goto LOp_BrIfCompareLong_2;
                            case Op.BrIfCompareLong + 3: goto LOp_BrIfCompareLong_3;
                            case Op.BrIfCompareLong + 4: goto LOp_BrIfCompareLong_4;
                            case Op.BrIfCompareLong + 5: goto LOp_BrIfCompareLong_5;
                            case Op.BrIfAnd: goto LOp_BrIfAnd;
                            case Op.BrIfAnd + 1: goto LOp_BrIfAnd_1;
                            case Op.BrIfAndLong: goto LOp_BrIfAndLong;
                            case Op.BrIfAndLong + 1: goto LOp_BrIfAndLong_1;
                            case Op.BrIfAndConst: goto LOp_BrIfAndConst;
                            case Op.BrIfAndConst + 1: goto LOp_BrIfAndConst_1;
                            case Op.BrIfLong: goto LOp_BrIfLong;
                            case Op.BrIfLong + 1: goto LOp_BrIfLong_1;
                            case Op.AddBr: goto LOp_AddBr;
                            case Op.AddConst: goto LOp_AddConst;
                            case Op.AddShifted: goto LOp_AddShifted;
                            case Op.ShlConst: goto LOp_ShlConst;
                            case Op.ShrSConst: goto LOp_ShrSConst;
                            case Op.ShrUConst: goto LOp_ShrUConst;
                            case Op.AndConst: goto LOp_AndConst;
                            default: goto Ldefault;
                        }
                    // Joined with the sum before them. It has 32 bits, and no offset can come to it.
                    case Op.LoadSum:
                        LOp_LoadSum:
                        place = (uint)((int)r[Cell.A(i)] + (int)(i >> 32));
                        if (Memory.IsOutside(m, place))
                            goto Outside;
                        if ((place & 3) != 0)
                            goto Apart;
                        r[Cell.D(i)] = Memory.At(m, place);
                        break;
                    case Op.LoadSumLong:
                        LOp_LoadSumLong:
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
                        LOp_LoadSumByte:
                        {
                            long e = (uint)((int)r[Cell.A(i)] + (int)(i >> 32));
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            r[Cell.D(i)] = (byte)(Memory.At(m, e) >> ((int)e << 3));
                        }
                        break;
                    case Op.LoadShifted:
                        LOp_LoadShifted:
                        place = (uint)((int)r[Cell.A(i)] + ((int)r[Cell.B(i)] << Cell.E(i)));
                        if (Memory.IsOutside(m, place))
                            goto Outside;
                        if ((place & 3) != 0)
                            goto Apart;
                        r[Cell.D(i)] = Memory.At(m, place);
                        break;
                    case Op.LoadShiftedLong:
                        LOp_LoadShiftedLong:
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
                        LOp_LoadShiftedShort:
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
                        LOp_LoadWord:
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
                        L0x35:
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
                        L0x29:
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
                        L0x2C:
                        {
                            long e = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            r[Cell.D(i)] = (sbyte)(Memory.At(m, e) >> ((int)e << 3));
                        }
                        break;
                    case 0x2D:
                    case 0x31:
                        L0x2D:
                        {
                            long e = (uint)r[Cell.A(i)] + (long)(uint)(i >> 32);
                            if (Memory.IsOutside(m, e))
                                goto Outside;
                            r[Cell.D(i)] = (byte)(Memory.At(m, e) >> ((int)e << 3));
                        }
                        i = Cell.At(c, pc++);
                        switch ((byte)i)
                        {
                            case Op.Unreachable: goto LOp_Unreachable;
                            case Op.Br: goto LOp_Br;
                            case Op.BrIf: goto LOp_BrIf;
                            case Op.BrIfNot: goto LOp_BrIfNot;
                            case Op.BrTable: goto LOp_BrTable;
                            case Op.GlobalSetReturn: goto LOp_GlobalSetReturn;
                            case Op.Return: goto LOp_Return;
                            case Op.GoOn: goto LOp_GoOn;
                            case Op.CallIndirect: goto LOp_CallIndirect;
                            case Op.CallCopy: goto LOp_CallCopy;
                            case Op.Call: goto LOp_Call;
#if !WASM_NO_FUNCTION_REFERENCES
                            case Op.CallRef: goto LOp_CallRef;
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallRef: goto LOp_ReturnCallRef;
#endif
#endif
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallIndirect: goto LOp_ReturnCallIndirect;
                            case Op.ReturnCall: goto LOp_ReturnCall;
#endif
#if !WASM_NO_STACKS
                            case Op.StackResume: goto LOp_StackResume;
                            case Op.StackSuspend: goto LOp_StackResume;
#endif
#if WASM_SWITCHING
                            case Op.Switching: goto LOp_Switching;
#endif
#if !WASM_NO_EXCEPTIONS
                            case Op.Throw: goto LOp_Throw;
                            case Op.ThrowRef: goto LOp_Throw;
#endif
                            case Op.Select: goto LOp_Select;
                            case Op.Copy: goto LOp_Copy;
                            case Op.CopyTwo: goto LOp_CopyTwo;
                            case Op.CopyRange: goto LOp_CopyRange;
                            case Op.Const: goto LOp_Const;
                            case Op.ConstHigh: goto LOp_ConstHigh;
                            case Op.ConstLong: goto LOp_ConstLong;
                            case Op.CopyIn: goto LOp_CopyIn;
                            case Op.CopyOut: goto LOp_CopyOut;
                            case Op.GlobalGet: goto LOp_GlobalGet;
                            case Op.GlobalGetAdd: goto LOp_GlobalGetAdd;
                            case Op.GlobalMove: goto LOp_GlobalMove;
                            case Op.GlobalSetAdd: goto LOp_GlobalSetAdd;
                            case Op.GlobalSet: goto LOp_GlobalSet;
                            case Op.TableGet: goto LOp_TableGet;
                            case Op.TableSet: goto LOp_TableSet;
                            case 0x28: goto L0x28;
                            case 0x2A: goto L0x28;
                            case 0x34: goto L0x28;
                            case Op.LoadSum: goto LOp_LoadSum;
                            case Op.LoadSumLong: goto LOp_LoadSumLong;
                            case Op.LoadSumByte: goto LOp_LoadSumByte;
                            case Op.LoadShifted: goto LOp_LoadShifted;
                            case Op.LoadShiftedLong: goto LOp_LoadShiftedLong;
                            case Op.LoadShiftedShort: goto LOp_LoadShiftedShort;
                            case Op.LoadWord: goto LOp_LoadWord;
                            case 0x35: goto L0x35;
                            case 0x29: goto L0x29;
                            case 0x2B: goto L0x29;
                            case 0x2C: goto L0x2C;
                            case 0x30: goto L0x2C;
                            case 0x2D: goto L0x2D;
                            case 0x31: goto L0x2D;
                            case 0x2E: goto L0x2E;
                            case 0x32: goto L0x2E;
                            case 0x2F: goto L0x2F;
                            case 0x33: goto L0x2F;
                            case 0x36: goto L0x36;
                            case 0x38: goto L0x36;
                            case 0x3E: goto L0x36;
                            case 0x37: goto L0x37;
                            case 0x39: goto L0x37;
                            case 0x3A: goto L0x3A;
                            case 0x3C: goto L0x3A;
                            case 0x3B: goto L0x3B;
                            case 0x3D: goto L0x3B;
#if !WASM_NO_MEMORIES
                            case Op.UseMemory: goto LOp_UseMemory;
                            case Op.MemorySize: goto LOp_MemorySize;
#else
                            case Op.MemorySize: goto LOp_MemorySize;
#endif
                            case Op.MemoryGrow: goto LOp_MemoryGrow;
                            case 0x45: goto L0x45;
                            case 0x46: goto L0x46;
                            case 0x47: goto L0x47;
                            case 0x48: goto L0x48;
                            case 0x49: goto L0x49;
                            case 0x4C: goto L0x4C;
                            case 0x4D: goto L0x4D;
                            case 0x50: goto L0x50;
                            case 0x51: goto L0x51;
                            case 0x52: goto L0x52;
                            case 0x53: goto L0x53;
                            case 0x54: goto L0x54;
                            case 0x57: goto L0x57;
                            case 0x58: goto L0x58;
                            case 0x5B: goto L0x5B;
                            case 0x5C: goto L0x5C;
                            case 0x5D: goto L0x5D;
                            case 0x5F: goto L0x5F;
                            case 0x61: goto L0x61;
                            case 0x62: goto L0x62;
                            case 0x63: goto L0x63;
                            case 0x65: goto L0x65;
                            case 0x67: goto L0x67;
                            case 0x68: goto L0x67;
                            case 0x69: goto L0x67;
                            case 0x6D: goto L0x67;
                            case 0x6E: goto L0x67;
                            case 0x6F: goto L0x67;
                            case 0x70: goto L0x67;
                            case 0x7F: goto L0x67;
                            case 0x80: goto L0x67;
                            case 0x81: goto L0x67;
                            case 0x82: goto L0x67;
                            case 0x78: goto L0x67;
                            case 0x79: goto L0x67;
                            case 0x7A: goto L0x67;
                            case 0x7B: goto L0x67;
                            case 0x8A: goto L0x67;
                            case 0x8D: goto L0x67;
                            case 0x8E: goto L0x67;
                            case 0x8F: goto L0x67;
                            case 0x90: goto L0x67;
                            case 0x96: goto L0x67;
                            case 0x97: goto L0x67;
                            case 0x98: goto L0x67;
                            case 0x9B: goto L0x67;
                            case 0x9C: goto L0x67;
                            case 0x9D: goto L0x67;
                            case 0x9E: goto L0x67;
                            case 0xA4: goto L0x67;
                            case 0xA5: goto L0x67;
                            case 0xA6: goto L0x67;
                            case 0xA8: goto L0x67;
                            case 0xA9: goto L0x67;
                            case 0xAA: goto L0x67;
                            case 0xAB: goto L0x67;
                            case 0xAE: goto L0x67;
                            case 0xAF: goto L0x67;
                            case 0xB0: goto L0x67;
                            case 0xB1: goto L0x67;
                            case 0xB4: goto L0x67;
                            case 0xB5: goto L0x67;
                            case 0xB9: goto L0x67;
                            case 0xBA: goto L0x67;
                            case Op.Saturated + 0: goto L0x67;
                            case Op.Saturated + 1: goto L0x67;
                            case Op.Saturated + 2: goto L0x67;
                            case Op.Saturated + 3: goto L0x67;
                            case Op.Saturated + 4: goto L0x67;
                            case Op.Saturated + 5: goto L0x67;
                            case Op.Saturated + 6: goto L0x67;
                            case Op.Saturated + 7: goto L0x67;
                            case 0x6A: goto L0x6A;
                            case 0x6B: goto L0x6B;
                            case 0x6C: goto L0x6C;
                            case 0x71: goto L0x71;
                            case 0x83: goto L0x71;
                            case 0x72: goto L0x72;
                            case 0x84: goto L0x72;
                            case 0x73: goto L0x73;
                            case 0x85: goto L0x73;
                            case 0x74: goto L0x74;
                            case 0x75: goto L0x75;
                            case 0x76: goto L0x76;
                            case 0x77: goto L0x77;
                            case 0x7C: goto L0x7C;
                            case 0x7D: goto L0x7D;
                            case 0x7E: goto L0x7E;
                            case 0x86: goto L0x86;
                            case 0x87: goto L0x87;
                            case 0x88: goto L0x88;
                            case 0x89: goto L0x89;
                            case 0x8B: goto L0x8B;
                            case 0x8C: goto L0x8C;
                            case 0x91: goto L0x91;
                            case 0x92: goto L0x92;
                            case 0x93: goto L0x93;
                            case 0x94: goto L0x94;
                            case 0x95: goto L0x95;
                            case 0x99: goto L0x99;
                            case 0x9A: goto L0x9A;
                            case 0x9F: goto L0x9F;
                            case 0xA0: goto L0xA0;
                            case 0xA1: goto L0xA1;
                            case 0xA2: goto L0xA2;
                            case 0xA3: goto L0xA3;
                            case 0xAC: goto L0xAC;
                            case 0xC4: goto L0xAC;
                            case 0xAD: goto L0xAD;
                            case 0xB2: goto L0xB2;
                            case 0xB3: goto L0xB3;
                            case 0xB6: goto L0xB6;
                            case 0xB7: goto L0xB7;
                            case 0xB8: goto L0xB8;
                            case 0xBB: goto L0xBB;
                            case 0xC0: goto L0xC0;
                            case 0xC2: goto L0xC0;
                            case 0xC1: goto L0xC1;
                            case 0xC3: goto L0xC1;
                            case Op.BrIfCompare + 0: goto LOp_BrIfCompare_0;
                            case Op.BrIfCompare + 1: goto LOp_BrIfCompare_1;
                            case Op.BrIfCompare + 2: goto LOp_BrIfCompare_2;
                            case Op.BrIfCompare + 3: goto LOp_BrIfCompare_3;
                            case Op.BrIfCompare + 4: goto LOp_BrIfCompare_4;
                            case Op.BrIfCompare + 5: goto LOp_BrIfCompare_5;
                            case Op.BrIfCompareConst + 0: goto LOp_BrIfCompareConst_0;
                            case Op.BrIfCompareConst + 1: goto LOp_BrIfCompareConst_1;
                            case Op.BrIfCompareConst + 2: goto LOp_BrIfCompareConst_2;
                            case Op.BrIfCompareConst + 3: goto LOp_BrIfCompareConst_3;
                            case Op.BrIfCompareConst + 4: goto LOp_BrIfCompareConst_4;
                            case Op.BrIfCompareConst + 5: goto LOp_BrIfCompareConst_5;
                            case Op.BrIfCompareLong + 0: goto LOp_BrIfCompareLong_0;
                            case Op.BrIfCompareLong + 1: goto LOp_BrIfCompareLong_1;
                            case Op.BrIfCompareLong + 2: goto LOp_BrIfCompareLong_2;
                            case Op.BrIfCompareLong + 3: goto LOp_BrIfCompareLong_3;
                            case Op.BrIfCompareLong + 4: goto LOp_BrIfCompareLong_4;
                            case Op.BrIfCompareLong + 5: goto LOp_BrIfCompareLong_5;
                            case Op.BrIfAnd: goto LOp_BrIfAnd;
                            case Op.BrIfAnd + 1: goto LOp_BrIfAnd_1;
                            case Op.BrIfAndLong: goto LOp_BrIfAndLong;
                            case Op.BrIfAndLong + 1: goto LOp_BrIfAndLong_1;
                            case Op.BrIfAndConst: goto LOp_BrIfAndConst;
                            case Op.BrIfAndConst + 1: goto LOp_BrIfAndConst_1;
                            case Op.BrIfLong: goto LOp_BrIfLong;
                            case Op.BrIfLong + 1: goto LOp_BrIfLong_1;
                            case Op.AddBr: goto LOp_AddBr;
                            case Op.AddConst: goto LOp_AddConst;
                            case Op.AddShifted: goto LOp_AddShifted;
                            case Op.ShlConst: goto LOp_ShlConst;
                            case Op.ShrSConst: goto LOp_ShrSConst;
                            case Op.ShrUConst: goto LOp_ShrUConst;
                            case Op.AndConst: goto LOp_AndConst;
                            default: goto Ldefault;
                        }
                    case 0x2E:
                    case 0x32:
                        L0x2E:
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
                        L0x2F:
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
                        L0x36:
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
                        L0x37:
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
                        L0x3A:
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
                        L0x3B:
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
                        LOp_UseMemory:
                        m = ((Memory)f.Home.Items[2][(int)(i >> 32)]).Words;
                        break;
                    case Op.MemorySize:
                        LOp_MemorySize:
                        r[Cell.D(i)] = ((Memory)f.Home.Items[2][(int)(i >> 32)]).Pages;
                        break;
#else
                    case Op.MemorySize:
                        LOp_MemorySize:
                        r[Cell.D(i)] = f.Home.Main.Pages;
                        break;
#endif
                    case Op.MemoryGrow:
                        LOp_MemoryGrow:
                        At(f, pc);
                        r[Cell.D(i)] = Grow(f.Home, (int)(i >> 32), r[Cell.A(i)]);
                        m = f.Main.Words;
                        break;

                    case 0x45:
                        L0x45:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] == 0 ? 1 : 0;
                        break;
                    case 0x46:
                        L0x46:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] == (int)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x47:
                        L0x47:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] != (int)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x48:
                        L0x48:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] < (int)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x49:
                        L0x49:
                        r[Cell.D(i)] = (uint)r[Cell.A(i)] < (uint)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x4C:
                        L0x4C:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] <= (int)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x4D:
                        L0x4D:
                        r[Cell.D(i)] = (uint)r[Cell.A(i)] <= (uint)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x50:
                        L0x50:
                        r[Cell.D(i)] = r[Cell.A(i)] == 0 ? 1 : 0;
                        break;
                    case 0x51:
                        L0x51:
                        r[Cell.D(i)] = r[Cell.A(i)] == r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x52:
                        L0x52:
                        r[Cell.D(i)] = r[Cell.A(i)] != r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x53:
                        L0x53:
                        r[Cell.D(i)] = r[Cell.A(i)] < r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x54:
                        L0x54:
                        r[Cell.D(i)] = (ulong)r[Cell.A(i)] < (ulong)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x57:
                        L0x57:
                        r[Cell.D(i)] = r[Cell.A(i)] <= r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x58:
                        L0x58:
                        r[Cell.D(i)] = (ulong)r[Cell.A(i)] <= (ulong)r[Cell.B(i)] ? 1 : 0;
                        break;
                    case 0x5B:
                        L0x5B:
                        r[Cell.D(i)] = Bits.Float(r[Cell.A(i)]) == Bits.Float(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x5C:
                        L0x5C:
                        r[Cell.D(i)] = Bits.Float(r[Cell.A(i)]) != Bits.Float(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x5D:
                        L0x5D:
                        r[Cell.D(i)] = Bits.Float(r[Cell.A(i)]) < Bits.Float(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x5F:
                        L0x5F:
                        r[Cell.D(i)] = Bits.Float(r[Cell.A(i)]) <= Bits.Float(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x61:
                        L0x61:
                        r[Cell.D(i)] = Bits.Double(r[Cell.A(i)]) == Bits.Double(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x62:
                        L0x62:
                        r[Cell.D(i)] = Bits.Double(r[Cell.A(i)]) != Bits.Double(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x63:
                        L0x63:
                        r[Cell.D(i)] = Bits.Double(r[Cell.A(i)]) < Bits.Double(r[Cell.B(i)]) ? 1 : 0;
                        break;
                    case 0x65:
                        L0x65:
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
                        L0x67:
                        At(f, pc);
                        r[Cell.D(i)] = Numerics.Rare(i, r[Cell.A(i)], r[Cell.B(i)]);
                        break;
                    case 0x6A:
                        L0x6A:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] + (int)r[Cell.B(i)];
                        i = Cell.At(c, pc++);
                        switch ((byte)i)
                        {
                            case Op.Unreachable: goto LOp_Unreachable;
                            case Op.Br: goto LOp_Br;
                            case Op.BrIf: goto LOp_BrIf;
                            case Op.BrIfNot: goto LOp_BrIfNot;
                            case Op.BrTable: goto LOp_BrTable;
                            case Op.GlobalSetReturn: goto LOp_GlobalSetReturn;
                            case Op.Return: goto LOp_Return;
                            case Op.GoOn: goto LOp_GoOn;
                            case Op.CallIndirect: goto LOp_CallIndirect;
                            case Op.CallCopy: goto LOp_CallCopy;
                            case Op.Call: goto LOp_Call;
#if !WASM_NO_FUNCTION_REFERENCES
                            case Op.CallRef: goto LOp_CallRef;
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallRef: goto LOp_ReturnCallRef;
#endif
#endif
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallIndirect: goto LOp_ReturnCallIndirect;
                            case Op.ReturnCall: goto LOp_ReturnCall;
#endif
#if !WASM_NO_STACKS
                            case Op.StackResume: goto LOp_StackResume;
                            case Op.StackSuspend: goto LOp_StackResume;
#endif
#if WASM_SWITCHING
                            case Op.Switching: goto LOp_Switching;
#endif
#if !WASM_NO_EXCEPTIONS
                            case Op.Throw: goto LOp_Throw;
                            case Op.ThrowRef: goto LOp_Throw;
#endif
                            case Op.Select: goto LOp_Select;
                            case Op.Copy: goto LOp_Copy;
                            case Op.CopyTwo: goto LOp_CopyTwo;
                            case Op.CopyRange: goto LOp_CopyRange;
                            case Op.Const: goto LOp_Const;
                            case Op.ConstHigh: goto LOp_ConstHigh;
                            case Op.ConstLong: goto LOp_ConstLong;
                            case Op.CopyIn: goto LOp_CopyIn;
                            case Op.CopyOut: goto LOp_CopyOut;
                            case Op.GlobalGet: goto LOp_GlobalGet;
                            case Op.GlobalGetAdd: goto LOp_GlobalGetAdd;
                            case Op.GlobalMove: goto LOp_GlobalMove;
                            case Op.GlobalSetAdd: goto LOp_GlobalSetAdd;
                            case Op.GlobalSet: goto LOp_GlobalSet;
                            case Op.TableGet: goto LOp_TableGet;
                            case Op.TableSet: goto LOp_TableSet;
                            case 0x28: goto L0x28;
                            case 0x2A: goto L0x28;
                            case 0x34: goto L0x28;
                            case Op.LoadSum: goto LOp_LoadSum;
                            case Op.LoadSumLong: goto LOp_LoadSumLong;
                            case Op.LoadSumByte: goto LOp_LoadSumByte;
                            case Op.LoadShifted: goto LOp_LoadShifted;
                            case Op.LoadShiftedLong: goto LOp_LoadShiftedLong;
                            case Op.LoadShiftedShort: goto LOp_LoadShiftedShort;
                            case Op.LoadWord: goto LOp_LoadWord;
                            case 0x35: goto L0x35;
                            case 0x29: goto L0x29;
                            case 0x2B: goto L0x29;
                            case 0x2C: goto L0x2C;
                            case 0x30: goto L0x2C;
                            case 0x2D: goto L0x2D;
                            case 0x31: goto L0x2D;
                            case 0x2E: goto L0x2E;
                            case 0x32: goto L0x2E;
                            case 0x2F: goto L0x2F;
                            case 0x33: goto L0x2F;
                            case 0x36: goto L0x36;
                            case 0x38: goto L0x36;
                            case 0x3E: goto L0x36;
                            case 0x37: goto L0x37;
                            case 0x39: goto L0x37;
                            case 0x3A: goto L0x3A;
                            case 0x3C: goto L0x3A;
                            case 0x3B: goto L0x3B;
                            case 0x3D: goto L0x3B;
#if !WASM_NO_MEMORIES
                            case Op.UseMemory: goto LOp_UseMemory;
                            case Op.MemorySize: goto LOp_MemorySize;
#else
                            case Op.MemorySize: goto LOp_MemorySize;
#endif
                            case Op.MemoryGrow: goto LOp_MemoryGrow;
                            case 0x45: goto L0x45;
                            case 0x46: goto L0x46;
                            case 0x47: goto L0x47;
                            case 0x48: goto L0x48;
                            case 0x49: goto L0x49;
                            case 0x4C: goto L0x4C;
                            case 0x4D: goto L0x4D;
                            case 0x50: goto L0x50;
                            case 0x51: goto L0x51;
                            case 0x52: goto L0x52;
                            case 0x53: goto L0x53;
                            case 0x54: goto L0x54;
                            case 0x57: goto L0x57;
                            case 0x58: goto L0x58;
                            case 0x5B: goto L0x5B;
                            case 0x5C: goto L0x5C;
                            case 0x5D: goto L0x5D;
                            case 0x5F: goto L0x5F;
                            case 0x61: goto L0x61;
                            case 0x62: goto L0x62;
                            case 0x63: goto L0x63;
                            case 0x65: goto L0x65;
                            case 0x67: goto L0x67;
                            case 0x68: goto L0x67;
                            case 0x69: goto L0x67;
                            case 0x6D: goto L0x67;
                            case 0x6E: goto L0x67;
                            case 0x6F: goto L0x67;
                            case 0x70: goto L0x67;
                            case 0x7F: goto L0x67;
                            case 0x80: goto L0x67;
                            case 0x81: goto L0x67;
                            case 0x82: goto L0x67;
                            case 0x78: goto L0x67;
                            case 0x79: goto L0x67;
                            case 0x7A: goto L0x67;
                            case 0x7B: goto L0x67;
                            case 0x8A: goto L0x67;
                            case 0x8D: goto L0x67;
                            case 0x8E: goto L0x67;
                            case 0x8F: goto L0x67;
                            case 0x90: goto L0x67;
                            case 0x96: goto L0x67;
                            case 0x97: goto L0x67;
                            case 0x98: goto L0x67;
                            case 0x9B: goto L0x67;
                            case 0x9C: goto L0x67;
                            case 0x9D: goto L0x67;
                            case 0x9E: goto L0x67;
                            case 0xA4: goto L0x67;
                            case 0xA5: goto L0x67;
                            case 0xA6: goto L0x67;
                            case 0xA8: goto L0x67;
                            case 0xA9: goto L0x67;
                            case 0xAA: goto L0x67;
                            case 0xAB: goto L0x67;
                            case 0xAE: goto L0x67;
                            case 0xAF: goto L0x67;
                            case 0xB0: goto L0x67;
                            case 0xB1: goto L0x67;
                            case 0xB4: goto L0x67;
                            case 0xB5: goto L0x67;
                            case 0xB9: goto L0x67;
                            case 0xBA: goto L0x67;
                            case Op.Saturated + 0: goto L0x67;
                            case Op.Saturated + 1: goto L0x67;
                            case Op.Saturated + 2: goto L0x67;
                            case Op.Saturated + 3: goto L0x67;
                            case Op.Saturated + 4: goto L0x67;
                            case Op.Saturated + 5: goto L0x67;
                            case Op.Saturated + 6: goto L0x67;
                            case Op.Saturated + 7: goto L0x67;
                            case 0x6A: goto L0x6A;
                            case 0x6B: goto L0x6B;
                            case 0x6C: goto L0x6C;
                            case 0x71: goto L0x71;
                            case 0x83: goto L0x71;
                            case 0x72: goto L0x72;
                            case 0x84: goto L0x72;
                            case 0x73: goto L0x73;
                            case 0x85: goto L0x73;
                            case 0x74: goto L0x74;
                            case 0x75: goto L0x75;
                            case 0x76: goto L0x76;
                            case 0x77: goto L0x77;
                            case 0x7C: goto L0x7C;
                            case 0x7D: goto L0x7D;
                            case 0x7E: goto L0x7E;
                            case 0x86: goto L0x86;
                            case 0x87: goto L0x87;
                            case 0x88: goto L0x88;
                            case 0x89: goto L0x89;
                            case 0x8B: goto L0x8B;
                            case 0x8C: goto L0x8C;
                            case 0x91: goto L0x91;
                            case 0x92: goto L0x92;
                            case 0x93: goto L0x93;
                            case 0x94: goto L0x94;
                            case 0x95: goto L0x95;
                            case 0x99: goto L0x99;
                            case 0x9A: goto L0x9A;
                            case 0x9F: goto L0x9F;
                            case 0xA0: goto L0xA0;
                            case 0xA1: goto L0xA1;
                            case 0xA2: goto L0xA2;
                            case 0xA3: goto L0xA3;
                            case 0xAC: goto L0xAC;
                            case 0xC4: goto L0xAC;
                            case 0xAD: goto L0xAD;
                            case 0xB2: goto L0xB2;
                            case 0xB3: goto L0xB3;
                            case 0xB6: goto L0xB6;
                            case 0xB7: goto L0xB7;
                            case 0xB8: goto L0xB8;
                            case 0xBB: goto L0xBB;
                            case 0xC0: goto L0xC0;
                            case 0xC2: goto L0xC0;
                            case 0xC1: goto L0xC1;
                            case 0xC3: goto L0xC1;
                            case Op.BrIfCompare + 0: goto LOp_BrIfCompare_0;
                            case Op.BrIfCompare + 1: goto LOp_BrIfCompare_1;
                            case Op.BrIfCompare + 2: goto LOp_BrIfCompare_2;
                            case Op.BrIfCompare + 3: goto LOp_BrIfCompare_3;
                            case Op.BrIfCompare + 4: goto LOp_BrIfCompare_4;
                            case Op.BrIfCompare + 5: goto LOp_BrIfCompare_5;
                            case Op.BrIfCompareConst + 0: goto LOp_BrIfCompareConst_0;
                            case Op.BrIfCompareConst + 1: goto LOp_BrIfCompareConst_1;
                            case Op.BrIfCompareConst + 2: goto LOp_BrIfCompareConst_2;
                            case Op.BrIfCompareConst + 3: goto LOp_BrIfCompareConst_3;
                            case Op.BrIfCompareConst + 4: goto LOp_BrIfCompareConst_4;
                            case Op.BrIfCompareConst + 5: goto LOp_BrIfCompareConst_5;
                            case Op.BrIfCompareLong + 0: goto LOp_BrIfCompareLong_0;
                            case Op.BrIfCompareLong + 1: goto LOp_BrIfCompareLong_1;
                            case Op.BrIfCompareLong + 2: goto LOp_BrIfCompareLong_2;
                            case Op.BrIfCompareLong + 3: goto LOp_BrIfCompareLong_3;
                            case Op.BrIfCompareLong + 4: goto LOp_BrIfCompareLong_4;
                            case Op.BrIfCompareLong + 5: goto LOp_BrIfCompareLong_5;
                            case Op.BrIfAnd: goto LOp_BrIfAnd;
                            case Op.BrIfAnd + 1: goto LOp_BrIfAnd_1;
                            case Op.BrIfAndLong: goto LOp_BrIfAndLong;
                            case Op.BrIfAndLong + 1: goto LOp_BrIfAndLong_1;
                            case Op.BrIfAndConst: goto LOp_BrIfAndConst;
                            case Op.BrIfAndConst + 1: goto LOp_BrIfAndConst_1;
                            case Op.BrIfLong: goto LOp_BrIfLong;
                            case Op.BrIfLong + 1: goto LOp_BrIfLong_1;
                            case Op.AddBr: goto LOp_AddBr;
                            case Op.AddConst: goto LOp_AddConst;
                            case Op.AddShifted: goto LOp_AddShifted;
                            case Op.ShlConst: goto LOp_ShlConst;
                            case Op.ShrSConst: goto LOp_ShrSConst;
                            case Op.ShrUConst: goto LOp_ShrUConst;
                            case Op.AndConst: goto LOp_AndConst;
                            default: goto Ldefault;
                        }
                    case 0x6B:
                        L0x6B:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] - (int)r[Cell.B(i)];
                        break;
                    case 0x6C:
                        L0x6C:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] * (int)r[Cell.B(i)];
                        break;
                    case 0x71:
                    case 0x83:
                        L0x71:
                        r[Cell.D(i)] = r[Cell.A(i)] & r[Cell.B(i)];
                        break;
                    case 0x72:
                    case 0x84:
                        L0x72:
                        r[Cell.D(i)] = r[Cell.A(i)] | r[Cell.B(i)];
                        break;
                    case 0x73:
                    case 0x85:
                        L0x73:
                        r[Cell.D(i)] = r[Cell.A(i)] ^ r[Cell.B(i)];
                        i = Cell.At(c, pc++);
                        switch ((byte)i)
                        {
                            case Op.Unreachable: goto LOp_Unreachable;
                            case Op.Br: goto LOp_Br;
                            case Op.BrIf: goto LOp_BrIf;
                            case Op.BrIfNot: goto LOp_BrIfNot;
                            case Op.BrTable: goto LOp_BrTable;
                            case Op.GlobalSetReturn: goto LOp_GlobalSetReturn;
                            case Op.Return: goto LOp_Return;
                            case Op.GoOn: goto LOp_GoOn;
                            case Op.CallIndirect: goto LOp_CallIndirect;
                            case Op.CallCopy: goto LOp_CallCopy;
                            case Op.Call: goto LOp_Call;
#if !WASM_NO_FUNCTION_REFERENCES
                            case Op.CallRef: goto LOp_CallRef;
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallRef: goto LOp_ReturnCallRef;
#endif
#endif
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallIndirect: goto LOp_ReturnCallIndirect;
                            case Op.ReturnCall: goto LOp_ReturnCall;
#endif
#if !WASM_NO_STACKS
                            case Op.StackResume: goto LOp_StackResume;
                            case Op.StackSuspend: goto LOp_StackResume;
#endif
#if WASM_SWITCHING
                            case Op.Switching: goto LOp_Switching;
#endif
#if !WASM_NO_EXCEPTIONS
                            case Op.Throw: goto LOp_Throw;
                            case Op.ThrowRef: goto LOp_Throw;
#endif
                            case Op.Select: goto LOp_Select;
                            case Op.Copy: goto LOp_Copy;
                            case Op.CopyTwo: goto LOp_CopyTwo;
                            case Op.CopyRange: goto LOp_CopyRange;
                            case Op.Const: goto LOp_Const;
                            case Op.ConstHigh: goto LOp_ConstHigh;
                            case Op.ConstLong: goto LOp_ConstLong;
                            case Op.CopyIn: goto LOp_CopyIn;
                            case Op.CopyOut: goto LOp_CopyOut;
                            case Op.GlobalGet: goto LOp_GlobalGet;
                            case Op.GlobalGetAdd: goto LOp_GlobalGetAdd;
                            case Op.GlobalMove: goto LOp_GlobalMove;
                            case Op.GlobalSetAdd: goto LOp_GlobalSetAdd;
                            case Op.GlobalSet: goto LOp_GlobalSet;
                            case Op.TableGet: goto LOp_TableGet;
                            case Op.TableSet: goto LOp_TableSet;
                            case 0x28: goto L0x28;
                            case 0x2A: goto L0x28;
                            case 0x34: goto L0x28;
                            case Op.LoadSum: goto LOp_LoadSum;
                            case Op.LoadSumLong: goto LOp_LoadSumLong;
                            case Op.LoadSumByte: goto LOp_LoadSumByte;
                            case Op.LoadShifted: goto LOp_LoadShifted;
                            case Op.LoadShiftedLong: goto LOp_LoadShiftedLong;
                            case Op.LoadShiftedShort: goto LOp_LoadShiftedShort;
                            case Op.LoadWord: goto LOp_LoadWord;
                            case 0x35: goto L0x35;
                            case 0x29: goto L0x29;
                            case 0x2B: goto L0x29;
                            case 0x2C: goto L0x2C;
                            case 0x30: goto L0x2C;
                            case 0x2D: goto L0x2D;
                            case 0x31: goto L0x2D;
                            case 0x2E: goto L0x2E;
                            case 0x32: goto L0x2E;
                            case 0x2F: goto L0x2F;
                            case 0x33: goto L0x2F;
                            case 0x36: goto L0x36;
                            case 0x38: goto L0x36;
                            case 0x3E: goto L0x36;
                            case 0x37: goto L0x37;
                            case 0x39: goto L0x37;
                            case 0x3A: goto L0x3A;
                            case 0x3C: goto L0x3A;
                            case 0x3B: goto L0x3B;
                            case 0x3D: goto L0x3B;
#if !WASM_NO_MEMORIES
                            case Op.UseMemory: goto LOp_UseMemory;
                            case Op.MemorySize: goto LOp_MemorySize;
#else
                            case Op.MemorySize: goto LOp_MemorySize;
#endif
                            case Op.MemoryGrow: goto LOp_MemoryGrow;
                            case 0x45: goto L0x45;
                            case 0x46: goto L0x46;
                            case 0x47: goto L0x47;
                            case 0x48: goto L0x48;
                            case 0x49: goto L0x49;
                            case 0x4C: goto L0x4C;
                            case 0x4D: goto L0x4D;
                            case 0x50: goto L0x50;
                            case 0x51: goto L0x51;
                            case 0x52: goto L0x52;
                            case 0x53: goto L0x53;
                            case 0x54: goto L0x54;
                            case 0x57: goto L0x57;
                            case 0x58: goto L0x58;
                            case 0x5B: goto L0x5B;
                            case 0x5C: goto L0x5C;
                            case 0x5D: goto L0x5D;
                            case 0x5F: goto L0x5F;
                            case 0x61: goto L0x61;
                            case 0x62: goto L0x62;
                            case 0x63: goto L0x63;
                            case 0x65: goto L0x65;
                            case 0x67: goto L0x67;
                            case 0x68: goto L0x67;
                            case 0x69: goto L0x67;
                            case 0x6D: goto L0x67;
                            case 0x6E: goto L0x67;
                            case 0x6F: goto L0x67;
                            case 0x70: goto L0x67;
                            case 0x7F: goto L0x67;
                            case 0x80: goto L0x67;
                            case 0x81: goto L0x67;
                            case 0x82: goto L0x67;
                            case 0x78: goto L0x67;
                            case 0x79: goto L0x67;
                            case 0x7A: goto L0x67;
                            case 0x7B: goto L0x67;
                            case 0x8A: goto L0x67;
                            case 0x8D: goto L0x67;
                            case 0x8E: goto L0x67;
                            case 0x8F: goto L0x67;
                            case 0x90: goto L0x67;
                            case 0x96: goto L0x67;
                            case 0x97: goto L0x67;
                            case 0x98: goto L0x67;
                            case 0x9B: goto L0x67;
                            case 0x9C: goto L0x67;
                            case 0x9D: goto L0x67;
                            case 0x9E: goto L0x67;
                            case 0xA4: goto L0x67;
                            case 0xA5: goto L0x67;
                            case 0xA6: goto L0x67;
                            case 0xA8: goto L0x67;
                            case 0xA9: goto L0x67;
                            case 0xAA: goto L0x67;
                            case 0xAB: goto L0x67;
                            case 0xAE: goto L0x67;
                            case 0xAF: goto L0x67;
                            case 0xB0: goto L0x67;
                            case 0xB1: goto L0x67;
                            case 0xB4: goto L0x67;
                            case 0xB5: goto L0x67;
                            case 0xB9: goto L0x67;
                            case 0xBA: goto L0x67;
                            case Op.Saturated + 0: goto L0x67;
                            case Op.Saturated + 1: goto L0x67;
                            case Op.Saturated + 2: goto L0x67;
                            case Op.Saturated + 3: goto L0x67;
                            case Op.Saturated + 4: goto L0x67;
                            case Op.Saturated + 5: goto L0x67;
                            case Op.Saturated + 6: goto L0x67;
                            case Op.Saturated + 7: goto L0x67;
                            case 0x6A: goto L0x6A;
                            case 0x6B: goto L0x6B;
                            case 0x6C: goto L0x6C;
                            case 0x71: goto L0x71;
                            case 0x83: goto L0x71;
                            case 0x72: goto L0x72;
                            case 0x84: goto L0x72;
                            case 0x73: goto L0x73;
                            case 0x85: goto L0x73;
                            case 0x74: goto L0x74;
                            case 0x75: goto L0x75;
                            case 0x76: goto L0x76;
                            case 0x77: goto L0x77;
                            case 0x7C: goto L0x7C;
                            case 0x7D: goto L0x7D;
                            case 0x7E: goto L0x7E;
                            case 0x86: goto L0x86;
                            case 0x87: goto L0x87;
                            case 0x88: goto L0x88;
                            case 0x89: goto L0x89;
                            case 0x8B: goto L0x8B;
                            case 0x8C: goto L0x8C;
                            case 0x91: goto L0x91;
                            case 0x92: goto L0x92;
                            case 0x93: goto L0x93;
                            case 0x94: goto L0x94;
                            case 0x95: goto L0x95;
                            case 0x99: goto L0x99;
                            case 0x9A: goto L0x9A;
                            case 0x9F: goto L0x9F;
                            case 0xA0: goto L0xA0;
                            case 0xA1: goto L0xA1;
                            case 0xA2: goto L0xA2;
                            case 0xA3: goto L0xA3;
                            case 0xAC: goto L0xAC;
                            case 0xC4: goto L0xAC;
                            case 0xAD: goto L0xAD;
                            case 0xB2: goto L0xB2;
                            case 0xB3: goto L0xB3;
                            case 0xB6: goto L0xB6;
                            case 0xB7: goto L0xB7;
                            case 0xB8: goto L0xB8;
                            case 0xBB: goto L0xBB;
                            case 0xC0: goto L0xC0;
                            case 0xC2: goto L0xC0;
                            case 0xC1: goto L0xC1;
                            case 0xC3: goto L0xC1;
                            case Op.BrIfCompare + 0: goto LOp_BrIfCompare_0;
                            case Op.BrIfCompare + 1: goto LOp_BrIfCompare_1;
                            case Op.BrIfCompare + 2: goto LOp_BrIfCompare_2;
                            case Op.BrIfCompare + 3: goto LOp_BrIfCompare_3;
                            case Op.BrIfCompare + 4: goto LOp_BrIfCompare_4;
                            case Op.BrIfCompare + 5: goto LOp_BrIfCompare_5;
                            case Op.BrIfCompareConst + 0: goto LOp_BrIfCompareConst_0;
                            case Op.BrIfCompareConst + 1: goto LOp_BrIfCompareConst_1;
                            case Op.BrIfCompareConst + 2: goto LOp_BrIfCompareConst_2;
                            case Op.BrIfCompareConst + 3: goto LOp_BrIfCompareConst_3;
                            case Op.BrIfCompareConst + 4: goto LOp_BrIfCompareConst_4;
                            case Op.BrIfCompareConst + 5: goto LOp_BrIfCompareConst_5;
                            case Op.BrIfCompareLong + 0: goto LOp_BrIfCompareLong_0;
                            case Op.BrIfCompareLong + 1: goto LOp_BrIfCompareLong_1;
                            case Op.BrIfCompareLong + 2: goto LOp_BrIfCompareLong_2;
                            case Op.BrIfCompareLong + 3: goto LOp_BrIfCompareLong_3;
                            case Op.BrIfCompareLong + 4: goto LOp_BrIfCompareLong_4;
                            case Op.BrIfCompareLong + 5: goto LOp_BrIfCompareLong_5;
                            case Op.BrIfAnd: goto LOp_BrIfAnd;
                            case Op.BrIfAnd + 1: goto LOp_BrIfAnd_1;
                            case Op.BrIfAndLong: goto LOp_BrIfAndLong;
                            case Op.BrIfAndLong + 1: goto LOp_BrIfAndLong_1;
                            case Op.BrIfAndConst: goto LOp_BrIfAndConst;
                            case Op.BrIfAndConst + 1: goto LOp_BrIfAndConst_1;
                            case Op.BrIfLong: goto LOp_BrIfLong;
                            case Op.BrIfLong + 1: goto LOp_BrIfLong_1;
                            case Op.AddBr: goto LOp_AddBr;
                            case Op.AddConst: goto LOp_AddConst;
                            case Op.AddShifted: goto LOp_AddShifted;
                            case Op.ShlConst: goto LOp_ShlConst;
                            case Op.ShrSConst: goto LOp_ShrSConst;
                            case Op.ShrUConst: goto LOp_ShrUConst;
                            case Op.AndConst: goto LOp_AndConst;
                            default: goto Ldefault;
                        }
                    case 0x74:
                        L0x74:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] << (int)r[Cell.B(i)];
                        break;
                    case 0x75:
                        L0x75:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] >> (int)r[Cell.B(i)];
                        break;
                    case 0x76:
                        L0x76:
                        r[Cell.D(i)] = (int)((uint)r[Cell.A(i)] >> (int)r[Cell.B(i)]);
                        break;
                    case 0x77:
                        L0x77:
                        {
                            uint x = (uint)r[Cell.A(i)];
                            int k = (int)r[Cell.B(i)] & 31;
                            r[Cell.D(i)] = (int)(x << k | x >> (32 - k & 31));
                        }
                        break;
                    case 0x7C:
                        L0x7C:
                        r[Cell.D(i)] = r[Cell.A(i)] + r[Cell.B(i)];
                        break;
                    case 0x7D:
                        L0x7D:
                        r[Cell.D(i)] = r[Cell.A(i)] - r[Cell.B(i)];
                        break;
                    case 0x7E:
                        L0x7E:
                        r[Cell.D(i)] = r[Cell.A(i)] * r[Cell.B(i)];
                        break;
                    case 0x86:
                        L0x86:
                        r[Cell.D(i)] = r[Cell.A(i)] << (int)r[Cell.B(i)];
                        break;
                    case 0x87:
                        L0x87:
                        r[Cell.D(i)] = r[Cell.A(i)] >> (int)r[Cell.B(i)];
                        break;
                    case 0x88:
                        L0x88:
                        r[Cell.D(i)] = (long)((ulong)r[Cell.A(i)] >> (int)r[Cell.B(i)]);
                        break;
                    case 0x89:
                        L0x89:
                        {
                            ulong x = (ulong)r[Cell.A(i)];
                            int k = (int)r[Cell.B(i)] & 63;
                            r[Cell.D(i)] = (long)(x << k | x >> (64 - k & 63));
                        }
                        break;
                    case 0x8B:
                        L0x8B:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] & 0x7FFFFFFF;
                        break;
                    case 0x8C:
                        L0x8C:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] ^ int.MinValue;
                        break;
                    case 0x91:
                        L0x91:
                        r[Cell.D(i)] = Bits.Of((float)Math.Sqrt(Bits.Float(r[Cell.A(i)])));
                        break;
                    case 0x92:
                        L0x92:
                        r[Cell.D(i)] = Bits.Of((float)(Bits.Float(r[Cell.A(i)]) + Bits.Float(r[Cell.B(i)])));
                        break;
                    case 0x93:
                        L0x93:
                        r[Cell.D(i)] = Bits.Of((float)(Bits.Float(r[Cell.A(i)]) - Bits.Float(r[Cell.B(i)])));
                        break;
                    case 0x94:
                        L0x94:
                        r[Cell.D(i)] = Bits.Of((float)(Bits.Float(r[Cell.A(i)]) * Bits.Float(r[Cell.B(i)])));
                        break;
                    case 0x95:
                        L0x95:
                        r[Cell.D(i)] = Bits.Of((float)(Bits.Float(r[Cell.A(i)]) / Bits.Float(r[Cell.B(i)])));
                        break;
                    case 0x99:
                        L0x99:
                        r[Cell.D(i)] = r[Cell.A(i)] & long.MaxValue;
                        break;
                    case 0x9A:
                        L0x9A:
                        r[Cell.D(i)] = r[Cell.A(i)] ^ long.MinValue;
                        break;
                    case 0x9F:
                        L0x9F:
                        r[Cell.D(i)] = Bits.Of(Math.Sqrt(Bits.Double(r[Cell.A(i)])));
                        break;
                    case 0xA0:
                        L0xA0:
                        r[Cell.D(i)] = Bits.Of(Bits.Double(r[Cell.A(i)]) + Bits.Double(r[Cell.B(i)]));
                        break;
                    case 0xA1:
                        L0xA1:
                        r[Cell.D(i)] = Bits.Of(Bits.Double(r[Cell.A(i)]) - Bits.Double(r[Cell.B(i)]));
                        break;
                    case 0xA2:
                        L0xA2:
                        r[Cell.D(i)] = Bits.Of(Bits.Double(r[Cell.A(i)]) * Bits.Double(r[Cell.B(i)]));
                        break;
                    case 0xA3:
                        L0xA3:
                        r[Cell.D(i)] = Bits.Of(Bits.Double(r[Cell.A(i)]) / Bits.Double(r[Cell.B(i)]));
                        break;
                    case 0xAC:
                    case 0xC4:
                        L0xAC:
                        r[Cell.D(i)] = (int)r[Cell.A(i)];
                        break;
                    case 0xAD:
                        L0xAD:
                        r[Cell.D(i)] = (uint)r[Cell.A(i)];
                        break;
                    case 0xB2:
                        L0xB2:
                        r[Cell.D(i)] = Bits.Of((float)(int)r[Cell.A(i)]);
                        break;
                    case 0xB3:
                        L0xB3:
                        r[Cell.D(i)] = Bits.Of((float)(long)(uint)r[Cell.A(i)]);
                        break;
                    case 0xB6:
                        L0xB6:
                        r[Cell.D(i)] = Bits.Of((float)Bits.Double(r[Cell.A(i)]));
                        break;
                    case 0xB7:
                        L0xB7:
                        r[Cell.D(i)] = Bits.Of((double)(int)r[Cell.A(i)]);
                        break;
                    case 0xB8:
                        L0xB8:
                        r[Cell.D(i)] = Bits.Of((double)(uint)r[Cell.A(i)]);
                        break;
                    case 0xBB:
                        L0xBB:
                        r[Cell.D(i)] = Bits.Of((double)Bits.Float(r[Cell.A(i)]));
                        break;
                    case 0xC0:
                    case 0xC2:
                        L0xC0:
                        r[Cell.D(i)] = (sbyte)r[Cell.A(i)];
                        break;
                    case 0xC1:
                    case 0xC3:
                        L0xC1:
                        r[Cell.D(i)] = (short)r[Cell.A(i)];
                        break;

                    case Op.BrIfCompare + 0:
                        LOp_BrIfCompare_0:
                        if ((int)r[Cell.D(i)] == (int)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 1:
                        LOp_BrIfCompare_1:
                        if ((int)r[Cell.D(i)] != (int)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 2:
                        LOp_BrIfCompare_2:
                        if ((int)r[Cell.D(i)] < (int)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 3:
                        LOp_BrIfCompare_3:
                        if ((uint)r[Cell.D(i)] < (uint)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 4:
                        LOp_BrIfCompare_4:
                        if ((int)r[Cell.D(i)] <= (int)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompare + 5:
                        LOp_BrIfCompare_5:
                        if ((uint)r[Cell.D(i)] <= (uint)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 0:
                        LOp_BrIfCompareConst_0:
                        if ((int)r[Cell.A(i)] == (short)(i >> 32))
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 1:
                        LOp_BrIfCompareConst_1:
                        if ((int)r[Cell.A(i)] != (short)(i >> 32))
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 2:
                        LOp_BrIfCompareConst_2:
                        if ((int)r[Cell.A(i)] < (short)(i >> 32))
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 3:
                        LOp_BrIfCompareConst_3:
                        if ((uint)r[Cell.A(i)] < (uint)(short)(i >> 32))
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 4:
                        LOp_BrIfCompareConst_4:
                        if ((int)r[Cell.A(i)] >= (short)(i >> 32))
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareConst + 5:
                        LOp_BrIfCompareConst_5:
                        if ((uint)r[Cell.A(i)] >= (uint)(short)(i >> 32))
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareLong + 0:
                        LOp_BrIfCompareLong_0:
                        if (r[Cell.D(i)] == r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareLong + 1:
                        LOp_BrIfCompareLong_1:
                        if (r[Cell.D(i)] != r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareLong + 2:
                        LOp_BrIfCompareLong_2:
                        if (r[Cell.D(i)] < r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareLong + 3:
                        LOp_BrIfCompareLong_3:
                        if ((ulong)r[Cell.D(i)] < (ulong)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareLong + 4:
                        LOp_BrIfCompareLong_4:
                        if (r[Cell.D(i)] <= r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfCompareLong + 5:
                        LOp_BrIfCompareLong_5:
                        if ((ulong)r[Cell.D(i)] <= (ulong)r[Cell.A(i)])
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfAnd:
                        LOp_BrIfAnd:
                        if (((int)r[Cell.D(i)] & (int)r[Cell.A(i)]) != 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfAnd + 1:
                        LOp_BrIfAnd_1:
                        if (((int)r[Cell.D(i)] & (int)r[Cell.A(i)]) == 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfAndLong:
                        LOp_BrIfAndLong:
                        if ((r[Cell.D(i)] & r[Cell.A(i)]) != 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfAndLong + 1:
                        LOp_BrIfAndLong_1:
                        if ((r[Cell.D(i)] & r[Cell.A(i)]) == 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfAndConst:
                        LOp_BrIfAndConst:
                        if (((int)r[Cell.A(i)] & (short)(i >> 32)) != 0)
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfAndConst + 1:
                        LOp_BrIfAndConst_1:
                        if (((int)r[Cell.A(i)] & (short)(i >> 32)) == 0)
                        {
                            go = (short)(i >> 48);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfLong:
                        LOp_BrIfLong:
                        if (r[Cell.A(i)] != 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.BrIfLong + 1:
                        LOp_BrIfLong_1:
                        if (r[Cell.A(i)] == 0)
                        {
                            go = (int)(i >> 32);
                            goto Taken;
                        }
                        break;
                    case Op.AddBr:
                        LOp_AddBr:
                        r[Cell.A(i)] = (int)r[Cell.A(i)] + (short)(i >> 32);
                        go = (short)(i >> 48);
                        goto Taken;
                    case Op.AddConst:
                        LOp_AddConst:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] + (int)(i >> 32);
                        i = Cell.At(c, pc++);
                        switch ((byte)i)
                        {
                            case Op.Unreachable: goto LOp_Unreachable;
                            case Op.Br: goto LOp_Br;
                            case Op.BrIf: goto LOp_BrIf;
                            case Op.BrIfNot: goto LOp_BrIfNot;
                            case Op.BrTable: goto LOp_BrTable;
                            case Op.GlobalSetReturn: goto LOp_GlobalSetReturn;
                            case Op.Return: goto LOp_Return;
                            case Op.GoOn: goto LOp_GoOn;
                            case Op.CallIndirect: goto LOp_CallIndirect;
                            case Op.CallCopy: goto LOp_CallCopy;
                            case Op.Call: goto LOp_Call;
#if !WASM_NO_FUNCTION_REFERENCES
                            case Op.CallRef: goto LOp_CallRef;
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallRef: goto LOp_ReturnCallRef;
#endif
#endif
#if !WASM_NO_TAIL_CALLS
                            case Op.ReturnCallIndirect: goto LOp_ReturnCallIndirect;
                            case Op.ReturnCall: goto LOp_ReturnCall;
#endif
#if !WASM_NO_STACKS
                            case Op.StackResume: goto LOp_StackResume;
                            case Op.StackSuspend: goto LOp_StackResume;
#endif
#if WASM_SWITCHING
                            case Op.Switching: goto LOp_Switching;
#endif
#if !WASM_NO_EXCEPTIONS
                            case Op.Throw: goto LOp_Throw;
                            case Op.ThrowRef: goto LOp_Throw;
#endif
                            case Op.Select: goto LOp_Select;
                            case Op.Copy: goto LOp_Copy;
                            case Op.CopyTwo: goto LOp_CopyTwo;
                            case Op.CopyRange: goto LOp_CopyRange;
                            case Op.Const: goto LOp_Const;
                            case Op.ConstHigh: goto LOp_ConstHigh;
                            case Op.ConstLong: goto LOp_ConstLong;
                            case Op.CopyIn: goto LOp_CopyIn;
                            case Op.CopyOut: goto LOp_CopyOut;
                            case Op.GlobalGet: goto LOp_GlobalGet;
                            case Op.GlobalGetAdd: goto LOp_GlobalGetAdd;
                            case Op.GlobalMove: goto LOp_GlobalMove;
                            case Op.GlobalSetAdd: goto LOp_GlobalSetAdd;
                            case Op.GlobalSet: goto LOp_GlobalSet;
                            case Op.TableGet: goto LOp_TableGet;
                            case Op.TableSet: goto LOp_TableSet;
                            case 0x28: goto L0x28;
                            case 0x2A: goto L0x28;
                            case 0x34: goto L0x28;
                            case Op.LoadSum: goto LOp_LoadSum;
                            case Op.LoadSumLong: goto LOp_LoadSumLong;
                            case Op.LoadSumByte: goto LOp_LoadSumByte;
                            case Op.LoadShifted: goto LOp_LoadShifted;
                            case Op.LoadShiftedLong: goto LOp_LoadShiftedLong;
                            case Op.LoadShiftedShort: goto LOp_LoadShiftedShort;
                            case Op.LoadWord: goto LOp_LoadWord;
                            case 0x35: goto L0x35;
                            case 0x29: goto L0x29;
                            case 0x2B: goto L0x29;
                            case 0x2C: goto L0x2C;
                            case 0x30: goto L0x2C;
                            case 0x2D: goto L0x2D;
                            case 0x31: goto L0x2D;
                            case 0x2E: goto L0x2E;
                            case 0x32: goto L0x2E;
                            case 0x2F: goto L0x2F;
                            case 0x33: goto L0x2F;
                            case 0x36: goto L0x36;
                            case 0x38: goto L0x36;
                            case 0x3E: goto L0x36;
                            case 0x37: goto L0x37;
                            case 0x39: goto L0x37;
                            case 0x3A: goto L0x3A;
                            case 0x3C: goto L0x3A;
                            case 0x3B: goto L0x3B;
                            case 0x3D: goto L0x3B;
#if !WASM_NO_MEMORIES
                            case Op.UseMemory: goto LOp_UseMemory;
                            case Op.MemorySize: goto LOp_MemorySize;
#else
                            case Op.MemorySize: goto LOp_MemorySize;
#endif
                            case Op.MemoryGrow: goto LOp_MemoryGrow;
                            case 0x45: goto L0x45;
                            case 0x46: goto L0x46;
                            case 0x47: goto L0x47;
                            case 0x48: goto L0x48;
                            case 0x49: goto L0x49;
                            case 0x4C: goto L0x4C;
                            case 0x4D: goto L0x4D;
                            case 0x50: goto L0x50;
                            case 0x51: goto L0x51;
                            case 0x52: goto L0x52;
                            case 0x53: goto L0x53;
                            case 0x54: goto L0x54;
                            case 0x57: goto L0x57;
                            case 0x58: goto L0x58;
                            case 0x5B: goto L0x5B;
                            case 0x5C: goto L0x5C;
                            case 0x5D: goto L0x5D;
                            case 0x5F: goto L0x5F;
                            case 0x61: goto L0x61;
                            case 0x62: goto L0x62;
                            case 0x63: goto L0x63;
                            case 0x65: goto L0x65;
                            case 0x67: goto L0x67;
                            case 0x68: goto L0x67;
                            case 0x69: goto L0x67;
                            case 0x6D: goto L0x67;
                            case 0x6E: goto L0x67;
                            case 0x6F: goto L0x67;
                            case 0x70: goto L0x67;
                            case 0x7F: goto L0x67;
                            case 0x80: goto L0x67;
                            case 0x81: goto L0x67;
                            case 0x82: goto L0x67;
                            case 0x78: goto L0x67;
                            case 0x79: goto L0x67;
                            case 0x7A: goto L0x67;
                            case 0x7B: goto L0x67;
                            case 0x8A: goto L0x67;
                            case 0x8D: goto L0x67;
                            case 0x8E: goto L0x67;
                            case 0x8F: goto L0x67;
                            case 0x90: goto L0x67;
                            case 0x96: goto L0x67;
                            case 0x97: goto L0x67;
                            case 0x98: goto L0x67;
                            case 0x9B: goto L0x67;
                            case 0x9C: goto L0x67;
                            case 0x9D: goto L0x67;
                            case 0x9E: goto L0x67;
                            case 0xA4: goto L0x67;
                            case 0xA5: goto L0x67;
                            case 0xA6: goto L0x67;
                            case 0xA8: goto L0x67;
                            case 0xA9: goto L0x67;
                            case 0xAA: goto L0x67;
                            case 0xAB: goto L0x67;
                            case 0xAE: goto L0x67;
                            case 0xAF: goto L0x67;
                            case 0xB0: goto L0x67;
                            case 0xB1: goto L0x67;
                            case 0xB4: goto L0x67;
                            case 0xB5: goto L0x67;
                            case 0xB9: goto L0x67;
                            case 0xBA: goto L0x67;
                            case Op.Saturated + 0: goto L0x67;
                            case Op.Saturated + 1: goto L0x67;
                            case Op.Saturated + 2: goto L0x67;
                            case Op.Saturated + 3: goto L0x67;
                            case Op.Saturated + 4: goto L0x67;
                            case Op.Saturated + 5: goto L0x67;
                            case Op.Saturated + 6: goto L0x67;
                            case Op.Saturated + 7: goto L0x67;
                            case 0x6A: goto L0x6A;
                            case 0x6B: goto L0x6B;
                            case 0x6C: goto L0x6C;
                            case 0x71: goto L0x71;
                            case 0x83: goto L0x71;
                            case 0x72: goto L0x72;
                            case 0x84: goto L0x72;
                            case 0x73: goto L0x73;
                            case 0x85: goto L0x73;
                            case 0x74: goto L0x74;
                            case 0x75: goto L0x75;
                            case 0x76: goto L0x76;
                            case 0x77: goto L0x77;
                            case 0x7C: goto L0x7C;
                            case 0x7D: goto L0x7D;
                            case 0x7E: goto L0x7E;
                            case 0x86: goto L0x86;
                            case 0x87: goto L0x87;
                            case 0x88: goto L0x88;
                            case 0x89: goto L0x89;
                            case 0x8B: goto L0x8B;
                            case 0x8C: goto L0x8C;
                            case 0x91: goto L0x91;
                            case 0x92: goto L0x92;
                            case 0x93: goto L0x93;
                            case 0x94: goto L0x94;
                            case 0x95: goto L0x95;
                            case 0x99: goto L0x99;
                            case 0x9A: goto L0x9A;
                            case 0x9F: goto L0x9F;
                            case 0xA0: goto L0xA0;
                            case 0xA1: goto L0xA1;
                            case 0xA2: goto L0xA2;
                            case 0xA3: goto L0xA3;
                            case 0xAC: goto L0xAC;
                            case 0xC4: goto L0xAC;
                            case 0xAD: goto L0xAD;
                            case 0xB2: goto L0xB2;
                            case 0xB3: goto L0xB3;
                            case 0xB6: goto L0xB6;
                            case 0xB7: goto L0xB7;
                            case 0xB8: goto L0xB8;
                            case 0xBB: goto L0xBB;
                            case 0xC0: goto L0xC0;
                            case 0xC2: goto L0xC0;
                            case 0xC1: goto L0xC1;
                            case 0xC3: goto L0xC1;
                            case Op.BrIfCompare + 0: goto LOp_BrIfCompare_0;
                            case Op.BrIfCompare + 1: goto LOp_BrIfCompare_1;
                            case Op.BrIfCompare + 2: goto LOp_BrIfCompare_2;
                            case Op.BrIfCompare + 3: goto LOp_BrIfCompare_3;
                            case Op.BrIfCompare + 4: goto LOp_BrIfCompare_4;
                            case Op.BrIfCompare + 5: goto LOp_BrIfCompare_5;
                            case Op.BrIfCompareConst + 0: goto LOp_BrIfCompareConst_0;
                            case Op.BrIfCompareConst + 1: goto LOp_BrIfCompareConst_1;
                            case Op.BrIfCompareConst + 2: goto LOp_BrIfCompareConst_2;
                            case Op.BrIfCompareConst + 3: goto LOp_BrIfCompareConst_3;
                            case Op.BrIfCompareConst + 4: goto LOp_BrIfCompareConst_4;
                            case Op.BrIfCompareConst + 5: goto LOp_BrIfCompareConst_5;
                            case Op.BrIfCompareLong + 0: goto LOp_BrIfCompareLong_0;
                            case Op.BrIfCompareLong + 1: goto LOp_BrIfCompareLong_1;
                            case Op.BrIfCompareLong + 2: goto LOp_BrIfCompareLong_2;
                            case Op.BrIfCompareLong + 3: goto LOp_BrIfCompareLong_3;
                            case Op.BrIfCompareLong + 4: goto LOp_BrIfCompareLong_4;
                            case Op.BrIfCompareLong + 5: goto LOp_BrIfCompareLong_5;
                            case Op.BrIfAnd: goto LOp_BrIfAnd;
                            case Op.BrIfAnd + 1: goto LOp_BrIfAnd_1;
                            case Op.BrIfAndLong: goto LOp_BrIfAndLong;
                            case Op.BrIfAndLong + 1: goto LOp_BrIfAndLong_1;
                            case Op.BrIfAndConst: goto LOp_BrIfAndConst;
                            case Op.BrIfAndConst + 1: goto LOp_BrIfAndConst_1;
                            case Op.BrIfLong: goto LOp_BrIfLong;
                            case Op.BrIfLong + 1: goto LOp_BrIfLong_1;
                            case Op.AddBr: goto LOp_AddBr;
                            case Op.AddConst: goto LOp_AddConst;
                            case Op.AddShifted: goto LOp_AddShifted;
                            case Op.ShlConst: goto LOp_ShlConst;
                            case Op.ShrSConst: goto LOp_ShrSConst;
                            case Op.ShrUConst: goto LOp_ShrUConst;
                            case Op.AndConst: goto LOp_AndConst;
                            default: goto Ldefault;
                        }
                    case Op.AddShifted:
                        LOp_AddShifted:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] + ((int)r[Cell.B(i)] << (int)(i >> 44));
                        break;
                    case Op.ShlConst:
                        LOp_ShlConst:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] << (int)(i >> 32);
                        break;
                    case Op.ShrSConst:
                        LOp_ShrSConst:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] >> (int)(i >> 32);
                        break;
                    case Op.ShrUConst:
                        LOp_ShrUConst:
                        r[Cell.D(i)] = (int)((uint)r[Cell.A(i)] >> (int)(i >> 32));
                        break;
                    case Op.AndConst:
                        LOp_AndConst:
                        r[Cell.D(i)] = (int)r[Cell.A(i)] & (int)(i >> 32);
                        break;
                    default:
                        Ldefault:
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
    }
}
#endif
