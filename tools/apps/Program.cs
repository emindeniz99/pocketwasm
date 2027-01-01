// apps check FOLDER [SCRIPT...] [--to UPLOAD]     whether each script fits each app that players have. FOLDER is the one into which Unity writes the files for scripts, and its scripts are looked at when none is named.
//      With --to each app gets a folder of its own there, UPLOAD/2.1/shop.js, with what fits it. TypeScript becomes JavaScript.
//      apps.json in FOLDER says what an app gets when a script does not fit: "olderApps": "keep", the script that it has; "stop", nobody gets anything; "warn", the new one all the same.
//      --tsc, --luals, --pyright FILE: the programs that know types. Without them it takes those of FOLDER/node_modules and of the PATH, and where there is none, or for the word none, a simple search.
// apps keep FOLDER VERSION [--out]                for a game without Unity: writes down what this version offers, from the files that GuestFiles.Write(FOLDER) wrote, and makes the types of FOLDER know older ones. --out: players have it now, so it does not change any more. A new VERSION says that of the one before.
// Ends with 0 when each script fits an app at least, with 1 when one fits none, when "stop" stopped it or when the version breaks scripts that are out, with 2 when the question was wrong.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;
using PocketWasm.Guests.Generator;

static class Program
{
    static int Main(string[] a)
    {
        List<string> words = a.ToList();
        string to = Option(words, "--to"),
            tsc = Option(words, "--tsc"),
            luals = Option(words, "--luals"),
            pyright = Option(words, "--pyright");
        bool isOut = words.Remove("--out");
        if (
            words.Count < 2
            || words.Any(w => w.StartsWith("--"))
            || words[0] != "check" && (words[0] != "keep" || words.Count != 3)
        )
            return Wrong("apps check FOLDER [SCRIPT...] [--to UPLOAD], or apps keep FOLDER VERSION [--out]");
        if (!Directory.Exists(words[1]))
            return Wrong("there is no folder " + words[1]);
        try
        {
            var apps = new Apps(words[1]);
            return words[0] == "keep"
                ? Keep(apps, words[2], isOut)
                : Check(apps, words.Skip(2).ToList(), to, new Checkers(words[1], tsc, luals, pyright));
        }
        catch (Exception e) when (e is FormatException || e is IOException || e is UnauthorizedAccessException)
        {
            return Wrong(e.Message);
        }
    }

    static string Option(List<string> words, string name)
    {
        int at = words.IndexOf(name);
        if (at < 0 || at + 1 == words.Count)
            return null;
        string value = words[at + 1];
        words.RemoveRange(at, 2);
        return value;
    }

    static int Wrong(string why)
    {
        Console.WriteLine("wrong: " + why);
        return 2;
    }

    // ---- keep

    static int Keep(Apps apps, string version, bool isOut)
    {
        if (Apps.Name(version) == "")
            return Wrong(version + " is no version");
        Dictionary<string, string> files = Directory
            .GetFiles(apps.Folder)
            .Where(f => f.EndsWith(ScriptApi.End) || f.EndsWith(".wit"))
            .ToDictionary(Path.GetFileName, File.ReadAllText);
        if (!files.Keys.Any(f => f.EndsWith(ScriptApi.End)))
            return Wrong(
                apps.Folder
                    + " has no file that ends in "
                    + ScriptApi.End
                    + ". Let your game write them first: PocketWasm.Generated.GuestFiles.Write(folder), with the define GUEST_FILES"
            );
        List<string> breaks = apps.Breaks(files, version);
        if (
            apps.Types(files, version)
                .Keys.Where(f => !files.ContainsKey(f))
                .Select(f => Path.Combine(apps.Folder, f))
                .FirstOrDefault(f => File.Exists(f) && !ScriptTypes.IsMade(File.ReadAllText(f)))
            is string mine
        )
            return Wrong(
                mine
                    + " is a file of yours, for \"Made from\" does not stand at its top, and nothing is written over it. Give it another name"
            );
        if (apps.AddSettings())
            Console.WriteLine(
                "tsconfig.json: new, so that an editor for TypeScript and JavaScript reads the types beside it"
            );
        apps.Keep(files, version);
        string today = apps.Today(files, version);
        if (today == Apps.Next)
            return Wrong("players have app " + version + ", and it offers something else. Give this one a new number");
        if (isOut)
            apps.Set("open", null);
        foreach (KeyValuePair<string, string> one in apps.Types(files, version).Where(f => !files.ContainsKey(f.Key)))
            File.WriteAllText(Path.Combine(apps.Folder, one.Key), one.Value);
        foreach (string line in breaks)
            Console.WriteLine("breaks: " + line);
        Console.WriteLine(
            "app "
                + today
                + ": what it offers is in "
                + apps.Folder.TrimEnd('/', '\\')
                + "/apps/"
                + today
                + (isOut ? ", and stays" : "")
        );
        return breaks.Count > 0 ? 1 : 0;
    }

    // ---- check

    static int Check(Apps apps, List<string> scripts, string to, Checkers checkers)
    {
        if (!new[] { "keep", "stop", "warn" }.Contains(apps.OlderApps))
            return Wrong("apps.json says \"olderApps\": \"" + apps.OlderApps + "\", and it can be keep, stop or warn");
        string version = apps.Versions().LastOrDefault();
        if (version == null)
            return Wrong(
                "no app is written down in "
                    + apps.Folder.TrimEnd('/', '\\')
                    + "/apps. Unity does it after each compile when this is the folder that you chose there; without Unity: apps keep FOLDER VERSION"
            );
        Dictionary<string, string> files = Directory
            .GetFiles(Path.Combine(apps.Folder, "apps", version))
            .ToDictionary(Path.GetFileName, f => File.ReadAllText(f).Replace("\r\n", "\n"));
        if (scripts.Count == 0)
            scripts = apps.Scripts();
        else
            scripts = scripts.Select(s => Path.GetRelativePath(apps.Folder, s).Replace('\\', '/')).ToList();
        if (scripts.Count == 0)
            return Wrong("there is no script in " + apps.Folder);
        if (
            scripts.FirstOrDefault(s => ScriptLook.LanguageOf(s) == null || !File.Exists(Path.Combine(apps.Folder, s)))
            is string none
        )
            return Wrong(
                none + (ScriptLook.LanguageOf(none) == null ? " is no script: .ts, .js, .lua or .py" : " is not there")
            );
        if (Apps.Mix(scripts) is string mix)
            return Wrong(mix);
        List<string> versions = apps.Of(apps.Roots(files)[0], files, version).Select(x => x.Version).ToList();
        Dictionary<string, string> texts = scripts.ToDictionary(
            s => s,
            s => File.ReadAllText(Path.Combine(apps.Folder, s))
        );

        var said = new List<string>();
        var made = new Dictionary<string, string>();
        var types = new Lazy<TypeScript>(() =>
            new TypeScript(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "typescript.wasm")))
        );
        foreach (string script in scripts)
            try
            {
                made[script] = TypeScript.Is(script) ? types.Value.Strip(texts[script], script) : texts[script];
            }
            catch (ScriptError e)
            {
                said.AddRange(e.Message.Split('\n'));
            }
        Dictionary<string, List<(string App, Problem Problem)>> found = checkers.Look(
            apps,
            files,
            version,
            versions,
            made.Keys.ToList(),
            texts
        );
        foreach (string script in made.Keys)
            said.AddRange(Apps.Lines(script, found[script]));
        foreach (string line in said)
            Console.WriteLine(line);
        bool isGood = apps.Give(scripts, made, found, versions, to, Console.WriteLine);
        Console.WriteLine(checkers.Who());
        return isGood ? 0 : 1;
    }
}
