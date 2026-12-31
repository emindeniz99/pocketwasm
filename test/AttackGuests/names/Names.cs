// Names CASES OUT KNOWN: gives each class of cases.txt to the generator and compiles what it writes. A case is right when the generator says a clear line, or writes C# that compiles and files that their own tools take.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using PocketWasm.Guests.Generator;

static class Names
{
    const string Head =
        "using System; using System.Collections.Generic; using System.Linq; using System.Threading.Tasks; using PocketWasm;\n";

    static readonly List<MetadataReference> References = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))
        .Split(Path.PathSeparator)
        .Where(f =>
            Path.GetFileName(f).StartsWith("System.") || Path.GetFileName(f) is "netstandard.dll" or "PocketWasm.dll"
        )
        .Select(f => (MetadataReference)MetadataReference.CreateFromFile(f))
        .ToList();

    static string Errors(IEnumerable<Diagnostic> all)
    {
        return string.Join(
            "; ",
            all.Where(d => d.Severity == DiagnosticSeverity.Error)
                .Select(d =>
                    d.Id
                    + " "
                    + d.GetMessage()
                    + (d.Location.IsInSource ? " in " + Path.GetFileName(d.Location.SourceTree.FilePath) : "")
                )
                .Distinct()
                .Take(3)
        );
    }

    static string Run(string program, params string[] arguments)
    {
        var info = new ProcessStartInfo(program) { RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (string one in arguments)
            info.ArgumentList.Add(one);
        using Process p = Process.Start(info);
        var error = p.StandardError.ReadToEndAsync();
        string said = p.StandardOutput.ReadToEnd() + error.Result;
        p.WaitForExit();
        return p.ExitCode == 0 ? "" : said.Trim();
    }

    static int Main(string[] a)
    {
        var tests = new Tests(a[2], "names");
        string bindgen = Environment.GetEnvironmentVariable("WIT_BINDGEN") ?? "wit-bindgen",
            tools = Environment.GetEnvironmentVariable("WASM_TOOLS") ?? "wasm-tools";
        foreach (string part in File.ReadAllText(a[0]).Split("\n==== ").Skip(1))
        {
            string name = part.Substring(0, part.IndexOf('\n')),
                code = Head + part.Substring(name.Length + 1),
                first = code.Split('\n')[1];
            // What the first line of a case says of it.
            bool says(string what) => first.StartsWith("//") && first.Contains(what);
            var options = new CSharpParseOptions(
                says("latest") ? LanguageVersion.Latest : LanguageVersion.CSharp9,
                preprocessorSymbols: ("GUEST_FILES WASM_GUESTS " + Environment.GetEnvironmentVariable("MORE")).Split(
                    ' ',
                    StringSplitOptions.RemoveEmptyEntries
                )
            );
            var compilation = CSharpCompilation.Create(
                "game",
                new[] { CSharpSyntaxTree.ParseText(code, options, name + ".cs", System.Text.Encoding.UTF8) },
                References,
                new CSharpCompilationOptions(
                    OutputKind.DynamicallyLinkedLibrary,
                    checkOverflow: says("checked"),
                    nullableContextOptions: says("nullable")
                        ? NullableContextOptions.Enable
                        : NullableContextOptions.Disable
                )
            );
            string own = Errors(compilation.GetDiagnostics());
            if (own != "")
            {
                tests.Check(name + ": the case itself", false, own);
                continue;
            }
            string error = "";
            var said = new List<string>();
            string text = "";
            try
            {
                GeneratorDriver driver = CSharpGeneratorDriver
                    .Create(new ISourceGenerator[] { new GuestGenerator() }, null, options)
                    .RunGeneratorsAndUpdateCompilation(
                        compilation,
                        out Compilation made,
                        out ImmutableArray<Diagnostic> found
                    );
                foreach (GeneratorRunResult one in driver.GetRunResult().Results)
                    if (one.Exception != null)
                        error = "the generator ends in " + one.Exception.GetType().Name + ": " + one.Exception.Message;
                said.AddRange(found.Where(d => d.Id.StartsWith("GUEST")).Select(d => d.Id + " " + d.GetMessage()));
                bool isRefused = found.Any(d => d.Id == "GUEST001");
                string folder = Path.Combine(a[1], name);
                Directory.CreateDirectory(folder);
                foreach (SyntaxTree tree in made.SyntaxTrees.Skip(1))
                    File.WriteAllText(Path.Combine(folder, Path.GetFileName(tree.FilePath)), tree.ToString());
                var bytes = new MemoryStream();
                if (error == "")
                {
                    var result = made.Emit(bytes);
                    error = isRefused ? "" : Errors(result.Diagnostics);
                    if (error != "")
                        error = "does not compile: " + error;
                    else if (!isRefused)
                    {
                        Type files = Assembly.Load(bytes.ToArray()).GetType("PocketWasm.Generated.GuestFiles");
                        var all = (string[])files.GetField("All").GetValue(null);
                        for (int i = 0; i < all.Length; i += 2)
                        {
                            File.WriteAllText(Path.Combine(folder, all[i]), all[i + 1]);
                            // What the files for Kotlin use themselves, which no name of a game can be.
                            if (all[i] != "guest.kt")
                                text += System.Text.RegularExpressions.Regex.Replace(all[i + 1], @"\w+_\d+\b", "");
                            if (!all[i].EndsWith(".wit"))
                                continue;
                            string wit = Path.Combine(folder, all[i]),
                                bad = Run(tools, "component", "wit", wit);
                            if (bad != "")
                                error = "wasm-tools: " + bad;
                            foreach (string language in new[] { "rust", "c" })
                                if (
                                    error == ""
                                    && (
                                        bad = Run(
                                            bindgen,
                                            language,
                                            wit,
                                            "-w",
                                            "guest",
                                            "--out-dir",
                                            Path.Combine(folder, language)
                                        )
                                    ) != ""
                                )
                                    error = "wit-bindgen " + language + ": " + bad;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
            }
            tests.Check(
                name,
                error == "",
                error.Replace('\n', ' ') + (said.Count > 0 ? " | " + string.Join(" | ", said) : "")
            );
            // What has to stand in a file or in a warning, and what must not.
            foreach (string line in code.Split('\n'))
            foreach (
                (string sign, bool should) in new[] { ("// has: ", true), ("// says: ", true), ("// has not: ", false) }
            )
                if (line.StartsWith(sign) && error == "")
                {
                    string want = line.Substring(sign.Length).Trim();
                    bool is_ = sign.Contains("says") ? said.Any(s => s.Contains(want)) : text.Contains(want);
                    tests.Check(
                        name + ", " + line.Substring(3).Trim(),
                        is_ == should,
                        said.Count > 0 ? string.Join(" | ", said) : "nothing is said"
                    );
                }
            if (Environment.GetEnvironmentVariable("TALK") != null)
                Console.WriteLine(
                    "    "
                        + name
                        + ": "
                        + (error == "" ? "compiles" : "BAD")
                        + (said.Count > 0 ? "; " + string.Join(" | ", said) : "")
                );
        }
        return tests.Done();
    }
}
