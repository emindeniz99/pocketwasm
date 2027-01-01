using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;

namespace PocketWasm.Guests.Generator
{
    /// <summary>The files for who writes a guest: name.wit for compiled ones, name.d.ts for JavaScript and TypeScript, name.d.lua for Lua, name.pyi for Python. They stand as texts in a class that no finished game has.</summary>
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
            var r = new StringBuilder("#if UNITY_EDITOR || GUEST_FILES\nnamespace PocketWasm.Generated\n{\n");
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
                    (".pyi", Python),
                    (".kt", x => text.Append(new Kotlin(reach).Write(x))),
                }
            )
            {
                text = new StringBuilder();
                write(c);
                r.Append("            \"" + (end == ".pyi" ? PythonName(c.Root) : c.Root) + end + "\",\n");
                r.Append("            @\"" + text.ToString().Replace("\"", "\"\"") + "\",\n");
            }
            if (roots.Any())
            {
                r.Append("            \"__builtins__.pyi\",\n");
                r.Append("            @\"# Pylance and pyright read this for all scripts of the folder.\n");
                foreach (Class c in roots)
                    r.Append("from " + PythonName(c.Root) + " import *\n");
                r.Append("\",\n");
            }
            // A whole name says that somebody else has the file.
            foreach (Class c in offered.Where(c => c.Root != null))
            {
                text = new StringBuilder();
                Wit(c);
                r.Append("            \"" + c.Root + ".wit\",\n");
                r.Append("            @\"" + text.ToString().Replace("\"", "\"\"") + "\",\n");
                r.Append("            \"" + c.Root + ".kt\",\n");
                r.Append("            @\"" + new Kotlin(reach).Write(c).Replace("\"", "\"\"") + "\",\n");
            }
            r.Append("            \"guest.kt\",\n");
            r.Append("            @\"" + Kotlin.Shared.Replace("\"", "\"\"") + "\",\n");
            r.Append("        };\n\n        public static void Write(string folder)\n        {\n");
            r.Append("            for (int i = 0; i < All.Length; i += 2)\n            {\n");
            r.Append(
                "                string at = global::System.IO.Path.Combine(folder, All[i]), text = All[i + 1];\n"
            );
            // Another part of the game has classes of its own, and one file says for all of them that scripts know them.
            r.Append(
                "                if (All[i] == \"__builtins__.pyi\" && global::System.IO.File.Exists(at))\n                {\n"
            );
            r.Append("                    text = global::System.IO.File.ReadAllText(at);\n");
            r.Append("                    foreach (string line in All[i + 1].Split('\\n'))\n");
            r.Append(
                "                        if (line != \"\" && !(\"\\n\" + text).Contains(\"\\n\" + line + \"\\n\"))\n"
            );
            r.Append("                            text += line + \"\\n\";\n                }\n");
            r.Append("                global::System.IO.File.WriteAllText(at, text);\n            }\n");
            return r.Append("        }\n    }\n}\n#endif\n").ToString();
        }

        // ---- comments

        // From /// above the member. Unity does not parse them, so this takes the text.
        public static string[] Said(ISymbol s)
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

        /// <summary>A line for each struct and enum: "offer name:string price:s32" or "rarity common rare", as GuestShapes reads them.</summary>
        public string Types(Class c)
        {
            root = c;
            var r = new List<string>();
            foreach (Shape s in reach.From(c))
                if (s.Kind == Kind.Enum)
                    r.Add(TypeOf(s) + string.Concat(s.Cases.Select(one => " " + Shapes.Kebab(one))));
                else if (s.Kind == Kind.Record)
                    r.Add(
                        TypeOf(s)
                            + string.Concat(
                                s.Fields.Select(f =>
                                    " " + Shapes.Kebab(f.Name) + ":" + WitOf(f.Shape, !reach.IsGiven(s))
                                )
                            )
                    );
            // The names of the file without its sign for words of the language.
            return r.Count == 0 ? null : string.Join("\n", r).Replace("%", "");
        }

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
                    Questions(reach.ClassOf(s), null, "        ", "static ");
                }
                Line("    }");
                Line("");
            }
            foreach (Member m in c.Members)
                Function(m, "    ");
            if (c.Interface == null)
                Questions(c, reach.NamesOf(c).Values.Select(n => n.Wit), "    ", "");
            Line("}");
            Line("");
            Line("world guest {");
            Line("    " + (c.Interface != null ? "export " : "import ") + Word(name) + ";");
            Line("}");
        }

        // wit-bindgen takes a comment for one of the function behind it. So the first one says what they all are, and what cannot be asked for stands at the end.
        void Questions(Class c, IEnumerable<string> types, string before, string kind)
        {
            if (c.Members.Count == 0)
                return;
            Line("");
            Line(before + "// Whether this app has it. A plugin that asks starts in an older app too.");
            foreach (Member m in c.Members.Where(m => c.CanAsk(m, types)))
                Line(before + m.Question + ": " + kind + "func() -> bool;");
            foreach (Member m in c.Members.Where(m => !c.CanAsk(m, types)))
                Line(before + "// has-" + m.Kebab + " is something else: import " + m.Question + " by hand.");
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

        static string PythonName(string name)
        {
            return PythonWords.Contains(name) ? name + "_" : name;
        }

        string Py(string type)
        {
            return !isHidden ? type
                : PythonOwn.Contains(type) ? "builtins." + type
                : "typing." + type;
        }

        void Python(Class c)
        {
            root = c;
            List<Shape> all = reach.From(c);
            pythonNames = new HashSet<string>(all.Select(PythonType));
            isHidden = pythonNames
                .Concat(new[] { c.Root })
                .Concat(c.Members.Select(m => m.Name))
                .Concat(all.Where(s => s.Kind == Kind.Record).SelectMany(s => s.Fields.Select(f => f.Name)))
                .Concat(
                    all.Where(s => s.Kind == Kind.Object).SelectMany(s => reach.ClassOf(s).Members.Select(m => m.Name))
                )
                .Any(n => PythonOwn.Contains(n) || PythonTypes.Contains(n));
            Line(
                "# Made from "
                    + c.Symbol.Name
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
            foreach (Shape s in all)
            {
                Line("");
                string type = PythonType(s);
                if (s.Kind == Kind.Enum)
                {
                    Line(
                        type
                            + ": "
                            + Py("TypeAlias")
                            + " = "
                            + Py("Literal")
                            + "["
                            + string.Join(", ", s.Cases.Select(n => "\"" + n + "\""))
                            + "]"
                    );
                    Doc("", Said(s.Symbol));
                }
                else if (s.Kind == Kind.Record)
                    PythonRecord(s, type);
                else
                    PythonClass(reach.ClassOf(s), type);
            }
            Line("");
            string own = "_" + char.ToUpperInvariant(c.Root[0]) + c.Root.Substring(1);
            while (pythonNames.Contains(own))
                own += "_";
            PythonClass(c, own);
            Line("");
            Line(PythonName(c.Root) + ": " + own);
            Doc("", Said(c.Symbol));
        }

        string PythonType(Shape s)
        {
            return reach.NamesOf(root)[s.Code].Script;
        }

        // A record that a script makes as a dict.
        string DictOf(Shape s)
        {
            string name = PythonType(s) + "Dict";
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
            string all = string.Join("\n" + before, said).Replace("\\", "\\\\").Replace("\"\"\"", "\"\" \"");
            Line(before + "\"\"\"" + all + (all.EndsWith("\"") ? " " : "") + "\"\"\"");
            return true;
        }

        void PythonRecord(Shape s, string type)
        {
            // Any object with these fields will do, such as one of a dataclass.
            Line("class " + type + "(" + Py("Protocol") + "):");
            Doc("    ", Said(s.Symbol));
            foreach (Field f in s.Fields)
            {
                Line("    " + PythonName(f.Name) + ": " + PythonOf(f.Shape, false));
                Doc("    ", Said(f.Symbol));
            }
            if (s.Fields.Count == 0)
                Line("    ...");
            Line("");
            string Field(Field f)
            {
                string of = PythonOf(f.Shape, true);
                return f.Shape.Kind == Kind.Option ? Py("NotRequired") + "[" + of + "]" : of;
            }
            // In a dict a word of Python is a name like others, and only this form of a TypedDict can say so.
            if (s.Fields.Any(f => PythonWords.Contains(f.Name)))
            {
                string name = DictOf(s);
                Line(
                    name
                        + " = "
                        + Py("TypedDict")
                        + "(\""
                        + name
                        + "\", {"
                        + string.Join(", ", s.Fields.Select(f => "\"" + f.Name + "\": " + Field(f)))
                        + "})"
                );
                return;
            }
            Line("class " + DictOf(s) + "(" + Py("TypedDict") + "):");
            foreach (Field f in s.Fields)
                Line("    " + f.Name + ": " + Field(f));
            if (s.Fields.Count == 0)
                Line("    ...");
        }

        void PythonClass(Class c, string type)
        {
            Line("@" + Py("final"));
            Line("class " + type + ":");
            if (!Doc("    ", c.Root == null ? Said(c.Symbol) : new string[0]) && c.Members.Count == 0)
                Line("    ...");
            foreach (Member m in c.Members)
            {
                string name = PythonName(m.Name);
                Member other = c.Members.FirstOrDefault(o =>
                    o != m
                    && o.Use != Use.Call
                    && m.Use != Use.Call
                    && o.Symbol.Equals(m.Symbol, SymbolEqualityComparer.Default)
                );
                if (m.Use == Use.Set && other != null)
                    continue;
                if (m.Use == Use.Get)
                {
                    string gives = PythonOf(m.Result, false),
                        takes = other == null ? null : PythonOf(other.Arguments[0].Shape, true);
                    if (gives == takes)
                    {
                        Line("    " + name + ": " + gives);
                        Doc("    ", Said(m.Symbol));
                        continue;
                    }
                    Line("    @" + Py("property"));
                    Def("def " + name + "(self) -> " + gives, Said(m.Symbol), null);
                    if (takes != null)
                    {
                        Line("    @" + name + ".setter");
                        Def("def " + name + "(self, value: " + takes + ") -> None", new string[0], null);
                    }
                    continue;
                }
                if (m.Use == Use.Set)
                {
                    Line("    " + name + ": " + PythonOf(m.Arguments[0].Shape, true));
                    Doc("    ", Said(m.Symbol));
                    continue;
                }
                string arguments = string.Join(
                    "",
                    m.Arguments.Select(
                        (a, i) =>
                            ", "
                            + (a.Name == "self" ? "self_" : PythonName(a.Name))
                            + ": "
                            + PythonOf(a.Shape, true)
                            + (CanLeaveOut(m, i) ? " = ..." : "")
                    )
                );
                Def(
                    (m.IsLater ? "async " : "")
                        + "def "
                        + name
                        + "(self"
                        + arguments
                        + ", /) -> "
                        + (m.Result == null ? "None" : PythonOf(m.Result, false)),
                    Said(m.Symbol),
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

        string PythonOf(Shape s, bool isArgument)
        {
            switch (s.Kind)
            {
                case Kind.Bool:
                    return Py("bool");
                case Kind.F32:
                case Kind.F64:
                    return Py("float");
                case Kind.Text:
                    return Py("str");
                case Kind.Bytes:
                    return isArgument ? Py("bytes") + " | " + Py("bytearray") : Py("bytes");
                case Kind.List:
                    return Py(isArgument ? "Sequence" : "list") + "[" + PythonOf(s.Of, isArgument) + "]";
                case Kind.Option:
                    return PythonOf(s.Of, isArgument) + " | None";
                case Kind.Record:
                    return isArgument ? PythonType(s) + " | " + DictOf(s) : PythonType(s);
                case Kind.Enum:
                case Kind.Object:
                    return PythonType(s);
                default:
                    return Py("int");
            }
        }
    }
}
