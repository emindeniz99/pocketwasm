using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using PocketWasm.Guests.Generator;

/// <summary>
/// Who looks at a script: ScriptLook always, and beside it the programs that know types, when they are there.
/// Each program sees the scripts twice for each app: with the types of this app, and with types in which nothing is missing. What it says only the first time is what the app lacks.
/// It gets settings of ours and never those of the project, which can switch off what matters here. And it gets a file with mistakes: a program that does not find them has looked at nothing, and then its scripts fit no app.
/// </summary>
sealed class Checkers
{
    readonly string tsc,
        luals,
        pyright;
    readonly List<string> who = new List<string>();

    public Checkers(string folder, string tsc, string luals, string pyright)
    {
        this.tsc = One(folder, tsc, "tsc");
        this.luals = One(folder, luals, "lua-language-server");
        this.pyright = One(folder, pyright, "pyright");
    }

    static string One(string folder, string given, string name)
    {
        return given == "none" ? null : given ?? Find(folder, name);
    }

    static string Find(string folder, string name)
    {
        var places = new List<string>();
        for (string at = Path.GetFullPath(folder); at != null; at = Path.GetDirectoryName(at))
            places.Add(Path.Combine(at, "node_modules/.bin"));
        places.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator));
        string[] ends = Path.DirectorySeparatorChar == '\\' ? new[] { ".cmd", ".exe" } : new[] { "" };
        return places.SelectMany(p => ends.Select(e => Path.Combine(p, name + e))).FirstOrDefault(File.Exists);
    }

    public string Who()
    {
        return string.Join("\n", who.Select(w => "looked at " + w));
    }

    public Dictionary<string, List<(string App, Problem Problem)>> Look(
        Apps apps,
        Dictionary<string, string> files,
        string version,
        List<string> versions,
        List<string> scripts,
        Dictionary<string, string> texts
    )
    {
        var r = scripts.ToDictionary(s => s, s => new List<(string App, Problem Problem)>());
        foreach (
            (
                string program,
                string name,
                string[] languages,
                Func<string, string, List<string>, List<Said>> run
            ) in new (string, string, string[], Func<string, string, List<string>, List<Said>>)[]
            {
                (tsc, "tsc", new[] { "ts", "js" }, TypeScript),
                (luals, "lua-language-server", new[] { "lua" }, Lua),
                (pyright, "pyright", new[] { "py" }, Python),
            }
        )
        {
            List<string> mine = scripts.Where(s => languages.Contains(ScriptLook.LanguageOf(s))).ToList();
            if (mine.Count == 0)
                continue;
            string by = program == null ? "" : name + " and ";
            if (program != null)
                try
                {
                    Known(
                        apps,
                        files,
                        version,
                        versions,
                        mine,
                        texts,
                        name != "tsc",
                        (folder, all) => run(program, folder, all),
                        r
                    );
                }
                catch (Exception e) when (e is InvalidOperationException || e is JsonException)
                {
                    by = "";
                    foreach (string script in mine)
                        r[script]
                            .AddRange(
                                versions.Select(v =>
                                    (v, new Problem { Text = "could not be checked: " + name + ": " + e.Message })
                                )
                            );
                }
            foreach (string script in mine)
            foreach (string app in versions)
            {
                var known = new HashSet<(int, string)>(
                    r[script].Where(x => x.App == app).Select(x => (x.Problem.Line, x.Problem.Name))
                );
                r[script]
                    .AddRange(
                        apps.Look(script, texts[script], app, files, version)
                            // Both found it, and the program says more.
                            .Where(p => p.Name == null || !known.Contains((p.Line, p.Name)))
                            .Select(p => (app, p))
                    );
            }
            who.Add(
                string.Join(", ", mine)
                    + ": "
                    + by
                    + "a simple search that knows no types"
                    + (
                        program == null ? ", for " + name + " is not there"
                        : by == "" ? ", for " + name + " did not end well"
                        : ""
                    )
            );
        }
        return r;
    }

    sealed class Said
    {
        public string File,
            Code,
            Text;
        public int Line,
            Column;

        // The script is none of its language, so the program did not see all of it.
        public bool IsBroken;
    }

    // isAlone: this program cannot say that something may be missing, so it gets only what the app has, and a question in the script takes its word back.
    static void Known(
        Apps apps,
        Dictionary<string, string> files,
        string version,
        List<string> versions,
        List<string> scripts,
        Dictionary<string, string> texts,
        bool isAlone,
        Func<string, List<string>, List<Said>> run,
        Dictionary<string, List<(string, Problem)>> to
    )
    {
        string work = Path.Combine(Path.GetTempPath(), "apps-" + Path.GetRandomFileName());
        try
        {
            Func<string, List<Said>> look = app =>
            {
                string folder = Path.Combine(work, app == null ? "all" : "app-" + app);
                SortedDictionary<string, string> types = apps.TypesFor(app, files, version, isAlone);
                Fill(apps.Folder, folder, scripts, texts, types);
                string mistakes = Mistakes(folder, scripts[0], types);
                List<Said> said = run(folder, scripts.Select(Plain).Append(mistakes).ToList());
                int lines = File.ReadAllLines(Path.Combine(folder, mistakes)).Length,
                    found = said.Where(x => x.File == mistakes).Select(x => x.Line).Distinct().Count();
                if (found < lines && !said.Any(x => x.IsBroken && Script(scripts, x.File) != null))
                    throw new InvalidOperationException(
                        said.FirstOrDefault(x => x.File != mistakes && Script(scripts, x.File) == null) is Said other
                            ? other.File + "(" + other.Line + "," + other.Column + "): " + other.Text
                            : "it did not find the mistakes that this tool put there, so it does not look at the types of the game"
                    );
                return said;
            };
            List<Said> always = look(null);
            // The others get a look without those that are broken: for tsc one of them ends all.
            while (always.Where(x => x.IsBroken && Script(scripts, x.File) != null).ToList() is { Count: > 0 } broken)
            {
                foreach (Said one in broken)
                    to[Script(scripts, one.File)]
                        .AddRange(versions.Select(v => (v, Problem(one, "could not be checked: " + one.Text, null))));
                scripts = scripts.Where(s => broken.All(x => Script(scripts, x.File) != s)).ToList();
                if (scripts.Count == 0)
                    return;
                Directory.Delete(work, true);
                always = look(null);
            }
            foreach (Said one in always)
                // What is wrong in each app. JavaScript has no types, so what a program thinks of them there says little.
                if (
                    Script(scripts, one.File) is string script
                    && ScriptLook.LanguageOf(script) == "ts"
                    && !IsQuiet(texts[script], one.Line)
                )
                    to[script].AddRange(versions.Select(v => (v, Problem(one, one.Text, null))));
            var before = new HashSet<string>(always.Select(Key));
            foreach (string app in versions)
            {
                HashSet<string> lacks = apps.Lacks(app, files, version),
                    words = apps.LacksWords(app, files, version);
                foreach (Said one in look(app).Where(x => !before.Contains(Key(x))))
                {
                    if (!(Script(scripts, one.File) is string script))
                        continue;
                    string line = texts[script].Split('\n').ElementAtOrDefault(one.Line - 1)?.TrimEnd('\r') ?? "",
                        missing = Missing(one, line, lacks);
                    // A word that this app does not know is said below.
                    if (
                        missing == null
                        && words.Any(w => line.Contains("\"" + w + "\"") || line.Contains("'" + w + "'"))
                    )
                        continue;
                    // This program does not see that the script asks.
                    if (missing != null && isAlone)
                    {
                        if (
                            new ScriptLook(ScriptLook.LanguageOf(script), texts[script]).IsFine(
                                missing,
                                one.Line,
                                apps.Roots(files)
                            )
                        )
                            continue;
                    }
                    to[script].Add((app, Problem(one, Text(one, script, missing), missing?.Split('.').Last())));
                }
            }
        }
        finally
        {
            if (Directory.Exists(work))
                Directory.Delete(work, true);
        }
    }

    static Problem Problem(Said at, string text, string name)
    {
        return new Problem
        {
            Line = at.Line,
            Column = at.Column,
            Text = text,
            Name = name,
        };
    }

    static string Key(Said s)
    {
        return s.File + ":" + s.Line + ":" + s.Column + ":" + s.Code + s.Text;
    }

    // A script with a name that nobody has, and with one on each class. Gives the name of its file.
    static string Mistakes(string folder, string beside, SortedDictionary<string, string> types)
    {
        string language = ScriptLook.LanguageOf(beside),
            file = "pocketwasm_mistakes." + (language == "js" ? "ts" : language);
        IEnumerable<string> roots = types
            .Keys.Where(n => n.EndsWith(".d.ts", StringComparison.Ordinal))
            .Select(n => n.Substring(0, n.Length - 5));
        File.WriteAllLines(
            Path.Combine(folder, file),
            roots
                .Select(r =>
                    language == "lua" ? "print(" + r + ".pocketwasm_mistake)"
                    : language == "py" ? ScriptTypes.PythonName(r) + ".pocketwasm_mistake"
                    : r + "!.pocketwasm_mistake"
                )
                .Append(language == "lua" ? "print(pocketwasm_mistake)" : "pocketwasm_mistake")
        );
        return file;
    }

    // The scripts and all other types that somebody put there, at their places, with these types in place of those of all apps.
    static void Fill(
        string from,
        string to,
        List<string> scripts,
        Dictionary<string, string> texts,
        SortedDictionary<string, string> types
    )
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from).Where(f => Regex.IsMatch(f, @"\.d\.(ts|lua)$|\.pyi$")))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (string script in scripts)
        {
            string at = Path.Combine(to, Plain(script));
            Directory.CreateDirectory(Path.GetDirectoryName(at));
            File.WriteAllText(at, Loud(script, texts[script]));
        }
        foreach (string gone in Directory.GetFiles(to).Where(f => !types.ContainsKey(Path.GetFileName(f)) && IsMade(f)))
            File.Delete(gone);
        foreach (KeyValuePair<string, string> one in types)
            File.WriteAllText(Path.Combine(to, one.Key), one.Value);
    }

    // A script without the comments that switch a program off, each letter at its place: none of them may hide a name that an app lacks.
    static string Loud(string script, string text)
    {
        switch (ScriptLook.LanguageOf(script))
        {
            case "lua":
                return Regex.Replace(text, "(---[ \t]*)@(?=diagnostic|meta)", "$1 ");
            case "py":
                return Regex.Replace(text, @"(#[ \t]*(?:type|pyright)[ \t]*):", "$1 ");
            default:
                return Regex.Replace(text, "@(?=ts-(?:nocheck|ignore|expect-error))", " ");
        }
    }

    // Whether somebody does not want to hear what is wrong in a line in each app.
    static bool IsQuiet(string text, int line)
    {
        string[] lines = text.Split('\n');
        for (int i = Math.Min(line - 2, lines.Length - 1); i >= 0; i--)
            if (Regex.IsMatch(lines[i], "@ts-(ignore|expect-error)"))
                return true;
            else if (!Regex.IsMatch(lines[i], @"^\s*(//.*|/?\*.*)?$"))
                break;
        return Regex.IsMatch(text, @"(?m)^\s*(//|/\*)\s*@ts-nocheck");
    }

    static bool IsMade(string file)
    {
        return Regex.IsMatch(file, @"\.d\.(ts|lua)$|\.pyi$")
            && File.ReadLines(file)
                .Take(4)
                .Any(l => l.Contains("Made from ") && l.Contains(" in C#. Change it there."));
    }

    static string Plain(string script)
    {
        return script.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
            ? script.Substring(0, script.Length - 4)
            : script;
    }

    static string Script(List<string> scripts, string file)
    {
        return scripts.FirstOrDefault(s => Plain(s) == file);
    }

    static string Text(Said one, string script, string missing)
    {
        if (missing == null)
            return "@: " + one.Text;
        int dot = missing.LastIndexOf('.');
        string language = ScriptLook.LanguageOf(script);
        return "@ does not have "
            + missing.TrimStart('.')
            + ". Ask first"
            // What stands before the dot is on another line, or too much for a simple look.
            + (
                dot == 0
                    ? ""
                    : ": "
                        + ScriptLook.Question(
                            language,
                            dot < 0 ? null : missing.Substring(0, dot),
                            missing.Substring(dot + 1)
                        )
            );
    }

    // game.offers()[0].left.trim(): names, and what stands in brackets behind them.
    const string Part =
        @"(?:\s*!)?(?:\s*\??(?:\.|:(?=\w))\s*(?<name>[\w$]+)|\s*\((?:[^()]|\([^()]*\))*\)|\s*\[[^\[\]]*\])";

    // The name that is not there, as the script writes it, when the program says that something is not there.
    static string Missing(Said one, string line, HashSet<string> lacks)
    {
        string rest = one.Column - 1 < line.Length ? line.Substring(one.Column - 1) : "";
        switch (one.Code)
        {
            // Possibly undefined: a call, a value, an object. The program shows where all of it begins.
            case "TS2722":
            case "TS18048":
            case "TS2532":
                Match all = Regex.Match(rest, @"^(?<name>[\w$]+)" + Part + "*");
                foreach (Capture name in all.Groups["name"].Captures)
                    if (lacks.Contains(name.Value))
                        return Regex.Replace(rest.Substring(0, name.Index + name.Length), @"\s+|\?(?=\.)", "");
                return null;
            case "undefined-field":
            case "undefined-global":
            case "reportAttributeAccessIssue":
            case "reportUndefinedVariable":
                string missing = Regex.Match(rest, @"^\w+").Value;
                if (!lacks.Contains(missing))
                    return null;
                string before = line.Substring(0, one.Column - 1);
                Match of = Regex.Match(before, @"[A-Za-z_]\w*" + Part + @"*\s*[.:]\s*$");
                return of.Success ? Regex.Replace(of.Value, @"\s+$", "").Replace(':', '.') + missing
                    : Regex.IsMatch(before, @"[.:]\s*$") ? "." + missing
                    : missing;
            default:
                return null;
        }
    }

    // ---- the programs

    // Each of them ends with 0 when it found nothing and with 1 or 2 when it did. All else is no answer.
    static string Run(string program, string folder, int most, params string[] arguments)
    {
        var start = new ProcessStartInfo(program)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = folder,
            UseShellExecute = false,
        };
        // pyright speaks the language of the computer.
        start.Environment["LC_ALL"] = "en";
        // A file of JavaScript, as the packages of npm have it.
        if (program.EndsWith(".js", StringComparison.Ordinal))
        {
            start.FileName = "node";
            start.ArgumentList.Add(program);
        }
        foreach (string one in arguments)
            start.ArgumentList.Add(one);
        try
        {
            using Process p = Process.Start(start);
            System.Threading.Tasks.Task<string> wrong = p.StandardError.ReadToEndAsync();
            string said = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            said += wrong.Result;
            if (p.ExitCode > most || p.ExitCode < 0)
                throw NoAnswer("it ended with " + p.ExitCode, said);
            return said;
        }
        catch (Win32Exception e)
        {
            throw new InvalidOperationException(e.Message);
        }
    }

    static InvalidOperationException NoAnswer(string what, string said)
    {
        string[] lines = said.Split('\n').Select(l => l.Trim()).Where(l => l != "").ToArray();
        string why = lines.FirstOrDefault(l => Regex.IsMatch(l, "error", RegexOptions.IgnoreCase))
            ?? lines.LastOrDefault();
        return new InvalidOperationException(what + (why == null ? "" : ": " + why));
    }

    static List<Said> TypeScript(string program, string folder, List<string> scripts)
    {
        File.WriteAllText(
            Path.Combine(folder, "tsconfig.json"),
            JsonSerializer.Serialize(
                new
                {
                    compilerOptions = new
                    {
                        // An older app may lack something: that is what matters here, and not how strict a team is with itself.
                        strict = false,
                        strictNullChecks = true,
                        // Without it an empty list takes nothing. What it says itself is left out below.
                        noImplicitAny = true,
                        allowJs = true,
                        checkJs = true,
                        noEmit = true,
                        target = "es2022",
                        module = "es2022",
                        lib = new[] { "es2022" },
                        types = new string[0],
                        moduleDetection = "force",
                    },
                    files = scripts,
                    include = new[] { "*.d.ts" },
                }
            )
        );
        // The engine has it, and es2022 does not.
        File.WriteAllText(Path.Combine(folder, "pocketwasm_console.d.ts"), "declare var console: any;\n");
        string said = Run(program, folder, 2, "-p", folder, "--pretty", "false");
        var r = new List<Said>();
        foreach (string line in said.Split('\n'))
        {
            Match m = Regex.Match(line.TrimEnd('\r'), @"^(.+?)\((\d+),(\d+)\): error (TS\d+): (.*)$");
            // It says that a question is not needed. In an older app it is.
            if (m.Success && m.Groups[4].Value == "TS2774")
                continue;
            // A script need not write types.
            if (m.Success && Regex.IsMatch(m.Groups[4].Value, @"^TS7\d\d\d$"))
                continue;
            if (m.Success)
                r.Add(
                    new Said
                    {
                        File = m.Groups[1].Value.Replace('\\', '/'),
                        Line = int.Parse(m.Groups[2].Value),
                        Column = int.Parse(m.Groups[3].Value),
                        Code = m.Groups[4].Value,
                        Text = m.Groups[5].Value,
                    }
                );
            else if (line.StartsWith("error TS", StringComparison.Ordinal))
                throw new InvalidOperationException(line.Trim());
        }
        if (r.Count == 0)
            throw NoAnswer("it found none of the mistakes that this tool put there", said);
        // After a mistake in the text of one file it says nothing of types in all others.
        if (r.All(x => x.File != scripts[scripts.Count - 1]))
            foreach (Said one in r)
                one.IsBroken = true;
        return r;
    }

    static List<Said> Lua(string program, string folder, List<string> scripts)
    {
        // It leaves out large files, and says so nowhere.
        File.WriteAllText(
            Path.Combine(folder, ".luarc.json"),
            "{\"runtime\":{\"version\":\"Lua 5.5\"},\"workspace\":{\"maxPreload\":1000000,\"preloadFileSize\":1000000,\"ignoreDir\":[],\"useGitIgnore\":false}}"
        );
        string log = folder + ".log",
            said = Run(
                program,
                folder,
                1,
                "--check=" + folder,
                "--checklevel=Warning",
                "--check_format=json",
                "--logpath=" + log
            );
        // Without the end of its work, nothing is known.
        string at = Path.Combine(log, "check.json");
        if (!said.Contains("Diagnosis complete") || !File.Exists(at))
            throw NoAnswer("it did not come to its end", said);
        var r = new List<Said>();
        using JsonDocument all = JsonDocument.Parse(File.ReadAllText(at));
        if (all.RootElement.ValueKind == JsonValueKind.Object)
            foreach (JsonProperty file in all.RootElement.EnumerateObject())
            foreach (JsonElement one in file.Value.EnumerateArray())
            {
                Said of = Of(
                    Relative(folder, new Uri(file.Name).LocalPath),
                    one.GetProperty("range").GetProperty("start"),
                    one.GetProperty("code").GetString(),
                    one.GetProperty("message").GetString()
                );
                // Only what is no Lua is an error for it, and all else a warning.
                of.IsBroken = one.GetProperty("severity").GetInt32() == 1;
                r.Add(of);
            }
        return r;
    }

    static List<Said> Python(string program, string folder, List<string> scripts)
    {
        File.WriteAllText(
            Path.Combine(folder, "pyrightconfig.json"),
            JsonSerializer.Serialize(
                new
                {
                    include = scripts,
                    exclude = new string[0],
                    typeCheckingMode = "standard",
                }
            )
        );
        string said = Run(program, folder, 1, "-p", folder, "--outputjson");
        int begin = said.IndexOf('{');
        if (begin < 0)
            throw NoAnswer("it gave no answer", said);
        using JsonDocument all = JsonDocument.Parse(said.Substring(begin, said.LastIndexOf('}') + 1 - begin));
        int looked = all.RootElement.GetProperty("summary").GetProperty("filesAnalyzed").GetInt32();
        if (looked < scripts.Count)
            throw new InvalidOperationException("it looked at " + looked + " of " + scripts.Count + " scripts");
        var r = new List<Said>();
        foreach (JsonElement one in all.RootElement.GetProperty("generalDiagnostics").EnumerateArray())
        {
            if (one.GetProperty("severity").GetString() != "error")
                continue;
            Said of = Of(
                Relative(folder, one.GetProperty("file").GetString()),
                one.GetProperty("range").GetProperty("start"),
                one.TryGetProperty("rule", out JsonElement rule) ? rule.GetString() : "",
                one.GetProperty("message").GetString()
            );
            // An engine runs a script as if it stood in such a function.
            if (Regex.IsMatch(of.Text, "^(\"await\"|Use of \"async\") .*allowed"))
                continue;
            // What is no Python breaks no rule of its own.
            of.IsBroken = of.Code == "" || of.Text.StartsWith("Code is too complex", StringComparison.Ordinal);
            r.Add(of);
        }
        return r;
    }

    static string Relative(string folder, string file)
    {
        return Path.GetRelativePath(folder, file).Replace('\\', '/');
    }

    static Said Of(string file, JsonElement start, string code, string text)
    {
        return new Said
        {
            File = file,
            Line = start.GetProperty("line").GetInt32() + 1,
            Column = start.GetProperty("character").GetInt32() + 1,
            Code = code,
            Text = text.Split('\n')[0],
        };
    }
}
