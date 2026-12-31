// By hand, for three loops: each instruction calls the next one through a pointer to a function, as wasm3 does in C. The register code is the core's own.
using System;
using System.Runtime.InteropServices;

namespace PocketWasm
{
    public static unsafe class Threaded
    {
        struct T
        {
            public delegate* <T*, long*, byte*, long, Ctx*, void> Do;
            public int D,
                A;
            public long B;
        }

        struct Frame
        {
            public T* Back;
            public long* S;
            public long Pc;
        }

        struct Ctx
        {
            public long End;
            public Frame* Frames,
                Bottom,
                Last;
            public long* Top;
            public T** Codes;
            public int* Needs;
            public int Trap;
        }

        static T** codes;
        static int* needs;
        static Frame* frames;
        const int Depth = 10000;
        static string[] traps = { null, "out of bounds memory access", "call stack exhausted", "out of fuel" };

        static T* Take(Function f)
        {
            T* t = (T*)Marshal.AllocHGlobal(sizeof(T) * f.Code.Length);
            for (int k = 0; k < f.Code.Length; k++)
            {
                Ins i = f.Code[k];
                T* x = t + k;
                x->D = i.D;
                x->A = i.A;
                x->B = i.B;
                // A jump: how far, from the instruction behind it.
                void J(T* y)
                {
                    y->D = i.D - k - 1;
                }
                switch (i.Op)
                {
                    case Op.Loop:
                        x->Do = &Loop;
                        x->B = k + 1;
                        break;
                    case Op.Br:
                        x->Do = &Br;
                        J(x);
                        break;
                    case Op.BrIf:
                        x->Do = &BrIf;
                        J(x);
                        break;
                    case Op.BrIfNot:
                        x->Do = &BrIfNot;
                        J(x);
                        break;
                    case Op.BrIfCompareConst + 1:
                        x->Do = &NeConst;
                        J(x);
                        break;
                    case Op.BrIfCompareConst + 3:
                        x->Do = &LtUConst;
                        J(x);
                        break;
                    case Op.BrIfCompareConst + 5:
                        x->Do = &GtUConst;
                        J(x);
                        break;
                    case Op.BrIfCompareConst + 8:
                        x->Do = &GeConst;
                        J(x);
                        break;
                    case Op.BrIfCompareConst + 9:
                        x->Do = &GeUConst;
                        J(x);
                        break;
                    case Op.Const:
                        x->Do = &Const;
                        x->B = (long)i.B << 32 | (uint)i.A;
                        break;
                    case Op.Copy:
                        x->Do = &Copy;
                        break;
                    case Op.AndConst:
                        x->Do = &AndConst;
                        break;
                    case Op.AddConst:
                        x->Do = &AddConst;
                        break;
                    case Op.ShlConst:
                        x->Do = &ShlConst;
                        break;
                    case 0x6A:
                        x->Do = &Add;
                        break;
                    case 0x6B:
                        x->Do = &Sub;
                        break;
                    case 0x73:
                        x->Do = &Xor;
                        break;
                    case 0x4A:
                        x->Do = &Gt;
                        break;
                    case 0x4B:
                        x->Do = &GtU;
                        break;
                    case 0x2D:
                        x->Do = &LoadByte;
                        break;
                    case 0x37:
                        x->Do = &StoreLong;
                        break;
                    case 0x3A:
                        x->Do = &StoreByte;
                        break;
                    case Op.Call:
                        x->Do = &Call;
                        x->B = k + 1;
                        break;
                    case Op.Return:
                        x->Do = &Return;
                        x->B = k + 1;
                        break;
                    default:
                        throw new Exception("operation " + i.Op);
                }
            }
            codes[f.Address] = t;
            needs[f.Address] = f.Frame;
            return t;
        }

        static void Loop(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            if (fuel < i->B)
            {
                c->Trap = 3;
                return;
            }
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void Br(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            int d = i->D;
            i += d + 1;
            i->Do(i, s, m, fuel + d, c);
        }

        static void BrIf(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            if ((int)s[i->A] != 0)
            {
                int d = i->D;
                i += d + 1;
                i->Do(i, s, m, fuel + d, c);
                return;
            }
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void BrIfNot(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            if ((int)s[i->A] == 0)
            {
                int d = i->D;
                i += d + 1;
                i->Do(i, s, m, fuel + d, c);
                return;
            }
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void NeConst(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            if ((int)s[i->A] != (int)i->B)
            {
                int d = i->D;
                i += d + 1;
                i->Do(i, s, m, fuel + d, c);
                return;
            }
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void LtUConst(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            if ((uint)s[i->A] < (uint)i->B)
            {
                int d = i->D;
                i += d + 1;
                i->Do(i, s, m, fuel + d, c);
                return;
            }
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void GtUConst(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            if ((uint)s[i->A] > (uint)i->B)
            {
                int d = i->D;
                i += d + 1;
                i->Do(i, s, m, fuel + d, c);
                return;
            }
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void GeConst(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            if ((int)s[i->A] >= (int)i->B)
            {
                int d = i->D;
                i += d + 1;
                i->Do(i, s, m, fuel + d, c);
                return;
            }
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void GeUConst(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            if ((uint)s[i->A] >= (uint)i->B)
            {
                int d = i->D;
                i += d + 1;
                i->Do(i, s, m, fuel + d, c);
                return;
            }
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void Const(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            s[i->D] = i->B;
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void Copy(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            s[i->D] = s[i->A];
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void AndConst(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            s[i->D] = (int)s[i->A] & (int)i->B;
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void AddConst(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            s[i->D] = (int)s[i->A] + (int)i->B;
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void ShlConst(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            s[i->D] = (int)s[i->A] << (int)i->B;
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void Add(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            s[i->D] = (int)s[i->A] + (int)s[i->B];
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void Sub(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            s[i->D] = (int)s[i->A] - (int)s[i->B];
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void Xor(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            s[i->D] = s[i->A] ^ s[i->B];
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void Gt(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            s[i->D] = (int)s[i->A] > (int)s[i->B] ? 1 : 0;
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void GtU(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            s[i->D] = (uint)s[i->A] > (uint)s[i->B] ? 1 : 0;
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void LoadByte(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            long e = (uint)s[i->A] + (long)(uint)i->B;
            if (e + 1 > c->End)
            {
                c->Trap = 1;
                return;
            }
            s[i->D] = m[e];
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void StoreLong(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            long e = (uint)s[i->A] + (long)(uint)i->D;
            if (e + 8 > c->End)
            {
                c->Trap = 1;
                return;
            }
            *(long*)(m + e) = s[i->B];
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void StoreByte(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            long e = (uint)s[i->A] + (long)(uint)i->D;
            if (e + 1 > c->End)
            {
                c->Trap = 1;
                return;
            }
            m[e] = (byte)s[i->B];
            i++;
            i->Do(i, s, m, fuel, c);
        }

        static void Call(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            long* at = s + i->A;
            Frame* f = c->Frames;
            int n = i->D;
            if (f == c->Last || at + c->Needs[n] > c->Top)
            {
                c->Trap = 2;
                return;
            }
            f->Back = i + 1;
            f->S = s;
            f->Pc = i->B;
            c->Frames = f + 1;
            fuel -= i->B + 1;
            i = c->Codes[n];
            i->Do(i, at, m, fuel, c);
        }

        static void Return(T* i, long* s, byte* m, long fuel, Ctx* c)
        {
            Frame* f = c->Frames - 1;
            s[0] = s[i->A];
            fuel -= i->B;
            if (f < c->Bottom)
                return;
            c->Frames = f;
            i = f->Back;
            i->Do(i, f->S, m, fuel + f->Pc, c);
        }

        public static int Run(Instance one, string name, int n, long fuel = 1L << 60, int depth = Depth)
        {
            var f = (Function)one.Function(name);
            var store = one.Store;
            if (codes == null)
            {
                codes = (T**)Marshal.AllocHGlobal(8 * 1000);
                needs = (int*)Marshal.AllocHGlobal(4 * 1000);
                frames = (Frame*)Marshal.AllocHGlobal(sizeof(Frame) * Depth);
                for (int k = 0; k < 1000; k++)
                    codes[k] = null;
            }
            if (codes[f.Address] == null)
                Take(f);
            Ctx c;
            c.End = one.Main.Size;
            c.Bottom = c.Frames = frames;
            c.Last = frames + depth;
            c.Top = store.StackAt + store.Stack.Length;
            c.Codes = codes;
            c.Needs = needs;
            c.Trap = 0;
            long* s = store.StackAt;
            s[0] = n;
            for (int k = 1; k < f.Locals; k++)
                s[k] = 0;
            T* i = codes[f.Address];
            i->Do(i, s, one.Main.Bytes, fuel, &c);
            if (c.Trap != 0)
                throw new Exception(traps[c.Trap]);
            return (int)s[0];
        }
    }
}
