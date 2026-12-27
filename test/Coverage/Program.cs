using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

// coverage DLL OUT FOLDER...: a copy of DLL, whose .pdb is beside it, that says where it was (Covered.cs), for the methods whose source is below one of the folders. OUT/places.txt has a line for each place:
//   statement FILE LINE COLUMN METHOD                   a statement was reached
//   branch FILE LINE COLUMN METHOD PART WAY HINT        a condition went this way. A condition with && and || is several, which PART counts, because C# makes a jump of each
//   value FILE LINE COLUMN METHOD PART false|true HINT       a comparison or a call that gives a bool had this value, where no jump follows it, as the last part of "return a && b"
//   case FILE LINE COLUMN METHOD NUMBER                 a switch went to this one of its ends
// What cannot be reached is left out: what follows a call of a method that always throws, such as the "return null;" behind a Fail that C# asks for. This program finds those methods itself.
// What only the compiler wrote is left out: the test whether a cached delegate is there, whether what a catch with "when" got is an exception, Dispose of nothing at the end of a using or foreach, the end of a lock, and the search for the case of a text by its hash.
// coverage -plant DLL OUT FOLDER... -- NUMBER...: for each number of a line in places.txt a copy of DLL without marks and with a fault, OUT/NUMBER/DLL: the code never goes that way. A jump goes the other way, a comparison always gives the other value, and a case of a switch is the next one.
static class Program
{
    static int Main(string[] arguments)
    {
        if (arguments[0] == "-plant")
            return Plant(arguments);

        string dll = arguments[0],
            to = arguments[1];
        string[] folders = arguments.Skip(2).Select(x => Path.GetFullPath(x) + "/").ToArray();
        Directory.CreateDirectory(to);
        using ModuleDefinition module = Read(dll);
        MethodReference hit = module.ImportReference(typeof(Covered).GetMethod("Hit")),
            value = module.ImportReference(typeof(Covered).GetMethod("Value"));
        var places = new List<string>();

        Instrument(module, hit, value, folders, places);
        string name = Path.GetFileName(dll);
        module.Write(Path.Combine(to, name), new WriterParameters { WriteSymbols = true });
        File.WriteAllLines(Path.Combine(to, "places.txt"), places);
        File.Copy(typeof(Covered).Assembly.Location, Path.Combine(to, "Covered.dll"), true);
        Console.WriteLine(places.Count + " places");
        return 0;
    }

    static ModuleDefinition Read(string dll)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(dll)));
        resolver.AddSearchDirectory(Path.GetDirectoryName(typeof(object).Assembly.Location));
        return ModuleDefinition.ReadModule(
            dll,
            new ReaderParameters
            {
                ReadSymbols = true,
                AssemblyResolver = resolver,
                InMemory = true,
            }
        );
    }

    // The place that the code never comes to, or -1.
    static int s_Planted = -1;
    static bool s_IsDone;

    static int Plant(string[] arguments)
    {
        int end = Array.IndexOf(arguments, "--");
        string dll = arguments[1];
        string[] folders = arguments.Skip(3).Take(end - 3).Select(x => Path.GetFullPath(x) + "/").ToArray();

        foreach (string one in arguments.Skip(end + 1))
        {
            s_Planted = int.Parse(one);
            s_IsDone = false;
            using ModuleDefinition module = Read(dll);
            Instrument(module, null, null, folders, new List<string>());

            if (!s_IsDone)
                throw new ArgumentException("no fault can be planted at " + one);

            string to = Path.Combine(arguments[2], one);
            Directory.CreateDirectory(to);
            module.Write(Path.Combine(to, Path.GetFileName(dll)));
        }

        return 0;
    }

    static void Instrument(
        ModuleDefinition module,
        MethodReference hit,
        MethodReference value,
        string[] folders,
        List<string> places
    )
    {
        MethodDefinition[] methods = module.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody).ToArray();
        Throws.Clear();

        // A method that only calls such ones is one too, so again until no more are found.
        for (int before = -1; before != Throws.Count; )
        {
            before = Throws.Count;

            foreach (MethodDefinition method in methods)
                if (!method.IsVirtual && !Reached(method.Body).Any(x => x.OpCode.Code == Code.Ret))
                    Throws.Add(method);
        }

        foreach (MethodDefinition method in methods)
            if (method.DebugInformation.HasSequencePoints)
                Instrument(method, hit, value, folders, places);
    }

    // The methods that never return.
    static readonly HashSet<MethodReference> Throws = new HashSet<MethodReference>();

    // The instructions of a method that something can come to.
    static HashSet<Instruction> Reached(MethodBody body)
    {
        var all = new HashSet<Instruction>();
        var next = new Stack<Instruction>();
        next.Push(body.Instructions[0]);

        // A handler can be reached when something in its try can.
        for (bool more = true; more; )
        {
            while (next.Count > 0)
            {
                Instruction x = next.Pop();

                if (x == null || !all.Add(x))
                    continue;

                if (x.Operand is Instruction to)
                    next.Push(to);

                if (x.Operand is Instruction[] many)
                    foreach (Instruction one in many)
                        next.Push(one);

                FlowControl flow = x.OpCode.FlowControl;
                bool isEnd = flow == FlowControl.Branch || flow == FlowControl.Return || flow == FlowControl.Throw;

                if (!isEnd && !(flow == FlowControl.Call && Throws.Contains((MethodReference)x.Operand)))
                    next.Push(x.Next);
            }

            more = false;

            foreach (ExceptionHandler h in body.ExceptionHandlers)
            foreach (Instruction start in new[] { h.FilterStart, h.HandlerStart })
                if (
                    start != null
                    && !all.Contains(start)
                    && all.Any(x => x.Offset >= h.TryStart.Offset && x.Offset < h.TryEnd.Offset)
                )
                {
                    next.Push(start);
                    more = true;
                }
        }

        return all;
    }

    static void Instrument(
        MethodDefinition method,
        MethodReference hit,
        MethodReference value,
        string[] folders,
        List<string> places
    )
    {
        MethodBody body = method.Body;
        SequencePoint[] points = method.DebugInformation.SequencePoints.OrderBy(p => p.Offset).ToArray();
        SequencePoint first = points.FirstOrDefault(p => !p.IsHidden);
        string folder =
            first == null
                ? null
                : folders.FirstOrDefault(f => first.Document.Url.StartsWith(f, StringComparison.Ordinal));

        if (folder == null)
            return;

        string name = method.DeclaringType.Name + "." + method.Name;
        string At(SequencePoint p)
        {
            return p.Document.Url.Substring(folder.Length) + "\t" + p.StartLine + "\t" + p.StartColumn + "\t" + name;
        }

        HashSet<Instruction> reached = Reached(body);
        body.SimplifyMacros();
        ILProcessor il = body.GetILProcessor();
        Instruction[] code = body.Instructions.ToArray();
        var number = new Dictionary<Instruction, int>();

        for (int k = 0; k < code.Length; k++)
            number.Add(code[k], k);

        // The statement that each instruction belongs to. What is hidden belongs to the one before it.
        var statement = new SequencePoint[code.Length];
        var starts = new Dictionary<int, SequencePoint>();
        var hidden = new bool[code.Length];
        SequencePoint now = first;
        bool isHidden = false;

        for (int k = 0, p = 0; k < code.Length; k++)
        {
            for (; p < points.Length && points[p].Offset <= code[k].Offset; p++)
            {
                isHidden = points[p].IsHidden;

                if (isHidden)
                    continue;

                now = points[p];
                starts[k] = now;
            }

            statement[k] = now;
            hidden[k] = isHidden;
        }

        // Each statement of the source once, however many places the compiler gave it in this method.
        var groups = new Dictionary<(int, int), List<int>>();

        for (int k = 0; k < code.Length; k++)
            if (code[k].OpCode.Code == Code.Switch || code[k].OpCode.FlowControl == FlowControl.Cond_Branch)
                if (reached.Contains(code[k]) && !IsOfCompiler(body, code, k))
                {
                    var key = (statement[k].StartLine, statement[k].StartColumn);

                    if (!groups.TryGetValue(key, out List<int> all))
                        groups.Add(key, all = new List<int>());

                    all.Add(k);
                }

        var before = new Dictionary<int, int>(); // instruction: place

        foreach (KeyValuePair<int, SequencePoint> one in starts)
        {
            if (!reached.Contains(code[one.Key]))
                continue;

            // A } is reached or not as what stands before it
            if (Text(one.Value).StartsWith("}", StringComparison.Ordinal))
                continue;

            before.Add(one.Key, places.Count);
            places.Add("statement\t" + At(one.Value));
        }

        var ways = new Dictionary<(int, int), int>(); // the jump, and which of its targets: place

        foreach (List<int> group in groups.Values)
        {
            SequencePoint at = statement[group[0]];

            if (group.Any(k => code[k].OpCode.Code == Code.Switch) || IsSwitch(at, group, code))
            {
                // Which jumps look for the case is the compiler's business. What counts is where they end: the targets that are not a part of the search.
                int from = group.Min(),
                    to = group.Max();
                var ends = new SortedDictionary<int, int>();
                int End(Instruction target)
                {
                    int k = number[target];

                    while (code[k].OpCode.Code == Code.Br && k > from && k <= to + 1)
                        k = number[(Instruction)code[k].Operand];

                    return k;
                }
                bool IsInside(int k)
                {
                    return k > from && k <= to && statement[k] == at;
                }

                foreach (int k in group)
                foreach (int end in Targets(code, k).Select(End))
                    if (!IsInside(end))
                        ends[end] = 0;

                int count = 0;

                foreach (int end in ends.Keys.ToArray())
                {
                    ends[end] = places.Count;
                    // By the first statement of the case.
                    places.Add("case\t" + At(statement[end] ?? at) + "\t" + count++);
                }

                foreach (int k in group)
                {
                    Instruction[] targets = Targets(code, k);

                    for (int t = 0; t < targets.Length; t++)
                        if (ends.TryGetValue(End(targets[t]), out int place))
                            ways[(k, t)] = place;
                }

                continue;
            }

            for (int part = 0; part < group.Count; part++)
            {
                int k = group[part];
                string hint =
                    string.Join(" ", code.Skip(Math.Max(0, k - 3)).Take(Math.Min(3, k)).Select(Short))
                    + " "
                    + code[k].OpCode.Name;

                for (int t = 0; t < 2; t++)
                {
                    ways[(k, t)] = places.Count;
                    places.Add(
                        "branch\t"
                            + At(at)
                            + "\t"
                            + (part + 1)
                            + "/"
                            + group.Count
                            + "\t"
                            + (t == 0 ? "goes on" : "jumps")
                            + "\t"
                            + hint
                    );
                }
            }
        }

        var values = new Dictionary<int, int>(); // the instruction that gives a bool: place of false, and the next one is true

        var found = new List<int>();

        for (int k = 0; k + 1 < code.Length; k++)
        {
            Code next = code[k + 1].OpCode.Code;
            bool isTurned = next == Code.Ldc_I4 && (int)code[k + 1].Operand == 0 && code[k + 2].OpCode.Code == Code.Ceq; // !x: the next one gives the bool

            // when (x) of a catch ends with x != 0
            bool isFilter = next == Code.Endfilter && code[k].OpCode.Code == Code.Cgt_Un;

            if (
                !IsBool(code, k)
                || isFilter
                || !reached.Contains(code[k])
                || isTurned
                || next == Code.Pop
                || code[k + 1].OpCode.FlowControl == FlowControl.Cond_Branch
                || IsOfCompiler(body, code, k)
            )
                continue;

            found.Add(k);
        }

        foreach (
            IGrouping<(int, int), int> group in found.GroupBy(k => (statement[k].StartLine, statement[k].StartColumn))
        )
        {
            int part = 0;

            foreach (int k in group)
            {
                values.Add(k, places.Count);
                part++;

                foreach (string one in new[] { "false", "true" })
                    places.Add(
                        "value\t"
                            + At(statement[k])
                            + "\t"
                            + part
                            + "/"
                            + group.Count()
                            + "\t"
                            + one
                            + "\t"
                            + Short(code[k])
                    );
            }
        }

        if (s_Planted >= 0)
        {
            foreach (KeyValuePair<int, int> one in values)
                if (s_Planted == one.Value || s_Planted == one.Value + 1)
                {
                    il.InsertAfter(
                        code[one.Key],
                        il.Create(s_Planted == one.Value ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0)
                    );
                    il.InsertAfter(code[one.Key], il.Create(OpCodes.Pop));
                    s_IsDone = true;
                }

            foreach (List<int> group in groups.Values)
            {
                var own = ways.Where(w => group.Contains(w.Key.Item1)).ToArray();
                var gone = own.Where(w => w.Value == s_Planted).Select(w => w.Key).ToArray();

                if (gone.Length == 0)
                    continue;

                // The other way of the same jump, or the next case, or the first one for the last.
                int jump = gone[0].Item1;
                bool isCase = places[s_Planted].StartsWith("case", StringComparison.Ordinal);
                (int from, int way) = (
                    isCase
                        ? own.OrderBy(w => w.Value < s_Planted ? w.Value + places.Count : w.Value)
                            .First(w => w.Value != s_Planted)
                        : own.First(w => w.Key.Item1 == jump && w.Value != s_Planted)
                ).Key;
                Instruction to = Targets(code, from)[way];

                foreach ((int k, int t) in gone)
                    if (t == 0)
                        il.InsertAfter(code[k], il.Create(OpCodes.Br, to));
                    else if (code[k].Operand is Instruction[] many)
                        many[t - 1] = to;
                    else
                        code[k].Operand = to;

                s_IsDone = true;
            }

            body.OptimizeMacros();
            return;
        }

        // Now the code changes, from the end to the beginning so that the numbers stay right.
        void Moved(Instruction old, Instruction by)
        {
            foreach (Instruction one in code)
                if (one.Operand == old && one != by)
                    one.Operand = by;
                else if (one.Operand is Instruction[] many)
                    for (int k = 0; k < many.Length; k++)
                        if (many[k] == old)
                            many[k] = by;

            foreach (ExceptionHandler h in body.ExceptionHandlers)
            {
                if (h.TryStart == old)
                    h.TryStart = by;
                if (h.TryEnd == old)
                    h.TryEnd = by;
                if (h.HandlerStart == old)
                    h.HandlerStart = by;
                if (h.HandlerEnd == old)
                    h.HandlerEnd = by;
                if (h.FilterStart == old)
                    h.FilterStart = by;
            }
        }

        var moved = new Dictionary<Instruction, Instruction>(); // a statement: its hit

        for (int k = code.Length - 1; k >= 0; k--)
        {
            Instruction one = code[k];

            if (values.TryGetValue(k, out int isFalse))
            {
                Instruction load = il.Create(OpCodes.Ldc_I4, isFalse),
                    copy = il.Create(OpCodes.Dup);
                il.InsertAfter(one, copy);
                il.InsertAfter(copy, load);
                il.InsertAfter(load, il.Create(OpCodes.Call, value));
            }

            Instruction[] targets = one.OpCode.FlowControl == FlowControl.Cond_Branch ? Targets(code, k) : null;

            if (targets != null && Enumerable.Range(0, targets.Length).Any(t => ways.ContainsKey((k, t))))
            {
                // jump T; next   ->   jump T1; [hit; ] br next; T1: hit; br T; next
                Instruction next = targets[0],
                    last = one;
                next = moved.TryGetValue(next, out Instruction hitOfNext) ? hitOfNext : next;
                void Add(Instruction x)
                {
                    il.InsertAfter(last, x);
                    last = x;
                }

                if (ways.TryGetValue((k, 0), out int beside))
                {
                    Add(il.Create(OpCodes.Ldc_I4, beside));
                    Add(il.Create(OpCodes.Call, hit));
                }

                Add(il.Create(OpCodes.Br, next));

                for (int t = 1; t < targets.Length; t++)
                {
                    if (!ways.TryGetValue((k, t), out int place))
                        continue;

                    Instruction way = il.Create(OpCodes.Ldc_I4, place);
                    Add(way);
                    Add(il.Create(OpCodes.Call, hit));
                    // The target as it is now: a hit may stand before it already, and later ones move with it.
                    Instruction target = one.Operand is Instruction[] many ? many[t - 1] : (Instruction)one.Operand;
                    Instruction leave = il.Create(OpCodes.Br, target);
                    Add(leave);
                    Later.Add(leave);

                    if (one.Operand is Instruction[] all)
                        all[t - 1] = way;
                    else
                        one.Operand = way;
                }
            }

            if (before.TryGetValue(k, out int mine))
            {
                Instruction load = il.Create(OpCodes.Ldc_I4, mine);
                il.InsertBefore(one, load);
                il.InsertBefore(one, il.Create(OpCodes.Call, hit));
                Moved(one, load);
                moved.Add(one, load);

                foreach (Instruction x in Later)
                    if (x.Operand == one)
                        x.Operand = load;
            }
        }

        Later.Clear();
        body.OptimizeMacros();
    }

    static readonly List<Instruction> Later = new List<Instruction>();

    // Where a jump can lead: first beside it.
    static Instruction[] Targets(Instruction[] code, int k)
    {
        var all = new List<Instruction> { code[k + 1] };

        if (code[k].Operand is Instruction[] many)
            all.AddRange(many);
        else
            all.Add((Instruction)code[k].Operand);

        return all.ToArray();
    }

    // A switch with few cases or far ones is a row of comparisons of the same variable with constants.
    static bool IsSwitch(SequencePoint at, List<int> group, Instruction[] code)
    {
        // The value may have a line of its own before, and then only that one is in the .pdb.
        return Text(at).StartsWith("switch", StringComparison.Ordinal)
            || group.Count > 1
                && Sources[at.Document.Url][at.EndLine].Trim().StartsWith("switch", StringComparison.Ordinal);
    }

    // The line of the source from where a statement begins.
    static string Text(SequencePoint at)
    {
        if (!Sources.TryGetValue(at.Document.Url, out string[] lines))
            Sources.Add(at.Document.Url, lines = File.ReadAllLines(at.Document.Url));

        return lines[at.StartLine - 1].Substring(at.StartColumn - 1);
    }

    static readonly Dictionary<string, string[]> Sources = new Dictionary<string, string[]>();

    static bool IsBool(Instruction[] code, int k)
    {
        switch (code[k].OpCode.Code)
        {
            case Code.Ceq:
            case Code.Cgt:
            case Code.Cgt_Un:
            case Code.Clt:
            case Code.Clt_Un:
                return true;
            case Code.Call:
            case Code.Callvirt:
                return ((MethodReference)code[k].Operand).ReturnType.MetadataType == MetadataType.Boolean;
            default:
                return false;
        }
    }

    static string Short(Instruction x)
    {
        string operand =
            x.Operand is MemberReference m ? m.Name
            : x.Operand is VariableDefinition v ? "V" + v.Index
            : x.Operand is ParameterDefinition p ? p.Name
            : x.Operand is Instruction || x.Operand is Instruction[] ? ""
            : x.Operand is string s ? "\"" + s.Replace("\n", " ").Replace("\t", " ") + "\""
            : x.Operand?.ToString() ?? "";
        return (x.OpCode.Name + " " + operand).Trim() + ";";
    }

    static bool IsOfCompiler(MethodBody body, Instruction[] code, int k)
    {
        // _9__1 ?? (_9__1 = new ..)
        if (
            k > 1
            && code[k - 1].OpCode.Code == Code.Dup
            && code[k - 2].OpCode.Code == Code.Ldsfld
            && ((FieldReference)code[k - 2].Operand).Name.Contains("<>9")
        )
            return true;

        // catch (Exception e) when (..): is it an exception?
        if (
            k > 1
            && code[k - 1].OpCode.Code == Code.Dup
            && code[k - 2].OpCode.Code == Code.Isinst
            && ((TypeReference)code[k - 2].Operand).FullName == "System.Exception"
        )
            return true;

        // if (x != null) x.Dispose(); and if (taken) Monitor.Exit(x);, in a finally that nobody wrote
        if (body.ExceptionHandlers.Any(h => h.HandlerType == ExceptionHandlerType.Finally && Within(body, h, code[k])))
            for (int j = k + 1; j < Math.Min(code.Length, k + 5); j++)
                if (
                    code[j].Operand is MethodReference m
                    && (
                        m.Name == "Dispose" && m.Parameters.Count == 0
                        || m.Name == "Exit" && m.DeclaringType.Name == "Monitor"
                    )
                )
                    return true;

        return false;
    }

    static bool Within(MethodBody body, ExceptionHandler h, Instruction x)
    {
        for (Instruction one = h.HandlerStart; one != null && one != h.HandlerEnd; one = one.Next)
            if (one == x)
                return true;

        return false;
    }
}
