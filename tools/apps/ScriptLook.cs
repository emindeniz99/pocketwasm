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
    /// It takes a script for right that asks for a name once, wherever that is: `if (game.gift)`, `game.gift?.(5)`, `if game.gift then`, `hasattr(game, "gift")`.
    /// It knows no types. So it finds a method of an object by its name alone, sees no arguments, no property of an object, and no name that a script puts together while it runs.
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

        public ScriptLook(string language, string text)
        {
            this.language = language;
            this.text = text;
            isPlain = language == "js" || language == "ts";
            isPython = language == "py";
            code = Code();
        }

        /// <summary>What a script uses of one class, and an app lacks.</summary>
        /// <param name="apps">What the class has in each app.</param>
        public List<Problem> Look(List<AppApi> apps, string app)
        {
            var r = new List<Problem>();
            ScriptApi all = ScriptAges.Join(apps),
                own = apps.First(a => a.Version == app).Api;
            if (all == null || IsOwn(all.Name))
                return r;
            if (own == null)
            {
                if (!AsksFor(all.Name))
                    foreach (Match m in Regex.Matches(code, Begin(all.Name) + @"(?![\w$]|\s*:)"))
                        r.Add(At(m.Index, Lacks(null, all.Name), all.Name));
                return r;
            }
            foreach (ScriptMember m in all.Members.Where(m => own.Members.All(x => x.Name != m.Name)))
            foreach (int at in Uses(Begin(all.Name), m.Name))
                r.Add(At(at, Lacks(all.Name, m.Name), m.Name));
            // A name that no app has is a wrong one. Lua and Python have none of their own there, and JavaScript has these.
            var names = new HashSet<string>(
                all.Members.Select(m => m.Name).Concat(new[] { "constructor", "hasOwnProperty", "toString", "valueOf" })
            );
            foreach (Match m in Regex.Matches(code, Begin(all.Name) + Dot + @"(?<name>[A-Za-z_]\w*)(?=\s*\()"))
                if (
                    !names.Contains(m.Groups["name"].Value)
                    && !m.Groups["name"].Value.StartsWith("__", StringComparison.Ordinal)
                )
                    foreach (
                        int at in Uses(Begin(all.Name), m.Groups["name"].Value)
                            .Where(at => at == m.Groups["name"].Index)
                    )
                        r.Add(At(at, "no app has " + all.Name + "." + m.Groups["name"].Value + ". Is the name right?"));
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
                if (!IsCommon(m.Name))
                    foreach (int at in Uses(@"[\w$)\]]", m.Name))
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
        public List<Problem> Cases(ScriptApi all, ScriptApi own)
        {
            var r = new List<Problem>();
            var has = new HashSet<string>(own.Types.SelectMany(t => t.Members).Concat(own.Members).Select(m => m.Name));
            if (
                all
                    .Members.Concat(all.Types.Where(t => t.Kind == ScriptKind.Object).SelectMany(t => t.Members))
                    .Any(m => !has.Contains(m.Name) && AsksForMember(m.Name))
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

        Problem At(int at, string what, string name = null)
        {
            return new Problem
            {
                Line = text.Take(at).Count(c => c == '\n') + 1,
                Column = at - (at == 0 ? -1 : text.LastIndexOf('\n', at - 1)),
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

        // ---- what a script asks for

        /// <summary>Whether a script asks for a member somewhere, of whatever it is.</summary>
        public bool AsksForMember(string name)
        {
            Uses(@"[\w$)\]]", name, out bool asks);
            return asks;
        }

        /// <summary>Whether a script asks for a class.</summary>
        public bool AsksFor(string root)
        {
            string name = Regex.Escape(root);
            return isPlain
                    ? Regex.IsMatch(code, @"\bglobalThis\s*(?:\?\.|\.)\s*" + name + @"\b|\btypeof\s+" + name + @"\b")
                : isPython ? texts.Any(x => x.Text == root) && Regex.IsMatch(code, @"\bin\s+globals\b")
                : Regex.IsMatch(code, Begin(root) + @"\b(?!\s*[.:\[(=])");
        }

        static string Begin(string root)
        {
            return @"(?<![\w$.:])" + Regex.Escape(root);
        }

        string Dot
        {
            get
            {
                return isPlain ? @"\s*!?\s*(?:\?\.|\.)\s*"
                    : language == "lua" ? @"\s*[.:]\s*"
                    : @"\s*\.\s*";
            }
        }

        List<int> Uses(string before, string name)
        {
            List<int> r = Uses(before, name, out bool asks);
            return asks ? new List<int>() : r;
        }

        // Where a script uses a member, and whether it asks for it.
        List<int> Uses(string before, string name, out bool asks)
        {
            // What follows a use. Everything else looks at the thing itself, and that is a question.
            string use =
                isPlain ? @"\s*(?:!\s*)?(?:\(|\.(?!\.)|\[|=(?![=>])|[-+*/]=|\+\+|--)"
                : language == "lua" ? @"\s*(?:\(|\{|""|'|\[|[.:](?!\.)|=(?!=))"
                // In Python the look itself fails.
                : "";
            var uses = new List<int>();
            asks =
                texts.Any(x => x.Text == name)
                && Regex.IsMatch(code, isPlain ? @"[""']\s+in\s" : @"\b(?:hasattr|getattr)\s*\(|[""']\s+in\s");
            foreach (Match m in Regex.Matches(code, before + Dot + @"(?<name>" + Regex.Escape(name) + @")(?![\w$])"))
            {
                Group found = m.Groups["name"];
                if (Regex.IsMatch(code.Substring(found.Index + found.Length), "^" + use))
                    uses.Add(found.Index);
                else
                    asks = true;
            }
            return uses;
        }

        // The script has a thing of its own with the name of the class.
        bool IsOwn(string root)
        {
            string name = Regex.Escape(root);
            return Regex.IsMatch(
                code,
                isPlain ? @"\b(?:let|const|var|function|class)\s+" + name + @"\b"
                    : language == "lua" ? @"\blocal\s+" + name + @"\b"
                    : @"(?m)^\s*" + name + @"\s*=(?!=)"
            );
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
                || Regex.IsMatch(
                    code,
                    @"(?m)(?:\bfunction\s+(?:\w+[.:])*|\bdef\s+|[{,;}\n]\s*(?:async\s+)?)"
                        + n
                        + @"\s*\(.*\)\s*(?:[:{].*)?$"
                )
                || Regex.IsMatch(code, @"(?<![\w$])" + n + @"\s*:|[.\]]" + n + @"\s*=(?!=)|[{,]\s*" + n + @"\s*=(?!=)");
        }

        /// <summary>The script with blanks in place of its comments and of what is in its texts, so that each letter stays where it is. What a text of JavaScript or Python calculates, `${...}` and f"{...}", stays.</summary>
        string Code()
        {
            var r = new StringBuilder(text);
            // How deep the braces were where a text goes on behind its }.
            var open = new Stack<(int Depth, string End)>();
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
                    if (calculates && (isPlain ? at(i, "${") : text[i] == '{'))
                    {
                        blank(from, i);
                        open.Push((depth++, end));
                        return i + (isPlain ? 2 : 1);
                    }
                    i += text[i] == '\\' && !end.StartsWith("]", StringComparison.Ordinal) ? 2 : 1;
                }
                i = Math.Min(i, text.Length);
                texts.Add((from, text.Substring(from, i - from)));
                blank(from, i);
                return Math.Min(i + end.Length, text.Length);
            };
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
                    i = skip(i + 3, text.Substring(i, 3), i > 0 && (text[i - 1] == 'f' || text[i - 1] == 'F'));
                else if (c == '"' || c == '\'')
                    i = skip(i + 1, c + "", isPython && i > 0 && (text[i - 1] == 'f' || text[i - 1] == 'F'));
                else if (isPlain && c == '`')
                    i = skip(i + 1, "`", true);
                // A regular expression: a / where a value begins.
                else if (
                    isPlain
                    && c == '/'
                    && Regex.IsMatch(
                        r.ToString(Math.Max(0, i - 12), i - Math.Max(0, i - 12)),
                        @"(?:^|[(,=:\[!&|?{};+\n]|\breturn)\s*$"
                    )
                )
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
            return r.ToString();
        }
    }
}
