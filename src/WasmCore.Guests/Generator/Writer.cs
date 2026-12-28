using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace WasmCore.Guests.Generator
{
    /// <summary>
    /// Writes the C# between a game and its guests. Each type with [Guest] gets its part:
    /// for compiled guests AddTo and GuestAdd with GuestFlat, GuestRead and GuestPut, laid out as the canonical ABI says; for scripts IGuest.Call with GuestTake and GuestGive.
    /// Lists have functions of their own in one class for the assembly, GuestLists.
    /// </summary>
    sealed partial class Writer
    {
        const string G = "global::WasmCore.Generated.",
            W = "global::WasmCore.",
            Hide =
                "[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)] ";

        /// <summary>Members that a type cannot have itself, beside AddTo and GuestEnd with a number.</summary>
        public static readonly string[] Own =
        {
            "GuestType",
            "GuestAdd",
            "GuestAlive",
            "GuestCheck",
            "GuestMembers",
            "GuestObject",
            "GuestFlat",
            "GuestRead",
            "GuestPut",
            "GuestTake",
            "GuestGive",
            "GuestOwns",
            "GuestOwnFlat",
            "GuestOwnRead",
        };

        /// <summary>Whether guests get this record from C#: Reach.IsGiven.</summary>
        public Func<Shape, bool> IsGiven;

        // While a record is read whose objects the guest gives away.
        bool owns;

        readonly StringBuilder text = new StringBuilder();
        readonly SortedDictionary<string, string> lists = new SortedDictionary<string, string>(StringComparer.Ordinal);
        int depth,
            variables;

        public override string ToString()
        {
            return text.ToString();
        }

        void Line(string line)
        {
            if (line == "}" || line == "};" || line.StartsWith("});") || line.StartsWith("}, "))
                depth--;
            text.Append(' ', Math.Max(0, depth) * 4).Append(line).Append('\n');
            if (line.EndsWith("{"))
                depth++;
        }

        string Variable()
        {
            return "v" + variables++;
        }

        // ---- the types

        public void Begin()
        {
            Line("// Written by the generator of WasmCore for the types with [Guest].");
            Line("#pragma warning disable");
        }

        public void End()
        {
            if (lists.Count == 0)
                return;
            Line("namespace WasmCore.Generated");
            Line("{");
            Line("internal static class GuestLists");
            Line("{");
            foreach (KeyValuePair<string, string> one in lists)
            {
                void Write()
                {
                    foreach (string line in one.Value.Split('\n'))
                        if (line.Length > 0)
                            Line(line);
                }
                if (one.Key.StartsWith("Values"))
                    Write();
                else
                    Half(one.Key.StartsWith("Take") || one.Key.StartsWith("Give") ? Scripts : Plugins, Write);
            }
            Line("}");
            Line("}");
        }

        void Part(INamedTypeSymbol t, string implements, Action body)
        {
            bool isNamed = !t.ContainingNamespace.IsGlobalNamespace;
            if (isNamed)
            {
                Line("namespace " + Shapes.SpaceOf(t));
                Line("{");
            }
            Line("partial " + KeywordOf(t) + " " + Shapes.Id(t.Name));
            if (implements != null)
                Half(Scripts, () => Line(": " + implements));
            Line("{");
            body();
            Line("}");
            if (isNamed)
                Line("}");
        }

        static string KeywordOf(INamedTypeSymbol t)
        {
            var syntax = (Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax)
                t.DeclaringSyntaxReferences[0].GetSyntax();
            string word = syntax.Keyword.Text;
            return word == "record" && t.TypeKind == TypeKind.Struct ? "record struct" : word;
        }

        // C# can be compiled so that a cast of a number that does not fit is an exception. These casts mean the bits.
        void Unchecked(Action body)
        {
            Line("unchecked");
            Line("{");
            body();
            Line("}");
        }

        // A game can leave out the half that it does not need. The compiler of the game sees its defines, so the generator does not look at them.
        const string Scripts = "WASM_NO_GUEST_SCRIPTS",
            Plugins = "WASM_NO_GUEST_PLUGINS";

        void Half(string without, Action body)
        {
            Line("#if !" + without);
            body();
            Line("#endif");
        }

        static string Quote(string s)
        {
            return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";
        }

        void TypeText(string root, string lines, string above, IEnumerable<string> uses, bool hides)
        {
            string all = string.Join(", ", uses.Select(u => u + ".GuestType"));
            Line(
                Hide
                    + "public "
                    + (hides ? "new " : "")
                    + "static readonly "
                    + G
                    + "GuestType GuestType = new "
                    + G
                    + "GuestType("
                    + (root == null ? "null" : Quote(root))
                    + ", "
                    + Quote(lines)
                    + ", "
                    + (above ?? "null")
                    + ", "
                    + (all == "" ? "null" : "() => new " + G + "GuestType[] { " + all + " }")
                    + ");"
            );
        }

        public void Record(Shape s)
        {
            Part((INamedTypeSymbol)s.Symbol, G + "IGuestCopy", () =>
            {
                var uses = new List<Shape>();
                foreach (Field f in s.Fields)
                    for (Shape one = f.Shape; one != null; one = one.Of)
                        if (one.Kind == Kind.Record || one.Kind == Kind.Object)
                            uses.Add(one);
                Half(Plugins, () =>
                {
                    bool isGiven = IsGiven(s);
                    if (s.HasObject)
                        Line(Hide + "public const bool GuestOwns = " + (isGiven ? "true" : "false") + ";");
                    foreach (bool own in new[] { false, true })
                    {
                        // Another assembly can give what this one only takes, so it finds both.
                        bool isSeen = s.Symbol.DeclaredAccessibility == Accessibility.Public;
                        if (own ? !s.HasObject || !isGiven && !isSeen : s.HasObject && isGiven)
                            continue;
                        owns = own;
                        string name = own ? "GuestOwn" : "Guest";
                        Reads(name + "Flat(" + W + "Call c, " + G + "GuestMemory m, int i)", s, f =>
                            Flat(f.Shape, "i + " + f.Register)
                        );
                        Reads(name + "Read(" + G + "GuestMemory m, int at)", s, f => Read(f.Shape, "at + " + f.At));
                    }
                    owns = false;
                    Line(Hide + "public void GuestPut(" + G + "GuestMemory m, int at)");
                    Line("{");
                    Unchecked(() =>
                    {
                        foreach (Field f in s.Fields)
                            Put(f.Shape, "at + " + f.At, "this." + Shapes.Id(f.Symbol.Name));
                    });
                    Line("}");
                });
                Half(Scripts, () =>
                {
                    TypeText(
                        null,
                        "r " + s.Symbol.Name + string.Concat(s.Fields.Select(f => "\nf " + f.Name)),
                        null,
                        uses.Select(u => u.Code).Distinct(),
                        false
                    );
                    Take(s);
                    Line(Hide + "public void GuestGive(" + G + "Packed p)");
                    Line("{");
                    Line("p.GiveFields(GuestType);");
                    foreach (Field f in s.Fields)
                        Give(f.Shape, "this." + Shapes.Id(f.Symbol.Name));
                    Line("}");
                    Line("void " + G + "IGuestCopy.Give(" + G + "Packed p)");
                    Line("{");
                    Line("GuestGive(p);");
                    Line("}");
                });
            });
        }

        void Reads(string head, Shape s, Func<Field, string> read)
        {
            Line(Hide + "public static " + s.Code + " " + head);
            Line("{");
            Unchecked(() =>
            {
                Line("var r = new " + s.Code + "();");
                foreach (Field f in s.Fields)
                    Line("r." + Shapes.Id(f.Symbol.Name) + " = " + read(f) + ";");
                Line("return r;");
            });
            Line("}");
        }

        void Take(Shape s)
        {
            Line(Hide + "public static " + s.Code + " GuestTake(" + G + "Packed p)");
            Line("{");
            Line("var r = new " + s.Code + "();");
            Line("ulong seen = 0;");
            Line("for (int n = p.Record(); n > 0; n--)");
            Line("{");
            Line("int k = p.Key(" + Quote(s.Names) + ");");
            Line("switch (k)");
            Line("{");
            for (int i = 0; i < s.Fields.Count; i++)
                Line(
                    "case "
                        + i
                        + ": r."
                        + Shapes.Id(s.Fields[i].Symbol.Name)
                        + " = "
                        + Take(s.Fields[i].Shape, "p")
                        + "; break;"
                );
            Line("default: p.Skip(); continue;");
            Line("}");
            Line("seen |= 1UL << k;");
            Line("}");
            ulong needed = 0;
            for (int i = 0; i < s.Fields.Count; i++)
                if (s.Fields[i].Shape.Kind != Kind.Option)
                    needed |= 1UL << i;
            if (needed != 0)
            {
                Line("if ((seen & " + needed + "UL) != " + needed + "UL)");
                Line("    p.Fields(" + Quote(s.Names) + ", seen, " + needed + "UL);");
            }
            Line("return r;");
            Line("}");
        }

        public void Class(Class c)
        {
            Part(c.Symbol, c.IsForPlugins ? null : G + "IGuest", () =>
            {
                INamedTypeSymbol above = Shapes.Above(c.Symbol);
                bool hides = above != null;
                if (Shapes.CanBeGone(c.Symbol))
                {
                    string isNull = " == (" + c.Code + ")null";
                    Line("/// <summary>The object, or null for one that the game destroyed.</summary>");
                    Line(
                        Hide
                            + "public "
                            + (hides && Shapes.CanBeGone(above) ? "new " : "")
                            + "static "
                            + c.Code
                            + " GuestAlive("
                            + c.Code
                            + " x)"
                    );
                    Line("{");
                    Line("return x" + isNull + " ? null : x;");
                    Line("}");
                    Line("void GuestCheck()");
                    Line("{");
                    Line("if (this" + isNull + ")");
                    Line(
                        "    throw new global::System.InvalidOperationException("
                            + Quote("the game has destroyed this " + c.Symbol.Name)
                            + ");"
                    );
                    Line("}");
                }
                // No script gets an object of one that belongs to a repair.
                if (!c.IsForPlugins)
                    Half(Scripts, () =>
                    {
                        string letters = "gsm";
                        TypeText(
                            c.Root,
                            "c "
                                + c.Symbol.Name
                                + string.Concat(
                                    c.Members.Select(m => "\n" + (m.IsLater ? 'a' : letters[(int)m.Use]) + " " + m.Name)
                                ),
                            hides ? Shapes.CodeOf(above) + ".GuestType" : null,
                            c.Uses.Select(u => u.Code).Concat(Below(c)),
                            hides
                        );
                        Line(G + "GuestType " + G + "IGuest.Type");
                        Line("{");
                        Line("get { return GuestType; }");
                        Line("}");
                        Line("void " + G + "IGuest.Call(int member, " + G + "Packed p)");
                        Line("{");
                        if (Shapes.CanBeGone(c.Symbol))
                            Line("GuestCheck();");
                        Line("switch (member)");
                        Line("{");
                        for (int i = 0; i < c.Members.Count; i++)
                            Script(i, c.Members[i]);
                        Line(
                            "default: throw new global::System.InvalidOperationException(\"there is no such member\");"
                        );
                        Line("}");
                        Line("}");
                    });
                Half(Plugins, () =>
                {
                    if (c.Root != null)
                        Add(c, hides);
                    // Most classes with a name are no object of another one.
                    if (c.Root != null && !IsObject(c))
                        return;
                    Line(
                        "/// <summary>Adds the functions of an object of this class, which the guest names by a number.</summary>"
                    );
                    Line(
                        Hide
                            + "public "
                            + (hides ? "new " : "")
                            + "static void GuestAdd("
                            + W
                            + "Imports imports, string at, string type, "
                            + G
                            + "GuestMemory m)"
                    );
                    Line("{");
                    Line("m.Add(imports, at, type, " + Quote(ListOf(c, true)) + ", GuestObject);");
                    Line("}");
                    Code(c, "static long GuestObject", c);
                });
            });
        }

        void Add(Class c, bool hides)
        {
            string name = Shapes.Kebab(c.Root);
            Line(
                "/// <summary>Gives the members to compiled guests: modules that take the functions of the interface guest:"
                    + name
                    + "/"
                    + name
                    + ". When it gives objects or tasks, pass a host and call its Update in each frame.</summary>"
            );
            Line(
                "public "
                    + (hides ? "new " : "")
                    + W
                    + "Imports AddTo("
                    + W
                    + "Imports imports, "
                    + W
                    + "GuestHost host = null)"
            );
            Line("{");
            Line("const string at = " + Quote("guest:" + name + "/" + name) + ";");
            Line("var m = (host ?? new " + W + "GuestHost()).Memory;");
            if (IsUnity)
                Line(
                    "#if UNITY_EDITOR || DEVELOPMENT_BUILD\nm.Warns(text => global::UnityEngine.Debug.LogWarning(text));\n#endif"
                );
            Line("m.Add(imports, at, null, " + Quote(ListOf(c, false)) + ", GuestMembers);");
            if (Types(c) is string types)
                Line(G + "GuestMemory.Know(imports, at, " + Quote(types) + ");");
            foreach ((string code, string name) one in Objects(c))
                Line(one.code + ".GuestAdd(imports, at, " + Quote(one.name) + ", m);");
            Line("return imports;");
            Line("}");
            Code(c, "long GuestMembers", null);
        }

        /// <summary>The classes that a guest can reach from this one, as resources of its interface.</summary>
        public Func<Class, IEnumerable<(string code, string name)>> Objects;

        /// <summary>Whether the assembly of the class can write to Unity's Console.</summary>
        public bool IsUnity;

        /// <summary>The structs and enums that a class shows to compiled guests, a line for each as GuestShapes reads it, or null when there are none.</summary>
        public Func<Class, string> Types;

        /// <summary>Whether a guest can get an object of this class.</summary>
        public Func<Class, bool> IsObject;

        /// <summary>The classes that extend this one.</summary>
        public Func<Class, IEnumerable<string>> Below;

        // ---- a member for compiled guests

        public static string FlatOf(Member m, bool isObject)
        {
            return (isObject ? "i" : "") + string.Concat(m.Arguments.Select(a => a.Shape.Flat));
        }

        // More arguments than that stand at one place in the memory of the guest.
        public static bool Packs(string flat)
        {
            return flat.Length > 16;
        }

        // One register comes back as the result; more, and each result<..>, goes to a place that the guest gives.
        public static bool IsPlaced(Member m)
        {
            return m.CanFail || m.Result != null && m.Result.Flat.Length > 1;
        }

        // A line for each member: its name and its registers.
        static string ListOf(Class c, bool isObject)
        {
            return string.Join(
                "\n",
                c.Members.Select(m =>
                {
                    string flat = FlatOf(m, isObject);
                    return m.Kebab
                        + " "
                        + (Packs(flat) ? "i" : flat)
                        + (IsPlaced(m) ? "i" : "")
                        + ":"
                        + (!IsPlaced(m) && m.Result != null ? m.Result.Flat : "");
                })
            );
        }

        // One function for all members: IL2CPP makes several times the code of a function for each.
        void Code(Class c, string head, Class self)
        {
            Line(head + "(int member, " + W + "Call c, " + G + "GuestMemory m)");
            Line("{");
            Unchecked(() =>
            {
                Line("switch (member)");
                Line("{");
                for (int i = 0; i < c.Members.Count; i++)
                {
                    Line("case " + i + ":");
                    Line("{");
                    Compiled(c, c.Members[i], self, "GuestEnd" + (self != null ? "Object" : "") + i);
                    Line("}");
                }
                // -1: the guest lets go of an object.
                Line(
                    "default: return "
                        + (self == null ? "0" : "m.Drop(c.Int(0), m.Object(c.Int(0)) is " + self.Code + ")")
                        + ";"
                );
                Line("}");
            });
            Line("}");
            foreach (string one in ends)
            foreach (string line in one.Split('\n'))
                if (line.Length > 0)
                    Line(line);
            ends.Clear();
        }

        // Functions for what a task gives, which stand behind the one that begins it.
        readonly List<string> ends = new List<string>();

        void Compiled(Class c, Member m, Class self, string end)
        {
            bool packs = Packs(FlatOf(m, self != null)),
                isPlaced = IsPlaced(m);
            int offset = m.Result != null && m.CanFail ? Math.Max(4, m.Result.Align) : 4;
            variables = 0;
            int register = self != null ? 1 : 0,
                at = self != null ? 4 : 0;
            if (packs)
                Line("int all = c.Int(0);");
            string on = "this";
            if (self != null)
            {
                Line(
                    "var self = m.Object("
                        + (packs ? "m.Int(all)" : "c.Int(0)")
                        + ") as "
                        + self.Code
                        + " ?? throw m.Wrong("
                        + Quote(self.Symbol.Name)
                        + ");"
                );
                on = "self";
            }
            var names = new List<string>();
            foreach (Argument a in m.Arguments)
            {
                at = Shape.Up(at, a.Shape.Align);
                string v = Variable();
                names.Add(v);
                Line(
                    a.Shape.Code
                        + " "
                        + v
                        + " = "
                        + (packs ? Read(a.Shape, "all + " + at) : Flat(a.Shape, register.ToString()))
                        + ";"
                );
                register += a.Shape.Flat.Length;
                at += a.Shape.Size;
            }
            if (isPlaced)
                Line("int to = c.Int(" + (packs ? 1 : register) + ");");
            if (m.CanFail)
            {
                Line("try");
                Line("{");
            }
            if (Shapes.CanBeGone(c.Symbol))
                Line(on + ".GuestCheck();");
            string call = CallOf(m, on, names);
            if (m.IsLater)
            {
                Line(
                    "return m.Later(c, "
                        + call
                        + (m.IsValueTask ? ".AsTask()" : "")
                        + ", "
                        + end
                        + ", "
                        + (isPlaced ? "to" : "0")
                        + ", "
                        + (!isPlaced && m.Result != null ? "true" : "false")
                        + ");"
                );
                ends.Add(
                    Aside(() =>
                    {
                        Line(
                            "static long "
                                + end
                                + "("
                                + G
                                + "GuestMemory m, global::System.Threading.Tasks.Task t, int to)"
                        );
                        Line("{");
                        Unchecked(() =>
                        {
                            if (m.CanFail)
                            {
                                Line("try");
                                Line("{");
                            }
                            Results(m, "((" + TaskOf(m) + ")t).GetAwaiter().GetResult()", isPlaced, offset);
                            if (m.CanFail)
                                Catch(offset);
                        });
                        Line("}");
                    })
                );
            }
            else
                Results(m, call, isPlaced, offset);
            if (m.CanFail)
                Catch(offset);
        }

        void Catch(int offset)
        {
            Line("}");
            Line("catch (global::System.Exception e) when (!m.IsOwn(e))");
            Line("{");
            Line("return m.Failed(to, " + offset + ", e);");
            Line("}");
        }

        void Results(Member m, string call, bool isPlaced, int offset)
        {
            if (m.Result == null)
                Line(call + ";");
            else
                Line(m.Result.Code + " r = " + call + ";");
            if (isPlaced && m.Result != null)
                Put(m.Result, m.CanFail ? "to + " + offset : "to", "r");
            if (m.CanFail)
                Line("m.PutByte(to, 0);");
            Line("return " + (isPlaced || m.Result == null ? "0" : Register(m.Result, "r")) + ";");
        }

        static string TaskOf(Member m)
        {
            return "global::System.Threading.Tasks.Task" + (m.Result == null ? "" : "<" + m.Result.Code + ">");
        }

        static string CallOf(Member m, string on, List<string> names)
        {
            if (m.IsCovered)
                on = "((" + Shapes.CodeOf(m.Symbol.ContainingType) + ")" + on + ")";
            string member = on + "." + Shapes.Id(m.Symbol.Name);
            return m.Use == Use.Get ? member
                : m.Use == Use.Set ? member + " = " + names[0]
                : member + "(" + string.Join(", ", names) + ")";
        }

        // A value from registers, from number i on.
        string Flat(Shape s, string i)
        {
            switch (s.Kind)
            {
                case Kind.Bool:
                    return "c.Int(" + i + ") != 0";
                case Kind.S32:
                    return "c.Int(" + i + ")";
                case Kind.S64:
                    return "c.Long(" + i + ")";
                case Kind.U64:
                    return "(ulong)c.Long(" + i + ")";
                case Kind.F32:
                    return "c.Float(" + i + ")";
                case Kind.F64:
                    return "c.Double(" + i + ")";
                case Kind.Text:
                case Kind.Bytes:
                    return "m." + s.Kind + "(c.Int(" + i + "), c.Int(" + i + " + 1))";
                case Kind.List:
                    return ReadList(s) + "(m, c.Int(" + i + "), c.Int(" + i + " + 1))";
                case Kind.Option:
                    return "m.Which(c.Int(" + i + "), 2) == 0 ? (" + s.Code + ")null : " + Flat(s.Of, i + " + 1");
                case Kind.Enum:
                    return Case(s, "c.Int(" + i + ")");
                case Kind.Record:
                    return s.Code + Owned(s) + "Flat(c, m, " + i + ")";
                case Kind.Object:
                    return ObjectOf(s, "c.Int(" + i + ")");
                default:
                    return "(" + s.Code + ")c.Int(" + i + ")";
            }
        }

        // Of two readers, the one that takes the objects in it from the guest, or the one that borrows them.
        string Owned(Shape s)
        {
            return s.HasObject && (owns || IsGiven(s)) ? ".GuestOwn" : ".Guest";
        }

        string ObjectOf(Shape s, string number)
        {
            return "(m."
                + (owns ? "Taken(" : "Object(")
                + number
                + ") as "
                + s.Code
                + " ?? throw m.Wrong("
                + Quote(s.Symbol.Name)
                + "))";
        }

        string Case(Shape s, string number)
        {
            string which = "m.Which(" + number + ", " + s.Cases.Length + ")";
            return "(" + s.Code + ")" + (s.CountsFromZero ? which : ValuesOf(s) + "[" + which + "]");
        }

        // The number of a case for the value v.
        string Number(Shape s, string v)
        {
            return s.CountsFromZero
                ? G + "GuestEnum.Case((int)" + v + ", " + s.Cases.Length + ")"
                : G + "GuestEnum.Place(" + ValuesOf(s) + ", (int)" + v + ")";
        }

        // The object v, and null for one that the game destroyed. C# compares an interface by its reference alone.
        static string Alive(Shape s, string v)
        {
            return Shapes.CanBeGone(s.Symbol) ? s.Code + ".GuestAlive(" + v + ")" : v;
        }

        // One result in a register.
        string Register(Shape s, string v)
        {
            switch (s.Kind)
            {
                case Kind.Bool:
                    return v + " ? 1 : 0";
                case Kind.F32:
                case Kind.F64:
                    return W + "Bits.Of(" + v + ")";
                case Kind.U64:
                    return "(long)" + v;
                case Kind.Enum:
                    return Number(s, v);
                case Kind.Object:
                    return "m.Keep(" + Alive(s, v) + ", " + Quote("a " + s.Symbol.Name) + ")";
                case Kind.Record:
                    return Register(s.Fields[0].Shape, v + "." + Shapes.Id(s.Fields[0].Symbol.Name));
                default:
                    return v;
            }
        }

        string Read(Shape s, string at)
        {
            switch (s.Kind)
            {
                case Kind.Bool:
                    return "m.Byte(" + at + ") != 0";
                case Kind.U8:
                    return "m.Byte(" + at + ")";
                case Kind.S8:
                    return "(sbyte)m.Byte(" + at + ")";
                case Kind.U16:
                case Kind.S16:
                    return "(" + s.Code + ")m.Short(" + at + ")";
                case Kind.S32:
                    return "m.Int(" + at + ")";
                case Kind.U32:
                    return "(uint)m.Int(" + at + ")";
                case Kind.S64:
                    return "m.Long(" + at + ")";
                case Kind.U64:
                    return "(ulong)m.Long(" + at + ")";
                case Kind.F32:
                    return W + "Bits.Float(m.Int(" + at + "))";
                case Kind.F64:
                    return W + "Bits.Double(m.Long(" + at + "))";
                case Kind.Text:
                case Kind.Bytes:
                    return "m." + s.Kind + "(m.Int(" + at + "), m.Int(" + at + " + 4))";
                case Kind.List:
                    return ReadList(s) + "(m, m.Int(" + at + "), m.Int(" + at + " + 4))";
                case Kind.Option:
                    return "m.Which(m.Byte("
                        + at
                        + "), 2) == 0 ? ("
                        + s.Code
                        + ")null : "
                        + Read(s.Of, at + " + " + s.Offset);
                case Kind.Enum:
                    return Case(s, "m.Byte(" + at + ")");
                case Kind.Record:
                    return s.Code + Owned(s) + "Read(m, " + at + ")";
                default:
                    return ObjectOf(s, "m.Int(" + at + ")");
            }
        }

        void Put(Shape s, string at, string v)
        {
            switch (s.Kind)
            {
                case Kind.Bool:
                    Line("m.PutByte(" + at + ", " + v + " ? 1 : 0);");
                    break;
                case Kind.U8:
                case Kind.S8:
                    Line("m.PutByte(" + at + ", " + v + ");");
                    break;
                case Kind.U16:
                case Kind.S16:
                    Line("m.PutShort(" + at + ", " + v + ");");
                    break;
                case Kind.U32:
                case Kind.S32:
                    Line("m.PutInt(" + at + ", (int)" + v + ");");
                    break;
                case Kind.U64:
                case Kind.S64:
                    Line("m.PutLong(" + at + ", (long)" + v + ");");
                    break;
                case Kind.F32:
                    Line("m.PutInt(" + at + ", (int)" + W + "Bits.Of(" + v + "));");
                    break;
                case Kind.F64:
                    Line("m.PutLong(" + at + ", " + W + "Bits.Of(" + v + "));");
                    break;
                case Kind.Text:
                    Line("m.PutText(" + at + ", " + v + ");");
                    break;
                case Kind.Bytes:
                    Line("m.PutBytes(" + at + ", " + v + ");");
                    break;
                case Kind.List:
                {
                    string x = Variable();
                    Line("var " + x + " = " + v + ";");
                    Line("m.PutPair(" + at + ", " + PutList(s) + "(m, " + x + "), " + x + "." + CountOf(s) + ");");
                    break;
                }
                case Kind.Option:
                {
                    string x = Variable();
                    Line("var " + x + " = " + v + ";");
                    Line("m.PutByte(" + at + ", " + x + " == null ? 0 : 1);");
                    Line("if (" + x + " != null)");
                    Line("{");
                    Put(s.Of, at + " + " + s.Offset, s.Of.Symbol.IsValueType ? x + ".Value" : x);
                    Line("}");
                    break;
                }
                case Kind.Enum:
                    Line("m.PutByte(" + at + ", " + Number(s, v) + ");");
                    break;
                case Kind.Record:
                    Line(v + ".GuestPut(m, " + at + ");");
                    break;
                default:
                    Line("m.PutInt(" + at + ", (int)" + Register(s, v) + ");");
                    break;
            }
        }

        // ---- lists

        string ValuesOf(Shape s)
        {
            string name = "Values_" + s.Word;
            lists[name] = "public static readonly int[] " + name + " = { " + string.Join(", ", s.Values) + " };";
            return G + "GuestLists." + name;
        }

        // new int[n][] and not new int[][n].
        static string NewArray(Shape element, string count)
        {
            string code = element.Code;
            // int[]?[] has the same code as int[][].
            if (element.Kind == Kind.Option && !element.Of.Symbol.IsValueType)
                element = element.Of;
            int i = code.IndexOf('[');
            // An array in the arguments of a generic type is not the one.
            if (i < 0 || element.Kind != Kind.List && element.Kind != Kind.Bytes || element.IsListClass)
                return "new " + code + "[" + count + "]";
            i = code.Length;
            while (code[i - 1] == ']')
                i -= 2;
            return "new " + code.Substring(0, i) + "[" + count + "]" + code.Substring(i);
        }

        string List(string how, Shape s, Func<string> body)
        {
            string name = how + "_" + s.Word;
            if (!lists.ContainsKey(name))
            {
                lists[name] = "";
                lists[name] = body();
            }
            return G + "GuestLists." + name;
        }

        // The lines of a function that is written while another one is.
        string Aside(Action write)
        {
            int was = text.Length,
                deep = depth,
                count = variables;
            depth = 0;
            variables = 0;
            write();
            string r = text.ToString(was, text.Length - was);
            text.Length = was;
            depth = deep;
            variables = count;
            return string.Join("\n", r.Split('\n').Select(l => l.Trim()));
        }

        string ReadList(Shape s)
        {
            return List(owns && s.HasObject ? "Own" : "Read", s, () =>
                Aside(() =>
                {
                    string how = owns && s.HasObject ? "Own_" : "Read_";
                    Line(
                        "public static " + s.Code + " " + how + s.Word + "(" + G + "GuestMemory m, int at, int count)"
                    );
                    Line("{");
                    Line("m.List(at, count, " + s.Of.Size + ", " + (8 + s.Of.Size * 2) + ");");
                    Line("var r = " + (s.IsListClass ? "new " + s.Code + "(count)" : NewArray(s.Of, "count")) + ";");
                    Unchecked(() =>
                    {
                        Line("for (int i = 0; i < count; i++, at += " + s.Of.Size + ")");
                        Line(s.IsListClass ? "r.Add(" + Read(s.Of, "at") + ");" : "r[i] = " + Read(s.Of, "at") + ";");
                    });
                    Line("return r;");
                    Line("}");
                })
            );
        }

        static string CountOf(Shape s)
        {
            return s.IsListClass ? "Count" : "Length";
        }

        // It makes room for the list, fills it and gives its place.
        string PutList(Shape s)
        {
            return List("Put", s, () =>
                Aside(() =>
                {
                    Line("public static int Put_" + s.Word + "(" + G + "GuestMemory m, " + s.Code + " all)");
                    Line("{");
                    Line(
                        "int count = "
                            + G
                            + "GuestMemory.NotNull(all, \"a list\")."
                            + CountOf(s)
                            + ", at = m.Room(count, "
                            + s.Of.Size
                            + ", "
                            + s.Of.Align
                            + ");"
                    );
                    Line("for (int i = 0, to = at; i < count; i++, to += " + s.Of.Size + ")");
                    Line("{");
                    Unchecked(() => Put(s.Of, "to", "all[i]"));
                    Line("}");
                    Line("return at;");
                    Line("}");
                })
            );
        }

        // ---- what a guest offers

        /// <summary>The methods of a class with [GuestExports], and its constructor.</summary>
        public void Offered(Class c)
        {
            Part(c.Symbol, null, () =>
                Half(Plugins, () =>
                {
                    Line("readonly " + G + "GuestCalls guestCalls;");
                    Line(
                        "/// <summary>The functions of a plugin. canLack: one that the plugin does not have is an error when you call it, and not now; Has says which are there. The host has the limits for what the plugin gives.</summary>"
                    );
                    Line(
                        "public "
                            + Shapes.Id(c.Symbol.Name)
                            + "("
                            + W
                            + "Instance guest, bool canLack = false, "
                            + W
                            + "GuestHost host = null)"
                    );
                    Line("{");
                    Line(
                        "guestCalls = new "
                            + G
                            + "GuestCalls(guest, host, "
                            + Quote(c.Interface)
                            + ", "
                            + Quote(string.Join("\n", c.Members.Select(OfferOf)))
                            + ", "
                            + (c.Root != null && Types(c) is string types ? Quote(types) : "null")
                            + ", canLack);"
                    );
                    Line("}");
                    // A repair is asked by the names of what the plugin offers.
                    if (!c.IsForPlugins)
                    {
                        Line("/// <summary>Whether the plugin has this method: Has(nameof(Greet)).</summary>");
                        Line("public bool Has(string method)");
                        Line("{");
                        Line("switch (method)");
                        Line("{");
                        for (int i = 0; i < c.Members.Count; i++)
                            Line("case " + Quote(c.Members[i].Symbol.Name) + ": return guestCalls.Has(" + i + ");");
                        Line("default: return false;");
                        Line("}");
                        Line("}");
                    }
                    for (int i = 0; i < c.Members.Count; i++)
                        Offered(c.Members[i], i);
                })
            );
        }

        // Its name and its registers. More than one for the result stand in the memory of the guest, and it gives their place.
        static string OfferOf(Member m)
        {
            string flat = FlatOf(m, false);
            return m.Kebab
                + " "
                + (Packs(flat) ? "i" : flat)
                + ":"
                + (
                    IsPlaced(m) ? "i"
                    : m.Result != null ? m.Result.Flat
                    : ""
                );
        }

        void Offered(Member m, int number)
        {
            variables = 0;
            List<string> names = m.Arguments.Select(a => Variable()).ToList();
            Line(
                "public partial "
                    + (m.Result == null ? "void" : m.Result.Code)
                    + " "
                    + Shapes.Id(m.Symbol.Name)
                    + "("
                    + string.Join(", ", m.Arguments.Select((a, i) => a.Shape.Code + " " + names[i]))
                    + ")"
            );
            Line("{");
            Unchecked(() =>
            {
                Line("long[] a = guestCalls.Begin(" + number + ", out var m);");
                if (Packs(FlatOf(m, false)))
                {
                    int size = 0,
                        align = 1;
                    var at = new List<int>();
                    foreach (Argument a in m.Arguments)
                    {
                        size = Shape.Up(size, a.Shape.Align);
                        at.Add(size);
                        size += a.Shape.Size;
                        align = Math.Max(align, a.Shape.Align);
                    }
                    Line("int all = m.Room(1, " + Shape.Up(size, align) + ", " + align + ");");
                    for (int i = 0; i < names.Count; i++)
                        Put(m.Arguments[i].Shape, "all + " + at[i], names[i]);
                    Line("a[0] = all;");
                }
                else
                {
                    int register = 0;
                    for (int i = 0; i < names.Count; i++)
                    {
                        Set(m.Arguments[i].Shape, register, names[i]);
                        register += m.Arguments[i].Shape.Flat.Length;
                    }
                }
                Line("long r = guestCalls.Call(" + number + ");");
                if (IsPlaced(m))
                {
                    int offset =
                        !m.CanFail ? 0
                        : m.Result != null ? Math.Max(4, m.Result.Align)
                        : 4;
                    Line("int to = (int)r;");
                    if (m.CanFail)
                    {
                        Line("if (m.Which(m.Byte(to), 2) != 0)");
                        Line("{");
                        Line("string error = m.Text(m.Int(to + " + offset + "), m.Int(to + " + (offset + 4) + "));");
                        Line("guestCalls.End(" + number + ", r);");
                        Line("throw new " + W + "GuestFailed(error);");
                        Line("}");
                    }
                    if (m.Result != null)
                        Line(m.Result.Code + " result = " + Read(m.Result, "to + " + offset) + ";");
                }
                else if (m.Result != null)
                    Line(m.Result.Code + " result = " + Given(m.Result) + ";");
                Line("guestCalls.End(" + number + ", r);");
                if (m.Result != null)
                    Line("return result;");
            });
            Line("}");
        }

        // A value from the one register of a result.
        string Given(Shape s)
        {
            switch (s.Kind)
            {
                case Kind.Bool:
                    return "(int)r != 0";
                case Kind.F32:
                    return W + "Bits.Float(r)";
                case Kind.F64:
                    return W + "Bits.Double(r)";
                case Kind.Enum:
                    return Case(s, "(int)r");
                case Kind.Record:
                    return "new "
                        + s.Code
                        + " { "
                        + Shapes.Id(s.Fields[0].Symbol.Name)
                        + " = "
                        + Given(s.Fields[0].Shape)
                        + " }";
                default:
                    return "(" + s.Code + ")r";
            }
        }

        // Puts a value into registers, from number i on.
        void Set(Shape s, int i, string v)
        {
            switch (s.Kind)
            {
                case Kind.Text:
                    Line("m.SetText(a, " + i + ", " + v + ");");
                    break;
                case Kind.Bytes:
                    Line("m.SetBytes(a, " + i + ", " + v + ");");
                    break;
                case Kind.List:
                {
                    string x = Variable();
                    Line("var " + x + " = " + v + ";");
                    Line("a[" + i + "] = " + PutList(s) + "(m, " + x + ");");
                    Line("a[" + (i + 1) + "] = " + x + "." + CountOf(s) + ";");
                    break;
                }
                // Without a value the registers behind it keep what an earlier call had, and no guest looks there.
                case Kind.Option:
                {
                    string x = Variable();
                    Line("var " + x + " = " + v + ";");
                    Line("a[" + i + "] = " + x + " == null ? 0 : 1;");
                    Line("if (" + x + " != null)");
                    Line("{");
                    Set(s.Of, i + 1, s.Of.Symbol.IsValueType ? x + ".Value" : x);
                    Line("}");
                    break;
                }
                case Kind.Record:
                    foreach (Field f in s.Fields)
                        Set(f.Shape, i + f.Register, v + "." + Shapes.Id(f.Symbol.Name));
                    break;
                default:
                    Line("a[" + i + "] = " + Register(s, v) + ";");
                    break;
            }
        }

        // ---- a member for scripts

        void Script(int number, Member m)
        {
            variables = 0;
            Line("case " + number + ":");
            Line("{");
            var names = new List<string>();
            foreach (Argument a in m.Arguments)
            {
                string v = Variable();
                names.Add(v);
                Line("p.Next();");
                Line(
                    a.Shape.Code
                        + " "
                        + v
                        + " = "
                        + (
                            a.Default == null
                                ? Take(a.Shape, "p")
                                // null is a value of its own where the type has one.
                                : (a.Shape.Kind == Kind.Option ? "p.IsMissing()" : "p.IsNull()")
                                    + " ? "
                                    + a.Default
                                    + " : "
                                    + Take(a.Shape, "p")
                        )
                        + ";"
                );
            }
            string call = CallOf(m, "this", names);
            if (m.IsLater)
            {
                Line("p.Later(" + call + (m.IsValueTask ? ".AsTask()" : "") + ", (q, t) =>");
                Line("{");
                string end = "((" + TaskOf(m) + ")t).GetAwaiter().GetResult()";
                if (m.Result == null)
                {
                    Line(end + ";");
                    Line("q.GiveNull();");
                }
                else
                {
                    Line(m.Result.Code + " r = " + end + ";");
                    Give(m.Result, "r", "q");
                }
                Line("});");
            }
            else if (m.Result == null)
            {
                Line(call + ";");
                Line("p.GiveNull();");
            }
            else
            {
                Line(m.Result.Code + " r = " + call + ";");
                Give(m.Result, "r");
            }
            Line("return;");
            Line("}");
        }

        string Take(Shape s, string p)
        {
            switch (s.Kind)
            {
                case Kind.Bool:
                    return p + ".Bool()";
                case Kind.F64:
                    return p + ".Double()";
                case Kind.F32:
                    return "(float)" + p + ".Double()";
                case Kind.S64:
                    return p + ".Long(long.MinValue, long.MaxValue)";
                case Kind.U64:
                    return "(ulong)" + p + ".Long(0, long.MaxValue)";
                case Kind.Text:
                    return p + ".Text()";
                case Kind.Bytes:
                    return p + ".Bytes()";
                case Kind.List:
                    return TakeList(s) + "(" + p + ")";
                case Kind.Option:
                    return p + ".IsNull() ? (" + s.Code + ")null : " + Take(s.Of, p);
                case Kind.Enum:
                    return "("
                        + s.Code
                        + ")"
                        + (
                            s.CountsFromZero
                                ? p + ".Case(" + Quote(s.Names) + ")"
                                : ValuesOf(s) + "[" + p + ".Case(" + Quote(s.Names) + ")]"
                        );
                case Kind.Record:
                    return s.Code + ".GuestTake(" + p + ")";
                case Kind.Object:
                    return "("
                        + p
                        + ".Object() as "
                        + s.Code
                        + " ?? throw "
                        + p
                        + ".NotA("
                        + Quote(s.Symbol.Name)
                        + "))";
                default:
                    return "(" + s.Code + ")" + p + ".Long(" + s.Code + ".MinValue, " + s.Code + ".MaxValue)";
            }
        }

        void Give(Shape s, string v, string p = "p")
        {
            switch (s.Kind)
            {
                case Kind.F32:
                    Line(p + ".Give((double)" + v + ");");
                    break;
                case Kind.Bool:
                case Kind.F64:
                case Kind.Text:
                case Kind.Bytes:
                case Kind.U64:
                    Line(p + ".Give(" + v + ");");
                    break;
                case Kind.List:
                    Line(GiveList(s) + "(" + p + ", " + v + ");");
                    break;
                case Kind.Option:
                {
                    string x = Variable();
                    Line("var " + x + " = " + v + ";");
                    Line("if (" + x + " == null)");
                    Line("    " + p + ".GiveNull();");
                    Line("else");
                    Line("{");
                    Give(s.Of, s.Of.Symbol.IsValueType ? x + ".Value" : x, p);
                    Line("}");
                    break;
                }
                case Kind.Enum:
                    Line(p + ".GiveCase(" + Quote(s.Names) + ", " + Number(s, v) + ");");
                    break;
                case Kind.Record:
                    Line(v + ".GuestGive(" + p + ");");
                    break;
                case Kind.Object:
                    Line(p + ".Give((" + G + "IGuest)" + Alive(s, v) + ");");
                    break;
                default:
                    Line(p + ".Give((long)" + v + ");");
                    break;
            }
        }

        string TakeList(Shape s)
        {
            return List("Take", s, () =>
                Aside(() =>
                {
                    Line("public static " + s.Code + " Take_" + s.Word + "(" + G + "Packed p)");
                    Line("{");
                    Line("int count = p.List(" + (8 + s.Of.Size * 2) + ");");
                    Line("var r = " + (s.IsListClass ? "new " + s.Code + "(count)" : NewArray(s.Of, "count")) + ";");
                    Line("for (int i = 0; i < count; i++)");
                    Line(s.IsListClass ? "r.Add(" + Take(s.Of, "p") + ");" : "r[i] = " + Take(s.Of, "p") + ";");
                    Line("return r;");
                    Line("}");
                })
            );
        }

        string GiveList(Shape s)
        {
            return List("Give", s, () =>
                Aside(() =>
                {
                    Line("public static void Give_" + s.Word + "(" + G + "Packed p, " + s.Code + " all)");
                    Line("{");
                    Line("if (all == null)");
                    Line("{");
                    Line("p.GiveNull();");
                    Line("return;");
                    Line("}");
                    string count = s.IsListClass ? "all.Count" : "all.Length";
                    Line("p.GiveList(" + count + ");");
                    Line("for (int i = 0; i < " + count + "; i++)");
                    Line("{");
                    Give(s.Of, "all[i]");
                    Line("}");
                    Line("}");
                })
            );
        }
    }
}
