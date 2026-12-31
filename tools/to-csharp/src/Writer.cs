using System.Globalization;
using System.Text;

namespace PocketWasm;

/// <summary>Writes the functions of a module as C#. The code is flat: each block of WebAssembly is a label, because C# lets a goto jump to any label of the same list of statements.</summary>
sealed class Writer
{
    readonly Module m;
    readonly string name;
    readonly int imported;

    // By the module's number: is it written as C#, why not, can something outside call it.
    readonly bool[] compiled,
        outside;
    public readonly Dictionary<int, string> Left = [];
    readonly Dictionary<int, int> types = [];
    readonly int[] typeOf;
    readonly SortedSet<int> usedImports = [],
        usedTables = [],
        usedGlobals = [],
        usedTypes = [],
        outTypes = [],
        targets = [];
    readonly StringBuilder all = new();
    public int Written { get; private set; }
    public long Bytes { get; private set; }

    /// <param name="only">The functions to write, by the module's number, or null for all.</param>
    public Writer(Module module, string name, ICollection<int>? only)
    {
        m = module;
        this.name = name;
        Item[] functions = m.Items[0];
        imported = m.Imported[0];
        compiled = new bool[functions.Length];
        outside = new bool[functions.Length];
        // The first type of several that are the same.
        typeOf = new int[functions.Length];
        for (int i = 0; i < m.Types.Length; i++)
            types.TryAdd(m.Types[i].Id, i);
        for (int i = 0; i < typeOf.Length; i++)
            typeOf[i] = types[functions[i].Function.Id];

        // Its references are plain numbers, in any variable, and the collector of the core looks for them in the registers of the interpreter only.
        bool translated = m.Imports.Any(x => x.Module == "lower" && x.Name == "clean");
        var scans = new Scan?[functions.Length];
        for (int i = imported; i < functions.Length; i++)
        {
            if (translated || only != null && !only.Contains(i))
            {
                Left[i] = translated
                    ? "tools/lower translated its objects, and the collector does not see them in C#"
                    : "not chosen";
                continue;
            }
            var scan = scans[i] = new Scan(m, i);
            if (scan.Refused != null)
                Left[i] = scan.Refused;
            else
                compiled[i] = true;
        }
        for (int i = imported; i < functions.Length; i++)
        {
            // An interpreted function before it may have marked it already.
            outside[i] |= functions[i].Named;
            if (compiled[i])
                continue;
            foreach (int c in (scans[i] ?? new Scan(m, i)).Calls)
                outside[c] = true;
        }
        if (m.Start >= 0)
            outside[m.Start] = true;
    }

    /// <summary>What the first look at a function finds.</summary>
    sealed class Scan : Reader
    {
        public readonly HashSet<int> Calls = [];
        public readonly string? Refused;

        public Scan(Module m, int i)
            : base(m.Bytes, m.Bodies[(i - m.Imported[0]) * 2], m.Bodies[(i - m.Imported[0]) * 2 + 1])
        {
            Known = m.List;
            Numbers = m.Numbers;
            // A reference to an object may stand only where the collector of the core sees it.
            bool Bad(int[] ts) => ts.Any(t => t == Type.V128 || Type.Followed(t));
            bool Other(int i) => i != 0 || m.Items[2][0].Wide || m.Items[2][0].PageLog != 16;
            bool Large(int i) => m.Items[1][i].Wide;
            bool wide = Bad(m.Items[0][i].Function.Params) || Bad(m.Items[0][i].Function.Results);
            for (int k = U(); k > 0; k--)
            {
                U();
                wide |= Bad([ValueType()]);
            }
            for (int depth = 1; depth > 0; )
            {
                int op = Next(m);
                if (op is Op.Block or Op.Loop or Op.If or Op.TryTable)
                {
                    depth++;
                    wide |= Bad(Block.Params) || Bad(Block.Results);
                }
                else if (op == Op.End)
                    depth--;
                else if (op is Op.Call or Op.ReturnCall)
                {
                    Calls.Add(X);
                    wide |= Bad(m.Items[0][X].Function.Params) || Bad(m.Items[0][X].Function.Results);
                }
                else if (op is Op.CallIndirect or Op.ReturnCallIndirect)
                {
                    wide |= Bad(m.Types[X].Params) || Bad(m.Types[X].Results);
                }
                else if (
                    op is Op.CallRef or Op.BrOnNull or Op.BrOnNonNull or Op.RefAsNonNull or Op.ReturnCallRef
                    || op == Op.RefEq
                    || op >= Op.StructNew && op < Op.FirstSimd
                )
                    Refused ??= "typed references and objects";
                if (
                    op is >= Op.FirstLoad and <= Op.LastStore ? Other(M)
                    : op is Op.MemorySize or Op.MemoryGrow or Op.MemoryFill ? Other(X)
                    : op == Op.MemoryCopy ? Other(X) || Other(Y)
                    : op == Op.MemoryInit ? Other(Y)
                    : op == Op.MemoryDiscard
                )
                    Refused ??= "another kind of memory";
                if (
                    op is Op.TableGet or Op.TableSet or Op.TableSize or Op.TableGrow or Op.TableFill ? Large(X)
                    : op == Op.TableCopy ? Large(X) || Large(Y)
                    : op is Op.TableInit or Op.CallIndirect && Large(Y)
                )
                    Refused ??= "a table with addresses of 64 bits";
                if (op is Op.GlobalGet or Op.GlobalSet)
                    wide |= Bad([m.Items[3][X].Type]);
                else if (op is Op.TableGet or Op.TableSet or Op.TableGrow or Op.TableFill)
                    wide |= Bad([m.Items[1][X].Type]);
                else if (op == Op.RefNull)
                    wide |= Bad([Y]);
                if (op >= Op.FirstSimd)
                    wide = true;
                if (op is Op.ReturnCall or Op.ReturnCallIndirect)
                    Refused ??= "tail call";
                if (op is Op.TryTable or Op.Throw or Op.ThrowRef)
                    Refused ??= "exceptions";
            }
            if (wide)
                Refused ??= "vectors, or references that the collector follows";
        }
    }

    // ---- names and types of C#

    static char Letter(int t) =>
        t switch
        {
            Type.I64 => 'l',
            Type.F32 => 'f',
            Type.F64 => 'd',
            _ => 'i',
        };

    static string Sharp(char t) =>
        t switch
        {
            'l' => "long",
            'f' => "float",
            'd' => "double",
            _ => "int",
        };

    static string Returns(FuncType f) => f.Results.Length == 0 ? "void" : Sharp(Letter(f.Results[0]));

    static string Parameters(FuncType f) => string.Concat(f.Params.Select((t, i) => $", {Sharp(Letter(t))} a{i}"));

    // The bits of a constant NaN stay a number: .NET may make a quiet NaN of a signalling one.
    static string ToBits(char t, string x) =>
        t is not ('f' or 'd') ? x
        : (x.StartsWith("N.F(") || x.StartsWith("N.D("))
        && x.IndexOf(')') == x.Length - 1
        && (char.IsDigit(x[4]) || x[4] == '-')
            ? x[4..^1]
        : $"N.I({x})";

    static string FromBits(char t, string x) =>
        t switch
        {
            'i' => $"(int){x}",
            'f' => $"N.F((int){x})",
            'd' => $"N.D({x})",
            _ => x,
        };

    string Global(int i)
    {
        if (i >= m.Imported[3])
            return $"s.Globals[q.G0 + {i}]";
        usedGlobals.Add(i);
        return $"s.Globals[q.g{i}]";
    }

    // il2cpp makes one file of C++ of a class, and clang compiles a file with one core. So a new class begins after so many bytes of WebAssembly.
    static readonly int Part = int.Parse(Environment.GetEnvironmentVariable("PART") ?? "50000");

    int TypeNumber(FuncType f) => types[f.Id];

    /// <summary>What Compiled.Mark gives for a file, as a text of C#.</summary>
    public static string Mark(byte[] file) => string.Concat(Compiled.Mark(file).Select(c => $"\\u{(int)c:X4}"));

    /// <summary>The whole file.</summary>
    /// <param name="when">Symbols of C#: the file is empty without them. Null: it asks for WASM_COMPILED.</param>
    public string Write(string space, string? when = null)
    {
        var body = new StringBuilder();
        var parts = new List<StringBuilder> { new() };
        int partBytes = 0;
        for (int i = imported; i < compiled.Length; i++)
        {
            if (!compiled[i])
                continue;
            var one = new Body(this, i);
            if (partBytes >= Part)
            {
                parts.Add(new StringBuilder());
                partBytes = 0;
            }
            parts[^1].Append(one.Text);
            partBytes += m.Bodies[(i - imported) * 2 + 1] - m.Bodies[(i - imported) * 2];
            Written++;
            Bytes += m.Bodies[(i - imported) * 2 + 1] - m.Bodies[(i - imported) * 2];
            if (outside[i])
                targets.Add(typeOf[i]);
        }
        // From a number in the store to a function, one for each type. Calls through tables come here too.
        foreach (int t in targets)
        {
            FuncType f = m.Types[t];
            string give = f.Results.Length == 0 ? "" : "return ",
                after = f.Results.Length == 0 ? " return;" : "",
                arguments = string.Concat(f.Params.Select((_, i) => $", a{i}"));
            body.Append(
                $"\t\tinternal {Returns(f)} d{t}(int o{Parameters(f)}, int x)\n\t\t{{\n\t\t\tswitch (x - F0)\n\t\t\t{{\n"
            );
            for (int i = imported; i < compiled.Length; i++)
                if (compiled[i] && outside[i] && typeOf[i] == t)
                    body.Append($"\t\t\t\tcase {i}: {give}f{i}(this, o - Way{arguments});{after}\n");
            usedTypes.Add(t);
            outTypes.Add(t);
            body.Append($"\t\t\t}}\n\t\t\t{give}o{t}(o{arguments}, S.Callee(x, t{t}));\n\t\t}}\n");
        }
        // To functions that are not compiled.
        foreach (int t in outTypes)
        {
            FuncType f = m.Types[t];
            body.Append(
                $"\t\tinternal {Returns(f)} o{t}(int o{Parameters(f)}, Function f)\n\t\t{{\n\t\t\tStore s = S;\n\t\t\t{(f.Params.Length + f.Results.Length == 0 ? "" : $"int at = s.Top; long[] r = s.Registers({Math.Max(f.Params.Length, f.Results.Length)});")}\n"
            );
            for (int i = 0; i < f.Params.Length; i++)
                body.Append($"\t\t\tr[at{(i == 0 ? "" : " + " + i)}] = {ToBits(Letter(f.Params[i]), "a" + i)};\n");
            body.Append("\t\t\ts.Out(f, o, I);\n");
            if (f.Results.Length > 0)
                body.Append($"\t\t\treturn {FromBits(Letter(f.Results[0]), "r[at]")};\n");
            body.Append("\t\t}\n");
        }

        var shapes = new StringBuilder();
        for (int i = imported; i < compiled.Length; i++)
            shapes.Append(compiled[i] && outside[i] ? "\\u" + (typeOf[i] + 1).ToString("X4") : "\\0");
        if (m.Types.Length > 65000)
            Fail.Limit("too many types");
        int most = m.Types.Length == 0 ? 0 : m.Types.Max(t => t.Results.Length);

        all.Append(
            "// Made by tools/to-csharp. Do not change it by hand.\n"
                + (when == null ? "" : "#if " + when + "\n")
                + "#if !WASM_COMPILED\n#error Add WASM_COMPILED to the scripting define symbols of the game: without it the core has no place for the functions of this file.\n#else\n#pragma warning disable\nusing System;\n"
        );
        for (int i = 0; i < parts.Count; i++)
            all.Append($"using static {space}.{name}_{i};\n");
        all.Append("namespace ").Append(space).Append("\n{\n");
        all.Append(
            $"\t[Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]\n\tpublic sealed class {name} : Compiled\n\t{{\n"
        );
        all.Append(
            $"\t\t/// <summary>Makes instances of the module use the functions here, if it is the file that they were made from: {m.Bytes.Length} bytes. Otherwise they are interpreted, and this returns false.</summary>\n"
        );
        all.Append(
            $"\t\tpublic static bool Attach(Module module) {{ return Use(module, {m.Bytes.Length}, \"{Mark(m.Bytes)}\", i => new {name}(i)); }}\n\n"
        );
        all.Append(
            "\t\tconst int form = Form2; // Is there no such name? This file is for another version of the core: run tools/to-csharp again.\n"
        );
        foreach (int i in usedImports)
            all.Append($"\t\tinternal readonly int i{i};\n");
        foreach (int i in usedTables)
            all.Append($"\t\tinternal readonly Table b{i};\n");
        foreach (int i in usedGlobals)
            all.Append($"\t\tinternal readonly int g{i};\n");
        foreach (int i in usedTypes)
            all.Append($"\t\treadonly int t{i};\n");
        all.Append($"\n\t\t{name}(Instance instance) : base(instance, \"{shapes}\", {most})\n\t\t{{\n");
        foreach (int i in usedImports)
            all.Append($"\t\t\ti{i} = Import({i});\n");
        foreach (int i in usedTables)
            all.Append($"\t\t\tb{i} = Table({i});\n");
        foreach (int i in usedGlobals)
            all.Append($"\t\t\tg{i} = GlobalAt({i});\n");
        foreach (int i in usedTypes)
            all.Append($"\t\t\tt{i} = TypeId({i});\n");
        all.Append(
            "\t\t}\n\n\t\tinternal override void Enter(int shape, int address, int at, int o)\n\t\t{\n\t\t\tlong[] r = S.Stack;\n\t\t\tswitch (shape)\n\t\t\t{\n"
        );
        foreach (int t in targets)
        {
            FuncType f = m.Types[t];
            string call =
                $"d{t}(o{string.Concat(f.Params.Select((p, i) => ", " + FromBits(Letter(p), $"r[at{(i == 0 ? "" : " + " + i)}]")))}, address)";
            all.Append(
                $"\t\t\t\tcase {t}: {(f.Results.Length == 0 ? call : "r[at] = " + ToBits(Letter(f.Results[0]), call))}; break;\n"
            );
        }
        all.Append("\t\t\t}\n\t\t}\n\n").Append(body).Append("\t}\n");
        for (int i = 0; i < parts.Count; i++)
            all.Append(
                    $"\n\t[Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]\n\tstatic class {name}_{i}\n\t{{\n"
                )
                .Append(parts[i])
                .Append("\t}\n");
        all.Append(when == null ? "}\n#endif\n" : "}\n#endif\n#endif\n");
        return all.ToString();
    }

    /// <summary>One function.</summary>
    sealed class Body : Reader
    {
        // An operand that waits: an expression without side effects, what it reads, its form as a condition when it has one, and how many operations are in it.
        sealed record Entry(
            char Type,
            string Text,
            string[] Reads,
            string? Condition = null,
            bool Constant = false,
            int Deep = 0
        );

        sealed class Label
        {
            public int Kind,
                Height,
                Number;
            public char[] Params = [],
                Results = [];
            public bool Used,
                Else;

            // A loop: the line for its label and what a round costs.
            public int Line;

            // A loop or the function: the number of its own payment, and how many instructions of small pieces are in it.
            public int Paid,
                Small;
            public char[] Takes => Kind == Op.Loop ? Params : Results;
        }

        readonly Writer w;
        readonly List<string> lines = [];
        readonly List<Entry> stack = [];
        readonly List<Label> labels = [];
        readonly List<char> locals = [];
        readonly HashSet<string> slots = [];
        readonly FuncType type;
        int next;

        // Where the fuel for the instructions of this piece is paid, and how many there are.
        int payAt,
            pay;

        // The loop or function around the piece, and what each start of one costs.
        Label payer = null!;
        readonly List<int> starts = [];
        bool payChecks,
            memory,
            calls,
            loops;
        int total;

        public string Text { get; }

        // Behind what throws, so that C++ knows that nothing follows.
        string Leave => type.Results.Length == 0 ? "return;" : "return 0;";

        // A function that calls nothing and has no loop is free up to so many instructions, that is all. Each payment is 8 bytes of machine code.
        // So a small piece is paid for where the loop or function around it starts, whether it runs or not. When there are many of them, the others are paid for where they stand: a round of the loop of QuickJS runs one out of hundreds.
        const int Free = 24,
            Small = 12,
            Together = 24;

        // The most characters of an operand that waits.
        const int Longest = 160;

        // The most operations in one expression, over all variables that it goes through.
        const int Deepest = 30;
        readonly Dictionary<string, int> deep = [];

        public Body(Writer w, int number)
            : base(w.m.Bytes, w.m.Bodies[(number - w.imported) * 2], w.m.Bodies[(number - w.imported) * 2 + 1])
        {
            this.w = w;
            Known = w.m.List;
            Numbers = w.m.Numbers;
            type = w.m.Items[0][number].Function;
            foreach (int t in type.Params)
                locals.Add(Letter(t));
            for (int i = U(); i > 0; i--)
            {
                int n = U();
                char t = Letter(ValueType());
                for (; n > 0; n--)
                    locals.Add(t);
            }
            lines.Add("");
            labels.Add(new Label { Kind = Op.Nop, Results = type.Results.Select(Letter).ToArray() });
            Piece(true);
            All();
            Pay();

            // .NET sets them all to 0 at each call, and clang the ones that it keeps. The interpreter pays the same.
            int variables = locals.Count + slots.Count >> 3;
            // At least what clang takes on x64 and ARM64, with -O3 and -Os: bench/stack.py compares. In a long function it keeps more than the variables, such as places in the memory and what it took over from functions that it calls.
            int frame = PocketWasm.Store.Least + 12 * (locals.Count + slots.Count);
            frame += Math.Min(600, 2 * total);
            bool leaf = !calls && !loops && total <= Free && frame < 1024;
            var r = new StringBuilder(
                $"\t\tpublic static {Returns(type)} f{number}({w.name} q, int o{Parameters(type)})\n\t\t{{\n\t\t\tunchecked\n\t\t\t{{\n"
            );
            void Line(string x)
            {
                if (x != "")
                    r.Append("\t\t\t\t").Append(x).Append('\n');
            }
            Line("Store s = q.S;");
            if (!leaf)
                Line(
                    $"if ((o -= {frame}{(type.Params.Length == 0 ? "" : $" + {type.Params.Length} * Compiled.Argument")}) < 0) {{ s.Deep(); {Leave} }}"
                );
            else
                lines[0] = "";
            if (memory)
                Line("Memory m = q.M;");
            foreach (
                var group in Enumerable
                    .Range(type.Params.Length, locals.Count - type.Params.Length)
                    .GroupBy(i => locals[i])
            )
                Line($"{Sharp(group.Key)} {string.Join(", ", group.Select(i => $"a{i} = 0"))};");
            foreach (var group in slots.GroupBy(x => x[0]))
                Line($"{Sharp("ilfd"["jkuv".IndexOf(group.Key)])} {string.Join(", ", group)};");
            foreach (string x in lines)
                Line(Start.Replace(x, m =>
                    {
                        int i = int.Parse(m.Groups[1].Value);
                        return (Half(starts[i]) + (i == 0 ? variables : 0)).ToString();
                    }));
            r.Append("\t\t\t}\n\t\t}\n");
            Text = r.ToString();
        }

        // ---- fuel: the instructions from here to the next label, all at once

        // Two instructions are one step. The interpreter does most of them in pairs, so a script takes about as many steps in Unity's editor, which interprets it, as on a phone that has it as C#, and one limit fits both.
        static int Half(int instructions) => instructions + 1 >> 1;

        // What a start costs is known at the end of the loop.
        static readonly System.Text.RegularExpressions.Regex Start = new("#(\\d+)#");

        // checks: the start of the loop or function that stands last in labels.
        void Piece(bool checks)
        {
            payAt = lines.Count - 1;
            payChecks = checks;
            pay = checks ? 1 : 0;
            if (checks)
            {
                labels[^1].Paid = starts.Count;
                starts.Add(0);
            }
            payer = labels.Last(l => l.Kind == Op.Loop || l == labels[0]);
        }

        void Pay()
        {
            total += pay;
            if (payChecks)
            {
                starts[payer.Paid] += pay;
                lines[payAt] += $" if ((s.Fuel -= #{payer.Paid}#) < 0) {{ s.Dry(); {Leave} }}";
            }
            else if (pay <= Small && payer.Small + pay <= Together)
            {
                starts[payer.Paid] += pay;
                payer.Small += pay;
            }
            else
                lines[payAt] += $" s.Fuel -= {Half(pay)};";
            lines[payAt] = lines[payAt].Trim();
            pay = 0;
        }

        // ---- operands

        // The variable for the operand at a place: j, k, u or v for each type.
        static string Slot(char t, int i) => "jkuv"["ilfd".IndexOf(t)] + i.ToString(CultureInfo.InvariantCulture);

        void Push(Entry e)
        {
            stack.Add(e);
            if (!e.Constant && e.Text.Length > Longest)
                Settle(stack.Count - 1);
        }

        void Push(char t, string text, params Entry[] from) =>
            Push(
                new Entry(
                    t,
                    text,
                    from.SelectMany(e => e.Reads).Distinct().ToArray(),
                    null,
                    false,
                    1 + from.Select(e => e.Deep).Append(0).Max()
                )
            );

        void Test(string condition, params Entry[] from) =>
            Push(
                new Entry(
                    'i',
                    $"({condition} ? 1 : 0)",
                    from.SelectMany(e => e.Reads).Distinct().ToArray(),
                    condition,
                    false,
                    1 + from.Select(e => e.Deep).Append(0).Max()
                )
            );

        void Variable(char t, string name) =>
            stack.Add(new Entry(t, name, [name], null, false, deep.GetValueOrDefault(name)));

        Entry Pop()
        {
            Entry e = stack[^1];
            stack.RemoveAt(stack.Count - 1);
            return e;
        }

        static string Condition(Entry e) => e.Condition ?? $"{e.Text} != 0";

        void Emit(string x) => lines.Add(x);

        // Before a variable changes, the operands that read it are worked out.
        // The compilers of C# and of Unity take a variable out that is used once, so a long row of assignments is one expression of C++ in the end, and clang takes no more than 256 brackets in brackets.
        // N.Keep ends such an expression and makes no machine code.
        void Assign(string variable, string text, int operations = 0, int except = -1)
        {
            if (operations > Deepest)
            {
                text = $"N.Keep({text})";
                operations = 0;
            }
            deep[variable] = operations;
            for (int i = 0; i < stack.Count; i++)
                if (i != except && stack[i].Reads.Contains(variable))
                    Settle(i);
            Emit($"{variable} = {text};");
        }

        // Brings an operand into the variable of its place.
        void Settle(int i)
        {
            Entry e = stack[i];
            string slot = Slot(e.Type, i);
            if (e.Text == slot)
                return;
            slots.Add(slot);
            Assign(slot, e.Text, e.Deep, i);
            stack[i] = new Entry(e.Type, slot, [slot], null, false, deep[slot]);
        }

        // What cannot wait: a load, a call.
        void Now(char t, string text)
        {
            string slot = Slot(t, stack.Count);
            slots.Add(slot);
            Assign(slot, text);
            Variable(t, slot);
        }

        // Before a block: nothing may wait, but constants can. Its own operands go to their places.
        void Rest(int own)
        {
            for (int i = 0; i < stack.Count; i++)
                if (!stack[i].Constant || i >= stack.Count - own)
                    Settle(i);
        }

        void Reset(int height, char[] of)
        {
            stack.RemoveRange(height, stack.Count - height);
            foreach (char t in of)
            {
                string slot = Slot(t, stack.Count);
                slots.Add(slot);
                deep[slot] = 0;
                Variable(t, slot);
            }
        }

        // ---- jumps

        // The statements that bring the operands to a label and jump there.
        string Go(Label l)
        {
            char[] takes = l.Takes;
            int from = stack.Count - takes.Length;
            var r = new StringBuilder();
            if (l.Kind == Op.Nop)
            {
                if (takes.Length == 0)
                    return "return;";
                if (takes.Length > 1)
                    r.Append("{ int at = s.Top; long[] r = s.Registers(").Append(takes.Length).Append("); ");
                for (int i = 1; i < takes.Length; i++)
                    r.Append($"r[at + {i}] = {ToBits(takes[i], stack[from + i].Text)}; ");
                r.Append($"return {stack[from].Text};");
                if (takes.Length > 1)
                    r.Append(" }");
                return r.ToString();
            }
            l.Used = true;
            for (int i = 0; i < takes.Length; i++)
            {
                string slot = Slot(takes[i], l.Height + i);
                if (stack[from + i].Text == slot)
                    continue;
                slots.Add(slot);
                r.Append($"{slot} = {stack[from + i].Text}; ");
            }
            return r.Append($"goto L{l.Number};").ToString();
        }

        static string Braces(string x) => x.IndexOf(';') == x.Length - 1 ? x : $"{{ {x} }}";

        Label Open(int kind)
        {
            char[] takes = Block.Params.Select(Letter).ToArray();
            var l = new Label
            {
                Kind = kind,
                Params = takes,
                Results = Block.Results.Select(Letter).ToArray(),
                Height = stack.Count - takes.Length,
                Number = next++,
            };
            labels.Add(l);
            return l;
        }

        void All()
        {
            Module m = w.m;
            bool dead = false;
            int nested = 0;
            while (labels.Count > 0)
            {
                int op = Next(m);
                if (dead && !(nested == 0 && op is Op.End or Op.Else))
                {
                    if (op is Op.Block or Op.Loop or Op.If)
                        nested++;
                    else if (op == Op.End)
                        nested--;
                    continue;
                }
                if (
                    !(
                        op
                        is Op.Block
                            or Op.Loop
                            or Op.End
                            or Op.Else
                            or Op.Nop
                            or Op.Drop
                            or Op.LocalGet
                            or Op.LocalSet
                            or Op.LocalTee
                            or >= Op.I32Const
                            and <= Op.F64Const
                            or Op.RefNull
                            or Op.RefFunc
                            or 0xA7
                            or >= 0xBC
                            and <= 0xBF
                    )
                )
                    pay++;
                switch (op)
                {
                    case Op.Nop:
                        break;
                    case Op.Unreachable:
                        Emit("s.Unreachable();");
                        Emit(Leave);
                        dead = true;
                        break;
                    case Op.Block:
                        Rest(Block.Params.Length);
                        Open(op);
                        break;
                    case Op.Loop:
                        {
                            Rest(Block.Params.Length);
                            Pay();
                            Label l = Open(op);
                            Emit($"L{l.Number}:");
                            l.Line = lines.Count - 1;
                            Piece(true);
                            loops = true;
                        }
                        break;
                    case Op.If:
                        {
                            Entry c = Pop();
                            Rest(Block.Params.Length);
                            Label l = Open(op);
                            Emit($"if (!({Condition(c)})) goto E{l.Number};");
                            l.Else = true;
                            Pay();
                            Emit("");
                            Piece(false);
                        }
                        break;
                    case Op.Else:
                        {
                            Label l = labels[^1];
                            if (!dead)
                                Emit(Go(l));
                            Pay();
                            Emit($"E{l.Number}:;");
                            Piece(false);
                            l.Else = false;
                            dead = false;
                            Reset(l.Height, l.Params);
                        }
                        break;
                    case Op.End:
                        {
                            Label l = labels[^1];
                            if (l.Kind == Op.Nop)
                            {
                                if (!dead)
                                    Emit(Go(l));
                                labels.RemoveAt(0);
                                break;
                            }
                            if (l.Else)
                            {
                                // Without an else the operands stay what they are.
                                if (!dead)
                                    for (int i = stack.Count - l.Results.Length; i < stack.Count; i++)
                                        Settle(i);
                                Pay();
                                Emit($"E{l.Number}:;");
                                Reset(l.Height, l.Results);
                                dead = false;
                                if (l.Used)
                                    Emit($"L{l.Number}:;");
                                Piece(false);
                            }
                            else if (l.Kind == Op.Loop)
                            {
                                if (!l.Used)
                                    lines[l.Line] = lines[l.Line].Replace($"L{l.Number}:", "");
                                else if (!dead)
                                {
                                    Pay();
                                    Emit("");
                                    Piece(false);
                                }
                            }
                            else if (l.Used)
                            {
                                if (!dead)
                                    for (int i = stack.Count - l.Results.Length; i < stack.Count; i++)
                                        Settle(i);
                                Pay();
                                Emit($"L{l.Number}:;");
                                Piece(false);
                                Reset(l.Height, l.Results);
                                dead = false;
                            }
                            labels.RemoveAt(labels.Count - 1);
                        }
                        break;
                    case Op.Br:
                        Emit(Go(labels[^(1 + X)]));
                        dead = true;
                        break;
                    case Op.BrIf:
                        {
                            Entry c = Pop();
                            Emit($"if ({Condition(c)}) {Braces(Go(labels[^(1 + X)]))}");
                        }
                        break;
                    case Op.BrTable:
                        Table();
                        dead = true;
                        break;
                    case Op.Return:
                        Emit(Go(labels[0]));
                        dead = true;
                        break;
                    case Op.Call:
                        Call(X, m.Items[0][X].Function, null);
                        break;
                    case Op.CallIndirect:
                        w.usedTables.Add(Y);
                        Call(-1, m.Types[X], $"s.Item(q.b{Y}, {Pop().Text})");
                        break;
                    case Op.Drop:
                        Pop();
                        break;
                    case Op.Select:
                    case Op.SelectTyped:
                        {
                            Entry c = Pop(),
                                no = Pop(),
                                yes = Pop();
                            Push(yes.Type, $"({Condition(c)} ? {yes.Text} : {no.Text})", yes, no, c);
                        }
                        break;
                    case Op.LocalGet:
                        Variable(locals[X], "a" + X);
                        break;
                    case Op.LocalSet:
                        {
                            Entry e = Pop();
                            if (e.Text != "a" + X)
                                Assign("a" + X, e.Text, e.Deep);
                        }
                        break;
                    case Op.LocalTee:
                        {
                            Entry e = Pop();
                            if (e.Text != "a" + X)
                                Assign("a" + X, e.Text, e.Deep);
                            Variable(locals[X], "a" + X);
                        }
                        break;
                    case Op.GlobalGet:
                        {
                            char t = Letter(m.Items[3][X].Type);
                            Now(t, FromBits(t, w.Global(X)));
                        }
                        break;
                    case Op.GlobalSet:
                        {
                            Entry e = Pop();
                            Emit($"{w.Global(X)} = {ToBits(e.Type, e.Text)};");
                        }
                        break;
                    case Op.I32Const:
                        Constant(
                            'i',
                            (int)W == int.MinValue ? "int.MinValue"
                                : W < 0 ? $"({W})"
                                : $"{W}"
                        );
                        break;
                    case Op.I64Const:
                        Constant(
                            'l',
                            W == long.MinValue ? "long.MinValue"
                                : W < 0 ? $"({W}L)"
                                : $"{W}L"
                        );
                        break;
                    case Op.F32Const:
                        {
                            float x = BitConverter.Int32BitsToSingle((int)W);
                            Constant(
                                'f',
                                float.IsFinite(x) && (int)W != int.MinValue
                                    ? $"({x.ToString("R", CultureInfo.InvariantCulture)}f)"
                                    : $"N.F({((int)W == int.MinValue ? "int.MinValue" : ((int)W).ToString(CultureInfo.InvariantCulture))})"
                            );
                        }
                        break;
                    case Op.F64Const:
                        {
                            double x = BitConverter.Int64BitsToDouble(W);
                            Constant(
                                'd',
                                double.IsFinite(x) && W != long.MinValue
                                    ? $"({x.ToString("R", CultureInfo.InvariantCulture)}d)"
                                    : $"N.D({(W == long.MinValue ? "long.MinValue" : W.ToString(CultureInfo.InvariantCulture) + "L")})"
                            );
                        }
                        break;
                    case Op.RefNull:
                        Constant('i', "0");
                        break;
                    case Op.RefFunc:
                        if (X < w.imported)
                        {
                            w.usedImports.Add(X);
                            Push('i', $"q.i{X}");
                        }
                        else
                            Push('i', $"(q.F0 + {X})");
                        break;
                    case Op.RefIsNull:
                        {
                            Entry e = Pop();
                            Test($"{e.Text} == 0", e);
                        }
                        break;
                    case Op.TableGet:
                        w.usedTables.Add(X);
                        Now('i', $"s.Get(q.b{X}, {Pop().Text})");
                        break;
                    case Op.TableSet:
                        {
                            w.usedTables.Add(X);
                            Entry e = Pop(),
                                at = Pop();
                            Emit($"s.Set(q.b{X}, {at.Text}, {e.Text});");
                        }
                        break;
                    case Op.TableSize:
                        w.usedTables.Add(X);
                        Now('i', $"q.b{X}.Length");
                        break;
                    case Op.MemorySize:
                        memory = true;
                        Now('i', "(int)m.Pages");
                        break;
                    case Op.MemoryGrow:
                        memory = true;
                        Now('i', $"s.Grow(q.I, {Pop().Text})");
                        break;
                    case Op.DataDrop:
                        Emit($"q.I.DataLengths[{X}] = 0;");
                        break;
                    case Op.ElemDrop:
                        Emit($"q.I.Elements[{X}] = new int[0];");
                        break;
                    case Op.TableGrow:
                        {
                            Entry b = Pop(),
                                a = Pop();
                            Now('i', $"s.Bulk({op}, {X}, 0, {a.Text}, {b.Text}, 0, q.I)");
                        }
                        break;
                    case Op.MemoryInit:
                    case Op.MemoryCopy:
                    case Op.MemoryFill:
                    case Op.TableInit:
                    case Op.TableCopy:
                    case Op.TableFill:
                        {
                            Entry c = Pop(),
                                b = Pop(),
                                a = Pop();
                            Emit($"s.Bulk({op}, {X}, {Y}, {a.Text}, {b.Text}, {c.Text}, q.I);");
                        }
                        break;
                    default:
                        if (op >= Op.FirstLoad && op < Op.FirstStore)
                            Load(op);
                        else if (op >= Op.FirstStore && op <= Op.LastStore)
                            Store(op);
                        else
                            Plain(op);
                        break;
                }
            }
        }

        void Constant(char t, string text) => Push(new Entry(t, text, [], null, true));

        void Table()
        {
            Entry at = Pop();
            int count = Y,
                after = P;
            P = X;
            var to = new int[count + 1];
            for (int i = 0; i <= count; i++)
                to[i] = U();
            P = after;
            var r = new StringBuilder($"switch ({at.Text}) {{");
            foreach (var group in Enumerable.Range(0, count).Where(i => to[i] != to[count]).GroupBy(i => to[i]))
            {
                foreach (int i in group)
                    r.Append($" case {i}:");
                r.Append(' ').Append(Go(labels[^(1 + group.Key)]));
            }
            Emit(r.Append(" default: ").Append(Go(labels[^(1 + to[count])])).Append(" }").ToString());
        }

        void Call(int function, FuncType f, string? address)
        {
            calls = true;
            pay += 2;
            var arguments = new Entry[f.Params.Length];
            for (int i = arguments.Length - 1; i >= 0; i--)
                arguments[i] = Pop();
            string list = string.Concat(arguments.Select(a => ", " + a.Text)),
                call;
            int t = w.TypeNumber(f);
            if (address != null)
            {
                w.targets.Add(t);
                call = $"q.d{t}(o{list}, {address})";
            }
            else if (w.compiled[function])
                call = $"f{function}(q, o{list})";
            else
            {
                w.outTypes.Add(t);
                w.usedImports.Add(function);
                call = $"q.o{t}(o{list}, s.Functions[q.i{function}])";
            }
            if (f.Results.Length == 0)
                Emit(call + ";");
            else
                Now(Letter(f.Results[0]), call);
            for (int i = 1; i < f.Results.Length; i++)
            {
                char c = Letter(f.Results[i]);
                Now(c, FromBits(c, $"s.Stack[s.Top + {i}]"));
            }
        }

        void Load(int op)
        {
            memory = true;
            string a = $"(m, {Pop().Text}, {(uint)X}u)";
            switch (op)
            {
                case 0x28:
                    Now('i', "N.L" + a);
                    break;
                case 0x29:
                    Now('l', "N.LL" + a);
                    break;
                case 0x2A:
                    Now('f', $"N.F(N.L{a})");
                    break;
                case 0x2B:
                    Now('d', $"N.D(N.LL{a})");
                    break;
                case 0x2C:
                case 0x30:
                    Now(op < 0x30 ? 'i' : 'l', "N.SB" + a);
                    break;
                case 0x2D:
                case 0x31:
                    Now(op < 0x30 ? 'i' : 'l', "N.B" + a);
                    break;
                case 0x2E:
                case 0x32:
                    Now(op < 0x30 ? 'i' : 'l', "N.SH" + a);
                    break;
                case 0x2F:
                case 0x33:
                    Now(op < 0x30 ? 'i' : 'l', "N.H" + a);
                    break;
                case 0x34:
                    Now('l', "N.L" + a);
                    break;
                default:
                    Now('l', "(uint)N.L" + a);
                    break;
            }
        }

        void Store(int op)
        {
            memory = true;
            Entry e = Pop();
            string x = e.Type == 'l' && op != 0x37 ? "(int)" + e.Text : ToBits(e.Type, e.Text);
            string f = op switch
            {
                0x36 or 0x38 or 0x3E => "PL",
                0x37 or 0x39 => "PLL",
                0x3A or 0x3C => "PB",
                _ => "PH",
            };
            Emit($"N.{f}(m, {Pop().Text}, {(uint)X}u, {x});");
        }

        static bool Plainest(Entry e) =>
            e.Text
                is "(0f)"
                    or "(1f)"
                    or "(-1f)"
                    or "(0d)"
                    or "(1d)"
                    or "(-1d)"
                    or "N.F(int.MinValue)"
                    or "N.D(long.MinValue)";

        static readonly string[] Compare = ["==", "!=", "<", "<", ">", ">", "<=", "<=", ">=", ">="];

        void Plain(int op)
        {
            if (op is 0x45 or 0x50)
            {
                Entry e = Pop();
                Test(e.Condition != null ? $"!({e.Condition})" : $"{e.Text} == 0", e);
                return;
            }
            if (op >= 0x46 && op <= 0x5A)
            {
                bool small = op < 0x50;
                int k = op - (small ? 0x46 : 0x51);
                Entry b = Pop(),
                    a = Pop();
                string cast =
                    k >= 2 && (k & 1) == 1
                        ? small
                            ? "(uint)"
                            : "(ulong)"
                        : "";
                Test($"{cast}{a.Text} {Compare[k]} {cast}{b.Text}", a, b);
                return;
            }
            if (op >= 0x5B && op <= 0x66)
            {
                int k = (op - 0x5B) % 6;
                Entry b = Pop(),
                    a = Pop();
                Test(
                    $"{a.Text} {(k == 0 ? "==" : k == 1 ? "!=" : k == 2 ? "<" : k == 3 ? ">" : k == 4 ? "<=" : ">=")} {b.Text}",
                    a,
                    b
                );
                return;
            }
            int signature = Op.Signature(op);
            char gives = "ilfd"[signature >> 2 & 3];
            Entry y = null!;
            if ((signature & 16) != 0)
                y = Pop();
            Entry x = Pop();
            string p = x.Text,
                q = y?.Text ?? "";
            // Those that can trap cannot wait.
            string? now = op switch
            {
                0x6D => $"N.Div({p}, {q})",
                0x7F => $"N.Div({p}, {q})",
                0x6E or 0x80 => $"N.DivU({p}, {q})",
                0x6F or 0x81 => $"N.Rem({p}, {q})",
                0x70 or 0x82 => $"N.RemU({p}, {q})",
                0xA8 or 0xAA => $"N.Int({p})",
                0xA9 or 0xAB => $"N.IntU({p})",
                0xAE or 0xB0 => $"N.Long({p})",
                0xAF or 0xB1 => $"N.LongU({p})",
                _ => null,
            };
            if (now != null)
            {
                Now(gives, now);
                return;
            }
            string text = op switch
            {
                0x67 or 0x79 => $"N.Clz({p})",
                0x68 or 0x7A => $"N.Ctz({p})",
                0x69 or 0x7B => $"N.Ones({p})",
                0x6A or 0x7C or 0xA0 => $"({p} + {q})",
                0x6B or 0x7D or 0xA1 => $"({p} - {q})",
                0x6C or 0x7E or 0xA2 => $"({p} * {q})",
                0xA3 => $"({p} / {q})",
                0x92 => $"(float)({p} + {q})",
                0x93 => $"(float)({p} - {q})",
                0x94 => $"(float)({p} * {q})",
                0x95 => $"(float)({p} / {q})",
                0x71 or 0x83 => $"({p} & {q})",
                0x72 or 0x84 => $"({p} | {q})",
                0x73 or 0x85 => $"({p} ^ {q})",
                0x74 => $"({p} << {q})",
                0x75 => $"({p} >> {q})",
                0x76 => $"(int)((uint){p} >> {q})",
                0x86 => $"({p} << (int){q})",
                0x87 => $"({p} >> (int){q})",
                0x88 => $"(long)((ulong){p} >> (int){q})",
                0x77 or 0x89 => $"N.Rotl({p}, {q})",
                0x78 or 0x8A => $"N.Rotr({p}, {q})",
                0x8B or 0x99 => $"N.Abs({p})",
                0x8C or 0x9A => $"N.Neg({p})",
                0x8D => $"(float)Math.Ceiling((double){p})",
                0x8E => $"(float)Math.Floor((double){p})",
                0x8F => $"(float)Numerics.Truncate({p})",
                0x90 => $"(float)Numerics.Nearest({p})",
                0x91 => $"(float)Math.Sqrt({p})",
                0x9B => $"Math.Ceiling({p})",
                0x9C => $"Math.Floor({p})",
                0x9D => $"Numerics.Truncate({p})",
                0x9E => $"Numerics.Nearest({p})",
                0x9F => $"Math.Sqrt({p})",
                0x96 => $"(float)Numerics.Min({p}, {q})",
                0x97 => $"(float)Numerics.Max({p}, {q})",
                0xA4 => $"Numerics.Min({p}, {q})",
                0xA5 => $"Numerics.Max({p}, {q})",
                0x98 or 0xA6 => $"N.CopySign({p}, {q})",
                0xA7 => $"(int){p}",
                0xAC => $"(long){p}",
                0xAD => $"(long)(uint){p}",
                0xB2 or 0xB4 => $"(float){p}",
                0xB3 => $"(float)(long)(uint){p}",
                0xB5 => $"Numerics.ToFloat({p})",
                0xB6 => $"N.Demote({p})",
                0xB7 or 0xB9 => $"(double){p}",
                0xB8 => $"(double)(uint){p}",
                0xBA => $"Numerics.ToDouble({p})",
                0xBB => $"(double){p}",
                0xBC or 0xBD => ToBits(x.Type, p),
                0xBE => $"N.F({p})",
                0xBF => $"N.D({p})",
                0xC0 => $"(int)(sbyte){p}",
                0xC1 => $"(int)(short){p}",
                0xC2 => $"(long)(sbyte){p}",
                0xC3 => $"(long)(short){p}",
                0xC4 => $"(long)(int){p}",
                0x100 or 0x102 => $"N.IntSat({p})",
                0x101 or 0x103 => $"N.IntUSat({p})",
                0x104 or 0x106 => $"N.LongSat({p})",
                0x105 or 0x107 => $"N.LongUSat({p})",
                _ => throw new NotSupportedException($"operation {op:X}"),
            };
            // Compilers leave these out when they see the constant, and with it that a signalling NaN becomes a quiet one.
            if ((op is >= 0x92 and <= 0x95 or >= 0xA0 and <= 0xA3) && (Plainest(x) || Plainest(y!)))
                text = $"N.Quiet({text})";
            Entry[] from = y == null ? [x] : [x, y];
            Push(gives, text, from);
        }
    }
}
