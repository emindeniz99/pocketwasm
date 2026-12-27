// Loads the RV32 ELF, runs the 8 programs on the interpreter, checks them against the
// native ground truth, and (with "time") measures. Throwaway, for the alternatives trial.
using System;
using System.Diagnostics;
using System.IO;

namespace Rv32
{
    static class Run
    {
        static uint U32(byte[] b, int o) => (uint)(b[o] | b[o + 1] << 8 | b[o + 2] << 16 | b[o + 3] << 24);
        static ushort U16(byte[] b, int o) => (ushort)(b[o] | b[o + 1] << 8);

        static int Main(string[] args)
        {
            byte[] elf = File.ReadAllBytes(args[0]);
            // ELF32 little-endian program headers: size the flat memory to the highest loaded vaddr + a stack.
            uint phoff = U32(elf, 0x1c);
            int phent = U16(elf, 0x2a), phnum = U16(elf, 0x2c);
            uint top = 0, xlo = uint.MaxValue, xhi = 0;
            for (int i = 0; i < phnum; i++)
            {
                int p = (int)phoff + i * phent;
                if (U32(elf, p) != 1) continue; // PT_LOAD
                uint vaddr = U32(elf, p + 8), memsz = U32(elf, p + 20), flags = U32(elf, p + 24);
                if (vaddr + memsz > top) top = vaddr + memsz;
                if ((flags & 1) != 0) { if (vaddr < xlo) xlo = vaddr; if (vaddr + memsz > xhi) xhi = vaddr + memsz; }
            }
            var mem = new byte[((top + 0x10000) + 15) & ~15u]; // + 64 KB of stack, 16-aligned
            for (int i = 0; i < phnum; i++)
            {
                int p = (int)phoff + i * phent;
                if (U32(elf, p) != 1) continue;
                uint off = U32(elf, p + 4), vaddr = U32(elf, p + 8), filesz = U32(elf, p + 16);
                Array.Copy(elf, off, mem, vaddr, filesz);
            }
            xhi = (xhi + 3) & ~3u;
            xlo &= ~3u;
            var m = new Machine(mem, xlo, xhi);

            // Section headers -> .symtab + its .strtab, to find the 8 entry addresses by name.
            uint shoff = U32(elf, 0x20);
            int shent = U16(elf, 0x2e), shnum = U16(elf, 0x30);
            int symOff = 0, symSize = 0, strOff = 0;
            for (int i = 0; i < shnum; i++)
            {
                int s = (int)shoff + i * shent;
                if (U32(elf, s + 4) == 2) // SHT_SYMTAB
                {
                    symOff = (int)U32(elf, s + 16);
                    symSize = (int)U32(elf, s + 20);
                    int link = (int)U32(elf, s + 24);
                    strOff = (int)U32(elf, (int)shoff + link * shent + 16);
                }
            }
            uint Addr(string name)
            {
                for (int o = symOff; o < symOff + symSize; o += 16)
                {
                    int nm = (int)U32(elf, o);
                    int e = strOff + nm;
                    int len = 0;
                    while (elf[e + len] != 0) len++;
                    if (System.Text.Encoding.ASCII.GetString(elf, e, len) == name)
                        return U32(elf, o + 4);
                }
                throw new Exception("no symbol " + name);
            }

            var ints = new (string name, int arg, int want)[]
            {
                ("loop", 1000, 558500), ("fib", 20, 6765), ("sieve", 50, 9592),
                ("checksum", 1, -1624530192), ("sort", 100, 8609211),
            };
            var dbls = new (string name, int arg, double want)[]
            {
                ("planets", 1000, 0.958189), ("matrix", 50, -70560.000000), ("update", 100, 88770.531250),
            };

            bool time = args.Length > 1 && args[1] == "time";
            if (!time)
            {
                int wrong = 0;
                foreach (var t in ints)
                {
                    long got = m.CallInt(Addr(t.name), t.arg);
                    bool ok = (int)got == t.want;
                    Console.WriteLine($"{t.name,-10} {got,14}  want {t.want,14}  {(ok ? "ok" : "WRONG")}");
                    if (!ok) wrong++;
                }
                foreach (var t in dbls)
                {
                    double got = m.CallDouble(Addr(t.name), t.arg);
                    bool ok = Math.Abs(got - t.want) < 1e-3;
                    Console.WriteLine($"{t.name,-10} {got,14:F6}  want {t.want,14:F6}  {(ok ? "ok" : "WRONG")}");
                    if (!ok) wrong++;
                }
                Console.WriteLine(wrong == 0 ? "all 8 ok" : wrong + " WRONG");
                return wrong == 0 ? 0 : 1;
            }

            // Timing: each program to about the same work as bench/speed.sh drives the wasm core.
            // Exactly the inputs bench/programs/Work.cs drives the wasm core with.
            var names = new (string name, int arg, bool d)[]
            {
                ("loop", 3000000, false), ("fib", 24, false), ("sieve", 3, false), ("checksum", 1, false),
                ("sort", 5000, false), ("planets", 3000, true), ("matrix", 2, true), ("update", 50, true),
            };
            foreach (var t in names)
            {
                uint at = Addr(t.name);
                for (int i = 0; i < 3; i++) { if (t.d) m.CallDouble(at, t.arg); else m.CallInt(at, t.arg); } // warm
                var sw = Stopwatch.StartNew();
                int reps = 0;
                while (sw.ElapsedMilliseconds < 2000) { if (t.d) m.CallDouble(at, t.arg); else m.CallInt(at, t.arg); reps++; }
                sw.Stop();
                Console.WriteLine($"{t.name,-10} {sw.Elapsed.TotalMilliseconds / reps,10:F4} ms/call  ({reps} calls)");
            }
            return 0;
        }
    }
}
