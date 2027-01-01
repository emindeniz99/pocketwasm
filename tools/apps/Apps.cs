using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PocketWasm.Guests.Generator
{
    /// <summary>
    /// The folder with the files for scripts, as it knows the apps that players have: apps/2.1/game.scripts.txt and game.wit are what app 2.1 offers, and apps.json says which apps count. All of it goes into git.
    /// Unity's editor and tools/apps compile this file.
    /// </summary>
    sealed class Apps
    {
        const string Builtins = "__builtins__.pyi",
            File_ = "apps.json",
            Kept = "apps";

        /// <summary>What an app is called whose number is that of one that is out already.</summary>
        public const string Next = "the next version";

        public readonly string Folder;

        /// <summary>The oldest app that counts, or null: all of them. Events have the same word in the same file.</summary>
        public string Oldest { get; private set; }

        /// <summary>What an app gets when a new script does not fit it: keep, stop or warn.</summary>
        public string OlderApps { get; private set; }

        /// <summary>The app that is still being made, or null. All others that are written down are out: they do not change any more.</summary>
        public string Open { get; private set; }

        public Apps(string folder)
        {
            Folder = folder;
            string text = Text;
            Oldest = Value(text, "oldest");
            OlderApps = Value(text, "olderApps") ?? "keep";
            Open = Value(text, "open");
        }

        // ---- apps.json

        string Text
        {
            get
            {
                string at = Path.Combine(Folder, File_);
                return File.Exists(at) ? File.ReadAllText(at) : "{}\n";
            }
        }

        static Regex Line(string key)
        {
            return new Regex("(\"" + key + "\"\\s*:\\s*)(\"[^\"]*\"|[0-9.]+|null)");
        }

        static string Value(string text, string key)
        {
            Match m = Line(key).Match(text);
            return m.Success && m.Groups[2].Value != "null" ? m.Groups[2].Value.Trim('"') : null;
        }

        /// <summary>Writes one word of apps.json and leaves the others.</summary>
        public void Set(string key, string value)
        {
            string text = Text,
                // Events count their games: 1, 2, 3.
                written = value == null ? "null"
                : Regex.IsMatch(value, "^[0-9]+$") ? value
                : "\"" + value + "\"";
            text = Line(key).IsMatch(text)
                ? Line(key).Replace(text, m => m.Groups[1].Value + written, 1)
                : Regex.Replace(
                    text,
                    @"\{\s*(\}?)",
                    m => "{\n  \"" + key + "\": " + written + (m.Groups[1].Value == "" ? ",\n  " : "\n}"),
                    RegexOptions.None
                );
            File.WriteAllText(Path.Combine(Folder, File_), text);
            if (key == "oldest")
                Oldest = value;
            else if (key == "olderApps")
                OlderApps = value;
            else if (key == "open")
                Open = value;
        }

        // ---- the apps

        /// <summary>A version as the name of a folder.</summary>
        public static string Name(string version)
        {
            return Regex.Replace(version, "[/\\\\:*?\"<>|\\s]+", "-").Trim('.', '-');
        }

        /// <summary>The apps whose offer is written down, from the oldest.</summary>
        public List<string> Versions()
        {
            string at = Path.Combine(Folder, Kept);
            List<string> all = Directory.Exists(at)
                ? Directory
                    .GetDirectories(at)
                    .Where(d => Directory.GetFiles(d, "*" + ScriptApi.End).Length > 0)
                    .Select(Path.GetFileName)
                    .ToList()
                : new List<string>();
            all.Sort(ScriptAges.Compare);
            return all;
        }

        /// <summary>Whether players have this app, so that what it left counts for ever.</summary>
        public bool IsOut(string version)
        {
            return Name(version) != Open && Versions().Contains(Name(version));
        }

        string At(string version)
        {
            return Path.Combine(Folder, Kept, Name(version));
        }

        /// <summary>The app of today: its number, or <see cref="Next"/> when players have one with this number that offers something else.</summary>
        public string Today(IDictionary<string, string> files, string version)
        {
            return IsOut(version) && !IsKept(files, version) ? Next : Name(version);
        }

        // Whether the folder of a version says the same as the files of today.
        bool IsKept(IDictionary<string, string> files, string version)
        {
            List<string> mine = Offers(files).ToList();
            return mine.All(n => Read(Path.Combine(At(version), n)) == files[n])
                && Directory.GetFiles(At(version)).Count(f => IsOffer(f)) == mine.Count;
        }

        static string Read(string at)
        {
            return File.Exists(at) ? File.ReadAllText(at).Replace("\r\n", "\n") : null;
        }

        static bool IsOffer(string name)
        {
            return name.EndsWith(ScriptApi.End, StringComparison.Ordinal)
                || name.EndsWith(".wit", StringComparison.Ordinal);
        }

        static IEnumerable<string> Offers(IDictionary<string, string> files)
        {
            return files.Keys.Where(IsOffer);
        }

        /// <summary>Writes down what the app of today offers, unless players have this version. A new number says that the one before is out. Gives whether something changed.</summary>
        public bool Keep(IDictionary<string, string> files, string version)
        {
            string at = At(version);
            if (IsOut(version) || !Offers(files).Any())
                return false;
            if (Name(version) != Open)
                Set("open", Name(version));
            if (Directory.Exists(at) && IsKept(files, version))
                return false;
            Directory.CreateDirectory(at);
            foreach (
                string old in Directory.GetFiles(at).Where(f => IsOffer(f) && !files.ContainsKey(Path.GetFileName(f)))
            )
                File.Delete(old);
            foreach (string name in Offers(files))
                File.WriteAllText(Path.Combine(at, name), files[name]);
            return true;
        }

        const string Settings =
            "{\n"
            + "  // So an editor for TypeScript and JavaScript knows the files for scripts beside this one. It is yours: change what you like.\n"
            + "  \"compilerOptions\": {\n"
            + "    \"strict\": true, // without it nobody warns you of a call that an older app lacks\n"
            + "    \"noImplicitAny\": false, // true wants a type for each argument, in JavaScript too\n"
            + "    \"allowJs\": true,\n"
            + "    \"checkJs\": true,\n"
            + "    \"noEmit\": true,\n"
            + "    \"target\": \"es2022\",\n"
            + "    \"module\": \"es2022\",\n"
            + "    \"lib\": [\"es2022\"], // a game has no window and no document\n"
            + "    \"types\": [],\n"
            + "    \"moduleDetection\": \"force\" // each script has its own names, and may await\n"
            + "  }\n"
            + "}\n";

        /// <summary>Writes tsconfig.json for a folder that is new here and has none, nor one above it. Without such a file an editor does not read game.d.ts.</summary>
        public bool AddSettings()
        {
            if (Versions().Count > 0)
                return false;
            for (string at = Path.GetFullPath(Folder); at != null; at = Path.GetDirectoryName(at))
                if (File.Exists(Path.Combine(at, "tsconfig.json")) || File.Exists(Path.Combine(at, "jsconfig.json")))
                    return false;
            File.WriteAllText(Path.Combine(Folder, "tsconfig.json"), Settings);
            return true;
        }

        /// <summary>The classes that scripts begin with, in the app of today or in one that counts: "game".</summary>
        public List<string> Roots(IDictionary<string, string> files)
        {
            return files
                .Keys.Concat(
                    Versions().Where(Counts).SelectMany(v => Directory.GetFiles(At(v)).Select(Path.GetFileName))
                )
                .Where(n => n.EndsWith(ScriptApi.End, StringComparison.Ordinal))
                .Select(n => n.Substring(0, n.Length - ScriptApi.End.Length))
                .Distinct()
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToList();
        }

        bool Counts(string version)
        {
            return Oldest == null || ScriptAges.Compare(version, Oldest) >= 0;
        }

        /// <summary>What a class offers in each app that counts and in that of today, from the oldest.</summary>
        /// <exception cref="FormatException">A file of an app is no such file.</exception>
        public List<AppApi> Of(string root, IDictionary<string, string> files, string version)
        {
            // It is the name of a folder in the upload.
            if (Oldest != null && Oldest != Name(Oldest))
                throw new FormatException(
                    "apps.json says \"oldest\": \"" + Oldest + "\", and that is no version, such as 1.2"
                );
            string today = Today(files, version);
            ScriptApi now = files.TryGetValue(root + ScriptApi.End, out string text) ? ScriptApi.Parse(text) : null;
            var r = new List<AppApi>();
            foreach (string v in Versions().Where(v => Counts(v) && v != today))
            {
                string at = Path.Combine(At(v), root + ScriptApi.End);
                try
                {
                    r.Add(new AppApi { Version = v, Api = Read(at) is string old ? ScriptApi.Parse(old) : null });
                }
                catch (FormatException e)
                {
                    throw new FormatException(
                        at.Replace('\\', '/') + ": " + e.Message + ". Did a merge break it? Get it from git again",
                        e
                    );
                }
            }
            // The app of today stands at its place: a repair of 2.0 can come after 2.1. A next version of the same number is behind that.
            int place = r.FindLastIndex(a => ScriptAges.Compare(a.Version, version) <= 0) + 1;
            r.Insert(place, new AppApi { Version = today, Api = now });
            // An app from before the first folder: [Since] in C# says what it lacks.
            if (Oldest != null && ScriptAges.Compare(Oldest, r[0].Version == Next ? version : r[0].Version) < 0)
                r.Insert(0, new AppApi { Version = Oldest, Api = ScriptAges.Before(now, Oldest) });
            return r;
        }

        /// <summary>The files of today for editors of code, with what any app that counts has.</summary>
        public SortedDictionary<string, string> Types(IDictionary<string, string> files, string version)
        {
            var r = new SortedDictionary<string, string>(files, StringComparer.Ordinal);
            foreach (string root in Roots(files))
            {
                List<AppApi> apps = Of(root, files, version);
                if (apps.Count > 1)
                    Write(r, ScriptAges.Join(apps));
            }
            if (r.Count > 0)
                r[Builtins] = ScriptTypes.Builtins(Roots(files));
            return r;
        }

        static void Write(IDictionary<string, string> to, ScriptApi api)
        {
            to[api.Name + ".d.ts"] = ScriptTypes.TypeScript(api);
            to[api.Name + ".d.lua"] = ScriptTypes.Lua(api);
            to[ScriptTypes.PythonName(api.Name) + ".pyi"] = ScriptTypes.Python(api);
        }

        /// <summary>The files as a check of one app needs them. isAlone: only what this app has. Else all that any app has, and what this one lacks may be missing. app: null for a check in which nothing is.</summary>
        public SortedDictionary<string, string> TypesFor(
            string app,
            IDictionary<string, string> files,
            string version,
            bool isAlone
        )
        {
            var r = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (string root in Roots(files))
            {
                List<AppApi> apps = Of(root, files, version);
                ScriptApi api =
                    app == null ? ScriptAges.Whole(ScriptAges.Join(apps))
                    : isAlone ? apps.First(a => a.Version == app).Api
                    : ScriptAges.Join(apps, app);
                if (api != null)
                    Write(r, api);
            }
            r[Builtins] = ScriptTypes.Builtins(
                r.Keys.Where(n => n.EndsWith(".d.ts", StringComparison.Ordinal))
                    .Select(n => n.Substring(0, n.Length - 5))
            );
            return r;
        }

        /// <summary>What the app of today breaks for scripts that are out, and where C# and the folder say two things. A line for each.</summary>
        public List<string> Breaks(IDictionary<string, string> files, string version)
        {
            var r = new List<string>();
            foreach (string root in Roots(files))
            {
                List<AppApi> apps = Of(root, files, version);
                ScriptApi now = apps.First(a => a.Version == Today(files, version)).Api;
                List<AppApi> older = apps.TakeWhile(a => a.Version != Today(files, version)).ToList();
                foreach (
                    IGrouping<string, string> one in older
                        .SelectMany(a => ScriptAges.Breaks(a.Api, now).Select(line => (line, a.Version)))
                        .GroupBy(x => x.line, x => x.Version)
                )
                    r.Add(one.Key + " (scripts for app " + string.Join(", ", one) + ")");
                r.AddRange(
                    ScriptAges.Quarrels(now, older.Where(a => Directory.Exists(At(a.Version))).ToList(), version)
                );
            }
            return r;
        }

        /// <summary>The names of members and classes that an app that counts has somewhere, and this one nowhere.</summary>
        public HashSet<string> Lacks(string app, IDictionary<string, string> files, string version)
        {
            return Lacks(app, files, version, a =>
                a.Types.Where(t => t.Kind != ScriptKind.Enum)
                    .SelectMany(t => t.Members)
                    .Concat(a.Members)
                    .Select(m => m.Name)
                    .Concat(new[] { a.Name })
            );
        }

        /// <summary>The same for the words of enums.</summary>
        public HashSet<string> LacksWords(string app, IDictionary<string, string> files, string version)
        {
            return Lacks(app, files, version, a =>
                a.Types.Where(t => t.Kind == ScriptKind.Enum).SelectMany(t => t.Members).Select(m => m.Name)
            );
        }

        HashSet<string> Lacks(
            string app,
            IDictionary<string, string> files,
            string version,
            Func<ScriptApi, IEnumerable<string>> names
        )
        {
            List<AppApi> all = Roots(files).SelectMany(r => Of(r, files, version)).Where(a => a.Api != null).ToList();
            var r = new HashSet<string>(all.SelectMany(a => names(a.Api)));
            r.ExceptWith(all.Where(a => a.Version == app).SelectMany(a => names(a.Api)));
            return r;
        }

        /// <summary>Apps in a sentence: app 2.0, or apps 2.0, 2.1 and 3.0.</summary>
        public static string Each(IEnumerable<string> versions)
        {
            List<string> all = versions.ToList();
            return all.Count == 1
                ? "app " + all[0]
                : "apps " + string.Join(", ", all.Take(all.Count - 1)) + " and " + all[all.Count - 1];
        }

        /// <summary>A problem as a line for a person: the same one of several apps is one line.</summary>
        public static string Say(string text, IEnumerable<string> versions)
        {
            if (text[0] != '@')
                return text;
            return Each(versions)
                + (
                    versions.Count() > 1
                        ? Regex.Replace(text.Substring(1), "^ (do|take)(es|s) ", " $1 ")
                        : text.Substring(1)
                );
        }

        /// <summary>What is wrong in a script, a line for each place.</summary>
        public static IEnumerable<string> Lines(string script, IEnumerable<(string App, Problem Problem)> found)
        {
            return found
                .GroupBy(x => (x.Problem.Line, x.Problem.Column, x.Problem.Text))
                .OrderBy(g => g.Key)
                .Select(g =>
                    script
                    // One that nobody could look at has no place.
                    + (g.Key.Line == 0 ? "" : ":" + g.Key.Line + ":" + g.Key.Column)
                    + ": "
                    + Say(g.Key.Text, g.Select(x => x.App).Distinct().ToList())
                );
        }

        /// <summary>What is wrong with the names of scripts that go to a server together, or null: two that the game asks for by one name, and one that is not in the folder.</summary>
        public static string Mix(List<string> scripts)
        {
            if (
                scripts.FirstOrDefault(s => s.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(s))
                is string outside
            )
                return outside
                    + " is not in the folder of your scripts. Put it there: its place in the folder is its place on the server";
            // Some disks take shop.js and Shop.js for one.
            List<string> same = scripts
                .GroupBy(Uploaded, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => g.ToList())
                .FirstOrDefault();
            return same == null
                ? null
                : string.Join(" and ", same)
                    + " would be one file for the game, "
                    + Uploaded(same[0])
                    + ". Give one of them another name";
        }

        /// <summary>Says for which apps each script is, and gives it to these: to/2.1/shop.js. Gives whether each script has an app and nothing was stopped.</summary>
        /// <param name="made">The scripts as an app takes them. One that is not there is broken.</param>
        /// <param name="found">What is wrong, by script.</param>
        /// <param name="to">A folder, or null: say it only.</param>
        public bool Give(
            List<string> scripts,
            Dictionary<string, string> made,
            Dictionary<string, List<(string App, Problem Problem)>> found,
            List<string> versions,
            string to,
            Action<string> say
        )
        {
            Dictionary<string, List<string>> fails = scripts.ToDictionary(
                s => s,
                s => made.ContainsKey(s) ? versions.Where(v => found[s].Any(x => x.App == v)).ToList() : versions
            );
            bool isStopped = OlderApps == "stop" && fails.Values.Any(f => f.Count > 0),
                isWarned = OlderApps == "warn",
                isGood = !isStopped;
            var writes = new List<(string At, string Text)>();
            foreach (string script in scripts)
            {
                string name = Uploaded(script);
                List<string> no = fails[script],
                    yes = versions.Except(no).ToList();
                bool isNobodys = !made.ContainsKey(script) || !isWarned && yes.Count == 0;
                isGood &= !isNobodys;
                if (isNobodys)
                    say(script + ": fits no app, and nobody gets it");
                else if (no.Count == 0)
                    say(script + ": fits " + Each(versions));
                else if (OlderApps == "keep")
                {
                    List<string> without =
                        to == null
                            ? new List<string>()
                            : no.Where(v => !File.Exists(Path.Combine(to, v, name))).ToList();
                    bool isOne = no.Count == 1;
                    string older = Each(no);
                    say(
                        script
                            + ": is for "
                            + Each(yes)
                            + ". A"
                            + older.Substring(1)
                            + (isOne ? " goes on with what it has" : " go on with what they have")
                    );
                    isOne = without.Count == 1;
                    if (without.Count > 0)
                        say(
                            script
                                + ": "
                                + Each(without)
                                + (isOne ? " has no " : " have no ")
                                + name
                                + " so far, and "
                                + (isOne ? "gets none" : "get none")
                        );
                }
                else
                    say(script + ": does not fit " + Each(no) + (isWarned ? ", and goes there all the same" : ""));
                if (to != null && !isStopped && !isNobodys)
                    foreach (string v in isWarned ? versions : yes)
                    {
                        string at = Path.Combine(to, v, name);
                        if (!File.Exists(at) || File.ReadAllText(at) != made[script])
                            writes.Add((at, made[script]));
                    }
            }
            Write(writes);
            if (isStopped)
                say(
                    "stopped: "
                        + (to == null ? "" : "nothing is written, ")
                        + "for apps.json says \"olderApps\": \"stop\""
                );
            else if (to != null)
                say("written: " + to.Replace('\\', '/').TrimEnd('/') + "/" + string.Join(", ", versions));
            return isGood;
        }

        // All of them beside the old ones first, and in their places when each is there: a full disk leaves no app with half of the new scripts.
        static void Write(List<(string At, string Text)> files)
        {
            const string Before = ".new";
            try
            {
                foreach ((string at, string text) in files)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(at));
                    if (Directory.Exists(at))
                        throw new IOException(at + " is a folder, and a script has to be there");
                    File.WriteAllText(at + Before, text);
                }
            }
            catch
            {
                foreach ((string at, string _) in files)
                    if (File.Exists(at + Before))
                        File.Delete(at + Before);
                throw;
            }
            foreach ((string at, string _) in files)
                if (File.Exists(at))
                    File.Replace(at + Before, at, null);
                else
                    File.Move(at + Before, at);
        }

        // shop.ts is shop.js for the game, and shop.lua.txt shop.lua.
        static string Uploaded(string script)
        {
            if (script.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                script = script.Substring(0, script.Length - 4);
            return script.EndsWith(".ts", StringComparison.OrdinalIgnoreCase)
                ? script.Substring(0, script.Length - 3) + ".js"
                : script;
        }

        // ---- scripts

        /// <summary>The scripts in the folder and below, with / in their names.</summary>
        public List<string> Scripts()
        {
            var r = new List<string>();
            Look(Folder, "", r);
            r.Sort(StringComparer.Ordinal);
            return r;
        }

        static void Look(string folder, string before, List<string> to)
        {
            foreach (string file in Directory.GetFiles(folder).Select(Path.GetFileName))
                if (ScriptLook.LanguageOf(file) != null)
                    to.Add(before + file);
            foreach (string one in Directory.GetDirectories(folder).Select(Path.GetFileName))
                if (
                    one[0] != '.'
                    && one != "node_modules"
                    && !one.EndsWith("~", StringComparison.Ordinal)
                    && (before != "" || one != Kept)
                )
                    Look(Path.Combine(folder, one), before + one + "/", to);
        }

        /// <summary>A simple search in one script for what one app lacks. It knows no types: ScriptLook says what it can see.</summary>
        public List<Problem> Look(
            string script,
            string text,
            string app,
            IDictionary<string, string> files,
            string version
        )
        {
            var r = new List<Problem>();
            var look = new ScriptLook(ScriptLook.LanguageOf(script), text);
            foreach (string root in Roots(files))
                r.AddRange(look.Look(Of(root, files, version), app));
            return r.OrderBy(p => p.Line).ThenBy(p => p.Column).ToList();
        }
    }
}
