using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

// The generator makes these files for the app of today. Unity's editor and tools/apps compile this file too, and make them for apps of different ages. So it knows nothing of the compiler, and both write the same.
namespace PocketWasm.Guests.Generator
{
    enum ScriptUse
    {
        Get,
        Set,
        Both,
        Call,
        Field,
        Case,
    }

    enum ScriptKind
    {
        Enum,
        Struct,
        Object,
    }

    /// <summary>A type where something uses it: "s32", "string", "bytes", "list" and "option" with what is in them, or the name of a type of the game.</summary>
    sealed class TypeUse
    {
        public string Word;
        public bool IsNamed;
        public TypeUse Of;

        public bool IsOption
        {
            get { return Word == "option" && !IsNamed; }
        }

        public bool IsList
        {
            get { return Word == "list" && !IsNamed; }
        }

        // A type of the game can be called as one of ours is.
        public override string ToString()
        {
            return IsNamed ? "@" + Word
                : Of != null ? Word + "<" + Of + ">"
                : Word;
        }

        public static TypeUse Parse(string text)
        {
            if (text.StartsWith("@", StringComparison.Ordinal))
                return new TypeUse { Word = text.Substring(1), IsNamed = true };
            int at = text.IndexOf('<');
            return at < 0
                ? new TypeUse { Word = text }
                : new TypeUse
                {
                    Word = text.Substring(0, at),
                    Of = Parse(text.Substring(at + 1, text.Length - at - 2)),
                };
        }
    }

    sealed class ScriptArgument
    {
        public string Name;
        public TypeUse Type;
        public bool CanLeaveOut;
    }

    /// <summary>A property, a method, a field of a struct or a case of an enum.</summary>
    sealed class ScriptMember
    {
        public ScriptUse Use;
        public string Name;
        public TypeUse Type; // of a method what it gives, or null
        public List<ScriptArgument> Arguments = new List<ScriptArgument>();
        public bool IsLater,
            CanFail;
        public string[] Said = new string[0];

        /// <summary>What [Since] says in C#, or null.</summary>
        public string Since;

        public Age Age = Age.OfAll;
    }

    /// <summary>What there is to know when apps of different ages are out. ScriptAges finds it, and the generator knows one app only.</summary>
    sealed class Age
    {
        /// <summary>Some app that counts lacks it.</summary>
        public readonly bool MayMiss;

        /// <summary>The first app that has it, when one before lacks it. The last one, when the newest lacks it.</summary>
        public readonly string From,
            Until;

        public Age(bool mayMiss, string from, string until)
        {
            MayMiss = mayMiss;
            From = from;
            Until = until;
        }

        public static readonly Age OfAll = new Age(false, null, null);

        public bool IsOfAll
        {
            get { return !MayMiss && From == null && Until == null; }
        }
    }

    /// <summary>A struct, a class or an enum of the game, as scripts know it.</summary>
    sealed class ScriptType
    {
        public ScriptKind Kind;
        public string Name;
        public List<ScriptMember> Members = new List<ScriptMember>();
        public string[] Said = new string[0];

        /// <summary>An enum that another file has too: each use writes its cases, for TypeScript takes no type twice.</summary>
        public bool IsShared;
    }

    /// <summary>All that scripts can use of a class that they begin with. As a text it is the file NAME.scripts.txt, which stays for each app that is out. The .wit file would not do: it does not say what is a property, which arguments can be left out, and how a script writes the names.</summary>
    sealed class ScriptApi
    {
        public const string End = ".scripts.txt";

        public string Name,
            Class;
        public string[] Said = new string[0];
        public string Since;
        public List<ScriptMember> Members = new List<ScriptMember>();
        public List<ScriptType> Types = new List<ScriptType>();

        public Age Age = Age.OfAll;

        public override string ToString()
        {
            var r = new StringBuilder(
                "# Made from "
                    + Class
                    + " in C#. Change it there. What scripts can use of "
                    + Name
                    + ", for the files for apps of different ages.\n"
            );
            Write(r, "", Said);
            r.Append("game ").Append(Name).Append(": ").Append(Class).Append(Flags(false, false, Since)).Append('\n');
            Write(r, Members);
            foreach (ScriptType t in Types)
            {
                Write(r, "", t.Said);
                r.Append(t.Kind.ToString().ToLowerInvariant())
                    .Append(' ')
                    .Append(t.Name)
                    .Append(t.IsShared ? "; shared" : "")
                    .Append('\n');
                Write(r, t.Members);
            }
            return r.ToString();
        }

        static void Write(StringBuilder r, string before, string[] said)
        {
            foreach (string one in said)
                r.Append(before).Append("/// ").Append(one).Append('\n');
        }

        static void Write(StringBuilder r, List<ScriptMember> members)
        {
            foreach (ScriptMember m in members)
            {
                Write(r, "    ", m.Said);
                r.Append("    ").Append(m.Use.ToString().ToLowerInvariant()).Append(' ').Append(m.Name);
                if (m.Use == ScriptUse.Call)
                    r.Append('(')
                        .Append(
                            string.Join(
                                ", ",
                                m.Arguments.Select(a => a.Name + (a.CanLeaveOut ? "?" : "") + ": " + a.Type)
                            )
                        )
                        .Append(')');
                if (m.Type != null)
                    r.Append(": ").Append(m.Type);
                r.Append(Flags(m.IsLater, m.CanFail, m.Since)).Append('\n');
            }
        }

        static string Flags(bool isLater, bool canFail, string since)
        {
            return (isLater ? "; later" : "")
                + (canFail ? "; can fail" : "")
                + (since != null ? "; since " + since : "");
        }

        /// <exception cref="FormatException">It is no such file, and the message says which line.</exception>
        public static ScriptApi Parse(string text)
        {
            var api = new ScriptApi();
            var said = new List<string>();
            List<ScriptMember> to = null;
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line == "" || line[0] == '#')
                    continue;
                if (line.StartsWith("///", StringComparison.Ordinal))
                {
                    said.Add(line.Substring(3).Trim());
                    continue;
                }
                try
                {
                    string[] flags = line.Split(new[] { "; " }, StringSplitOptions.None);
                    int blank = flags[0].IndexOf(' ');
                    string word = flags[0].Substring(0, blank),
                        rest = flags[0].Substring(blank + 1),
                        since = flags
                            .Skip(1)
                            .Where(f => f.StartsWith("since ", StringComparison.Ordinal))
                            .Select(f => f.Substring(6))
                            .FirstOrDefault();
                    if (word == "game")
                    {
                        int colon = rest.IndexOf(": ", StringComparison.Ordinal);
                        api.Name = rest.Substring(0, colon);
                        // It becomes the name of a file.
                        if (api.Name == "" || !api.Name.All(c => char.IsLetterOrDigit(c) || c == '_'))
                            throw new ArgumentException();
                        api.Class = rest.Substring(colon + 2);
                        api.Said = said.ToArray();
                        api.Since = since;
                        to = api.Members;
                    }
                    else if (word == "enum" || word == "struct" || word == "object")
                    {
                        var type = new ScriptType
                        {
                            Kind =
                                word == "enum" ? ScriptKind.Enum
                                : word == "struct" ? ScriptKind.Struct
                                : ScriptKind.Object,
                            Name = rest,
                            Said = said.ToArray(),
                            IsShared = flags.Contains("shared"),
                        };
                        api.Types.Add(type);
                        to = type.Members;
                    }
                    else
                        to.Add(MemberOf(word, rest, flags, since, said.ToArray()));
                }
                catch (Exception e) when (!(e is FormatException))
                {
                    throw new FormatException("line " + (i + 1) + " is none of such a file: " + line);
                }
                said.Clear();
            }
            if (api.Name == null)
                throw new FormatException("the file has no line that begins with \"game\"");
            return api;
        }

        static ScriptMember MemberOf(string word, string rest, string[] flags, string since, string[] said)
        {
            var m = new ScriptMember
            {
                Use = (ScriptUse)Enum.Parse(typeof(ScriptUse), char.ToUpperInvariant(word[0]) + word.Substring(1)),
                IsLater = flags.Contains("later"),
                CanFail = flags.Contains("can fail"),
                Since = since,
                Said = said,
            };
            if (m.Use == ScriptUse.Call)
            {
                int open = rest.IndexOf('('),
                    close = rest.IndexOf(')');
                m.Name = rest.Substring(0, open);
                foreach (
                    string a in rest.Substring(open + 1, close - open - 1)
                        .Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries)
                )
                {
                    int colon = a.IndexOf(": ", StringComparison.Ordinal);
                    string name = a.Substring(0, colon);
                    m.Arguments.Add(
                        new ScriptArgument
                        {
                            Name = name.TrimEnd('?'),
                            CanLeaveOut = name.EndsWith("?", StringComparison.Ordinal),
                            Type = TypeUse.Parse(a.Substring(colon + 2)),
                        }
                    );
                }
                rest = rest.Substring(close + 1);
                m.Type = rest == "" ? null : TypeUse.Parse(rest.Substring(2));
            }
            else if (m.Use == ScriptUse.Case)
                m.Name = rest;
            else
            {
                int colon = rest.IndexOf(": ", StringComparison.Ordinal);
                m.Name = rest.Substring(0, colon);
                m.Type = TypeUse.Parse(rest.Substring(colon + 2));
            }
            return m;
        }
    }

    /// <summary>The files that tell an editor for code what a script can use: name.d.ts for JavaScript and TypeScript, name.d.lua for LuaLS, name.pyi for pyright.</summary>
    sealed class ScriptTypes
    {
        readonly ScriptApi api;
        readonly StringBuilder text = new StringBuilder();

        ScriptTypes(ScriptApi api)
        {
            this.api = api;
        }

        public static string TypeScript(ScriptApi api)
        {
            var one = new ScriptTypes(api);
            one.TypeScript();
            return one.text.ToString();
        }

        public static string Lua(ScriptApi api)
        {
            var one = new ScriptTypes(api);
            one.Lua();
            return one.text.ToString();
        }

        public static string Python(ScriptApi api)
        {
            var one = new ScriptTypes(api);
            one.Python();
            return one.text.ToString();
        }

        /// <summary>Whether a file with this text is from here. Nobody writes over another one. GuestFiles.Write looks in the same way.</summary>
        public static bool IsMade(string text)
        {
            return text.Trim() == ""
                || text.Split(new[] { '\n' }, 5)
                    .Take(4)
                    .Any(l => l.Contains("Made from ") && l.Contains(" in C#. Change it there."));
        }

        void Line(string line)
        {
            text.Append(line).Append('\n');
        }

        ScriptType TypeOf(TypeUse t)
        {
            return api.Types.First(x => x.Name == t.Word);
        }

        /// <summary>Whether JavaScript, TypeScript or Lua have something of this name for all scripts, or no file for Python can have it.</summary>
        public static bool IsTaken(string name)
        {
            return ScriptWords.Contains(name) || LuaWords.Contains(name) || Globals.Contains(name);
        }

        static readonly HashSet<string> Globals = new HashSet<string>(
            (
                "undefined NaN Infinity globalThis console Object Function Array Number Boolean String Symbol BigInt Math JSON Date RegExp Error EvalError RangeError ReferenceError SyntaxError TypeError URIError AggregateError "
                + "Promise Proxy Reflect Map Set WeakMap WeakSet WeakRef FinalizationRegistry Iterator Generator ArrayBuffer SharedArrayBuffer Atomics DataView Int8Array Uint8Array Uint8ClampedArray Int16Array Uint16Array "
                + "Int32Array Uint32Array Float16Array Float32Array Float64Array BigInt64Array BigUint64Array Intl Record Partial Required Readonly Pick Omit Exclude Extract Parameters ReturnType Awaited "
                // What an editor knows beside, when no tsconfig.json says that there is no browser.
                + "Text Node Event Range Image Element Document Window Location History Screen Animation Audio Option Selection Request Response File Blob Worker Notification Storage Lock Plugin Comment Cache Gamepad Touch Path2D "
                + "None True False GameError "
                + "string table math utf8 coroutine print pairs ipairs next select type tostring tonumber error assert pcall xpcall load require"
            ).Split(' ')
        );

        // ---- apps of different ages

        // What an editor shows above a member, with what is to know of older and newer apps. ask: the question in this language.
        static string[] Said(ScriptMember m, string ask, bool isTagged)
        {
            return Said(m.Said, m.Age, m.Since, ask, isTagged);
        }

        static string[] Said(string[] said, Age age, string since, string ask, bool isTagged)
        {
            var r = new List<string>(said);
            if (age.MayMiss)
                r.Add("Not every app has it" + (ask == null ? "." : ". Ask first: " + ask));
            since = age.From ?? since;
            if (since != null)
                r.Add(isTagged ? "@since " + since : "Since app " + since + ".");
            if (age.Until != null)
                r.Add((isTagged ? "@deprecated " : "") + "The last app that has it is " + age.Until + ".");
            return r.ToArray();
        }

        // ---- TypeScript

        static readonly HashSet<string> ScriptWords = new HashSet<string>(
            "function var let with yield await arguments eval delete export import instanceof debugger super extends package implements in new typeof default this class enum null void case switch for if else do while return try catch finally throw break continue const true false static interface private protected public".Split(
                ' '
            )
        );

        void TypeScript()
        {
            Line("// Made from " + api.Class + " in C#. Change it there.");
            foreach (ScriptType t in api.Types)
            {
                if (t.Kind == ScriptKind.Enum && t.IsShared)
                    continue;
                if (t.Kind == ScriptKind.Enum)
                {
                    Comment("", t.Said.Concat(Ages(t)).ToArray());
                    Line("type " + t.Name + " = " + Cases(t) + ";");
                    Line("");
                    continue;
                }
                Comment("", t.Said);
                Line("interface " + t.Name + " {");
                if (t.Kind == ScriptKind.Struct)
                    foreach (ScriptMember f in t.Members)
                    {
                        Comment("\t", Said(f, null, true));
                        Line(
                            "\t"
                                + f.Name
                                + (f.Type.IsOption || f.Age.MayMiss ? "?" : "")
                                + ": "
                                + ScriptOf(f.Type)
                                + ";"
                        );
                    }
                else
                    Members(t.Members, char.ToLowerInvariant(t.Name[0]) + t.Name.Substring(1));
                Line("}");
                Line("");
            }
            Comment("", Said(api.Said, api.Age, api.Since, "if (typeof " + api.Name + " !== \"undefined\")", true));
            // Only a var can be missing for TypeScript.
            // Only what stands there as var can a script ask for with globalThis.shop.
            Line("declare " + (api.Age.IsOfAll ? "const " : "var ") + api.Name + ": {");
            Members(api.Members, api.Name);
            Line(api.Age.MayMiss ? "} | undefined;" : "};");
        }

        static string Cases(ScriptType t)
        {
            return string.Join(" | ", t.Members.Select(n => "\"" + n.Name + "\""));
        }

        // No language here can say that a case is missing, so the text above the enum does.
        static IEnumerable<string> Ages(ScriptType t)
        {
            foreach (ScriptMember one in t.Members)
                if (one.Age.Until != null)
                    yield return "\"" + one.Name + "\": the last app that has it is " + one.Age.Until + ".";
                else if ((one.Age.From ?? one.Since) != null)
                    yield return "\""
                        + one.Name
                        + "\": since app "
                        + (one.Age.From ?? one.Since)
                        + ". An older one takes it for an error.";
        }

        void Comment(string before, string[] said)
        {
            if (said.Length == 1)
                Line(before + "/** " + said[0].Replace("*/", "* /") + " */");
            else if (said.Length > 1)
            {
                Line(before + "/**");
                foreach (string one in said)
                    Line(before + " * " + one.Replace("*/", "* /"));
                Line(before + " */");
            }
        }

        // object: how a script calls what has these members, for the question.
        void Members(List<ScriptMember> members, string of)
        {
            foreach (ScriptMember m in members)
            {
                string[] said = Said(m, "if (" + of + "." + m.Name + ")", true);
                Comment(
                    "\t",
                    m.CanFail
                        ? said.Concat(new[] { "@throws an Error with the reason when it does not work" }).ToArray()
                        : said
                );
                string maybe = m.Age.MayMiss ? "?" : "";
                if (m.Use == ScriptUse.Get || m.Use == ScriptUse.Both)
                    Line(
                        "\t"
                            + (m.Use == ScriptUse.Both ? "" : "readonly ")
                            + m.Name
                            + maybe
                            + ": "
                            + ScriptOf(m.Type)
                            + ";"
                    );
                else if (m.Use == ScriptUse.Set)
                    Line(
                        m.Age.MayMiss
                            ? "\t" + m.Name + "?: " + ScriptOf(m.Type) + ";"
                            : "\tset " + m.Name + "(value: " + ScriptOf(m.Type) + ");"
                    );
                else
                {
                    string result = m.Type == null ? "void" : ScriptOf(m.Type);
                    Line(
                        "\t"
                            + m.Name
                            + maybe
                            + "("
                            + string.Join(
                                ", ",
                                m.Arguments.Select(a =>
                                    (ScriptWords.Contains(a.Name) ? a.Name + "_" : a.Name)
                                    + (a.CanLeaveOut ? "?" : "")
                                    + ": "
                                    + ScriptOf(a.Type)
                                )
                            )
                            + "): "
                            + (m.IsLater ? "Promise<" + result + ">" : result)
                            + ";"
                    );
                }
            }
        }

        string ScriptOf(TypeUse t)
        {
            if (t.IsNamed)
                return TypeOf(t).IsShared ? Cases(TypeOf(t)) : t.Word;
            switch (t.Word)
            {
                case "bool":
                    return "boolean";
                case "string":
                    return "string";
                case "bytes":
                    return "Uint8Array";
                case "list":
                    string one = ScriptOf(t.Of);
                    return (one.Contains(" ") ? "(" + one + ")" : one) + "[]";
                case "option":
                    return ScriptOf(t.Of) + " | null";
                case "s64":
                case "u64":
                    // Up to 2^53 it is a number.
                    return "number | bigint";
                default:
                    return "number";
            }
        }

        // ---- Lua, for the language server LuaLS

        static readonly HashSet<string> LuaWords = new HashSet<string>(
            "and break do else elseif end false for function global goto if in local nil not or repeat return then true until while".Split(
                ' '
            )
        );

        void Lua()
        {
            Line("---@meta");
            // Two files of one game can have the same types.
            Line("---@diagnostic disable: duplicate-doc-field, duplicate-set-field, duplicate-doc-alias");
            Line("-- Made from " + api.Class + " in C#. Change it there.");
            Line("");
            foreach (ScriptType t in api.Types)
            {
                if (t.Kind == ScriptKind.Enum && t.IsShared)
                    continue;
                foreach (string one in t.Kind == ScriptKind.Enum ? t.Said.Concat(Ages(t)) : t.Said)
                    Line("---" + one);
                if (t.Kind == ScriptKind.Enum)
                    Line("---@alias " + t.Name + " " + Cases(t));
                else if (t.Kind == ScriptKind.Struct)
                {
                    Line("---@class " + t.Name);
                    foreach (ScriptMember f in t.Members)
                        LuaField(f, null);
                }
                else
                    LuaClass(
                        t.Members,
                        t.Name,
                        "local " + t.Name,
                        t.Name + ":",
                        char.ToLowerInvariant(t.Name[0]) + t.Name.Substring(1)
                    );
                Line("");
            }
            foreach (string one in Said(api.Said, api.Age, api.Since, "if " + api.Name + " then", false))
                Line("---" + one);
            LuaClass(api.Members, api.Name + "lib", api.Name, api.Name + ".", api.Name);
        }

        static string LuaKey(string name)
        {
            return LuaWords.Contains(name) ? "[\"" + name + "\"]" : name;
        }

        void LuaField(ScriptMember m, string ask)
        {
            bool maybe = m.Type.IsOption;
            string[] said = Said(m, ask, false);
            Line(
                "---@field "
                    + LuaKey(m.Name)
                    + (maybe || m.Age.MayMiss ? "?" : "")
                    + " "
                    + LuaOf(maybe ? m.Type.Of : m.Type)
                    + (said.Length > 0 ? " " + string.Join(" ", said) : "")
            );
        }

        // A function that an app can lack is a field that can be nil. LuaLS says so when a script takes it into a variable of its own and calls that.
        void LuaMaybe(ScriptMember m, string self, string ask)
        {
            foreach (string one in Said(m, ask, false))
                Line("---" + one);
            if (m.CanFail)
                Line("---Raises an error with the reason when it does not work.");
            IEnumerable<string> arguments = m.Arguments.Select(a =>
                LuaName(a.Name)
                + (a.CanLeaveOut ? "?" : "")
                + ": "
                + LuaOf(a.CanLeaveOut && a.Type.IsOption ? a.Type.Of : a.Type)
            );
            string type =
                (m.IsLater ? "async " : "")
                + "fun("
                + string.Join(", ", self == null ? arguments : new[] { "self: " + self }.Concat(arguments))
                + ")";
            // Behind fun() without a result the language server takes the next comment for a part of this line.
            Line(
                "---@field " + LuaKey(m.Name) + "? " + (m.Type == null ? "(" + type + ")" : type + ": " + LuaOf(m.Type))
            );
        }

        void LuaClass(List<ScriptMember> members, string type, string variable, string before, string of)
        {
            bool isObject = before.EndsWith(":", StringComparison.Ordinal);
            Line("---@class " + type);
            foreach (ScriptMember m in members.Where(m => m.Use != ScriptUse.Call))
                LuaField(m, "if " + of + "." + m.Name + " then");
            foreach (ScriptMember m in members.Where(m => m.Use == ScriptUse.Call && m.Age.MayMiss))
                LuaMaybe(m, isObject ? type : null, "if " + of + "." + m.Name + " then");
            Line(variable + " = {}");
            foreach (ScriptMember m in members.Where(m => m.Use == ScriptUse.Call && !m.Age.MayMiss))
            {
                Line("");
                foreach (string one in Said(m, null, false))
                    Line("---" + one);
                if (m.CanFail)
                    Line("---Raises an error with the reason when it does not work.");
                if (m.IsLater)
                    Line("---@async");
                foreach (ScriptArgument a in m.Arguments)
                    Line(
                        "---@param "
                            + LuaName(a.Name)
                            + (a.CanLeaveOut ? "?" : "")
                            + " "
                            + LuaOf(a.Type.IsOption && a.CanLeaveOut ? a.Type.Of : a.Type)
                    );
                if (m.Type != null)
                    Line("---@return " + LuaOf(m.Type));
                string arguments = string.Join(", ", m.Arguments.Select(a => LuaName(a.Name)));
                // A word of Lua cannot stand behind a dot.
                Line(
                    LuaWords.Contains(m.Name)
                        ? before.Substring(0, before.Length - 1)
                            + "[\""
                            + m.Name
                            + "\"] = function("
                            + (isObject ? "self" + (arguments == "" ? "" : ", ") : "")
                            + arguments
                            + ") end"
                        : "function " + before + m.Name + "(" + arguments + ") end"
                );
            }
        }

        static string LuaName(string name)
        {
            return LuaWords.Contains(name) ? name + "_" : name;
        }

        string LuaOf(TypeUse t)
        {
            if (t.IsNamed)
                return TypeOf(t).IsShared ? Cases(TypeOf(t)) : t.Word;
            switch (t.Word)
            {
                case "bool":
                    return "boolean";
                case "f32":
                case "f64":
                    return "number";
                case "string":
                case "bytes":
                    return "string";
                case "list":
                    string one = LuaOf(t.Of);
                    return (one.EndsWith("?", StringComparison.Ordinal) || one.Contains(" ") ? "(" + one + ")" : one)
                        + "[]";
                case "option":
                    string some = LuaOf(t.Of);
                    return (some.Contains(" ") ? "(" + some + ")" : some) + "?";
                default:
                    return "integer";
            }
        }

        // ---- Python, for pyright, Pylance and mypy

        // As in plugins/guests/python/python.c, which gives them the same _.
        static readonly HashSet<string> PythonWords = new HashSet<string>(
            "False None True and as assert async await break class continue def del elif else except finally for from global if import in is lambda nonlocal not or pass raise return try while with yield".Split(
                ' '
            )
        );

        static readonly HashSet<string> PythonOwn = new HashSet<string>(
            "bool bytearray bytes float int list property str Exception".Split(' ')
        );

        static readonly HashSet<string> PythonTypes = new HashSet<string>(
            "Any Awaitable Coroutine Literal NotRequired Protocol Sequence TypeAlias TypedDict final".Split(' ')
        );

        // Something of the game has the name of a type: a method list would be what "list" means in its class.
        bool isHidden;

        // The names of the types in this file.
        HashSet<string> pythonNames;

        /// <summary>What __builtins__.pyi has, so that scripts in Python import nothing.</summary>
        public static string Builtins(IEnumerable<string> roots)
        {
            return "# Made from the classes of the game in C#. Change it there. Pylance and pyright read this for all scripts of the folder.\n"
                + string.Concat(roots.Select(r => "from " + PythonName(r) + " import *\n"));
        }

        public static string PythonName(string name)
        {
            return PythonWords.Contains(name) ? name + "_" : name;
        }

        string Py(string type)
        {
            return !isHidden ? type
                : PythonOwn.Contains(type) ? "builtins." + type
                : "typing." + type;
        }

        void Python()
        {
            pythonNames = new HashSet<string>(api.Types.Select(t => t.Name));
            isHidden = pythonNames
                .Concat(new[] { api.Name })
                .Concat(api.Members.Select(m => m.Name))
                .Concat(api.Types.Where(t => t.Kind != ScriptKind.Enum).SelectMany(t => t.Members.Select(m => m.Name)))
                .Any(n => PythonOwn.Contains(n) || PythonTypes.Contains(n));
            Line(
                "# Made from "
                    + api.Class
                    + " in C#. Change it there. The names of types are for annotations: scripts cannot use them in another way."
            );
            if (isHidden)
            {
                Line("import builtins");
                Line("import typing");
            }
            else
            {
                Line("from collections.abc import Awaitable, Coroutine, Sequence");
                Line("from typing import Any, Literal, NotRequired, Protocol, TypeAlias, TypedDict, final");
            }
            Line("");
            Line("class GameError(" + Py("Exception") + "):");
            Line("    \"\"\"The game says no.\"\"\"");
            Line("");
            Line(
                "def create_task[T](run: "
                    + Py("Coroutine")
                    + "["
                    + Py("Any")
                    + ", "
                    + Py("Any")
                    + ", T], /) -> "
                    + Py("Awaitable")
                    + "[T]:"
            );
            Line("    \"\"\"Lets it run beside this script. await gives its result.\"\"\"");
            foreach (ScriptType t in api.Types)
            {
                Line("");
                if (t.Kind == ScriptKind.Enum)
                {
                    Line(
                        t.Name
                            + ": "
                            + Py("TypeAlias")
                            + " = "
                            + Py("Literal")
                            + "["
                            + string.Join(", ", t.Members.Select(n => "\"" + n.Name + "\""))
                            + "]"
                    );
                    Doc("", t.Said.Concat(Ages(t)).ToArray());
                }
                else if (t.Kind == ScriptKind.Struct)
                    PythonRecord(t);
                else
                    PythonClass(t.Members, t.Name, t.Said, char.ToLowerInvariant(t.Name[0]) + t.Name.Substring(1));
            }
            Line("");
            string own = "_" + char.ToUpperInvariant(api.Name[0]) + api.Name.Substring(1);
            while (pythonNames.Contains(own))
                own += "_";
            PythonClass(api.Members, own, new string[0], PythonName(api.Name));
            Line("");
            Line(PythonName(api.Name) + ": " + own);
            Doc("", Said(api.Said, api.Age, api.Since, "if \"" + PythonName(api.Name) + "\" in globals():", false));
        }

        // A record that a script makes as a dict.
        string DictOf(string type)
        {
            string name = type + "Dict";
            while (pythonNames.Contains(name))
                name += "_";
            return name;
        }

        bool Doc(string before, string[] said, string more = null)
        {
            if (more != null)
                said = said.Concat(new[] { more }).ToArray();
            if (said.Length == 0)
                return false;
            // Three quotes end the text, and of five the last three do.
            string all = string.Join("\n" + before, said).Replace("\\", "\\\\").Replace("\"\"", "\\\"\\\"");
            Line(before + "\"\"\"" + all + (all.EndsWith("\"", StringComparison.Ordinal) ? " " : "") + "\"\"\"");
            return true;
        }

        void PythonRecord(ScriptType t)
        {
            // Any object with these fields will do, such as one of a dataclass.
            Line("class " + t.Name + "(" + Py("Protocol") + "):");
            Doc("    ", t.Said);
            foreach (ScriptMember f in t.Members)
            {
                Line("    " + PythonName(f.Name) + ": " + PythonOf(f.Type, false));
                Doc("    ", Said(f, null, false));
            }
            if (t.Members.Count == 0)
                Line("    ...");
            Line("");
            string Field(ScriptMember f)
            {
                string of = PythonOf(f.Type, true);
                return f.Type.IsOption || f.Age.MayMiss ? Py("NotRequired") + "[" + of + "]" : of;
            }
            // In a dict a word of Python is a name like others, and only this form of a TypedDict can say so.
            if (t.Members.Any(f => PythonWords.Contains(f.Name)))
            {
                string name = DictOf(t.Name);
                Line(
                    name
                        + " = "
                        + Py("TypedDict")
                        + "(\""
                        + name
                        + "\", {"
                        + string.Join(", ", t.Members.Select(f => "\"" + f.Name + "\": " + Field(f)))
                        + "})"
                );
                return;
            }
            Line("class " + DictOf(t.Name) + "(" + Py("TypedDict") + "):");
            foreach (ScriptMember f in t.Members)
                Line("    " + f.Name + ": " + Field(f));
            if (t.Members.Count == 0)
                Line("    ...");
        }

        void PythonClass(List<ScriptMember> members, string type, string[] about, string of)
        {
            Line("@" + Py("final"));
            Line("class " + type + ":");
            if (!Doc("    ", about) && members.Count == 0)
                Line("    ...");
            foreach (ScriptMember m in members)
            {
                string name = PythonName(m.Name);
                string[] said = Said(m, "if hasattr(" + of + ", \"" + name + "\"):", false);
                if (m.Use == ScriptUse.Get || m.Use == ScriptUse.Both)
                {
                    string gives = PythonOf(m.Type, false),
                        takes = m.Use == ScriptUse.Get ? null : PythonOf(m.Type, true);
                    if (gives == takes)
                    {
                        Line("    " + name + ": " + gives);
                        Doc("    ", said);
                        continue;
                    }
                    Line("    @" + Py("property"));
                    Def("def " + name + "(self) -> " + gives, said, null);
                    if (takes != null)
                    {
                        Line("    @" + name + ".setter");
                        Def("def " + name + "(self, value: " + takes + ") -> None", new string[0], null);
                    }
                    continue;
                }
                if (m.Use == ScriptUse.Set)
                {
                    Line("    " + name + ": " + PythonOf(m.Type, true));
                    Doc("    ", said);
                    continue;
                }
                string arguments = string.Join(
                    "",
                    m.Arguments.Select(a =>
                        ", "
                        + (a.Name == "self" ? "self_" : PythonName(a.Name))
                        + ": "
                        + PythonOf(a.Type, true)
                        + (a.CanLeaveOut ? " = ..." : "")
                    )
                );
                Def(
                    (m.IsLater ? "async " : "")
                        + "def "
                        + name
                        + "(self"
                        + arguments
                        + ", /) -> "
                        + (m.Type == null ? "None" : PythonOf(m.Type, false)),
                    said,
                    m.CanFail ? "Raises GameError with the reason when it does not work." : null
                );
            }
        }

        void Def(string head, string[] said, string more)
        {
            bool isSaid = said.Length > 0 || more != null;
            Line("    " + head + (isSaid ? ":" : ": ..."));
            Doc("        ", said, more);
        }

        string PythonOf(TypeUse t, bool isArgument)
        {
            if (t.IsNamed)
                return TypeOf(t).Kind == ScriptKind.Struct && isArgument ? t.Word + " | " + DictOf(t.Word) : t.Word;
            switch (t.Word)
            {
                case "bool":
                    return Py("bool");
                case "f32":
                case "f64":
                    return Py("float");
                case "string":
                    return Py("str");
                case "bytes":
                    return isArgument ? Py("bytes") + " | " + Py("bytearray") : Py("bytes");
                case "list":
                    return Py(isArgument ? "Sequence" : "list") + "[" + PythonOf(t.Of, isArgument) + "]";
                case "option":
                    return PythonOf(t.Of, isArgument) + " | None";
                default:
                    return Py("int");
            }
        }
    }
}
