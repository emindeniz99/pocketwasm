// What the register code is made of. form.sh puts this file into a copy of the core and one line into its compiler and its main loop each.
using System;
using System.Collections.Generic;
using System.Linq;

namespace PocketWasm
{
    public static class Form
    {
        internal sealed class One
        {
            public Function F;
            public Ins[] Code;

            // For each instruction: how many operations of WebAssembly stand between the one before and it, those that calculate and those that only give the code its blocks, and how often it ran.
            public int[] Works,
                Blocks;
            public long[] Ran;
            public long Calls;
            public int Bytes;
        }

        internal static readonly Dictionary<Function, One> All = new Dictionary<Function, One>();
        static int[] works = new int[1 << 16],
            blocks = new int[1 << 16];
        static One now;

        internal static void Read(int cn, int op)
        {
            if (cn >= works.Length)
            {
                Array.Resize(ref works, cn * 2);
                Array.Resize(ref blocks, cn * 2);
            }
            // block, loop, else, end, nop
            if (op >= 1 && op <= 3 || op == 5 || op == 0x0B)
                blocks[cn]++;
            else
                works[cn]++;
        }

        internal static void Made(Function f, Ins[] code)
        {
            int n = code.Length;
            var one = new One { F = f, Code = code, Works = works.Take(n + 1).ToArray(), Blocks = blocks.Take(n + 1).ToArray(), Ran = new long[n + 1], Bytes = f.End - f.Start };
            Array.Clear(works, 0, works.Length);
            Array.Clear(blocks, 0, blocks.Length);
            All[f] = one;
        }

        // Code of functions that the core makes itself has no entry.
        internal static void Ran(Ins[] c, Function f, int pc)
        {
            if (now == null || now.Code != c)
                All.TryGetValue(f, out now);
            if (now != null)
                now.Ran[pc]++;
        }

        internal static void Called(Function f)
        {
            if (All.TryGetValue(f, out One one))
                one.Calls++;
        }

        public static void Clear()
        {
            All.Clear();
            now = null;
        }

        // Forgets what ran, and keeps the code.
        public static void Zero()
        {
            foreach (One one in All.Values)
            {
                Array.Clear(one.Ran, 0, one.Ran.Length);
                one.Calls = 0;
            }
        }

        // What D, A and B are: r a register, j a jump, c a constant of 32 bits, o an offset, n another number, k half of a constant of 64 bits, . nothing.
        static string Kinds(int op)
        {
            op &= 0x3FF;
            if (op >= Op.BrIfCompare && op < Op.BrIfCompareConst)
                return "jrr";
            if (op >= Op.BrIfCompareConst && op < Op.AddConst)
                return "jrc";
            if (op >= Op.AddConst && op <= Op.AndConst)
                return "rrc";
            if (op >= Op.FirstLoad && op < Op.FirstStore)
                return "rro";
            if (op >= Op.FirstStore && op <= Op.LastStore)
                return "orr";
            switch (op)
            {
                case Op.Unreachable:
                case Op.Loop:
                    return "...";
                case Op.Nop:
                    return ".r.";
                case Op.Br:
                    return "j..";
                case Op.BrIf:
                case Op.BrIfNot:
                    return "jr.";
                case Op.BrTable:
                    return ".rn";
                case Op.Return:
                    return ".r.";
                case Op.Call:
                case Op.ReturnCall:
                    return "nr.";
                case Op.CallIndirect:
                case Op.ReturnCallIndirect:
                    return "nrr";
                case Op.Copy:
                    return "rr.";
                case Op.CopyRange:
                    return "rrn";
                case Op.Const:
                    return "rkk";
                case Op.GlobalGet:
                    return "rn.";
                case Op.GlobalSet:
                    return "nr.";
                case Op.MemorySize:
                case Op.TableSize:
                    return "rn.";
                case Op.MemoryGrow:
                    return "rrn";
                case Op.I32Eqz:
                case 0x50:
                    return "rr.";
            }
            if (op >= 0x67 && op <= 0x69 || op >= 0x79 && op <= 0x7B || op >= 0x8B && op <= 0x91 || op >= 0x99 && op <= 0x9F || op >= 0xA7 && op <= 0xC4 || op >= 0x100 && op <= 0x107)
                return "rr.";
            if (op >= Op.MemoryInit && op <= Op.MemoryDiscard)
                return "nrn";
            return "rrr";
        }

        static int Number(ref Ins i, int k)
        {
            return k == 0 ? i.D : k == 1 ? i.A : i.B;
        }

        // Whether four numbers of 16 bits hold it: registers, a jump as a distance, a constant with sign, an offset without; Const has its 32 bits in A and B.
        static bool Fits(ref Ins i, int at)
        {
            string kinds = Kinds(i.Op);
            if ((i.Op & 0x3FF) == Op.Const)
                return i.B == 0 || i.B == -1 && i.A < 0;
            if ((i.Op & 0x3FF) == Op.Br)
                return true;
            for (int k = 0; k < 3; k++)
            {
                int x = Number(ref i, k);
                switch (kinds[k])
                {
                    case 'r':
                    case 'o':
                    case 'n':
                        if ((uint)x > 65535)
                            return false;
                        break;
                    case 'j':
                        if ((short)(x - at) != x - at)
                            return false;
                        break;
                    case 'c':
                        if ((short)x != x)
                            return false;
                        break;
                }
            }
            return true;
        }

        // The same with an operation of 8 bits, or 7 and a place for three registers of 8 bits: 4 bytes, as Lua has them.
        static bool FitsFour(ref Ins i, int at)
        {
            string kinds = Kinds(i.Op);
            if ((i.Op & 0x3FF) == Op.Const)
                return i.A >= -128 && i.A < 128 && (i.B == 0 || i.B == -1);
            for (int k = 0; k < 3; k++)
            {
                int x = Number(ref i, k);
                if (kinds[k] == 'j' && kinds[1] != '.' && kinds[2] == '.' || kinds[k] == 'n' && kinds[0] != '.')
                {
                    if ((uint)x > 65535 && kinds[k] == 'n' || kinds[k] == 'j' && (short)(x - at) != x - at)
                        return false;
                }
                else if (kinds[k] == 'j' && kinds[1] == '.')
                    continue;
                else if (kinds[k] == 'j' || kinds[k] == 'c')
                {
                    x = kinds[k] == 'j' ? x - at : x;
                    if ((sbyte)x != x)
                        return false;
                }
                else if (kinds[k] != '.' && (uint)x > 255)
                    return false;
            }
            return true;
        }

        static string Name(int op)
        {
            op &= 0x3FF;
            string[] compare = { "eq", "ne", "lt_s", "lt_u", "gt_s", "gt_u", "le_s", "le_u", "ge_s", "ge_u" };
            if (op >= Op.BrIfCompare && op < Op.AddConst)
                return "br_if " + compare[(op - Op.BrIfCompare) % 10] + (op >= Op.BrIfCompareConst ? " const" : "");
            if (names.TryGetValue(op, out string name))
                return name;
            return "0x" + op.ToString("X");
        }

        static readonly Dictionary<int, string> names = Names();

        static Dictionary<int, string> Names()
        {
            var r = new Dictionary<int, string>();
            string[] load = "i32.load i64.load f32.load f64.load i32.load8_s i32.load8_u i32.load16_s i32.load16_u i64.load8_s i64.load8_u i64.load16_s i64.load16_u i64.load32_s i64.load32_u i32.store i64.store f32.store f64.store i32.store8 i32.store16 i64.store8 i64.store16 i64.store32".Split(' ');
            for (int i = 0; i < load.Length; i++)
                r[Op.FirstLoad + i] = load[i];
            string[] more = "45 i32.eqz 46 i32.eq 47 i32.ne 48 i32.lt_s 49 i32.lt_u 4A i32.gt_s 4B i32.gt_u 4C i32.le_s 4D i32.le_u 4E i32.ge_s 4F i32.ge_u 50 i64.eqz 51 i64.eq 52 i64.ne 6A i32.add 6B i32.sub 6C i32.mul 71 i32.and 72 i32.or 73 i32.xor 74 i32.shl 75 i32.shr_s 76 i32.shr_u 77 i32.rotl 7C i64.add 7D i64.sub 7E i64.mul 83 i64.and 84 i64.or 85 i64.xor 86 i64.shl 87 i64.shr_s 88 i64.shr_u 92 f32.add 94 f32.mul A0 f64.add A1 f64.sub A2 f64.mul A3 f64.div AC i64.extend_i32_s AD i64.extend_i32_u B7 f64.convert_i32_s 0C br 0D br_if 05 br_if_not 0E br_table 0F return 10 call 11 call_indirect 1B select 20 copy 21 copy_range 23 global.get 24 global.set 41 const 03 loop 01 nop 134 add_const 135 shl_const 136 shr_s_const 137 shr_u_const 138 and_const".Split(' ');
            for (int i = 0; i < more.Length; i += 2)
                r[Convert.ToInt32(more[i], 16)] = more[i + 1];
            return r;
        }

        static string P(double part, double all)
        {
            return all == 0 ? "" : (100 * part / all).ToString("F1");
        }

        // ---- what form.sh prints

        public static string Heads()
        {
            return "| | functions | KB of wasm | operations, thousands | instructions, thousands | instructions for one operation | KB of code | code for one byte | of 4 ints used | fit in 8 bytes, % | fit in 4 bytes, % |\n|---|" + string.Concat(Enumerable.Repeat("---:|", 10));
        }

        // What the code is, whether it ran or not.
        public static string Code(string what)
        {
            long works = 0, n = 0, bytes = 0, ints = 0, eight = 0, four = 0;
            foreach (One one in All.Values)
            {
                works += one.Works.Sum();
                n += one.Code.Length;
                bytes += one.Bytes;
                for (int i = 0; i < one.Code.Length; i++)
                {
                    ref Ins x = ref one.Code[i];
                    ints += 1 + Kinds(x.Op).Count(c => c != '.');
                    eight += Fits(ref x, i) ? 1 : 0;
                    four += FitsFour(ref x, i) ? 1 : 0;
                }
            }
            return "| " + what + " | " + All.Count + " | " + (bytes / 1024.0).ToString("F0") + " | " + (works / 1e3).ToString("F1") + " | " + (n / 1e3).ToString("F1") + " | " + ((double)n / works).ToString("F2") + " | " + (n * 16 / 1024.0).ToString("F0") + " | " + (n * 16.0 / bytes).ToString("F1") + " | " + ((double)ints / n).ToString("F2") + " | " + P(eight, n) + " | " + P(four, n) + " |";
        }

        public static string RunHeads()
        {
            return "| | operations ran, millions | instructions ran, millions | instructions for one operation | const | copy | loop | br | registers read or written for one | reads and writes of memory for one | fit in 8 bytes, % |\n|---|" + string.Concat(Enumerable.Repeat("---:|", 10));
        }

        static double[] Sum(IEnumerable<One> all)
        {
            var r = new double[10];
            foreach (One one in all)
                for (int i = 0; i < one.Code.Length; i++)
                {
                    double k = one.Ran[i];
                    if (k == 0)
                        continue;
                    ref Ins x = ref one.Code[i];
                    int op = x.Op & 0x3FF;
                    r[0] += k * one.Works[i];
                    r[1] += k;
                    r[2] += op == Op.Const ? k : 0;
                    r[3] += op == Op.Copy || op == Op.CopyRange ? k : 0;
                    r[4] += op == Op.Loop ? k : 0;
                    r[5] += op == Op.Br ? k : 0;
                    r[6] += k * Kinds(op).Count(c => c == 'r');
                    r[7] += op >= Op.FirstLoad && op <= Op.LastStore ? k : 0;
                    r[8] += Fits(ref x, i) ? k : 0;
                }
            return r;
        }

        static string Line(string what, double[] r)
        {
            return "| " + what + " | " + (r[0] / 1e6).ToString("F2") + " | " + (r[1] / 1e6).ToString("F2") + " | " + (r[1] / r[0]).ToString("F2") + " | " + P(r[2], r[1]) + " | " + P(r[3], r[1]) + " | " + P(r[4], r[1]) + " | " + P(r[5], r[1]) + " | " + (r[6] / r[1]).ToString("F2") + " | " + (r[7] / r[1]).ToString("F2") + " | " + P(r[8], r[1]) + " |";
        }

        public static string Running(string what)
        {
            return Line(what, Sum(All.Values));
        }

        public static string Hottest(int most)
        {
            double all = All.Values.Sum(o => (double)o.Ran.Sum());
            return string.Join("\n", All.Values.OrderByDescending(o => o.Ran.Sum()).Take(most).Select(o => Line("function " + o.F.Home.Module.Number(o.F.Start) + ", " + P(o.Ran.Sum(), all) + " %", Sum(new[] { o }))));
        }

        // Which instructions run, and what follows them.
        public static string Mix(int most)
        {
            var one = new Dictionary<int, double>();
            var two = new Dictionary<string, double>();
            double all = 0, constant = 0, constantThen = 0, toBr = 0, toReturn = 0, jumps = 0, wideConstant = 0, wideOffset = 0, far = 0, zero = 0, unused = 0, copyFromLast = 0;
            foreach (One o in All.Values)
                for (int i = 0; i < o.Code.Length; i++)
                {
                    double k = o.Ran[i];
                    if (k == 0)
                        continue;
                    all += k;
                    ref Ins x = ref o.Code[i];
                    int op = x.Op & 0x3FF, next = i + 1 < o.Code.Length ? o.Code[i + 1].Op & 0x3FF : 0;
                    one[op] = one.GetValueOrDefault(op) + k;
                    string kinds = Kinds(op), then = Kinds(next);
                    unused += k * kinds.Count(c => c == '.');
                    if (op == Op.Const)
                    {
                        constant += k;
                        for (int j = 1; j < 3; j++)
                            if (then[j] == 'r' && Number(ref o.Code[i + 1], j) == x.D)
                            {
                                constantThen += k;
                                string p = "const, then " + Name(next) + (j == 1 ? " (left)" : "");
                                two[p] = two.GetValueOrDefault(p) + k;
                                break;
                            }
                        if (!Fits(ref x, i))
                            wideConstant += k;
                        if (x.A == 0 && x.B == 0)
                            zero += k;
                    }
                    if (op == Op.Copy)
                    {
                        string p = "copy, then " + Name(next);
                        two[p] = two.GetValueOrDefault(p) + k;
                        if (i > 0 && Kinds(o.Code[i - 1].Op)[0] == 'r' && o.Code[i - 1].D == x.A)
                            copyFromLast += k;
                    }
                    if (kinds[2] == 'o' && (uint)x.B > 65535 || kinds[0] == 'o' && (uint)x.D > 65535)
                        wideOffset += k;
                    if (kinds[0] == 'j')
                    {
                        jumps += k;
                        int to = o.Code[x.D].Op & 0x3FF;
                        if (to == Op.Br)
                            toBr += k;
                        if (to == Op.Return)
                            toReturn += k;
                        if ((short)(x.D - i) != x.D - i)
                            far += k;
                    }
                }
            string r = string.Join(", ", one.OrderByDescending(p => p.Value).Take(most).Select(p => Name(p.Key) + " " + P(p.Value, all)));
            r += "\nin % of all that ran: const " + P(constant, all) + " (the next instruction reads it: " + P(constantThen, all) + ", it is 0: " + P(zero, all) + ", needs 64 bits: " + P(wideConstant, all) + "); a copy of what the one before made " + P(copyFromLast, all) + "; an offset above 65,535: " + P(wideOffset, all) + "; jumps " + P(jumps, all) + ", at whose end stands a br " + P(toBr, all) + " or a return " + P(toReturn, all) + ", further than 32,767: " + P(far, all) + "; ints that nobody reads, of four: " + (unused / all).ToString("F2");
            r += "\n" + string.Join(", ", two.OrderByDescending(p => p.Value).Take(16).Select(p => p.Key + " " + P(p.Value, all)));
            return r;
        }

        // How often functions are called, and what their code takes: for the question whether rare ones could do without it.
        public static string Calls(string what)
        {
            double all = All.Values.Sum(o => (double)o.Code.Length), ran = All.Values.Sum(o => (double)o.Ran.Sum());
            string r = "| " + what + " | " + All.Count + " | " + (all * 16 / 1024).ToString("F0");
            foreach (int most in new[] { 1, 2, 5, 10, 100 })
            {
                var some = All.Values.Where(o => o.Calls <= most).ToList();
                r += " | " + P(some.Count, All.Count) + " / " + P(some.Sum(o => (double)o.Code.Length), all) + " / " + P(some.Sum(o => (double)o.Ran.Sum()), ran);
            }
            // Of the code of functions that ran: how much of it never did.
            double never = All.Values.Sum(o => (double)o.Code.Where((x, i) => o.Ran[i] == 0).Count());
            // To translate an instruction takes as long as to run some 25. So functions of which less ran would have been cheaper with a second way to run them that is as fast as this one.
            foreach (int most in new[] { 1, 25 })
            {
                var poor = All.Values.Where(o => o.Ran.Sum() < (double)o.Code.Length * most).ToList();
                r += " | " + P(poor.Count, All.Count) + " / " + P(poor.Sum(o => (double)o.Code.Length), all);
                if (most == 1)
                    r = r.Substring(0, r.LastIndexOf(" | ", StringComparison.Ordinal)) + " | " + P(never, all) + r.Substring(r.LastIndexOf(" | ", StringComparison.Ordinal));
            }
            return r + " |";
        }

        public static string CallHeads()
        {
            return "| functions in %, their code in %, what ran in them in % | functions | KB | 1 call | up to 2 | up to 5 | up to 10 | up to 100 | code that never ran | fewer instructions ran than they have | fewer than 25 times as many |\n|---|" + string.Concat(Enumerable.Repeat("---:|", 10));
        }
    }
}
