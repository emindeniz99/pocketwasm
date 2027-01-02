// What live.json of your server says, and what this phone makes of it: which version of a plugin or a text it runs, or none. It knows nothing of Unity. docs/live-game.md
#nullable disable
using System;
using System.Collections.Generic;
using System.Text;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace LiveGame
{
    /// <summary>live.json. publish.mjs writes it.</summary>
    [Serializable]
    public sealed class Plan
    {
        /// <summary>1. A server that answers with something else in JSON has not switched everything off.</summary>
        public int live;

        /// <summary>No plugin runs, and no text. {"off":true} is enough: somebody can write that on a phone, at night.</summary>
        public bool off;

        /// <summary>After how many seconds the game asks for this file again. 0: five minutes.</summary>
        public int lookAgainSeconds;
        public Line[] plugins = new Line[0];
    }

    /// <summary>One version of a plugin, or of a text such as a script. A phone takes the first line of a name that is for it, whose needs its app has, and that has not failed there. So the version before stands below the new one.</summary>
    [Serializable]
    public sealed class Line
    {
        public string name = "",
            file = "";
        public int version;

        /// <summary>For how many of a hundred players.</summary>
        public int percent = 100;
        public bool off;

        /// <summary>Of a text alone: how long its file is, its SHA-256 in small letters, and a signature of "name/version sha256". publish.mjs writes them.</summary>
        public int bytes;
        public string sha256 = "",
            signature = "";

        /// <summary>The limits for this version, in place of those of your Prepare: a name of <c>LivePlugins.Set</c> and a number, such as "MemoryMegabytes 8". -1 is no limit. What is not here is as Prepare says. Who can write the plan can raise them.</summary>
        public string[] limits = new string[0];

        /// <summary>The servers that this version may ask, in place of <c>Servers</c> of your Prepare. None: as Prepare says. One empty line alone: nobody.</summary>
        public string[] servers = new string[0];

        /// <summary>What an app has to have for this version: words of Module.Parts, and "game gift i:" for a function that the game gives. publish.mjs reads it out of the file. With --only also words of the phone: app-2.1, from-2.1 for that one and all later ones, ios, android, web or other, and those of <c>LivePlugins.Words</c>. A later plan may name what this app has never heard of, and that is something it lacks.</summary>
        public string[] needs = new string[0];

        /// <summary>The first of its needs that this app lacks, or null. "game [method]boss.hit i:" is no need where nobody knows a boss: a plugin that asks for what gives one starts there. One that does not ask needs that function too, and it stands in the list.</summary>
        /// <param name="parts">The words of this phone, with blanks between them.</param>
        /// <param name="gives">Whether the game gives a function: module, name, and its type, or null.</param>
        public string Lacks(string parts, Func<string, string, string, bool> gives)
        {
            string[] has = parts.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            // JsonUtility gives none for a plan from before.
            foreach (string one in needs ?? new string[0])
            {
                string[] words = one.Split(' ');
                const string drop = "[resource-drop]";
                string of = words.Length < 2 ? "" : words[1].Split('.')[0].Replace("[method]", drop);
                if (of.StartsWith(drop, StringComparison.Ordinal) && !gives(words[0], of, null))
                    continue;
                if (
                    words.Length == 1
                        ? Array.IndexOf(has, one) < 0 && !IsFrom(one, has)
                        : words.Length > 3 || !gives(words[0], words[1], words.Length > 2 ? words[2] : null)
                )
                    return one;
            }
            return null;
        }

        // from-2.1: whether the app is 2.1 or a later one.
        static bool IsFrom(string one, string[] has)
        {
            string app = Array.Find(has, x => x.StartsWith("app-", StringComparison.Ordinal));
            if (app == null || !one.StartsWith("from-", StringComparison.Ordinal))
                return false;
            Version from = Number(one.Substring(5));
            return from != null && Number(app.Substring(4)) >= from;
        }

        // 2.1 is 2.1.0.0, and so is 2.1-beta.
        static Version Number(string text)
        {
            string[] parts = (text.Split('-')[0] + ".0.0.0").Split('.');
            return Version.TryParse(string.Join(".", parts, 0, 4), out Version number) ? number : null;
        }

        /// <summary>Whether this is the whole file of this line, and no other one.</summary>
        public bool Is(byte[] file)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant() == sha256;
        }
    }

    public sealed class LivePlan
    {
        const int Strikes = 2,
            ReportsInDay = 3;
        readonly Func<string, string> load;
        readonly Action<string, string> save;
        readonly Func<string, Plan> read;
        readonly string player;
        Plan plan;

        /// <param name="load">What <paramref name="save"/> kept under a name, or null.</param>
        /// <param name="read">Makes a Plan of JSON. An ArgumentException: it is none.</param>
        /// <param name="player">Your name for the player, which is the same on all their phones. It does not leave the phone. Null: one for this phone, by chance.</param>
        public LivePlan(
            Func<string, string> load,
            Action<string, string> save,
            Func<string, Plan> read,
            string player = null
        )
        {
            this.load = load;
            this.save = save;
            this.read = read;
            if (string.IsNullOrEmpty(player))
            {
                player = load("player");
                if (string.IsNullOrEmpty(player))
                    save("player", player = Guid.NewGuid().ToString("N"));
            }
            this.player = player;
            plan = Read(load("plan"));
        }

        /// <summary>After how many seconds the game asks again.</summary>
        public int LookAgainSeconds
        {
            get { return plan != null && plan.lookAgainSeconds > 0 ? plan.lookAgainSeconds : 300; }
        }

        /// <summary>Whether this phone has ever got a plan.</summary>
        public bool IsThere
        {
            get { return plan != null; }
        }

        Plan Read(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            try
            {
                Plan one = read(text.TrimStart('\uFEFF'));
                return one != null && (one.live == 1 || one.off) ? one : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>Takes what the server says, and keeps it for the starts without a server. False: it is no plan, and the one before stays.</summary>
        public bool Follow(string text)
        {
            Plan one = Read(text);
            if (one == null)
                return false;
            plan = one;
            save("plan", text);
            return true;
        }

        /// <summary>The version that this phone runs, or null: the game goes on without this plugin. tried: versions that failed since the game began, or that want what this app lacks.</summary>
        public Line Choose(string name, ICollection<int> tried)
        {
            if (plan == null || plan.off || plan.plugins == null)
                return null;
            Line chosen = null;
            string[] failed = Words("failed");
            foreach (Line one in plan.plugins)
            {
                if (one == null || one.name != name)
                    continue;
                if (one.off)
                    return null;
                string word = name + "/" + one.version;
                if (
                    chosen == null
                    && PartOf(player, name) < one.percent
                    && !tried.Contains(one.version)
                    && Array.FindAll(failed, x => x == word).Length < Strikes
                )
                    chosen = one;
            }
            return chosen;
        }

        /// <summary>Whether the plan still names this version. The team has taken back one that it does not name.</summary>
        public bool Names(string name, int version)
        {
            return plan?.plugins != null
                && Array.Exists(plan.plugins, x => x != null && x.name == name && x.version == version);
        }

        /// <summary>This version ended. The second time this phone leaves it alone, until there is another one.</summary>
        public void Failed(string name, int version)
        {
            string[] had = Words("failed");
            // Old ones go: a hundred are the failures of years.
            save(
                "failed",
                string.Join(" ", had, Math.Max(0, had.Length - 99), Math.Min(99, had.Length))
                    + " "
                    + name
                    + "/"
                    + version
            );
        }

        /// <summary>Whether this phone may send one more report: one a day for a version, and three in all.</summary>
        public bool MayReport(string name, int version, DateTime now)
        {
            string day = now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture),
                word = name + "/" + version;
            string[] had = Words("reports");
            if (had.Length == 0 || had[0] != day)
                had = new[] { day };
            if (had.Length > ReportsInDay || Array.IndexOf(had, word) > 0)
                return false;
            save("reports", string.Join(" ", had) + " " + word);
            return true;
        }

        string[] Words(string key)
        {
            return (load(key) ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>A number from 0 to 99 that a player keeps, another one for each plugin: so 10 percent are among the 50 percent of later, and not always the same players are the first.</summary>
        public static int PartOf(string player, string name)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return (int)(
                    BitConverter.ToUInt32(sha.ComputeHash(Encoding.UTF8.GetBytes(name + "/" + player)), 0) % 100
                );
        }

        static readonly string[] kinds =
        {
            // The words of the engine itself stand behind these, and they help.
            "Malformed",
            "Invalid",
            "Unlinkable",
            "Limit",
            // Behind these stands what the plugin or your own C# said, and that can be the name of a player.
            "Trap",
            "Exception",
            "Exit",
            "Engine",
            "TypeError",
            "RangeError",
            "SyntaxError",
            "ReferenceError",
            "Error",
        };

        /// <summary>What goes home of an error, in the form that tools/scripts/reports.mjs reads: its kind, and the functions on the way there. Nothing that a player wrote or is called.</summary>
        public static string Report(string error)
        {
            string[] lines = error.Split('\n');
            string what = "an error of the game",
                calls = "";
            int load = lines[0].IndexOf(": could not load it", StringComparison.Ordinal);
            if (load >= 0)
                what = "Load, " + lines[0].Substring(load + 19).TrimStart(':', ' ');
            else if (lines[0].EndsWith("The next start tries it again", StringComparison.Ordinal))
                what = "the app ended in this version";
            foreach (string kind in kinds)
            {
                int at = lines[0].IndexOf(": " + kind + ": ", StringComparison.Ordinal);
                if (at < 0)
                    continue;
                string words = lines[0].Substring(at + kind.Length + 4);
                // The engine says this of a function that the plugin calls and this app does not have.
                what =
                    Array.IndexOf(kinds, kind) < 4
                    || words.StartsWith("nothing gives the function ", StringComparison.Ordinal)
                        ? kind + ", " + words
                        : kind;
                break;
            }
            for (int i = 1, n = 0; i < lines.Length && n < 5; i++)
                // [C] is the library of Lua, and no place in a script.
                if (
                    lines[i].StartsWith("    at ", StringComparison.Ordinal)
                    && !lines[i].StartsWith("    at [C]", StringComparison.Ordinal)
                )
                {
                    string call = Short(lines[i]);
                    if (n++ == 0)
                        calls = "\nline: " + call.Substring(7);
                    calls += "\n" + call;
                }
            return "error: " + Short(what) + calls;
        }

        static string Short(string text)
        {
            return text.Length > 200 ? text.Substring(0, 200) : text;
        }
    }
}
