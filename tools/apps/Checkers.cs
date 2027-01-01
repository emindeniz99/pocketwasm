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
/// Who looks at a script: the programs that know types, when they are there, and else ScriptLook.
/// Each program sees the scripts twice for each app: with the types of this app, and with types in which nothing is missing. What it says only the first time is what the app lacks.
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
        var r = scripts.ToDictionary(s => s, s => new List<(string, Problem)>());
        foreach (
            (string program, string name, string[] languages, Func<string, string, List<Said>> run) in new (
                string,
                string,
                string[],
                Func<string, string, List<Said>>
            )[]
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
            string why = "for " + name + " is not there";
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
                        folder => run(program, folder),
                        r
                    );
                    // No program knows that a script asked before it says such a word, and that of Lua does not look at it.
                    foreach (string script in mine)
                    foreach (string app in versions)
                        r[script]
                            .AddRange(apps.Cases(script, texts[script], app, files, version).Select(p => (app, p)));
                    who.Add(string.Join(", ", mine) + ": " + name);
                    continue;
                }
                catch (InvalidOperationException e)
                {
                    why = "for " + name + " did not end well: " + e.Message;
                }
            foreach (string script in mine)
            foreach (string app in versions)
                r[script].AddRange(apps.Look(script, texts[script], app, files, version).Select(p => (app, p)));
            who.Add(string.Join(", ", mine) + ": a simple search that knows no types, " + why);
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
        Func<string, List<Said>> run,
        Dictionary<string, List<(string, Problem)>> to
    )
    {
        string work = Path.Combine(Path.GetTempPath(), "apps-" + Path.GetRandomFileName());
        try
        {
            Func<string, List<Said>> look = app =>
            {
                string folder = Path.Combine(work, app == null ? "all" : "app-" + app);
                Fill(apps.Folder, folder, scripts, texts, apps.TypesFor(app, files, version, isAlone));
                return run(folder);
            };
            List<Said> always = look(null);
            foreach (Said one in always)
                // What is wrong in each app. JavaScript has no types, so what a program thinks of them there says little.
                if (Script(scripts, one.File) is string script && ScriptLook.LanguageOf(script) == "ts")
                    to[script]
                        .AddRange(
                            versions.Select(v =>
                                (
                                    v,
                                    new Problem
                                    {
                                        Line = one.Line,
                                        Column = one.Column,
                                        Text = one.Text,
                                    }
                                )
                            )
                        );
            var before = new HashSet<string>(always.Select(Key));
            foreach (string app in versions)
            {
                HashSet<string> lacks = apps.Lacks(app, files, version),
                    words = apps.LacksWords(app, files, version);
                foreach (Said one in look(app).Where(x => !before.Contains(Key(x))))
                {
                    if (!(Script(scripts, one.File) is string script))
                        continue;
                    string line = texts[script].Split('\n')[one.Line - 1].TrimEnd('\r'),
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
                        var asked = new ScriptLook(ScriptLook.LanguageOf(script), texts[script]);
                        if (
                            missing.Contains('.')
                                ? asked.AsksForMember(missing.Split('.').Last())
                                : asked.AsksFor(missing)
                        )
                            continue;
                    }
                    to[script]
                        .Add(
                            (
                                app,
                                new Problem
                                {
                                    Line = one.Line,
                                    Column = one.Column,
                                    Text = Text(one, script, missing),
                                }
                            )
                        );
                }
            }
        }
        finally
        {
            if (Directory.Exists(work))
                Directory.Delete(work, true);
        }
    }

    static string Key(Said s)
    {
        return s.File + ":" + s.Line + ":" + s.Column + ":" + s.Code + s.Text;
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
        foreach (string file in Directory.GetFiles(from).Where(f => Regex.IsMatch(f, @"\.d\.(ts|lua)$|\.pyi$|\.json$")))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (string script in scripts)
        {
            string at = Path.Combine(to, Plain(script));
            Directory.CreateDirectory(Path.GetDirectoryName(at));
            File.WriteAllText(at, texts[script]);
        }
        foreach (string gone in Directory.GetFiles(to).Where(f => !types.ContainsKey(Path.GetFileName(f)) && IsMade(f)))
            File.Delete(gone);
        foreach (KeyValuePair<string, string> one in types)
            File.WriteAllText(Path.Combine(to, one.Key), one.Value);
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

    static string Run(string program, string folder, params string[] arguments)
    {
        var start = new ProcessStartInfo(program)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = folder,
            UseShellExecute = false,
        };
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
            return said + wrong.Result;
        }
        catch (Win32Exception e)
        {
            throw new InvalidOperationException(e.Message);
        }
    }

    static List<Said> TypeScript(string program, string folder)
    {
        if (!File.Exists(Path.Combine(folder, "tsconfig.json")))
            File.WriteAllText(
                Path.Combine(folder, "tsconfig.json"),
                "{\"compilerOptions\":{\"strict\":true,\"target\":\"es2022\",\"module\":\"es2022\",\"lib\":[\"es2022\"],\"types\":[],\"moduleDetection\":\"force\"}}"
            );
        string said = Run(
            program,
            folder,
            "-p",
            folder,
            "--noEmit",
            "--pretty",
            "false",
            "--strictNullChecks",
            "true",
            "--allowJs",
            "true",
            "--checkJs",
            "true"
        );
        var r = new List<Said>();
        foreach (string line in said.Split('\n'))
        {
            Match m = Regex.Match(line.TrimEnd('\r'), @"^(.+?)\((\d+),(\d+)\): error (TS\d+): (.*)$");
            // It says that a question is not needed. In an older app it is.
            if (m.Success && m.Groups[4].Value == "TS2774")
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
            // Its settings are wrong, so it looked at nothing.
            else if (Regex.IsMatch(line, @"^error TS|^node:|^Error"))
                throw new InvalidOperationException(line.Trim());
        }
        return r;
    }

    static List<Said> Lua(string program, string folder)
    {
        string log = folder + ".log",
            said = Run(
                program,
                folder,
                "--check=" + folder,
                "--checklevel=Warning",
                "--check_format=json",
                "--logpath=" + log
            );
        // Without the end of its work, nothing is known.
        if (!said.Contains("Diagnosis complete"))
            throw new InvalidOperationException(said.Split('\n').Last(l => l.Trim() != "" || l == said).Trim());
        string at = Path.Combine(log, "check.json");
        var r = new List<Said>();
        if (File.Exists(at))
            using (JsonDocument all = JsonDocument.Parse(File.ReadAllText(at)))
                if (all.RootElement.ValueKind == JsonValueKind.Object)
                    foreach (JsonProperty file in all.RootElement.EnumerateObject())
                    foreach (JsonElement one in file.Value.EnumerateArray())
                        r.Add(
                            Of(
                                Relative(folder, new Uri(file.Name).LocalPath),
                                one.GetProperty("range").GetProperty("start"),
                                one.GetProperty("code").GetString(),
                                one.GetProperty("message").GetString()
                            )
                        );
        return r;
    }

    static List<Said> Python(string program, string folder)
    {
        string said = Run(program, folder, "-p", folder, "--outputjson");
        int begin = said.IndexOf('{');
        if (begin < 0)
            throw new InvalidOperationException(said.Trim().Split('\n').Last());
        using JsonDocument all = JsonDocument.Parse(said.Substring(begin, said.LastIndexOf('}') + 1 - begin));
        if (all.RootElement.GetProperty("summary").GetProperty("filesAnalyzed").GetInt32() == 0)
            throw new InvalidOperationException("it looked at nothing");
        return all
            .RootElement.GetProperty("generalDiagnostics")
            .EnumerateArray()
            .Where(one => one.GetProperty("severity").GetString() == "error")
            .Select(one =>
                Of(
                    Relative(folder, one.GetProperty("file").GetString()),
                    one.GetProperty("range").GetProperty("start"),
                    one.TryGetProperty("rule", out JsonElement rule) ? rule.GetString() : "",
                    one.GetProperty("message").GetString()
                )
            )
            .ToList();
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
