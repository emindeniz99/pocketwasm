using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;

namespace WasmCore.Guests.Generator
{
    /// <summary>The files for who writes a guest: name.wit for compiled ones, name.d.ts for JavaScript and TypeScript, name.d.lua for Lua. They stand as texts in a class that no finished game has.</summary>
    sealed class Files
    {
        readonly Reach reach;
        StringBuilder text;

        public Files(Reach reach)
        {
            this.reach = reach;
        }

        void Line(string line)
        {
            text.Append(line).Append('\n');
        }

        public string Write(IEnumerable<Class> roots, IEnumerable<Class> offered)
        {
            var r = new StringBuilder("#if UNITY_EDITOR || GUEST_FILES\nnamespace WasmCore.Generated\n{\n");
            r.Append("    /// <summary>The files for who writes guests: name and text by turns.</summary>\n");
            r.Append(
                "    public static class GuestFiles\n    {\n        public static readonly string[] All =\n        {\n"
            );
            foreach (Class c in roots)
            foreach (
                (string end, Action<Class> write) in new (string, Action<Class>)[]
                {
                    (".wit", Wit),
                    (".d.ts", TypeScript),
                    (".d.lua", Lua),
                }
            )
            {
                text = new StringBuilder();
                write(c);
                r.Append("            \"" + c.Root + end + "\",\n");
                r.Append("            @\"" + text.ToString().Replace("\"", "\"\"") + "\",\n");
            }
            // A whole name says that somebody else has the file.
            foreach (Class c in offered.Where(c => c.Root != null))
            {
                text = new StringBuilder();
                Wit(c);
                r.Append("            \"" + c.Root + ".wit\",\n");
                r.Append("            @\"" + text.ToString().Replace("\"", "\"\"") + "\",\n");
            }
            r.Append("        };\n\n        public static void Write(string folder)\n        {\n");
            r.Append("            for (int i = 0; i < All.Length; i += 2)\n");
            r.Append(
                "                global::System.IO.File.WriteAllText(global::System.IO.Path.Combine(folder, All[i]), All[i + 1]);\n"
            );
            return r.Append("        }\n    }\n}\n#endif\n").ToString();
        }

        // ---- comments

        // From /// above the member. Unity does not parse them, so this takes the text.
        static string[] Said(ISymbol s)
        {
            foreach (SyntaxReference one in s.DeclaringSyntaxReferences)
            {
                SyntaxNode node = one.GetSyntax();
                // A field: the comment stands above the whole declaration.
                while (!node.HasLeadingTrivia && node.Parent != null && node.SpanStart == node.Parent.SpanStart)
                    node = node.Parent;
                if (s is IFieldSymbol { ContainingType: { TypeKind: not TypeKind.Enum } })
                    node = node.Parent?.Parent ?? node;
                var lines = Regex
                    .Matches(node.GetLeadingTrivia().ToFullString(), @"^[ \t]*/// ?(.*?)\r?$", RegexOptions.Multiline)
                    .Cast<Match>()
                    .Select(m => m.Groups[1].Value);
                string all = string.Join("\n", lines);
                if (all == "")
                    continue;
                // What <param> and the others say has no place here.
                all = Regex.Replace(
                    all,
                    @"<(param|returns|exception|remarks)\b.*?</\1>|<exception[^>]*/>",
                    "",
                    RegexOptions.Singleline
                );
                all = Regex.Replace(all, "<(see|paramref|seealso)[^>]*?(cref|name|langword)=\"([^\"]*)\"[^>]*/>", "$3");
                all = Regex
                    .Replace(all, "</?[a-z][^>]*>", "")
                    .Replace("&lt;", "<")
                    .Replace("&gt;", ">")
                    .Replace("&amp;", "&");
                return all.Split('\n').Select(l => l.Trim()).Where(l => l != "").ToArray();
            }
            return new string[0];
        }

        // ---- the interface file

        // Whose file this is.
        Class root;

        string TypeOf(Shape s)
        {
            return Word(reach.NamesOf(root)[s.Code].Wit);
        }

        // For scripts. An enum that two files have would stand there twice, which TypeScript refuses, so each member has its names.
        string ScriptName(Shape s)
        {
            return s.Kind == Kind.Enum && reach.IsShared(s) ? Cases(s) : reach.NamesOf(root)[s.Code].Script;
        }

        static string Cases(Shape s)
        {
            return string.Join(" | ", s.Cases.Select(n => "\"" + n + "\""));
        }

        /// <summary>Whether JavaScript, TypeScript or Lua have something of this name for all scripts.</summary>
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
                + "string table math utf8 coroutine print pairs ipairs next select type tostring tonumber error assert pcall xpcall load require"
            ).Split(' ')
        );

        void Wit(Class c)
        {
            string name = Shapes.Kebab(c.Root);
            root = c;
            Line("// Made from " + c.Symbol.Name + " in C#. Change it there.");
            Line("package guest:" + Word(name) + ";");
            Line("");
            Documented("", c.Symbol, "///");
            Line("interface " + Word(name) + " {");
            foreach (Shape s in reach.From(c))
            {
                string type = TypeOf(s);
                Documented("    ", s.Symbol, "///");
                if (s.Kind == Kind.Enum)
                {
                    Line("    enum " + type + " {");
                    foreach (string one in s.Cases)
                        Line("        " + Word(Shapes.Kebab(one)) + ",");
                }
                else if (s.Kind == Kind.Record)
                {
                    Line("    record " + type + " {");
                    foreach (Field f in s.Fields)
                    {
                        Documented("        ", f.Symbol, "///");
                        Line("        " + Word(Shapes.Kebab(f.Name)) + ": " + WitOf(f.Shape, !reach.IsGiven(s)) + ",");
                    }
                }
                else
                {
                    Line("    resource " + type + " {");
                    foreach (Member m in reach.ClassOf(s).Members)
                        Function(m, "        ");
                }
                Line("    }");
                Line("");
            }
            foreach (Member m in c.Members)
                Function(m, "    ");
            Line("}");
            Line("");
            Line("world guest {");
            Line("    " + (c.Interface != null ? "export " : "import ") + Word(name) + ";");
            Line("}");
        }

        void Function(Member m, string before)
        {
            Documented(before, m.Symbol, "///");
            if (m.IsLater)
                Line(before + "/// The answer can take a while, and the caller waits.");
            string result = m.Result == null ? "" : WitOf(m.Result, false);
            if (m.CanFail)
                result = "result<" + (result == "" ? "_" : result) + ", string>";
            Line(
                before
                    + Word(m.Kebab)
                    + ": func("
                    + string.Join(", ", m.Arguments.Select(a => ArgumentOf(a.Name) + ": " + WitOf(a.Shape, true)))
                    + ")"
                    + (result == "" ? "" : " -> " + result)
                    + ";"
            );
        }

        void Documented(string before, ISymbol s, string sign)
        {
            foreach (string one in Said(s))
                Line(before + sign + " " + one);
        }

        static readonly HashSet<string> WitWords = new HashSet<string>(
            "use type func u8 u16 u32 u64 s8 s16 s32 s64 f32 f64 char bool string flags variant enum record own borrow resource static interface tuple list option result as from world package constructor import export include with async stream future error-context map".Split(
                ' '
            )
        );

        // The object of a method is called self there.
        static string ArgumentOf(string name)
        {
            name = Shapes.Kebab(name);
            return name == "self" ? "self-value" : Word(name);
        }

        // A word of the language gets a sign before it.
        static string Word(string name)
        {
            return WitWords.Contains(name) ? "%" + name : name;
        }

        string WitOf(Shape s, bool isArgument)
        {
            switch (s.Kind)
            {
                case Kind.Text:
                    return "string";
                case Kind.Bytes:
                    return "list<u8>";
                case Kind.List:
                    return "list<" + WitOf(s.Of, isArgument) + ">";
                case Kind.Option:
                    return "option<" + WitOf(s.Of, isArgument) + ">";
                case Kind.Enum:
                case Kind.Record:
                    return TypeOf(s);
                case Kind.Object:
                    string name = TypeOf(s);
                    return isArgument ? "borrow<" + name + ">" : name;
                default:
                    return s.Kind.ToString().ToLowerInvariant();
            }
        }

        // ---- TypeScript

        static readonly HashSet<string> ScriptWords = new HashSet<string>(
            "function var let with yield await arguments eval delete export import instanceof debugger super extends package implements in new typeof default this class enum null void case switch for if else do while return try catch finally throw break continue const true false static interface private protected public".Split(
                ' '
            )
        );

        void TypeScript(Class c)
        {
            root = c;
            Line("// Made from " + c.Symbol.Name + " in C#. Change it there.");
            foreach (Shape s in reach.From(c))
            {
                if (s.Kind == Kind.Enum && reach.IsShared(s))
                    continue;
                Comment("", Said(s.Symbol));
                if (s.Kind == Kind.Enum)
                {
                    Line("type " + ScriptName(s) + " = " + Cases(s) + ";");
                    Line("");
                    continue;
                }
                Line("interface " + ScriptName(s) + " {");
                if (s.Kind == Kind.Record)
                    foreach (Field f in s.Fields)
                    {
                        Comment("\t", Said(f.Symbol));
                        Line("\t" + f.Name + (f.Shape.Kind == Kind.Option ? "?" : "") + ": " + ScriptOf(f.Shape) + ";");
                    }
                else
                    Members(reach.ClassOf(s));
                Line("}");
                Line("");
            }
            string own = char.ToUpperInvariant(c.Root[0]) + c.Root.Substring(1);
            Comment("", Said(c.Symbol));
            Line("declare const " + c.Root + ": {");
            Members(c);
            Line("};");
        }

        void Comment(string before, string[] said, string more = null)
        {
            if (more != null)
                said = said.Concat(new[] { more }).ToArray();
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

        void Members(Class c)
        {
            foreach (Member m in c.Members)
            {
                if (
                    m.Use == Use.Set
                    && c.Members.Any(o => o.Use == Use.Get && o.Symbol.Equals(m.Symbol, SymbolEqualityComparer.Default))
                )
                    continue;
                Comment(
                    "\t",
                    Said(m.Symbol),
                    m.CanFail ? "@throws an Error with the reason when it does not work" : null
                );
                if (m.Use == Use.Get)
                {
                    bool writes = c.Members.Any(o =>
                        o.Use == Use.Set && o.Symbol.Equals(m.Symbol, SymbolEqualityComparer.Default)
                    );
                    Line("\t" + (writes ? "" : "readonly ") + m.Name + ": " + ScriptOf(m.Result) + ";");
                }
                else if (m.Use == Use.Set)
                    Line("\tset " + m.Name + "(value: " + ScriptOf(m.Arguments[0].Shape) + ");");
                else
                {
                    string result = m.Result == null ? "void" : ScriptOf(m.Result);
                    Line(
                        "\t"
                            + m.Name
                            + "("
                            + string.Join(", ", m.Arguments.Select((a, i) => Parameter(a, CanLeaveOut(m, i))))
                            + "): "
                            + (m.IsLater ? "Promise<" + result + ">" : result)
                            + ";"
                    );
                }
            }
        }

        // Only the last ones can be left out.
        static bool CanLeaveOut(Member m, int i)
        {
            return m.Arguments.Skip(i).All(a => a.Default != null || a.Shape.Kind == Kind.Option);
        }

        string Parameter(Argument a, bool isOptional)
        {
            return (ScriptWords.Contains(a.Name) ? a.Name + "_" : a.Name)
                + (isOptional ? "?" : "")
                + ": "
                + ScriptOf(a.Shape);
        }

        string ScriptOf(Shape s)
        {
            switch (s.Kind)
            {
                case Kind.Bool:
                    return "boolean";
                case Kind.Text:
                    return "string";
                case Kind.Bytes:
                    return "Uint8Array";
                case Kind.List:
                    string one = ScriptOf(s.Of);
                    return (one.Contains(" ") ? "(" + one + ")" : one) + "[]";
                case Kind.Option:
                    return ScriptOf(s.Of) + " | null";
                case Kind.Enum:
                case Kind.Record:
                case Kind.Object:
                    return ScriptName(s);
                case Kind.S64:
                case Kind.U64:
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

        void Lua(Class c)
        {
            root = c;
            Line("---@meta");
            // Two files of one game can have the same types.
            Line("---@diagnostic disable: duplicate-doc-field, duplicate-set-field, duplicate-doc-alias");
            Line("-- Made from " + c.Symbol.Name + " in C#. Change it there.");
            Line("");
            foreach (Shape s in reach.From(c))
            {
                if (s.Kind == Kind.Enum && reach.IsShared(s))
                    continue;
                foreach (string one in Said(s.Symbol))
                    Line("---" + one);
                string type = ScriptName(s);
                if (s.Kind == Kind.Enum)
                    Line("---@alias " + type + " " + Cases(s));
                else if (s.Kind == Kind.Record)
                {
                    Line("---@class " + type);
                    foreach (Field f in s.Fields)
                        LuaField(f.Name, f.Shape, Said(f.Symbol));
                }
                else
                    LuaClass(reach.ClassOf(s), type, "local " + type, type + ":");
                Line("");
            }
            foreach (string one in Said(c.Symbol))
                Line("---" + one);
            LuaClass(c, c.Root + "lib", c.Root, c.Root + ".");
        }

        void LuaField(string name, Shape s, string[] said)
        {
            bool maybe = s.Kind == Kind.Option;
            Line(
                "---@field "
                    + (LuaWords.Contains(name) ? "[\"" + name + "\"]" : name)
                    + (maybe ? "?" : "")
                    + " "
                    + LuaOf(maybe ? s.Of : s)
                    + (said.Length > 0 ? " " + string.Join(" ", said) : "")
            );
        }

        void LuaClass(Class c, string type, string variable, string before)
        {
            Line("---@class " + type);
            var done = new HashSet<string>();
            foreach (Member m in c.Members.Where(m => m.Use != Use.Call))
                if (done.Add(m.Name))
                    LuaField(m.Name, m.Use == Use.Get ? m.Result : m.Arguments[0].Shape, Said(m.Symbol));
            Line(variable + " = {}");
            foreach (Member m in c.Members.Where(m => m.Use == Use.Call))
            {
                Line("");
                foreach (string one in Said(m.Symbol))
                    Line("---" + one);
                if (m.CanFail)
                    Line("---Raises an error with the reason when it does not work.");
                if (m.IsLater)
                    Line("---@async");
                for (int i = 0; i < m.Arguments.Count; i++)
                {
                    Argument a = m.Arguments[i];
                    bool maybe = a.Shape.Kind == Kind.Option;
                    Line(
                        "---@param "
                            + LuaName(a.Name)
                            + (CanLeaveOut(m, i) ? "?" : "")
                            + " "
                            + LuaOf(maybe && CanLeaveOut(m, i) ? a.Shape.Of : a.Shape)
                    );
                }
                if (m.Result != null)
                    Line("---@return " + LuaOf(m.Result));
                string arguments = string.Join(", ", m.Arguments.Select(a => LuaName(a.Name)));
                // A word of Lua cannot stand behind a dot.
                Line(
                    LuaWords.Contains(m.Name)
                        ? before.Substring(0, before.Length - 1)
                            + "[\""
                            + m.Name
                            + "\"] = function("
                            + (before.EndsWith(":") ? "self" + (arguments == "" ? "" : ", ") : "")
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

        string LuaOf(Shape s)
        {
            switch (s.Kind)
            {
                case Kind.Bool:
                    return "boolean";
                case Kind.F32:
                case Kind.F64:
                    return "number";
                case Kind.Text:
                case Kind.Bytes:
                    return "string";
                case Kind.List:
                    string one = LuaOf(s.Of);
                    return (one.EndsWith("?") || one.Contains(" ") ? "(" + one + ")" : one) + "[]";
                case Kind.Option:
                    string some = LuaOf(s.Of);
                    return (some.Contains(" ") ? "(" + some + ")" : some) + "?";
                case Kind.Enum:
                case Kind.Record:
                case Kind.Object:
                    return ScriptName(s);
                default:
                    return "integer";
            }
        }
    }
}
