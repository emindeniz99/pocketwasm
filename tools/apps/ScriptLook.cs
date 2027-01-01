using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PocketWasm.Guests.Generator
{
    sealed class Problem
    {
        public int Line,
            Column;

        /// <summary>For a person. A @ at its begin is for the apps that have the problem: Apps.Say.</summary>
        public string Text;

        /// <summary>The name that is missing, or null.</summary>
        public string Name;
    }

    /// <summary>
    /// A simple search for what a script uses and an app lacks. It needs no other program, so Unity can do it.
    /// It takes a script for right that asks for a name once, wherever that is: `if (game.gift)`, `if game.gift then`, `hasattr(game, "gift")`. What looks after itself, `game.gift?.(5)`, needs no question and is none.
    /// It follows `const g = game` and the like. Where it cannot see what becomes of a class, such as `play(game)`, it says so, and that counts as what does not fit.
    /// It knows no types. So it finds a method of an object by its name alone. README.md of tools/apps lists what it does not see.
    /// </summary>
    sealed class ScriptLook
    {
        /// <summary>js, ts, lua or py, or null for a file that is no script. shop.js.txt is Unity's way to have a text.</summary>
        public static string LanguageOf(string name)
        {
            Match m = Regex.Match(name, @"(\.d)?\.(js|ts|lua|py)(\.txt)?$", RegexOptions.IgnoreCase);
            return m.Success && !m.Groups[1].Success ? m.Groups[2].Value.ToLowerInvariant() : null;
        }

        readonly string language,
            text,
            code;
        readonly bool isPlain,
            isPython;

        // What stands in quotes, and where.
        readonly List<(int At, string Text)> texts = new List<(int, string)>();

        // A text or a comment without an end: what stands behind it was not looked at. -1: there is none.
        int lost = -1;

        public ScriptLook(string language, string text)
        {
            this.language = language;
            this.text = text;
            isPlain = language == "js" || language == "ts";
            isPython = language == "py";
            lines = new List<int> { 0 };
            for (int i = text.IndexOf('\n'); i >= 0; i = text.IndexOf('\n', i + 1))
                lines.Add(i + 1);
            code = Code();
        }

        /// <summary>What a script uses of one class, and an app lacks.</summary>
        /// <param name="apps">What the class has in each app.</param>
        public List<Problem> Look(List<AppApi> apps, string app)
        {
            var r = new List<Problem>();
            ScriptApi all = ScriptAges.Join(apps),
                own = apps.First(a => a.Version == app).Api;
            if (all == null)
                return r;
            string root = all.Name;
            bool isOwn = IsOwn(root);
            Func<string, string> says = what =>
                isOwn
                    ? "@ may lack "
                        + what
                        + ". The script has a "
                        + root
                        + " of its own too, and this search cannot tell them apart. Give yours another name"
                : what == root ? Lacks(null, root)
                : Lacks(root, what.Substring(root.Length + 1));
            List<ScriptMember> lacks =
                own == null ? all.Members : all.Members.Where(m => own.Members.All(x => x.Name != m.Name)).ToList();
            if (lost >= 0 && (own == null || lacks.Count > 0))
                r.Add(
                    At(
                        lost,
                        "@ does not have all of "
                            + root
                            + ", and this search lost its way here: for it, this text has no end. It looked at nothing behind it"
                    )
                );
            if (own == null)
            {
                if (!AsksFor(root))
                    foreach (int at in Needs(root))
                        r.Add(At(at, says(root), root));
                return r;
            }
            foreach (ScriptMember m in lacks)
            {
                Seen seen = See(root, m.Name);
                if (!seen.Asks)
                    // Who gives a method away wants somebody to call it.
                    foreach (int at in m.Use == ScriptUse.Call ? seen.Uses.Concat(seen.Values) : seen.Uses)
                        r.Add(At(at, says(root + "." + m.Name), m.Name));
            }
            if (lacks.Count > 0)
                foreach (int at in Unseen(root))
                    r.Add(
                        At(
                            at,
                            "@ does not have all of "
                                + root
                                + ", and this search does not see what becomes of it here. Write "
                                + root
                                + ".NAME at each place"
                        )
                    );
            // A name that no app has is a wrong one. Lua and Python have none of their own there, and JavaScript has these.
            var has = new HashSet<string>(
                all.Members.Select(m => m.Name).Concat(new[] { "constructor", "hasOwnProperty", "toString", "valueOf" })
            );
            int looked = 0;
            if (!isOwn)
                foreach (Match m in Find(Of(Names(root)) + Dot + @"(?<name>[A-Za-z_][\w$]*)(?=\s*\()").Matches(code))
                {
                    string name = m.Groups["name"].Value;
                    if (name.StartsWith("__", StringComparison.Ordinal) || !has.Add(name))
                        continue;
                    // Each name is a look at the whole script, and who has more of them has another game.
                    if (looked++ == 100)
                        break;
                    Seen seen = See(root, name);
                    if (seen.Asks)
                        continue;
                    foreach (int at in seen.Uses)
                        r.Add(At(at, "no app has " + root + "." + name + ". Is the name right?", name));
                }
            // Names that this app has somewhere, or that the script or the language has, say nothing.
            var known = new HashSet<string>(
                own.Members.Concat(own.Types.SelectMany(t => t.Members)).Concat(all.Members).Select(m => m.Name)
            );
            // An app without the whole class never has an object of it. What gives one is looked at above.
            foreach (
                ScriptType t in all.Types.Where(t =>
                    t.Kind == ScriptKind.Object && own.Types.Any(x => x.Name == t.Name)
                )
            )
            foreach (ScriptMember m in t.Members.Where(m => m.Use == ScriptUse.Call && known.Add(m.Name)))
                if (!IsCommon(m.Name) && See(null, m.Name) is { Asks: false } seen)
                    foreach (int at in seen.Uses)
                        r.Add(
                            At(
                                at,
                                "@ does not have "
                                    + m.Name
                                    + " of "
                                    + t.Name
                                    + ". Ask first: "
                                    + Question(
                                        language,
                                        char.ToLowerInvariant(t.Name[0]) + t.Name.Substring(1),
                                        m.Name
                                    ),
                                m.Name
                            )
                        );
            r.AddRange(Cases(all, own));
            return r;
        }

        /// <summary>Words of an enum that an app does not know. A script that asks for anything that this app lacks is taken for right.</summary>
        List<Problem> Cases(ScriptApi all, ScriptApi own)
        {
            var r = new List<Problem>();
            var has = new HashSet<string>(own.Types.SelectMany(t => t.Members).Concat(own.Members).Select(m => m.Name));
            if (
                all.Members.Any(m => !has.Contains(m.Name) && See(all.Name, m.Name).Asks)
                || all.Types.Where(t => t.Kind == ScriptKind.Object)
                    .SelectMany(t => t.Members)
                    .Any(m => !has.Contains(m.Name) && See(null, m.Name).Asks)
            )
                return r;
            foreach (ScriptType t in all.Types.Where(t => t.Kind == ScriptKind.Enum))
            foreach (ScriptMember m in t.Members.Where(m => !has.Contains(m.Name)))
            foreach ((int at, string what) in texts.Where(x => x.Text == m.Name))
                r.Add(
                    At(
                        at,
                        "@ takes \""
                            + m.Name
                            + "\" of "
                            + t.Name
                            + " for an error. Ask first for something that came with it"
                    )
                );
            return r;
        }

        // Where each line begins.
        readonly List<int> lines;

        Problem At(int at, string what, string name = null)
        {
            int line = lines.BinarySearch(at);
            line = line < 0 ? ~line : line + 1;
            return new Problem
            {
                Line = line,
                Column = at - lines[line - 1] + 1,
                Text = what,
                Name = name,
            };
        }

        string Lacks(string of, string name)
        {
            return "@ does not have "
                + (of == null ? "" : of + ".")
                + name
                + ". Ask first: "
                + Question(language, of, name);
        }

        /// <summary>How a script asks for a member, or for a class when of is null.</summary>
        public static string Question(string language, string of, string name)
        {
            bool isLua = language == "lua",
                isPython = language == "py";
            return isLua ? "if " + (of == null ? "" : of + ".") + name + " then"
                : of == null
                    ? (isPython ? "if \"" + name + "\" in globals():" : "if (typeof " + name + " !== \"undefined\")")
                : isPython ? "if hasattr(" + of + ", \"" + name + "\"):"
                : "if (" + of + "." + name + ")";
        }

        // ---- what a script does with a class, a member or a name of its own for one

        enum Way
        {
            /// <summary>An error when it is not there.</summary>
            Use,

            /// <summary>It looks whether it is there.</summary>
            Ask,

            /// <summary>No error when it is not there, and no question either: game.gift?.(5).</summary>
            Safe,

            /// <summary>It goes somewhere else.</summary>
            Value,
        }

        // Where a script uses a member, and whether it asks for it anywhere.
        sealed class Seen
        {
            public bool Asks;
            public readonly List<int> Uses = new List<int>(),
                Values = new List<int>(),
                Safe = new List<int>();

            // The script's own names for it.
            public readonly HashSet<string> Names = new HashSet<string>();

            public void Add(Way way, int at)
            {
                Asks |= way == Way.Ask;
                if (way == Way.Use)
                    Uses.Add(at);
                else if (way == Way.Value)
                    Values.Add(at);
                else if (way == Way.Safe)
                    Safe.Add(at);
            }
        }

        /// <summary>Whether a script asks for what it names so: "shop", "game.gift", or "game.offers()[0].left" for a member of something. Or whether it needs no question in this line: print(game.bonus or "none").</summary>
        public bool IsFine(string what, int line, IEnumerable<string> roots)
        {
            int dot = what.LastIndexOf('.');
            if (dot < 0)
                return AsksFor(what);
            Seen seen = See(
                roots.FirstOrDefault(r => Names(r).Contains(what.Substring(0, dot))),
                what.Substring(dot + 1)
            );
            return seen.Asks
                || seen.Safe.Concat(seen.Values).Any(at => At(at, "").Line == line)
                    && !seen.Uses.Any(at => At(at, "").Line == line);
        }

        bool AsksFor(string root)
        {
            return Find(Quoted(root) + @"\s+in\s+(?:globalThis|globals\s*\()").IsMatch(code)
                || Places(root).Any(m => !IsError(m, root) && WayOf(m) == Way.Ask);
        }

        // JavaScript and Python end at the bare name of a class that is not there, also in a question.
        bool IsError(Match m, string root)
        {
            return language != "lua"
                && m.Value == root
                && !Names(root, false).Contains(root)
                && !Find(@"\btypeof\s*\(?\s*$").IsMatch(Before(m));
        }

        // Where a script needs a class that is not there.
        IEnumerable<int> Needs(string root)
        {
            return Places(root)
                .Where(m => IsError(m, root) || WayOf(m) == Way.Use || WayOf(m) == Way.Value && !IsNamed(m, root))
                .Select(m => m.Groups["root"].Index);
        }

        // Where a class goes and this search does not follow: each place that has none of the plain forms.
        IEnumerable<int> Unseen(string root)
        {
            return Places(root)
                .Where(m =>
                    !Find("^(?:" + Dot + @"[\w$]|" + Bracket + @"[""'`][\w$]+[""'`]\s*\])").IsMatch(After(m))
                    && !IsNamed(m, root)
                    && WayOf(m) != Way.Ask
                    && WayOf(m) != Way.Safe
                    // const { gift } = game, "gift" in game, hasattr(game, "gift")
                    && !Find(@"\{[^{}.]*\}\s*=\s*$|[""'`][\w$]+[""'`]\s+in\s+(?:dir\s*\(\s*)?$").IsMatch(Before(m))
                    && !(
                        Find(@"\b(?:hasattr|getattr)\s*\(\s*$").IsMatch(Before(m))
                        && Find(@"^\s*,\s*[""']\w+[""']").IsMatch(After(m))
                    )
                )
                .Select(m => m.Groups["root"].Index)
                // globalThis["game"], _G[name], const { game } = globalThis
                .Concat(
                    Find(
                            @"(?<![\w$.])(?:globalThis|_G|globals\s*\(\s*\))\s*(?:\?\.\s*)?\[\s*(?![""'`](?!"
                                + Regex.Escape(root)
                                + @"[""'`]))|\}\s*=\s*globalThis(?!\s*[\w$.?])"
                        )
                        .Matches(code)
                        .Cast<Match>()
                        .Select(m => m.Index)
                );
        }

        // Each place where a script says the class or its own name for it, but for those that give the name to something: let game, { game: 1 }, play(game=1).
        IEnumerable<Match> Places(string root)
        {
            return Find(Of(Names(root)))
                .Matches(code)
                .Cast<Match>()
                .Where(m =>
                    !Find(@"\b(?:let|const|var|function|class|local)\s+(?:function\s+)?$").IsMatch(Before(m))
                    && !Find(@"^\s*=(?![=>])").IsMatch(After(m))
                    && (
                        language == "lua"
                        || !Find(@"^\s*\??\s*:").IsMatch(After(m))
                        || Find(@"\?[^?:;{}]*$|\b(?:if|elif|while|in|and|or|not)\b[^\n]*$").IsMatch(Before(m))
                    )
                    // { game() { } }
                    && !(
                        isPlain
                        && Find(@"[{};,]\s*$").IsMatch(Before(m))
                        && Find(@"^\s*\([^()]*\)\s*\{").IsMatch(After(m))
                    )
                );
        }

        readonly Dictionary<string, List<string>> names = new Dictionary<string, List<string>>();

        // The class and the names that the script has for it: const g = game. Nobody has more than ten, and from there on it is a place that this search does not follow.
        List<string> Names(string root, bool isWith = true)
        {
            if (!names.TryGetValue(root, out List<string> own))
            {
                names[root] = own = new List<string>();
                int before;
                do
                {
                    before = own.Count;
                    foreach (Match m in Find(Of(own.Append(root).ToList())).Matches(code))
                        if (
                            own.Count < 10
                            && Bound(m) is string to
                            && !own.Contains(to)
                            && !Find("^(?:" + Dot + "|" + Bracket + @"|\s*[(?])").IsMatch(After(m))
                        )
                            own.Add(to);
                } while (own.Count > before);
            }
            return isWith ? own.Append(root).ToList() : own;
        }

        bool IsNamed(Match m, string root)
        {
            return Bound(m) is string to && Names(root, false).Contains(to);
        }

        // The name that a script gives to what stands at this place, or null.
        string Bound(Match m)
        {
            Match to = Find(
                    isPlain ? @"(?<![\w$.])(?<to>[\w$]+)\s*(?::[^=;{}\n]*)?=\s*$"
                    : language == "lua" ? @"(?:\blocal\s+|(?<![\w.:,{]\s*))\b(?<to>[A-Za-z_]\w*)\s*(?:<\w+>\s*)?=\s*$"
                    : @"(?:^|\n)[ \t]*(?<to>\w+)\s*(?::[^=\n]*)?=\s*$"
                )
                .Match(Before(m));
            return to.Success ? to.Groups["to"].Value : null;
        }

        // What a script does with what stands there.
        Way WayOf(Match m)
        {
            string before = Before(m),
                after = After(m);
            if (isPlain)
                return Find(@"^\s*(?:\?\.|\?\?)").IsMatch(after) ? Way.Safe
                    : Find(@"^\s*(?:!\s*)?(?:[(\[`]|\.(?!\.)|=(?![=>])|[-+*/]=|\+\+|--)").IsMatch(after)
                    || Find(@"(?:\bof|\bnew|\.\.\.|[}\]]\s*=)\s*$").IsMatch(before)
                        ? Way.Use
                    : Find(@"(?:!|\btypeof|\b(?:if|while|Boolean)\s*\(|&&|\|\|)[\s(]*$").IsMatch(before)
                    || Find(@"^\s*(?:&&|[!=]==?|\?)").IsMatch(after)
                        ? Way.Ask
                    : Find(@"^\s*\|\|").IsMatch(after) ? Way.Safe
                    : Way.Value;
            if (language == "lua")
                return Find(@"\bpcall\s*\(\s*$").IsMatch(before) ? Way.Safe
                    : Find(@"^\s*(?:[({""'\[<>*/%^+-]|[.:](?![.:])|\.\.|=(?!=))").IsMatch(after)
                    || Find(@"(?:\.\.|[#*/%^+<>-]|\bi?pairs\s*\(|\bin)\s*$").IsMatch(before)
                        ? Way.Use
                    : Find(@"\b(?:if|elseif|while|until|and|or|not|type)[\s(]*$").IsMatch(before)
                    || Find(@"^\s*(?:and\b|then\b|==|~=)").IsMatch(after)
                        ? Way.Ask
                    : Find(@"^\s*or\b").IsMatch(after) ? Way.Safe
                    : Way.Value;
            return Find(@"\b(?:if|elif|while|and|or|not)\s+$").IsMatch(before)
                || Find(@"^\s*(?:and\b|or\b|is\b|==|!=)").IsMatch(after)
                    ? Way.Ask
                : Find(@"^\s*[.(\[]").IsMatch(after) ? Way.Use
                : Way.Value;
        }

        // What a script does with a member of a class, and of anything when root is null.
        Seen See(string root, string name)
        {
            var r = new Seen();
            string of = root == null ? @"(?<=[\w$)\]])" : Of(Names(root)),
                quoted = Quoted(name);
            if (language != "lua")
                r.Asks = Find(quoted + @"\s+in\s+" + (root == null ? "" : @"(?:dir\s*\(\s*)?" + of)).IsMatch(code);
            // getattr(game, "gift") without a third word fails as game.gift does.
            if (isPython)
                foreach (
                    Match m in Find(
                            @"\b(?:(?<asks>hasattr)|getattr)\s*\(\s*"
                                + (root == null ? @"[^\n""']{0,99}" : of)
                                + @"\s*,\s*(?<name>"
                                + quoted
                                + @")\s*(?<asks>,)?"
                        )
                        .Matches(code)
                )
                    r.Add(m.Groups["asks"].Success ? Way.Ask : Way.Use, m.Groups["name"].Index);
            string member =
                of
                + "(?:"
                + Dot
                + "(?<name>"
                + Regex.Escape(name)
                + @")(?![\w$])|"
                + Bracket
                + "(?<name>"
                + quoted
                + @")\s*\])";
            foreach (Match m in Find(member).Matches(code))
            {
                // In Python the look itself fails.
                Way way = isPython ? Way.Use : WayOf(m);
                // if (hero.fly): of a thing without a name here, all that is no use is a question.
                if (root == null && way == Way.Value)
                    r.Asks = true;
                else if (way == Way.Value && Bound(m) is string local)
                    Follow(r, local, m.Index);
                else
                    r.Add(way, m.Groups["name"].Index);
            }
            // const { gift, pay: price, bonus = "none" } = game
            if (isPlain && root != null)
                foreach (Match m in Find(@"\{(?<all>[^{}]*)\}\s*=\s*" + of + @"(?!\s*[.\[(])").Matches(code))
                foreach (string one in m.Groups["all"].Value.Split(','))
                {
                    Match part = Find(@"^\s*(?:(?<rest>\.\.\.)|(?<name>[\w$]+)\s*(?::\s*(?<to>[\w$]+)\s*)?(?<or>=)?)")
                        .Match(one);
                    if (part.Groups["rest"].Success)
                        r.Uses.Add(m.Index);
                    else if (part.Groups["name"].Value == name && !part.Groups["or"].Success)
                        Follow(r, part.Groups[part.Groups["to"].Success ? "to" : "name"].Value, m.Index);
                }
            return r;
        }

        // What a script does with its own name for a member: const gift = game.gift.
        void Follow(Seen to, string local, int at)
        {
            if (!to.Names.Add(local))
                return;
            if (to.Names.Count > 10)
            {
                to.Uses.Add(at);
                return;
            }
            foreach (Match m in Find(Of(new List<string> { local })).Matches(code))
                // Not where it gets its value, and no key of the same name.
                if (
                    !Find(@"^\s*(?:<\w+>\s*)?(?::[^=;,(){}\n]{0,99})?=(?![=>])|^[^{};]*\}\s*=(?![=>])")
                        .IsMatch(After(m)) && !(isPlain && Find(@"^\s*:").IsMatch(After(m)))
                )
                    to.Add(WayOf(m), m.Index);
        }

        // The script has a thing of its own with the name of the class, and it is not the class.
        bool IsOwn(string root)
        {
            return Find(
                        isPlain ? @"\b(?:let|const|var|function|class)\s+" + Regex.Escape(root) + @"(?![\w$])"
                        : language == "lua" ? @"\blocal\s+(?:function\s+)?" + Regex.Escape(root) + @"\b"
                        : @"(?m)^\s*" + Regex.Escape(root) + @"\s*=(?!=)"
                    )
                    .Matches(code)
                    .Count > (Names(root, false).Contains(root) ? 1 : 0);
        }

        // ---- parts of patterns

        // One dot before a name is that of another object, and two are those of "a" .. game.bonus or ...game.offers.
        static string Of(List<string> names)
        {
            return @"(?<![\w$:""'`]|(?<!\.)\.)(?:globalThis\s*(?:\?\.|\.)\s*|_G\s*\.\s*)?(?<root>"
                + string.Join("|", names.Select(Regex.Escape))
                + @")(?![\w$""'`])";
        }

        static string Quoted(string name)
        {
            return @"[""'`]" + Regex.Escape(name) + @"[""'`]";
        }

        string Dot
        {
            get
            {
                return isPlain ? @"\s*!?\s*(?:\?\.|\.)\s*"
                    : language == "lua" ? @"\s*(?:\.(?!\.)|:(?!:))\s*"
                    : @"\s*\.\s*";
            }
        }

        const string Bracket = @"\s*(?:!\s*)?(?:\?\.\s*)?\[\s*";

        // A line before and behind a place is enough for what these patterns ask.
        const int Near = 100;

        string Before(Match m)
        {
            int from = Math.Max(0, m.Index - Near);
            return code.Substring(from, m.Index - from);
        }

        string After(Match m)
        {
            int at = m.Index + m.Length;
            return code.Substring(at, Math.Min(Near, code.Length - at));
        }

        readonly Dictionary<string, Regex> patterns = new Dictionary<string, Regex>();

        // A long comment is as many blanks here. No pattern goes over all of them again from each, so the time grows with the length of the script and no faster.
        Regex Find(string pattern)
        {
            if (!patterns.TryGetValue(pattern, out Regex r))
                patterns[pattern] = r = new Regex(pattern.Replace(@"\s*", @"\s{0,99}").Replace(@"\s+", @"\s{1,99}"));
            return r;
        }

        const string Common =
            " at concat copyWithin entries every fill filter find findIndex findLast flat flatMap forEach includes indexOf join keys lastIndexOf map pop push reduce reverse shift slice some sort splice unshift values"
            + " charAt charCodeAt endsWith match matchAll normalize padEnd padStart repeat replace replaceAll search split startsWith substring toLowerCase toUpperCase trim add clear delete get has set then catch finally"
            + " call apply bind toString toFixed log warn error"
            + " byte char format gmatch gsub len lower rep sub upper insert remove unpack"
            + " append extend index count items update strip title capitalize encode decode ";

        // A name that JavaScript, Lua or Python have, or that the script itself gives to something.
        bool IsCommon(string name)
        {
            string n = Regex.Escape(name);
            return Common.Contains(" " + name + " ")
                || Find(
                        @"(?m)(?:\bfunction\s+(?:\w+[.:])?|\bdef\s+|[{,;}\n]\s*(?:async\s+)?)"
                            + n
                            + @"\s*\([^\n]{0,200}\)\s*(?:[:{][^\n]{0,200})?$"
                    )
                    .IsMatch(code)
                || Find(@"(?<![\w$])" + n + @"\s*:|[.\]]" + n + @"\s*=(?!=)|[{,]\s*" + n + @"\s*=(?!=)").IsMatch(code);
        }

        /// <summary>The script with blanks in place of its comments and of what is in its texts, so that each letter stays where it is. A text that is one name stays, for it can be that of a member, and so does what a text of JavaScript or Python calculates, `${...}` and f"{...}".</summary>
        string Code()
        {
            var r = new StringBuilder(text);
            // How deep the braces were where a text goes on behind its }.
            var open = new Stack<(int Depth, string End, int At)>();
            int depth = 0;
            Action<int, int> blank = (from, to) =>
            {
                for (int k = from; k < to && k < r.Length; k++)
                    if (r[k] != '\n' && r[k] != '\r')
                        r[k] = ' ';
            };
            Func<int, string, bool> at = (i, what) => string.CompareOrdinal(text, i, what, 0, what.Length) == 0;
            // From behind the first quote to the last one, or to a part that calculates.
            Func<int, string, bool, int> skip = (i, end, calculates) =>
            {
                int from = i;
                while (i < text.Length && !at(i, end))
                {
                    if (end.Length == 1 && end != "`" && text[i] == '\n')
                        break;
                    // f"{{" is a brace.
                    if (calculates && isPython && at(i, "{{"))
                    {
                        i += 2;
                        continue;
                    }
                    if (calculates && (isPlain ? at(i, "${") : text[i] == '{'))
                    {
                        blank(from, i);
                        open.Push((depth++, end, i));
                        return i + (isPlain ? 2 : 1);
                    }
                    i += text[i] == '\\' && !end.StartsWith("]", StringComparison.Ordinal) ? 2 : 1;
                }
                i = Math.Min(i, text.Length);
                if (!at(i, end) && lost < 0)
                    lost = Math.Max(0, from - 1);
                string what = text.Substring(from, i - from);
                texts.Add((from, what));
                if (end[0] == ']' || text[from - 1] != end[0] || !Regex.IsMatch(what, @"^[\w$]+$"))
                    blank(from, i);
                return Math.Min(i + end.Length, text.Length);
            };
            // f"", and rf"" in any order.
            Func<int, bool> calculatesAt = i =>
                Regex.IsMatch(text.Substring(Math.Max(0, i - 3), Math.Min(3, i)), @"(?<!\w)(?:[fF][rR]?|[rR][fF])$");
            for (int i = 0; i < text.Length; )
            {
                char c = text[i];
                if (isPlain && (at(i, "//") || at(i, "/*")) || language == "lua" && at(i, "--") || isPython && c == '#')
                {
                    Match longOne =
                        language == "lua"
                            ? Regex.Match(text.Substring(i, Math.Min(12, text.Length - i)), @"^--\[(=*)\[")
                            : Match.Empty;
                    string end =
                        at(i, "/*") && isPlain ? "*/"
                        : longOne.Success ? "]" + longOne.Groups[1].Value + "]"
                        : "\n";
                    int to = text.IndexOf(
                        end,
                        i + 2 > text.Length ? text.Length : i + (c == '#' ? 1 : 2),
                        StringComparison.Ordinal
                    );
                    if (to < 0 && end != "\n" && lost < 0)
                        lost = i;
                    to = to < 0 ? text.Length : to + (end == "\n" ? 0 : end.Length);
                    blank(i, to);
                    i = to;
                }
                else if (
                    language == "lua"
                    && c == '['
                    && Regex.Match(text.Substring(i, Math.Min(12, text.Length - i)), @"^\[(=*)\[")
                        is { Success: true } start
                )
                    i = skip(i + start.Length, "]" + start.Groups[1].Value + "]", false);
                else if (isPython && (at(i, "\"\"\"") || at(i, "'''")))
                    i = skip(i + 3, text.Substring(i, 3), calculatesAt(i));
                else if (c == '"' || c == '\'')
                    i = skip(i + 1, c + "", isPython && calculatesAt(i));
                else if (isPlain && c == '`')
                    i = skip(i + 1, "`", true);
                // A regular expression: a / where a value begins.
                else if (isPlain && c == '/' && IsPattern(r, i))
                {
                    int k = i + 1;
                    for (bool isSet = false; k < text.Length && text[k] != '\n' && (text[k] != '/' || isSet); k++)
                        if (text[k] == '\\')
                            k++;
                        else if (text[k] == '[' || text[k] == ']')
                            isSet = text[k] == '[';
                    blank(i + 1, k);
                    i = Math.Min(k + 1, text.Length);
                }
                else
                {
                    if (c == '{')
                        depth++;
                    else if (c == '}')
                    {
                        depth--;
                        if (open.Count > 0 && open.Peek().Depth == depth)
                        {
                            i = skip(i + 1, open.Pop().End, true);
                            continue;
                        }
                    }
                    i++;
                }
            }
            if (open.Count > 0 && lost < 0)
                lost = open.Peek().At;
            return r.ToString();
        }

        // Whether a / begins a regular expression and divides nothing: by what stands before it.
        static bool IsPattern(StringBuilder code, int at)
        {
            int i = at - 1;
            while (i >= 0 && char.IsWhiteSpace(code[i]))
                i--;
            if (i < 0)
                return true;
            if (code[i] == ')')
            {
                // if (a) /b/.test(c)
                for (int depth = 0; i >= Math.Max(0, at - 200); i--)
                    if (code[i] == ')')
                        depth++;
                    else if (code[i] == '(' && --depth == 0)
                        break;
                i = Math.Max(i, 0);
                return Regex.IsMatch(
                    code.ToString(Math.Max(0, i - 20), i - Math.Max(0, i - 20)),
                    @"\b(?:if|while|for)\s*$"
                );
            }
            return Regex.IsMatch(
                code.ToString(Math.Max(0, i - 11), i + 1 - Math.Max(0, i - 11)),
                @"(?:[(,=:\[!&|?{};*%^~<>]|(?<!\+)\+|(?<!-)-|(?<![\w$.])(?:return|typeof|case|in|of|else|do|void|throw|new|delete|await|yield))$"
            );
        }
    }
}
