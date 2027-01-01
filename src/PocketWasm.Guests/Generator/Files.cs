using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace PocketWasm.Guests.Generator
{
    /// <summary>The files for who writes a guest: name.wit and name.kt for compiled ones, and what ScriptTypes makes for scripts. They stand as texts in a class that no finished game has.</summary>
    sealed class Files
    {
        readonly Reach reach;
        readonly Action<ISymbol, string> error;
        StringBuilder text;

        public Files(Reach reach, Action<ISymbol, string> error)
        {
            this.reach = reach;
            this.error = error;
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
            {
                text = new StringBuilder();
                Wit(c);
                ScriptApi api = ApiOf(c);
                foreach (
                    (string name, string what) in new[]
                    {
                        (c.Root + ".wit", text.ToString()),
                        (c.Root + ".d.ts", ScriptTypes.TypeScript(api)),
                        (c.Root + ".d.lua", ScriptTypes.Lua(api)),
                        (ScriptTypes.PythonName(c.Root) + ".pyi", ScriptTypes.Python(api)),
                        (c.Root + ".kt", new Kotlin(reach).Write(c)),
                        (c.Root + ScriptApi.End, api.ToString()),
                    }
                )
                {
                    r.Append("            \"" + name + "\",\n");
                    r.Append("            " + Writer.Quote(what) + ",\n");
                }
            }
            if (roots.Any())
            {
                r.Append("            \"__builtins__.pyi\",\n");
                r.Append("            " + Writer.Quote(ScriptTypes.Builtins(roots.Select(c => c.Root))) + ",\n");
            }
            // A whole name says that somebody else has the file.
            foreach (Class c in offered.Where(c => c.Root != null))
            {
                text = new StringBuilder();
                Wit(c);
                r.Append("            \"" + c.Root + ".wit\",\n");
                r.Append("            " + Writer.Quote(text.ToString()) + ",\n");
                r.Append("            \"" + c.Root + ".kt\",\n");
                r.Append("            " + Writer.Quote(new Kotlin(reach).Write(c)) + ",\n");
            }
            r.Append("            \"guest.kt\",\n");
            r.Append("            " + Writer.Quote(Kotlin.Shared) + ",\n");
            r.Append("        };\n\n        public static void Write(string folder)\n        {\n");
            // As ScriptTypes.IsMade: nobody loses a file, and nothing is written when one is in the way.
            r.Append("            for (int i = 0; i < All.Length; i += 2)\n            {\n");
            r.Append("                string at = global::System.IO.Path.Combine(folder, All[i]);\n");
            r.Append(
                "                if (All[i] == \"__builtins__.pyi\" || !global::System.IO.File.Exists(at))\n                    continue;\n"
            );
            r.Append("                string text = global::System.IO.File.ReadAllText(at);\n");
            r.Append("                string[] lines = text.Split('\\n');\n");
            r.Append("                bool isMade = text.Trim() == \"\";\n");
            r.Append("                for (int k = 0; k < lines.Length && k < 4; k++)\n");
            r.Append(
                "                    isMade |= lines[k].Contains(\"Made from \") && lines[k].Contains(\" in C#. Change it there.\");\n"
            );
            r.Append("                if (!isMade)\n");
            r.Append(
                "                    throw new global::System.IO.IOException(at + \" is a file of yours, for \\\"Made from\\\" does not stand at its top, and nothing is written over it. Give it another name, or choose another folder\");\n            }\n"
            );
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
                // What an #if leaves out belongs to a member that is not there.
                string above = string.Concat(
                    node.GetLeadingTrivia()
                        .Where(t => !t.IsKind(SyntaxKind.DisabledTextTrivia))
                        .Select(t => t.ToFullString())
                );
                var lines = Regex
                    .Matches(above, @"^[ \t]*/// ?(.*?)\r?$", RegexOptions.Multiline)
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

        /// <summary>The same for who writes a plugin, with what [Since] says. The files for scripts have that in words of their own.</summary>
        public static IEnumerable<string> SaidToPlugins(ISymbol s)
        {
            return Shapes.SinceOf(s) is string since ? Said(s).Append("Since app " + since + ".") : Said(s);
        }

        // ---- the interface file

        // Whose file this is.
        Class root;

        string TypeOf(Shape s)
        {
            return Word(reach.NamesOf(root)[s.Code].Wit);
        }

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
            foreach (string one in SaidToPlugins(s))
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

        // ---- scripts

        // What [Since("1.3")] says.
        string SinceOf(ISymbol s)
        {
            string r = Shapes.SinceOf(s);
            if (r != null && !Regex.IsMatch(r, "^[0-9][^\\s;]*$"))
                error(
                    s,
                    "[Since(\""
                        + r
                        + "\")] is no version; write one as in Project Settings > Player, such as [Since(\"1.3\")]"
                );
            return r;
        }

        /// <summary>What the files for scripts say, in the words of ScriptTypes.cs. An app keeps it for the types of later apps.</summary>
        ScriptApi ApiOf(Class c)
        {
            root = c;
            var api = new ScriptApi
            {
                Name = c.Root,
                Class = c.Symbol.Name,
                Said = Said(c.Symbol),
                Since = SinceOf(c.Symbol),
            };
            api.Members.AddRange(Members(c));
            foreach (Shape s in reach.From(c))
            {
                var type = new ScriptType
                {
                    Name = reach.NamesOf(c)[s.Code].Script,
                    Kind =
                        s.Kind == Kind.Enum ? ScriptKind.Enum
                        : s.Kind == Kind.Record ? ScriptKind.Struct
                        : ScriptKind.Object,
                    Said = Said(s.Symbol),
                    IsShared = s.Kind == Kind.Enum && reach.IsShared(s),
                };
                if (s.Kind == Kind.Enum)
                    foreach (string one in s.Cases)
                        type.Members.Add(
                            new ScriptMember
                            {
                                Use = ScriptUse.Case,
                                Name = one,
                                Since = SinceOf(
                                    s.Symbol.GetMembers().First(m => m is IFieldSymbol && Shapes.NameOf(m) == one)
                                ),
                            }
                        );
                else if (s.Kind == Kind.Record)
                    foreach (Field f in s.Fields)
                        type.Members.Add(
                            new ScriptMember
                            {
                                Use = ScriptUse.Field,
                                Name = f.Name,
                                Type = TypeFor(f.Shape),
                                Said = Said(f.Symbol),
                                Since = SinceOf(f.Symbol),
                            }
                        );
                else
                    type.Members.AddRange(Members(reach.ClassOf(s)));
                api.Types.Add(type);
            }
            return api;
        }

        IEnumerable<ScriptMember> Members(Class c)
        {
            foreach (Member m in c.Members)
            {
                bool hasOther = c.Members.Any(o =>
                    o != m && o.Use != Use.Call && o.Symbol.Equals(m.Symbol, SymbolEqualityComparer.Default)
                );
                if (m.Use == Use.Set && hasOther)
                    continue;
                yield return new ScriptMember
                {
                    Use =
                        m.Use == Use.Call ? ScriptUse.Call
                        : m.Use == Use.Set ? ScriptUse.Set
                        : hasOther ? ScriptUse.Both
                        : ScriptUse.Get,
                    Name = m.Name,
                    Type =
                        m.Use == Use.Set ? TypeFor(m.Arguments[0].Shape)
                        : m.Result == null ? null
                        : TypeFor(m.Result),
                    Arguments =
                        m.Use != Use.Call
                            ? new List<ScriptArgument>()
                            : m
                                .Arguments.Select(
                                    (a, i) =>
                                        new ScriptArgument
                                        {
                                            Name = a.Name,
                                            Type = TypeFor(a.Shape),
                                            CanLeaveOut = CanLeaveOut(m, i),
                                        }
                                )
                                .ToList(),
                    IsLater = m.IsLater,
                    CanFail = m.CanFail,
                    Said = Said(m.Symbol),
                    Since = SinceOf(m.Symbol),
                };
            }
        }

        // Only the last ones can be left out.
        static bool CanLeaveOut(Member m, int i)
        {
            return m.Arguments.Skip(i).All(a => a.Default != null || a.Shape.Kind == Kind.Option);
        }

        TypeUse TypeFor(Shape s)
        {
            switch (s.Kind)
            {
                case Kind.Text:
                    return new TypeUse { Word = "string" };
                case Kind.List:
                case Kind.Option:
                    return new TypeUse { Word = s.Kind == Kind.List ? "list" : "option", Of = TypeFor(s.Of) };
                case Kind.Enum:
                case Kind.Record:
                case Kind.Object:
                    return new TypeUse { Word = reach.NamesOf(root)[s.Code].Script, IsNamed = true };
                default:
                    return new TypeUse { Word = s.Kind.ToString().ToLowerInvariant() };
            }
        }
    }
}
