using System;
using System.Text;

namespace PocketWasm
{
    // Where a trap was. While a module runs, the store knows the functions that wait (frames), and the main loop notes a place before it does something that can trap.
    // Each border to C# (Store.Call, Go, Enter) takes the calls above it apart and gives them to the trap on its way out. What costs time, offsets and names, is made when somebody asks.
    partial class Store
    {
        // Without traces it has no body, and the compiler leaves out all calls of it, with what stands in their brackets.
        partial void At(Function f, int pc);

#if !WASM_NO_TRACES
        // The function of the last place, 0 for none, and the instruction behind it, or 0 at the start of the function.
        int where,
            place;

        [System.Runtime.CompilerServices.MethodImpl(
            System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining
        )]
        partial void At(Function f, int pc)
        {
            where = f.Address;
            place = pc;
        }

        // Gives the trap the calls above bottom, the innermost first. isLast: no module waits below.
        // For the filter of a catch, so it is always false: with a catch that throws again, .NET would keep the stack of each of 250 calls into each other.
        // .NET runs the filters of all of them before the first finally, IL2CPP each after those above it. So this leaves depth as the finally does, and the next one finds its own state either way: see Below.
        bool Note(WasmTrap e, int bottom, bool isLast)
        {
#if !WASM_NO_STACKS
            Lost(frames, bottom * 3, depth * 3, Stack, 0);
#endif
            if (where != 0 || depth > bottom)
            {
                Trace trace = e.Way = e.Way ?? new Trace();
                trace.Border();
                if (where != 0)
                    trace.Add(Functions[where], place);
                for (int d = depth - 1; d >= bottom; d--)
                    trace.Add(Functions[frames[d * 3]], frames[d * 3 + 1]);
            }
            depth = bottom;
            where = 0;
            if (!isLast || e.Way == null)
                return false;
            e.Way.Bytes = taken;
            // Below 0 is how much was missing.
            long steps = Ints.Min(limits.Fuel, MostFuel) - Ints.Max(0, Fuel);
#if !WASM_NO_PAUSE
            if (running != null)
                steps = running.Used + running.Given - reserve - Fuel;
#endif
            e.Way.Steps = Ints.Max(0, steps);
            return false;
        }

        // After Note: the place of the module that waits below the C# function.
        bool Below(int hadWhere, int hadPlace)
        {
            where = hadWhere;
            place = hadPlace;
            return false;
        }

#if WASM_COMPILED
        // The same for a function that runs as C#. Those that it called as C# are only in the trace of .NET, as f and their number.
        bool Note(WasmTrap e, int bottom, Function f)
        {
            Note(e, bottom, false);
            e.Way = e.Way ?? new Trace();
            e.Way.Add(f, -1);
            return false;
        }
#endif

        // The place in the file of each instruction of a function, or null: translates it once more, at nobody's cost.
        internal int[] Places(Function f)
        {
            long fuel = Fuel,
                bytes = taken;
            try
            {
                Fuel = MostFuel;
                taken = 0;
                return new Compiler(this).Places(f);
            }
            catch (WasmTrap)
            {
                return null;
            }
            finally
            {
                Fuel = fuel;
                taken = bytes;
            }
        }
#endif

        // The end of the main loop at a trap that it finds itself. Run returns behind it.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        void Trap(Function f, int pc, string message)
        {
            At(f, pc);
            Fail.Trap(message);
        }
    }

#if !WASM_NO_TRACES
    partial class Compiler
    {
        // For Store.Places: where the operation begins that is being translated, and that of each instruction.
        int[] places;
        int here;

        internal int[] Places(Function f)
        {
            places = new int[code.Length];
            Compile(f);
            if (cn + 1 != f.Code.Length)
                return null;
            return places;
        }
    }

    // The calls of a trap, the innermost first. Of a long way it keeps both ends.
    sealed class Trace
    {
        const int First = 40,
            Last = 24;

        // Null for a border to C#. Places: as Store.place, or -1 for a function that runs as C#.
        readonly Function[] functions = new Function[First + Last];
        readonly int[] places = new int[First + Last];
        long count;
        string text;

        // What the store held when the trap left the last module.
        public long Bytes,
            Steps = -1;

        public void Add(Function f, int place)
        {
            int k = (int)(count < First ? count : First + (count - First) % Last);
            functions[k] = f;
            places[k] = place;
            count++;
            text = null;
        }

        // Something comes behind it, on the other side of a C# function.
        public void Border()
        {
            if (count > 0)
                Add(null, 0);
        }

        public Instance Outermost
        {
            get
            {
                for (long i = count - 1; i >= 0 && i >= count - Last; i--)
                {
                    Function f = functions[i < First ? i : First + (i - First) % Last];
                    if (f != null)
                        return f.Home;
                }
                return null;
            }
        }

        public override string ToString()
        {
            if (text != null)
                return text;
            var r = new StringBuilder();
            long cut = Ints.Max(0, count - First - Last);
            // Two functions that call each other fill all lines. To translate one and to look for its name take as long as the function and the file, so each is done once.
            var names = new string[First + Last];
            var offsets = new int[First + Last][];
            for (long i = 0; i < count; i++)
            {
                if (i == First && cut > 0)
                {
                    r.Append("    ... ").Append(cut).Append(" more calls\n");
                    i += cut;
                }
                int k = (int)(i < First ? i : First + (i - First) % Last);
                Function f = functions[k];
                if (f == null)
                {
                    r.Append("    at a function of C#\n");
                    continue;
                }
                Module module = f.Home.Module;
                int number = module.Number(f.Start),
                    at = 0;
                while (functions[at] != f)
                    at++;
                // Empty: it has none.
                string name = names[at] = names[at] ?? module.NameOf(number) ?? "";
                r.Append("    at ");
                if (name != "")
                    r.Append(name).Append(" (");
                r.Append(module.Name ?? "wasm");
                // Code that func.new made has no number.
                if (number >= 0)
                    r.Append(":wasm-function[").Append(number).Append(']');
                if (places[k] >= 0)
                {
                    if (places[k] == 0)
                        r.Append(":0x").Append(f.Start.ToString("x"));
                    else if (f.Code != null)
                    {
                        int[] all = offsets[at] = offsets[at] ?? f.Store.Places(f) ?? new int[0];
                        if (all.Length > 0)
                            r.Append(":0x").Append(all[places[k] - 1].ToString("x"));
                    }
                }
                if (name != "")
                    r.Append(')');
                r.Append('\n');
            }
            text = r.ToString();
            return text;
        }
    }

    partial class Module
    {
        // The function whose code begins there.
        internal int Number(int start)
        {
            for (int i = 0; i < Bodies.Length; i += 2)
                if (Bodies[i] == start)
                    return Imported[0] + i / 2;
            return -1;
        }

        // The name that the custom section "name" has for a function, or null. A stranger wrote it, so it is cut and has no line breaks.
        internal string NameOf(int function)
        {
            try
            {
                var r = new Reader(Bytes, 8, Bytes.Length);
                while (r.P < Bytes.Length)
                {
                    r.End = Bytes.Length;
                    int id = r.Byte(),
                        size = r.Count(),
                        end = r.P + size;
                    if (id == 0 && r.Name() == "name")
                        while (r.P < end)
                        {
                            r.End = end;
                            int part = r.Byte(),
                                next = r.Count();
                            // Each part says how many names it has. One that said more than it has would be read to the end of the file, and the next one again.
                            r.End = next += r.P;
                            if (part == 1)
                                for (int i = r.U(); i != 0; i--)
                                {
                                    int number = r.U(),
                                        length = r.Count();
                                    if (number == function && length > 0)
                                        return Plain(Encoding.UTF8.GetString(Bytes, r.P, Ints.Min(length, 200)));
                                    r.P += length;
                                }
                            r.P = next;
                        }
                    r.P = end;
                }
            }
            catch (WasmTrap) { }
            return null;
        }

        static string Plain(string s)
        {
            var r = new StringBuilder(s);
            for (int i = 0; i < r.Length; i++)
                if (char.IsControl(r[i]) || r[i] == '\u2028' || r[i] == '\u2029')
                    r[i] = '?';
            return r.ToString();
        }
    }
#endif
}
