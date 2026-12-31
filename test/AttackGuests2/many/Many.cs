// KNOWN: how long the generator takes for a game with many classes. It runs at each compilation, and in an editor at each pause while one types.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using PocketWasm.Guests.Generator;

static class Many
{
    // So many classes, structs and, with enums, enums, that use each other.
    static string Code(int count, bool enums)
    {
        var r = new StringBuilder(
            "using System.Collections.Generic; using PocketWasm; [Guest(\"game\")] public partial class Game { "
        );
        for (int i = 0; i < count; i++)
            r.Append($"public C{i} G{i}() => null; ");
        r.Append("}\n");
        for (int i = 0; i < count; i++)
        {
            string of = enums ? "E" + i : "int";
            r.Append(
                $"[Guest] public partial struct S{i} {{ public int A; public string B; public {of} C; }} public enum E{i} {{ A, B }}\n"
            );
            r.Append(
                $"[Guest] public partial class C{i} {{ public int A; public string B {{ get; set; }} public S{i} S(S{i} x, List<S{i}> y) => x; public C{(i * 7 + 1) % count} N(int a, int b = 3) => null; public {of} E; }}\n"
            );
        }
        return r.ToString();
    }

    static double Seconds(int count, bool enums)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))
            .Split(Path.PathSeparator)
            .Where(f =>
                Path.GetFileName(f).StartsWith("System.")
                || Path.GetFileName(f) is "netstandard.dll" or "PocketWasm.dll"
            )
            .Select(f => (MetadataReference)MetadataReference.CreateFromFile(f))
            .ToList();
        var options = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: new[] { "WASM_GUESTS" });
        double best = double.MaxValue;
        for (int i = 0; i < 2; i++)
        {
            var c = CSharpCompilation.Create(
                "game",
                new[] { CSharpSyntaxTree.ParseText(Code(count, enums), options) },
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            );
            c.GetDiagnostics();
            best = Math.Min(
                best,
                Cost.Milliseconds(() =>
                    CSharpGeneratorDriver
                        .Create(new ISourceGenerator[] { new GuestGenerator() }, null, options)
                        .RunGenerators(c)
                ) / 1000
            );
        }
        return best;
    }

    static int Main(string[] a)
    {
        var tests = new Tests(a[0], "many");
        Seconds(20, true);
        foreach (bool enums in new[] { false, true })
        {
            double few = Seconds(75, enums),
                many = Seconds(300, enums);
            string how = enums ? "with an enum each" : "without enums";
            // With the third power of the number, the second one is 64 times the first.
            tests.Check("300 classes " + how, many < 2, $"{many:0.0} s, and {few:0.00} s for 75");
            tests.Note($"300 classes {how}: {many:0.0} s, 75: {few:0.00} s");
        }
        // A search through all types for each enum shows only when there are many. The same machine measures both.
        double plain = Seconds(1200, false),
            mixed = Seconds(1200, true);
        tests.Check("an enum in each of 1,200 classes", mixed < plain * 3, $"{mixed:0.0} s, and {plain:0.0} s without");
        tests.Note($"1,200 classes without enums: {plain:0.0} s, with an enum each: {mixed:0.0} s");
        return tests.Done();
    }
}
