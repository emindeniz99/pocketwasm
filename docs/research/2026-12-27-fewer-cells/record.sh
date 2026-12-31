#!/usr/bin/env bash
# record.sh OUT [FOLDER]: how often each cell of the register code runs, for the 8 programs in C, the 11 scripts and the 5 events of bench/programs/Work.cs. Counts on .NET in a copy of the core, so it needs no quiet machine and says nothing about time. FOLDER: another checkout of this project.
# OUT/GROUP.NAME.txt has for each function that ran a line for each global variable of its module that was not named before (GLOBAL, its number in the cells, whether it can change, type, value now), a line FUNCTION, address, registers before the operands, arguments, constants in registers, and then a line for each cell: how often it ran, and the cell. What the engine does before the program is not counted, but for events, which are one run from the file on.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; modules="$("$here/../2026-12-26-is-our-fast-form-right/modules.sh")"
mkdir -p "$1"; out="$(cd "$1" && pwd)"; from="$(cd "${2:-$project}" && pwd)"; mkdir -p "$BENCH/build"; copy="$(mktemp -d "$BENCH/build/record.XXXX")"; mkdir "$copy/app"
cp "$from"/src/PocketWasm/*.cs "$copy/app/"; cp "$bench/programs/Work.cs" "$project"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs "$copy/app/"
put() { python3 "$project/tools/find_code.py" "$copy/app/$1" "$2" "$3"; }
put Interpreter.cs "long i = Cell.At(c, pc++);" "f.Hits[pc]++; long i = Cell.At(c, pc++);"
put Compiler.cs "f.Take(made);" "f.Take(made); Record.Made(f, made.Code);"
put Externs.cs "Code = new long[] { Op.GoOn };" "Code = new long[] { Op.GoOn }; Hits = new long[1];"
put Stacks.cs "Code = code;" "Code = code; Hits = new long[code.Length];"
cat > "$copy/app/Record.cs" <<'C'
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PocketWasm;

namespace PocketWasm
{
    partial class Function
    {
        internal long[] Hits;
    }

    static class Record
    {
        static readonly List<(Function, long[], long[], int, int, int)> all = new List<(Function, long[], long[], int, int, int)>();

        internal static void Made(Function f, long[] code)
        {
            f.Hits = new long[code.Length];
            all.Add((f, code, f.Hits, f.Locals, f.Given, f.Constants == null ? 0 : f.Constants.Length));
        }

        internal static void Zero()
        {
            foreach (var one in all)
                Array.Clear(one.Item3, 0, one.Item3.Length);
        }

        internal static void Write(string file)
        {
            var known = new HashSet<int>();
            using (var w = new StreamWriter(file, false, new UTF8Encoding(false)))
                foreach (var (f, code, hits, locals, given, constants) in all)
                    if (Array.Exists(hits, x => x > 0))
                    {
                        foreach (Extern one in f.Home.Items[3])
                            if (one is Global g && known.Add(g.Address))
                                w.Write("GLOBAL " + g.Address + " " + (g.Mutable ? 1 : 0) + " " + g.Type + " " + f.Home.Store.Globals[g.Address].ToString("x16") + "\n");
                        w.Write("FUNCTION " + f.Address + " " + locals + " " + given + " " + constants + "\n");
                        for (int i = 0; i < code.Length; i++)
                            w.Write(hits[i] + " " + code[i].ToString("x16") + "\n");
                    }
            all.Clear();
        }
    }
}

static class Program
{
    static void Main(string[] a)
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        Work.File_ = name => File.ReadAllBytes(Path.Combine(a[0], name));
        foreach (Step s in Work.All())
        {
            string group = s.Group == "C" ? "c" : s.Group == "Event" ? "event" : s.Group == "QuickJS" && s.Name != "start" && s.Name != "small script" ? "script" : null;
            if (group == null)
                continue;
            Func<string> run = s.Ready();
            if (group != "event")
                Record.Zero();
            string got = run();
            Record.Write(Path.Combine(a[1], group + "." + s.Name + ".txt"));
            Console.WriteLine(group + " " + s.Name + ": " + (got.Length > 60 ? got.Substring(0, 60) : got));
        }
    }
}
C
echo '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization><Nullable>disable</Nullable></PropertyGroup></Project>' > "$copy/app/app.csproj"
dotnet build "$copy/app" -c Release -v q -nologo -clp:NoSummary -o "$copy/out" > "$copy/log" || { grep -m 8 error "$copy/log" >&2; exit 1; }
dotnet "$copy/out/app.dll" "$modules" "$out"
