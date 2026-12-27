// A small RV32IMFD interpreter in safe C#, translated once into cells, for the
// alternatives trial (docs/research/2026-12-27-risc-v-trial.md). Throwaway.
// No unsafe, no reflection, no runtime code generation: the bar the real core keeps.
using System;

namespace Rv32
{
    // One decoded instruction. Translated once from the 32-bit word, then run from here.
    struct Cell
    {
        public byte Op; // an Op below
        public byte A, B, C; // rd/rs1, rs1/rs2, rs2/rs3 as each op needs
        public int Imm; // immediate, shift amount, or rounding mode
    }

    static class Op
    {
        public const byte
            Lui = 1, Auipc = 2, Jal = 3, Jalr = 4,
            Beq = 5, Bne = 6, Blt = 7, Bge = 8, Bltu = 9, Bgeu = 10,
            Lb = 11, Lh = 12, Lw = 13, Lbu = 14, Lhu = 15, Sb = 16, Sh = 17, Sw = 18,
            Addi = 19, Slti = 20, Sltiu = 21, Xori = 22, Ori = 23, Andi = 24, Slli = 25, Srli = 26, Srai = 27,
            Add = 28, Sub = 29, Sll = 30, Slt = 31, Sltu = 32, Xor = 33, Srl = 34, Sra = 35, Or = 36, And = 37,
            Mul = 38, Mulh = 39, Mulhsu = 40, Mulhu = 41, Div = 42, Divu = 43, Rem = 44, Remu = 45,
            Flw = 46, Fld = 47, Fsw = 48, Fsd = 49,
            // single and double share an op; A kind bit in Imm's low bit says which (0 single, 1 double).
            Fadd = 50, Fsub = 51, Fmul = 52, Fdiv = 53, Fsqrt = 54, Fmin = 55, Fmax = 56, Fsgnj = 57, Fsgnjn = 58, Fsgnjx = 59,
            Feq = 60, Flt = 61, Fle = 62, FcvtWF = 63, FcvtWuF = 64, FcvtFW = 65, FcvtFWu = 66, FmvXF = 67, FmvFX = 68,
            FcvtSD = 69, FcvtDS = 70, Fmadd = 71, Fmsub = 72, Fnmsub = 73, Fnmadd = 74,
            Ecall = 75, Bad = 76;
    }

    sealed class Machine
    {
        readonly byte[] mem;
        readonly Cell[] code; // one per 4-byte word of the executable range
        readonly uint lo, hi; // bounds of the executable range
        readonly int[] x = new int[32]; // integer registers, XLEN 32
        readonly ulong[] f = new ulong[32]; // float registers, raw bits (NaN-boxed single or double)
        const uint Done = 0xFFFFFFF0;
        static int Trace => int.TryParse(Environment.GetEnvironmentVariable("RVTRACE"), out var t) ? t : 0;
        static long Cap => long.TryParse(Environment.GetEnvironmentVariable("RVCAP"), out var t) ? t : 0;

        public Machine(byte[] memory, uint textLo, uint textHi)
        {
            mem = memory;
            lo = textLo;
            hi = textHi;
            code = new Cell[(hi - lo) >> 2];
        }

        // Little-endian loads and stores, bounds-checked (safe C# throws on a bad index; a real
        // guest would trap). The trial only needs them not to read the host's memory.
        int Load(uint a, int bytes, bool signed)
        {
            int v = 0;
            for (int i = 0; i < bytes; i++)
                v |= mem[a + i] << (8 * i);
            if (signed && bytes < 4)
            {
                int sh = 32 - 8 * bytes;
                v = v << sh >> sh;
            }
            return v;
        }

        void Store(uint a, int v, int bytes)
        {
            for (int i = 0; i < bytes; i++)
                mem[a + i] = (byte)(v >> (8 * i));
        }

        static double F64(ulong b) => BitConverter.Int64BitsToDouble((long)b);
        static ulong B64(double d) => (ulong)BitConverter.DoubleToInt64Bits(d);
        static float F32(ulong b) => BitConverter.Int32BitsToSingle((int)(uint)b);
        static ulong Box(float s) => 0xFFFFFFFF00000000UL | (uint)BitConverter.SingleToInt32Bits(s);

        // Call an exported function at pc with one int argument; returns a0 (int) or fa0 (double).
        public long CallInt(uint pc, int arg) { Enter(pc, arg); return x[10]; }
        public double CallDouble(uint pc, int arg) { Enter(pc, arg); return F64(f[10]); }

        void Enter(uint pc, int arg)
        {
            Array.Clear(x, 0, 32);
            x[2] = (int)(mem.Length - 16); // sp: top of memory, a little headroom
            x[1] = unchecked((int)Done); // ra
            x[10] = arg; // a0
            Run(pc);
        }

        Cell At(uint pc)
        {
            uint k = (pc - lo) >> 2;
            Cell c = code[k];
            if (c.Op != 0)
                return c;
            c = Decode(Load(pc, 4, false));
            code[k] = c;
            return c;
        }

        void Run(uint pc)
        {
            int trace = Trace;
            long cap = Cap;
            while (pc != Done)
            {
                if (cap > 0 && --cap == 0) throw new Exception($"step cap hit at pc={pc:x}");
                Cell c = At(pc);
                uint next = pc + 4;
                int a = c.A, b = c.B;
                if (trace > 0) { Console.Error.WriteLine($"pc={pc:x} op={c.Op} a={a} b={b} c={c.C} imm={c.Imm} | x10={x[10]} x11={x[11]} x12={x[12]} x13={x[13]}"); trace--; }
                switch (c.Op)
                {
                    case Op.Lui: x[a] = c.Imm; break;
                    case Op.Auipc: x[a] = (int)pc + c.Imm; break;
                    case Op.Jal: if (a != 0) x[a] = (int)next; next = (uint)((int)pc + c.Imm); break;
                    case Op.Jalr: { uint t = (uint)((x[b] + c.Imm) & ~1); if (a != 0) x[a] = (int)next; next = t; break; }
                    case Op.Beq: if (x[b] == x[c.C]) next = (uint)((int)pc + c.Imm); break;
                    case Op.Bne: if (x[b] != x[c.C]) next = (uint)((int)pc + c.Imm); break;
                    case Op.Blt: if (x[b] < x[c.C]) next = (uint)((int)pc + c.Imm); break;
                    case Op.Bge: if (x[b] >= x[c.C]) next = (uint)((int)pc + c.Imm); break;
                    case Op.Bltu: if ((uint)x[b] < (uint)x[c.C]) next = (uint)((int)pc + c.Imm); break;
                    case Op.Bgeu: if ((uint)x[b] >= (uint)x[c.C]) next = (uint)((int)pc + c.Imm); break;
                    case Op.Lb: x[a] = Load((uint)(x[b] + c.Imm), 1, true); break;
                    case Op.Lh: x[a] = Load((uint)(x[b] + c.Imm), 2, true); break;
                    case Op.Lw: x[a] = Load((uint)(x[b] + c.Imm), 4, false); break;
                    case Op.Lbu: x[a] = Load((uint)(x[b] + c.Imm), 1, false); break;
                    case Op.Lhu: x[a] = Load((uint)(x[b] + c.Imm), 2, false); break;
                    case Op.Sb: Store((uint)(x[b] + c.Imm), x[c.C], 1); break;
                    case Op.Sh: Store((uint)(x[b] + c.Imm), x[c.C], 2); break;
                    case Op.Sw: Store((uint)(x[b] + c.Imm), x[c.C], 4); break;
                    case Op.Addi: x[a] = x[b] + c.Imm; break;
                    case Op.Slti: x[a] = x[b] < c.Imm ? 1 : 0; break;
                    case Op.Sltiu: x[a] = (uint)x[b] < (uint)c.Imm ? 1 : 0; break;
                    case Op.Xori: x[a] = x[b] ^ c.Imm; break;
                    case Op.Ori: x[a] = x[b] | c.Imm; break;
                    case Op.Andi: x[a] = x[b] & c.Imm; break;
                    case Op.Slli: x[a] = x[b] << c.Imm; break;
                    case Op.Srli: x[a] = (int)((uint)x[b] >> c.Imm); break;
                    case Op.Srai: x[a] = x[b] >> c.Imm; break;
                    case Op.Add: x[a] = x[b] + x[c.C]; break;
                    case Op.Sub: x[a] = x[b] - x[c.C]; break;
                    case Op.Sll: x[a] = x[b] << (x[c.C] & 31); break;
                    case Op.Slt: x[a] = x[b] < x[c.C] ? 1 : 0; break;
                    case Op.Sltu: x[a] = (uint)x[b] < (uint)x[c.C] ? 1 : 0; break;
                    case Op.Xor: x[a] = x[b] ^ x[c.C]; break;
                    case Op.Srl: x[a] = (int)((uint)x[b] >> (x[c.C] & 31)); break;
                    case Op.Sra: x[a] = x[b] >> (x[c.C] & 31); break;
                    case Op.Or: x[a] = x[b] | x[c.C]; break;
                    case Op.And: x[a] = x[b] & x[c.C]; break;
                    case Op.Mul: x[a] = x[b] * x[c.C]; break;
                    case Op.Mulh: x[a] = (int)((long)x[b] * x[c.C] >> 32); break;
                    case Op.Mulhsu: x[a] = (int)((long)x[b] * (uint)x[c.C] >> 32); break;
                    case Op.Mulhu: x[a] = (int)((ulong)(uint)x[b] * (uint)x[c.C] >> 32); break;
                    case Op.Div: x[a] = x[c.C] == 0 ? -1 : x[b] == int.MinValue && x[c.C] == -1 ? int.MinValue : x[b] / x[c.C]; break;
                    case Op.Divu: x[a] = x[c.C] == 0 ? -1 : (int)((uint)x[b] / (uint)x[c.C]); break;
                    case Op.Rem: x[a] = x[c.C] == 0 ? x[b] : x[b] == int.MinValue && x[c.C] == -1 ? 0 : x[b] % x[c.C]; break;
                    case Op.Remu: x[a] = x[c.C] == 0 ? x[b] : (int)((uint)x[b] % (uint)x[c.C]); break;
                    case Op.Flw: f[a] = Box(F32((ulong)(uint)Load((uint)(x[b] + c.Imm), 4, false))); break;
                    case Op.Fld: { uint ad = (uint)(x[b] + c.Imm); f[a] = (uint)Load(ad, 4, false) | ((ulong)(uint)Load(ad + 4, 4, false) << 32); break; }
                    case Op.Fsw: Store((uint)(x[b] + c.Imm), BitConverter.SingleToInt32Bits(F32(f[c.C])), 4); break;
                    case Op.Fsd: { uint ad = (uint)(x[b] + c.Imm); Store(ad, (int)(uint)f[c.C], 4); Store(ad + 4, (int)(uint)(f[c.C] >> 32), 4); break; }
                    default: Float(c); break;
                }
                x[0] = 0; // x0 stays zero
                pc = next;
            }
        }

        // The floating-point ops, kept out of the hot integer path. The kind bit (Imm & 1): 0 single, 1 double.
        void Float(Cell c)
        {
            int a = c.A, b = c.B, cc = c.C;
            bool d = (c.Imm & 1) != 0;
            switch (c.Op)
            {
                case Op.Fadd: f[a] = d ? B64(F64(f[b]) + F64(f[cc])) : Box(F32(f[b]) + F32(f[cc])); break;
                case Op.Fsub: f[a] = d ? B64(F64(f[b]) - F64(f[cc])) : Box(F32(f[b]) - F32(f[cc])); break;
                case Op.Fmul: f[a] = d ? B64(F64(f[b]) * F64(f[cc])) : Box(F32(f[b]) * F32(f[cc])); break;
                case Op.Fdiv: f[a] = d ? B64(F64(f[b]) / F64(f[cc])) : Box(F32(f[b]) / F32(f[cc])); break;
                case Op.Fsqrt: f[a] = d ? B64(Math.Sqrt(F64(f[b]))) : Box(MathF.Sqrt(F32(f[b]))); break;
                case Op.Fmin: f[a] = d ? B64(Math.Min(F64(f[b]), F64(f[cc]))) : Box(MathF.Min(F32(f[b]), F32(f[cc]))); break;
                case Op.Fmax: f[a] = d ? B64(Math.Max(F64(f[b]), F64(f[cc]))) : Box(MathF.Max(F32(f[b]), F32(f[cc]))); break;
                case Op.Fsgnj: f[a] = d ? Sgn64(f[b], f[cc]) : Sgn32(f[b], f[cc]); break;
                case Op.Fsgnjn: f[a] = d ? Sgn64(f[b], ~f[cc]) : Sgn32(f[b], ~f[cc]); break;
                case Op.Fsgnjx: f[a] = d ? f[b] ^ (f[cc] & 0x8000000000000000UL) : Box32((uint)f[b] ^ ((uint)f[cc] & 0x80000000u)); break;
                case Op.Feq: x[a] = (d ? F64(f[b]) == F64(f[cc]) : F32(f[b]) == F32(f[cc])) ? 1 : 0; break;
                case Op.Flt: x[a] = (d ? F64(f[b]) < F64(f[cc]) : F32(f[b]) < F32(f[cc])) ? 1 : 0; break;
                case Op.Fle: x[a] = (d ? F64(f[b]) <= F64(f[cc]) : F32(f[b]) <= F32(f[cc])) ? 1 : 0; break;
                case Op.FcvtWF: x[a] = (int)(d ? Round(F64(f[b]), c.Imm >> 1) : Round(F32(f[b]), c.Imm >> 1)); break;
                case Op.FcvtWuF: x[a] = (int)(uint)(long)(d ? Round(F64(f[b]), c.Imm >> 1) : Round(F32(f[b]), c.Imm >> 1)); break;
                case Op.FcvtFW: f[a] = d ? B64(x[b]) : Box(x[b]); break;
                case Op.FcvtFWu: f[a] = d ? B64((uint)x[b]) : Box((uint)x[b]); break;
                case Op.FmvXF: x[a] = (int)(uint)f[b]; break;
                case Op.FmvFX: f[a] = Box(BitConverter.Int32BitsToSingle(x[b])); break;
                case Op.FcvtSD: f[a] = Box((float)F64(f[b])); break;
                case Op.FcvtDS: f[a] = B64(F32(f[b])); break;
                // The core keeps to the Unity BCL, which has no fused multiply-add; a*b+c is one rounding more.
                case Op.Fmadd: f[a] = d ? B64(F64(f[b]) * F64(f[cc]) + F64(f[c.Imm >> 1])) : Box(F32(f[b]) * F32(f[cc]) + F32(f[c.Imm >> 1])); break;
                case Op.Fmsub: f[a] = d ? B64(F64(f[b]) * F64(f[cc]) - F64(f[c.Imm >> 1])) : Box(F32(f[b]) * F32(f[cc]) - F32(f[c.Imm >> 1])); break;
                case Op.Fnmsub: f[a] = d ? B64(-(F64(f[b]) * F64(f[cc])) + F64(f[c.Imm >> 1])) : Box(-(F32(f[b]) * F32(f[cc])) + F32(f[c.Imm >> 1])); break;
                case Op.Fnmadd: f[a] = d ? B64(-(F64(f[b]) * F64(f[cc])) - F64(f[c.Imm >> 1])) : Box(-(F32(f[b]) * F32(f[cc])) - F32(f[c.Imm >> 1])); break;
                default: throw new Exception("rv32: op " + c.Op);
            }
        }

        static ulong Sgn64(ulong v, ulong sign) => (v & 0x7FFFFFFFFFFFFFFFUL) | (sign & 0x8000000000000000UL);
        static ulong Box32(uint bits) => 0xFFFFFFFF00000000UL | bits;
        static ulong Sgn32(ulong v, ulong sign) => Box32(((uint)v & 0x7FFFFFFFu) | ((uint)sign & 0x80000000u));
        static double Round(double v, int rm) => rm == 1 ? Math.Truncate(v) : rm == 0 ? Math.Round(v, MidpointRounding.ToEven) : v;

        // Translate one 32-bit word into a cell.
        static Cell Decode(int w)
        {
            Cell c = default;
            int op = w & 0x7f, rd = (w >> 7) & 31, f3 = (w >> 12) & 7, rs1 = (w >> 15) & 31, rs2 = (w >> 20) & 31, f7 = (w >> 25) & 127;
            int immI = w >> 20;
            int immS = w >> 25 << 5 | (w >> 7) & 31;
            int immB = (w >> 31) << 12 | ((w >> 7) & 1) << 11 | ((w >> 25) & 63) << 5 | ((w >> 8) & 15) << 1;
            int immU = w & unchecked((int)0xFFFFF000);
            int immJ = (w >> 31) << 20 | ((w >> 12) & 255) << 12 | ((w >> 20) & 1) << 11 | ((w >> 21) & 1023) << 1;
            c.A = (byte)rd; c.B = (byte)rs1; c.C = (byte)rs2;
            switch (op)
            {
                case 0x37: c.Op = Op.Lui; c.Imm = immU; break;
                case 0x17: c.Op = Op.Auipc; c.Imm = immU; break;
                case 0x6F: c.Op = Op.Jal; c.Imm = immJ; break;
                case 0x67: c.Op = Op.Jalr; c.Imm = immI; break;
                case 0x63: c.Op = f3 == 0 ? Op.Beq : f3 == 1 ? Op.Bne : f3 == 4 ? Op.Blt : f3 == 5 ? Op.Bge : f3 == 6 ? Op.Bltu : Op.Bgeu; c.Imm = immB; break;
                case 0x03: c.Op = f3 == 0 ? Op.Lb : f3 == 1 ? Op.Lh : f3 == 2 ? Op.Lw : f3 == 4 ? Op.Lbu : Op.Lhu; c.Imm = immI; break;
                case 0x23: c.Op = (byte)(Op.Sb + f3); c.Imm = immS; break;
                case 0x13:
                    c.Imm = f3 == 1 || f3 == 5 ? (w >> 20) & 31 : immI;
                    c.Op = f3 == 0 ? Op.Addi : f3 == 2 ? Op.Slti : f3 == 3 ? Op.Sltiu : f3 == 4 ? Op.Xori
                        : f3 == 6 ? Op.Ori : f3 == 7 ? Op.Andi : f3 == 1 ? Op.Slli : f7 == 0x20 ? Op.Srai : Op.Srli;
                    break;
                case 0x33:
                    if (f7 == 1) c.Op = (byte)(Op.Mul + f3);
                    else if (f3 == 0) c.Op = f7 == 0x20 ? Op.Sub : Op.Add;
                    else if (f3 == 5) c.Op = f7 == 0x20 ? Op.Sra : Op.Srl;
                    else c.Op = (byte)(Op.Add + (f3 == 1 ? 2 : f3 == 2 ? 3 : f3 == 3 ? 4 : f3 == 4 ? 5 : f3 == 6 ? 8 : 9));
                    break;
                case 0x07: c.Op = f3 == 3 ? Op.Fld : Op.Flw; c.Imm = immI; break;
                case 0x27: c.Op = f3 == 3 ? Op.Fsd : Op.Fsw; c.Imm = immS; break;
                case 0x43: case 0x47: case 0x4B: case 0x4F:
                    c.Op = (byte)(op == 0x43 ? Op.Fmadd : op == 0x47 ? Op.Fmsub : op == 0x4B ? Op.Fnmsub : Op.Fnmadd);
                    c.Imm = ((w >> 27) & 31) << 1 | ((w >> 25) & 1); // rs3 in Imm>>1, kind in Imm&1
                    break;
                case 0x53: Fp(ref c, w, f3, f7, rs2); break;
                case 0x73: c.Op = Op.Ecall; break;
                default: c.Op = Op.Bad; break;
            }
            return c;
        }

        static void Fp(ref Cell c, int w, int f3, int f7, int rs2)
        {
            int kind = f7 & 1; // 0 single, 1 double
            c.Imm = (f3 << 1) | kind; // rounding mode in Imm>>1, kind in Imm&1
            switch (f7 & ~1)
            {
                case 0x00: c.Op = Op.Fadd; break;
                case 0x04: c.Op = Op.Fsub; break;
                case 0x08: c.Op = Op.Fmul; break;
                case 0x0C: c.Op = Op.Fdiv; break;
                case 0x2C: c.Op = Op.Fsqrt; break;
                case 0x10: c.Op = (byte)(f3 == 0 ? Op.Fsgnj : f3 == 1 ? Op.Fsgnjn : Op.Fsgnjx); break;
                case 0x14: c.Op = (byte)(f3 == 0 ? Op.Fmin : Op.Fmax); break;
                case 0x50: c.Op = (byte)(f3 == 2 ? Op.Feq : f3 == 1 ? Op.Flt : Op.Fle); break;
                case 0x60: c.Op = rs2 == 1 ? Op.FcvtWuF : Op.FcvtWF; break;
                case 0x68: c.Op = rs2 == 1 ? Op.FcvtFWu : Op.FcvtFW; break;
                case 0x70: c.Op = f3 == 0 ? Op.FmvXF : Op.FmvXF; break; // fmv.x.w / fclass -> read bits
                case 0x78: c.Op = Op.FmvFX; break;
                case 0x20: c.Op = Op.FcvtSD; break; // fcvt.s.d (f7=0x20, rs2=1)
                case 0x21: c.Op = Op.FcvtDS; break; // fcvt.d.s (f7=0x21, rs2=0) -- handled below
                default:
                    // fcvt.s.d is f7=0x20 rs2=1; fcvt.d.s is f7=0x21 rs2=0.
                    c.Op = (f7 == 0x21) ? Op.FcvtDS : (f7 == 0x20) ? Op.FcvtSD : Op.Bad;
                    break;
            }
            if (f7 == 0x21) c.Op = Op.FcvtDS;
            if (f7 == 0x20) c.Op = Op.FcvtSD;
        }
    }
}
