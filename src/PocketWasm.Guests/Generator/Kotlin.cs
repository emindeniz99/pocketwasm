using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace PocketWasm.Guests.Generator
{
    /// <summary>name.kt: a class for plugins in Kotlin, over the same functions that name.wit names. guest.kt has what all of them share. In every name that ends in _0 or another number is a word that no guest can write, so it meets no name of a game.</summary>
    sealed class Kotlin
    {
        readonly Reach reach;
        readonly Dictionary<string, string> types = new Dictionary<string, string>();
        readonly StringBuilder text = new StringBuilder();
        readonly List<string> outside = new List<string>();
        string module;
        int number,
            depth;

        public Kotlin(Reach reach)
        {
            this.reach = reach;
        }

        static readonly HashSet<string> Words = new HashSet<string>(
                "as break class continue do else false for fun if in interface is null object package return super this throw true try typealias typeof val var when while".Split(
                    ' '
                )
            ),
            // What the file itself uses.
            Types = new HashSet<string>(
                "Any AutoCloseable Boolean Byte ByteArray Double Exception Float GuestFailed GuestObject Int List Long Short String UByte UInt ULong UShort Unit OptIn WasmExport WasmImport".Split(
                    ' '
                )
            ),
            Functions = new HashSet<string> { "close", "equals", "hashCode", "toString" };

        static string Name(string name)
        {
            return Words.Contains(name) ? name + "_" : name;
        }

        static string Upper(string name)
        {
            return char.ToUpperInvariant(name[0]) + name.Substring(1);
        }

        void Line(string line)
        {
            text.Append(line).Append('\n');
        }

        public string Write(Class c)
        {
            string wit = Shapes.Kebab(c.Root),
                own = c.Interface != null ? c.Symbol.Name : Name(c.Root);
            module = "guest:" + wit + "/" + wit;
            var taken = new HashSet<string>(Types) { own };
            foreach (Shape s in reach.From(c))
            {
                string type = reach.NamesOf(c)[s.Code].Script;
                while (!taken.Add(type))
                    type += "_";
                types[s.Code] = type;
            }
            Line("// Made from " + c.Symbol.Name + " in C#. Change it there. It needs guest.kt.");
            Line("@file:OptIn(ExperimentalWasmInterop::class)");
            Line("package guest." + Name(c.Root));
            Line("");
            Line("import guest.*");
            Line("import kotlin.wasm.*");
            foreach (Shape s in reach.From(c))
            {
                Line("");
                Comment("", s.Symbol);
                string type = types[s.Code];
                if (s.Kind == Kind.Enum)
                    Line("enum class " + type + " { " + string.Join(", ", s.Cases.Select(Upper)) + " }");
                else if (s.Kind == Kind.Record)
                    Record(s, type);
                else
                {
                    string drop = Import("[resource-drop]" + reach.NamesOf(c)[s.Code].Wit, "i", "");
                    Line("class " + type + " internal constructor(number: Int) : GuestObject(number) {");
                    Line("    override fun drop_0(number: Int) = " + drop + "(number)");
                    Members(reach.ClassOf(s), "[method]" + reach.NamesOf(c)[s.Code].Wit + ".");
                    Line("    companion object {");
                    Questions(reach.ClassOf(s), null, "        ", "[static]" + reach.NamesOf(c)[s.Code].Wit + ".");
                    Line("    }");
                    Line("}");
                }
            }
            Line("");
            Comment("", c.Symbol);
            if (c.Interface == null)
            {
                Line("object " + own + " {");
                Members(c, null);
                Questions(c, reach.NamesOf(c).Values.Select(n => n.Wit), "    ", "");
                Line("}");
            }
            else
                Offered(c, own);
            Line("");
            foreach (string one in outside)
                Line(one);
            return text.ToString();
        }

        void Comment(string before, ISymbol s, params string[] more)
        {
            string[] said = Files
                .SaidToPlugins(s)
                .Concat(more)
                .Select(l => l.Replace("*/", "* /").Replace("/*", "/ *"))
                .ToArray();
            if (said.Length > 0)
                Line(before + "/** " + string.Join("\n" + before + " * ", said) + " */");
        }

        // ---- types

        string TypeOf(Shape s)
        {
            switch (s.Kind)
            {
                case Kind.Bool:
                    return "Boolean";
                case Kind.U8:
                    return "UByte";
                case Kind.S8:
                    return "Byte";
                case Kind.U16:
                    return "UShort";
                case Kind.S16:
                    return "Short";
                case Kind.U32:
                    return "UInt";
                case Kind.S32:
                    return "Int";
                case Kind.U64:
                    return "ULong";
                case Kind.S64:
                    return "Long";
                case Kind.F32:
                    return "Float";
                case Kind.F64:
                    return "Double";
                case Kind.Text:
                    return "String";
                case Kind.Bytes:
                    return "ByteArray";
                case Kind.List:
                    return "List<" + TypeOf(s.Of) + ">";
                case Kind.Option:
                    return TypeOf(s.Of) + "?";
                default:
                    return types[s.Code];
            }
        }

        static string Registers(string flat, Func<char, int, string> one)
        {
            return string.Join(
                ", ",
                flat.Select(
                    (f, i) =>
                        one(f, i)
                        + (
                            f == 'i' ? "Int"
                            : f == 'l' ? "Long"
                            : f == 'f' ? "Float"
                            : "Double"
                        )
                )
            );
        }

        void Record(Shape s, string type)
        {
            Line("data class " + type + "(");
            foreach (Field f in s.Fields)
            {
                Comment("    ", f.Symbol);
                Line("    val " + Name(f.Name) + ": " + TypeOf(f.Shape) + ",");
            }
            Line(")");
            outside.Add("private fun put_0(at_0: Int, x_0: " + type + ") {");
            foreach (Field f in s.Fields)
                outside.Add("    " + Put(f.Shape, Plus("at_0", f.At), "x_0." + Name(f.Name), reach.IsGiven(s)));
            outside.Add("}");
            outside.Add(
                "private fun get_"
                    + type
                    + "_0(at_0: Int): "
                    + type
                    + " = "
                    + type
                    + "("
                    + string.Join(", ", s.Fields.Select(f => Get(f.Shape, Plus("at_0", f.At))))
                    + ")"
            );
        }

        // ---- values

        static string Plus(string at, int offset)
        {
            int plus = at.IndexOf(" + ");
            if (plus > 0)
            {
                offset += int.Parse(at.Substring(plus + 3));
                at = at.Substring(0, plus);
            }
            return offset == 0 ? at : at + " + " + offset;
        }

        // The one register of a value.
        string Register(Shape s, string x, bool owns = false)
        {
            switch (s.Kind)
            {
                case Kind.Bool:
                    return "(if (" + x + ") 1 else 0)";
                case Kind.U64:
                    return x + ".toLong()";
                case Kind.S32:
                case Kind.S64:
                case Kind.F32:
                case Kind.F64:
                    return x;
                case Kind.Enum:
                    return x + ".ordinal";
                case Kind.Object:
                    return x + (owns ? ".give_0()" : ".number_0");
                case Kind.Record:
                    return Register(s.Fields[0].Shape, x + "." + Name(s.Fields[0].Name));
                default:
                    return x + ".toInt()";
            }
        }

        // A value out of its registers.
        string From(Shape s, IEnumerator<string> registers)
        {
            if (s.Kind == Kind.Record)
                return types[s.Code] + "(" + string.Join(", ", s.Fields.Select(f => From(f.Shape, registers))) + ")";
            registers.MoveNext();
            string r = registers.Current;
            switch (s.Kind)
            {
                case Kind.Bool:
                    return r + " != 0";
                case Kind.Enum:
                    return types[s.Code] + ".entries[" + r + "]";
                case Kind.Object:
                    return types[s.Code] + "(" + r + ")";
                case Kind.Option:
                    return "if (" + r + " == 0) null else " + From(s.Of, registers);
                case Kind.Text:
                case Kind.Bytes:
                    registers.MoveNext();
                    return (s.Kind == Kind.Text ? "toText_0(" : "toBytes_0(") + r + ", " + registers.Current + ")";
                case Kind.List:
                    registers.MoveNext();
                    return "toList_0("
                        + r
                        + ", "
                        + registers.Current
                        + ", "
                        + s.Of.Size
                        + ")"
                        + Each(s, "p", p => Get(s.Of, p));
                case Kind.S32:
                case Kind.S64:
                case Kind.F32:
                case Kind.F64:
                    return r;
                default:
                    return r + ".to" + TypeOf(s) + "()";
            }
        }

        // Lists stand in lists, and each has names of its own.
        string Each(Shape s, string names, Func<string, string> body)
        {
            depth++;
            string r =
                " { "
                + string.Join(", ", names.Split(' ').Select(n => n + "_" + depth))
                + " -> "
                + body("p_" + depth)
                + " }";
            depth--;
            return r;
        }

        string List(Shape s, string x, bool owns)
        {
            return "list_0("
                + x
                + ", "
                + s.Of.Size
                + ")"
                + Each(s, "p x", p => Put(s.Of, p, "x" + p.Substring(1), owns));
        }

        string Put(Shape s, string at, string x, bool owns = false)
        {
            switch (s.Kind)
            {
                case Kind.Text:
                    return "putLong_0(" + at + ", text_0(" + x + "))";
                case Kind.Bytes:
                    return "putLong_0(" + at + ", bytes_0(" + x + "))";
                case Kind.List:
                    return "putLong_0(" + at + ", " + List(s, x, owns) + ")";
                case Kind.Option:
                    return "if ("
                        + x
                        + " == null) putByte_0("
                        + at
                        + ", 0) else { putByte_0("
                        + at
                        + ", 1); "
                        + Put(s.Of, Plus(at, s.Offset), x, owns)
                        + " }";
                case Kind.Record:
                    return "put_0(" + at + ", " + x + ")";
                case Kind.F32:
                    return "putInt_0(" + at + ", " + x + ".toRawBits())";
                case Kind.F64:
                    return "putLong_0(" + at + ", " + x + ".toRawBits())";
                default:
                    return "put" + Width(s) + "_0(" + at + ", " + Register(s, x, owns) + ")";
            }
        }

        static string Width(Shape s)
        {
            return s.Size == 1 ? "Byte"
                : s.Size == 2 ? "Short"
                : s.Size == 4 ? "Int"
                : "Long";
        }

        string Get(Shape s, string at)
        {
            switch (s.Kind)
            {
                case Kind.Text:
                    return "getText_0(" + at + ")";
                case Kind.Bytes:
                    return "getBytes_0(" + at + ")";
                case Kind.List:
                    return "getList_0(" + at + ", " + s.Of.Size + ")" + Each(s, "p", p => Get(s.Of, p));
                case Kind.Option:
                    return "if (getByte_0(" + at + ") == 0) null else " + Get(s.Of, Plus(at, s.Offset));
                case Kind.Record:
                    return "get_" + types[s.Code] + "_0(" + at + ")";
                default:
                    return From(s, Load(s, at).GetEnumerator());
            }
        }

        // The registers of a value that stands in the memory.
        IEnumerable<string> Load(Shape s, string at)
        {
            switch (s.Kind)
            {
                case Kind.Text:
                case Kind.Bytes:
                case Kind.List:
                    return new[] { "getInt_0(" + at + ")", "getInt_0(" + Plus(at, 4) + ")" };
                case Kind.Option:
                    return new[] { "getByte_0(" + at + ")" }.Concat(Load(s.Of, Plus(at, s.Offset)));
                case Kind.Record:
                    return s.Fields.SelectMany(f => Load(f.Shape, Plus(at, f.At)));
                case Kind.F32:
                    return new[] { "Float.fromBits(getInt_0(" + at + "))" };
                case Kind.F64:
                    return new[] { "Double.fromBits(getLong_0(" + at + "))" };
                default:
                    return new[] { "get" + Width(s) + "_0(" + at + ")" };
            }
        }

        // ---- what the game gives

        string Import(string name, string flat, string result)
        {
            string r = name.Substring(name.LastIndexOfAny(new[] { ']', '.' }) + 1).Replace('-', '_') + "_" + ++number;
            outside.Add(
                "@WasmImport(\""
                    + module
                    + "\", \""
                    + name
                    + "\") private external fun "
                    + r
                    + "("
                    + Registers(flat, (f, i) => "r" + i + ": ")
                    + ")"
                    + (result == "" ? "" : ": " + Registers(result, (f, i) => ""))
            );
            return r;
        }

        void Members(Class c, string method)
        {
            foreach (Member m in c.Members)
            {
                Member other = c.Members.FirstOrDefault(o =>
                    o != m && o.Use != Use.Call && SymbolEqualityComparer.Default.Equals(o.Symbol, m.Symbol)
                );
                // Nothing in game.boss.hp looks like something to close, so what gives an object is a function.
                if (other != null && (m.Use == Use.Get ? m : other).Result?.HasObject == true)
                    other = null;
                if (m.Use == Use.Set && other != null)
                    continue;
                Say(m);
                string result = m.Result == null ? "" : ": " + TypeOf(m.Result);
                if (m.Use == Use.Get && !m.Result.HasObject)
                {
                    Line("    " + (other == null ? "val " : "var ") + Name(m.Name) + result);
                    Body("        get()", m, method);
                    if (other != null)
                        Body("        set(value)", other, method);
                }
                else
                    Body("    " + Head(m, method != null), m, method);
            }
        }

        void Questions(Class c, IEnumerable<string> types, string before, string at)
        {
            Line(before + "// Whether this app has it. A plugin that asks starts in an older app too.");
            foreach (Member m in c.Members)
                if (c.CanAsk(m, types))
                    Line(
                        before
                            + "fun has"
                            + (m.Use == Use.Set ? "Set" : "")
                            + Upper(m.Name)
                            + "(): Boolean = "
                            + Import(at + m.Question, "", "i")
                            + "() != 0"
                    );
        }

        void Say(Member m)
        {
            var more = new List<string>();
            if (m.Result?.HasObject == true)
                more.Add(
                    m.Result.Kind == Kind.List
                        ? "Close each of them when you are done with it."
                        : "Close it when you are done with it, best with `use { }`."
                );
            if (m.IsLater)
                more.Add("The answer can take a while, and the caller waits.");
            if (m.CanFail)
                more.Add("@throws GuestFailed with the reason when it does not work");
            Comment("    ", m.Symbol, more.ToArray());
        }

        // A property that can only be set has no form in Kotlin.
        string Head(Member m, bool isObject)
        {
            string name =
                m.Use == Use.Set ? "set" + Upper(m.Name)
                : Functions.Contains(m.Name) && (isObject || m.Name != "close") ? m.Name + "_"
                : Name(m.Name);
            return "fun "
                + name
                + "("
                + string.Join(", ", m.Arguments.Select((a, i) => Name(a.Name) + ": " + TypeOf(a.Shape) + Default(m, i)))
                + ")"
                + (m.Result == null ? "" : ": " + TypeOf(m.Result));
        }

        string Default(Member m, int i)
        {
            if (m.Arguments[i].Default == null)
                return "";
            object v = ((IMethodSymbol)m.Symbol).Parameters[i].ExplicitDefaultValue;
            Shape s = m.Arguments[i].Shape;
            if (v == null)
                return s.Kind == Kind.Option ? " = null" : "";
            if (s.Kind == Kind.Option)
                s = s.Of;
            if (s.Kind == Kind.Enum)
            {
                int at = Array.IndexOf(s.Values, (int)(v is ulong u ? (long)u : Convert.ToInt64(v)));
                return at < 0 ? "" : " = " + types[s.Code] + "." + Upper(s.Cases[at]);
            }
            if (v is string t)
                return " = \""
                    + string.Concat(
                        t.Select(c =>
                            c < ' ' || c > '~' || "\"\\$".IndexOf(c) >= 0
                                ? "\\u" + ((int)c).ToString("x4")
                                : c.ToString()
                        )
                    )
                    + "\"";
            if (v is bool b)
                return b ? " = true" : " = false";
            // The smallest numbers have no literal of their own there.
            if (v is long.MinValue || v is int.MinValue)
                return " = " + TypeOf(s) + ".MIN_VALUE";
            if (v is double || v is float)
            {
                double d = Convert.ToDouble(v);
                string type = TypeOf(s);
                if (double.IsNaN(d) || double.IsInfinity(d))
                    return " = "
                        + type
                        + "."
                        + (
                            double.IsNaN(d) ? "NaN"
                            : d > 0 ? "POSITIVE_INFINITY"
                            : "NEGATIVE_INFINITY"
                        );
                return " = "
                    + (
                        v is float f
                            ? f.ToString("R", CultureInfo.InvariantCulture)
                            : d.ToString("R", CultureInfo.InvariantCulture)
                    )
                    + (v is float ? "f" : ".to" + type + "()");
            }
            string whole = Convert.ToString(v, CultureInfo.InvariantCulture);
            return " = "
                + whole
                + (
                    s.Kind == Kind.U64 ? "uL"
                    : s.Kind == Kind.S64 ? "L"
                    : s.Kind == Kind.U8 || s.Kind == Kind.U16 || s.Kind == Kind.U32 ? "u"
                    : ""
                );
        }

        static int Offset(Member m)
        {
            return m.CanFail && m.Result != null ? Math.Max(4, m.Result.Align)
                : m.CanFail ? 4
                : 0;
        }

        // How much room the result takes in the memory: its value, or the text of an error.
        static int RoomOf(Member m)
        {
            int size = Offset(m) + Math.Max(m.CanFail ? 8 : 0, m.Result == null ? 0 : m.Result.Size);
            return Shape.Up(size, 8);
        }

        void Body(string head, Member m, string method)
        {
            string flat = Writer.FlatOf(m, method != null);
            bool packs = Writer.Packs(flat),
                isPlaced = Writer.IsPlaced(m);
            string call = Import(
                method + m.Kebab,
                (packs ? "i" : flat) + (isPlaced ? "i" : ""),
                !isPlaced && m.Result != null ? m.Result.Flat : ""
            );
            var lines = new List<string>();
            var registers = new List<string>();
            if (packs)
            {
                List<int> places = PlacesOf(m, method != null ? 4 : 0, out int size);
                lines.Add("val all_0 = room_0(" + size + ")");
                registers.Add("all_0");
                if (method != null)
                    lines.Add("putInt_0(all_0, number_0)");
                for (int i = 0; i < places.Count; i++)
                    lines.Add(Put(m.Arguments[i].Shape, Plus("all_0", places[i]), Name(m.Arguments[i].Name)));
            }
            else
            {
                if (method != null)
                    registers.Add("number_0");
                for (int i = 0; i < m.Arguments.Count; i++)
                    Give(m.Arguments[i].Shape, Name(m.Arguments[i].Name), "a_" + i, lines, registers);
            }
            bool isKept = m.IsLater && isPlaced;
            if (isPlaced)
            {
                if (!isKept && lines.Count > 0)
                    lines.Add("val to_0 = room_0(" + RoomOf(m) + ")");
                registers.Add("to_0");
            }
            call += "(" + string.Join(", ", registers) + ")";
            if (lines.Count > 0)
            {
                lines.Insert(0, "val mark_0 = top_0");
                lines.Add("ready_0(mark_0)");
            }
            if (!isPlaced && lines.Count == 0)
            {
                Line(head + (m.Result == null ? " { " + call + " }" : " = " + From(m.Result, One(call))));
                return;
            }
            if (isPlaced && !isKept && lines.Count == 0)
                lines.Add("val to_0 = place_0(" + RoomOf(m) + ")");
            Line(head + " {");
            string before = head.Substring(0, head.Length - head.TrimStart().Length) + "    ";
            foreach (string one in lines)
                Line(before + one);
            if (!isPlaced)
                Line(before + (m.Result == null ? call : "return " + From(m.Result, One(call))));
            else
            {
                string result = m.Result == null ? "" : Get(m.Result, Plus("to_0", Offset(m)));
                string check = m.CanFail ? "check_0(to_0, " + Offset(m) + ")" : null;
                if (isKept)
                    Line(before + (result == "" ? "" : "return ") + "later_0(" + RoomOf(m) + ") { to_0 ->");
                string inner = isKept ? before + "    " : before;
                Line(inner + call);
                if (check != null)
                    Line(inner + check);
                if (result != "")
                    Line(inner + (isKept ? "" : "return ") + result);
                if (isKept)
                    Line(before + "}");
            }
            Line(before.Substring(4) + "}");
        }

        static IEnumerator<string> One(string x)
        {
            yield return x;
        }

        static List<int> PlacesOf(Member m, int at, out int size)
        {
            var r = new List<int>();
            foreach (Argument a in m.Arguments)
            {
                r.Add(at = Shape.Up(at, a.Shape.Align));
                at += a.Shape.Size;
            }
            size = Shape.Up(at, 8);
            return r;
        }

        // An argument as registers.
        void Give(Shape s, string x, string name, List<string> lines, List<string> to)
        {
            if (s.Flat.Length == 1)
                to.Add(Register(s, x));
            else if (s.Kind == Kind.Option && s.Of.Flat.Length == 1)
            {
                to.Add("if (" + x + " == null) 0 else 1");
                to.Add(
                    "if ("
                        + x
                        + " == null) "
                        + (
                            s.Flat[1] == 'i' ? "0"
                            : s.Flat[1] == 'l' ? "0L"
                            : s.Flat[1] == 'f' ? "0f"
                            : "0.0"
                        )
                        + " else "
                        + Register(s.Of, x)
                );
            }
            else if (s.Kind == Kind.Text || s.Kind == Kind.Bytes || s.Kind == Kind.List)
            {
                lines.Add(
                    "val "
                        + name
                        + " = "
                        + (
                            s.Kind == Kind.Text ? "text_0(" + x + ")"
                            : s.Kind == Kind.Bytes ? "bytes_0(" + x + ")"
                            : List(s, x, false)
                        )
                );
                to.Add("at_0(" + name + ")");
                to.Add("length_0(" + name + ")");
            }
            else
            {
                lines.Add("val " + name + " = room_0(" + s.Size + ")");
                lines.Add(Put(s, name, x));
                to.AddRange(Load(s, name));
            }
        }

        // ---- what the plugin offers

        void Offered(Class c, string own)
        {
            Line("interface " + own + " {");
            foreach (Member m in c.Members)
            {
                Say(m);
                Line("    " + Head(m, false));
            }
            Line("}");
            Line("");
            Line("/** What the plugin offers: its main sets it. */");
            string on = Name(c.Root);
            Line("lateinit var " + on + ": " + own);
            foreach (Member m in c.Members)
            {
                string flat = Writer.FlatOf(m, false);
                bool packs = Writer.Packs(flat),
                    isPlaced = Writer.IsPlaced(m);
                outside.Add(
                    "@WasmExport(\""
                        + c.Interface
                        + "#"
                        + m.Kebab
                        + "\") internal fun "
                        + m.Kebab.Replace('-', '_')
                        + "_"
                        + ++number
                        + "("
                        + Registers(packs ? "i" : flat, (f, i) => "r_" + i + ": ")
                        + ")"
                        + (
                            isPlaced ? ": Int"
                            : m.Result != null ? ": " + Registers(m.Result.Flat, (f, i) => "")
                            : ""
                        )
                        + " {"
                );
                IEnumerable<string> values;
                if (packs)
                {
                    List<int> places = PlacesOf(m, 0, out int size);
                    outside.AddRange(
                        places.Select((p, i) => "    val a_" + i + " = " + Get(m.Arguments[i].Shape, Plus("r_0", p)))
                    );
                    // What C# asked for, without the blanks behind it.
                    outside.Add("    free_0(r_0, " + size + ")");
                    values = places.Select((p, i) => "a_" + i);
                }
                else
                {
                    IEnumerator<string> registers = flat.Select((f, i) => "r_" + i).GetEnumerator();
                    values = m.Arguments.Select(a => From(a.Shape, registers));
                }
                string call =
                    on + "." + Head(m, false).Substring(4).Split('(')[0] + "(" + string.Join(", ", values) + ")";
                if (!isPlaced)
                    outside.Add("    " + (m.Result == null ? call : "return " + Register(m.Result, call)));
                else
                {
                    // C# reads the result before anything else of the plugin runs.
                    int offset = Offset(m);
                    string room = "val mark_0 = top_0; val to_0 = room_0(" + RoomOf(m) + ")";
                    if (m.CanFail)
                        outside.Add("    " + room + "\n    try {");
                    outside.Add("    " + (m.Result == null ? "" : "val result_0 = ") + call);
                    if (!m.CanFail)
                        outside.Add("    " + room);
                    if (m.Result != null)
                        outside.Add("    " + Put(m.Result, Plus("to_0", offset), "result_0"));
                    if (m.CanFail)
                        outside.Add(
                            "    putByte_0(to_0, 0)\n    } catch (e: GuestFailed) { putByte_0(to_0, 1); putLong_0("
                                + Plus("to_0", offset)
                                + ", text_0(e.message!!)) }"
                        );
                    outside.Add("    ready_0(mark_0)\n    return to_0");
                }
                outside.Add("}");
            }
        }

        public const string Shared =
            @"// Made from PocketWasm's generator in C#. Change it there. What the files for Kotlin share, such as game.kt: values in the memory of the plugin, laid out as the canonical ABI says. For Kotlin 2.5.
// The names end in _0, for no class of a game can have such a name. Nothing here is for you but GuestFailed and GuestObject.
@file:OptIn(ExperimentalWasmInterop::class, UnsafeWasmMemoryApi::class, ComponentModelInternalApi::class)
package guest

import kotlin.wasm.ExperimentalWasmInterop
import kotlin.wasm.WasmExport
import kotlin.wasm.WasmImport
import kotlin.wasm.unsafe.*

/** The game says why something does not work. For a function that the plugin offers: throw it, and the game gets the message. */
class GuestFailed(message: String) : Exception(message)

/** An object of the game. The plugin holds it until it calls [close], or `use { }` does. */
abstract class GuestObject internal constructor(private var number: Int) : AutoCloseable {
    internal val number_0: Int get() = if (number != 0) number else error(""this object of the game is closed"")
    internal abstract fun drop_0(number: Int)

    // The game has it from now on.
    internal fun give_0(): Int = number_0.also { number = 0 }

    override fun close() { if (number != 0) drop_0(give_0()) }
}

internal fun getByte_0(at: Int): Int = Pointer(at.toUInt()).loadByte().toInt() and 255
internal fun getShort_0(at: Int): Int = Pointer(at.toUInt()).loadShort().toInt() and 65535
internal fun getInt_0(at: Int): Int = Pointer(at.toUInt()).loadInt()
internal fun getLong_0(at: Int): Long = Pointer(at.toUInt()).loadLong()
internal fun putByte_0(at: Int, x: Int) = Pointer(at.toUInt()).storeByte(x.toByte())
internal fun putShort_0(at: Int, x: Int) = Pointer(at.toUInt()).storeShort(x.toShort())
internal fun putInt_0(at: Int, x: Int) = Pointer(at.toUInt()).storeInt(x)
internal fun putLong_0(at: Int, x: Long) = Pointer(at.toUInt()).storeLong(x)

// ---- room for arguments: C# reads them before anything else of the plugin runs, so each call begins at the same place again

private var begin = 0
private var end = 0
internal var top_0 = 0

internal fun room_0(size: Int): Int {
    var at = (top_0 + 7) and -8
    if (size > end - at) {
        // The one before stays, for a call that stands around this one can have its values there.
        val all = maxOf(size, (end - begin) * 2, 1024)
        begin = take_0(all); end = begin + all; at = begin
    }
    top_0 = at + size
    return at
}

/** The arguments stand there now, and C# reads them next. */
internal fun ready_0(top: Int) { top_0 = if (top in begin..end) top else begin }

/** Room for a result: C# writes it at the end, and the plugin reads it at once. */
internal fun place_0(size: Int): Int { val top = top_0; val at = room_0(size); ready_0(top); return at }

// ---- room for results, which C# asks for: all pieces of one result, and then the plugin reads them all. So 4 KB serve again and again. Kotlin's own way costs 1,400 steps for each piece

private const val SMALL = 4096
private var small = 0
private var got = 0

// Calls that wait. Their answers can stand there while others run, so all room comes from Kotlin then.
private var waiting = 0

/** C# takes this before cabi_realloc, which Kotlin's library has. */
@WasmExport(""guest_realloc"")
internal fun realloc_0(old: Int, size: Int, align: Int, new: Int): Int {
    if (small == 0) { small = take_0(SMALL); got = small }
    val at = (got + 7) and -8
    if (waiting > 0 || old != 0 || new > small + SMALL - at) return componentModelRealloc(old, size, new)
    got = at + new
    return at
}

internal fun take_0(size: Int): Int = componentModelRealloc(0, 0, size)

internal fun free_0(at: Int, size: Int) {
    if (size == 0) return
    if (small == 0 || at < small || at >= small + SMALL) componentModelRealloc(at, size, 0)
    else got = small
}

internal inline fun <T> later_0(size: Int, use: (Int) -> T): T {
    val at = take_0(size)
    waits_0(1)
    try { return use(at) } finally { waits_0(-1); free_0(at, size) }
}
internal fun waits_0(more: Int) { waiting += more }

// ---- the words of an exception that nobody caught. Only Kotlin knows them, so C# calls this, and again_0 throws that exception once more

@WasmImport(""guest"", ""again"") private external fun again_0()

@WasmExport(""guest_words"")
internal fun words_0(): Int {
    try { again_0() } catch (e: Throwable) {
        var words = e.toString()
        var from = e.cause
        while (from != null && words.length < 1000) { words += "", because of "" + from; from = from.cause }
        val top = top_0
        val at = room_0(8)
        putLong_0(at, text_0(words.take(1000)))
        ready_0(top)
        return at
    }
    return 0
}

internal fun check_0(at: Int, offset: Int) { if (getByte_0(at) != 0) throw GuestFailed(getText_0(at + offset)) }

// ---- texts and lists: a place and a length, in two registers or in one Long

internal fun pair_0(at: Int, length: Int): Long = (length.toLong() shl 32) or at.toLong()
internal fun at_0(x: Long): Int = x.toInt()
internal fun length_0(x: Long): Int = (x ushr 32).toInt()

internal fun bytes_0(x: ByteArray): Long {
    val at = room_0(x.size)
    for (i in x.indices) Pointer((at + i).toUInt()).storeByte(x[i])
    return pair_0(at, x.size)
}

internal fun text_0(x: String): Long {
    val from = x.toCharArray()
    val at = room_0(from.size)
    for (i in from.indices) {
        val c = from[i].code
        if (c > 127) return wide_0(from)
        putByte_0(at + i, c)
    }
    return pair_0(at, from.size)
}

// With letters beyond ASCII. Half of a pair alone is a question mark in a diamond, as Kotlin does it.
private fun wide_0(from: CharArray): Long {
    val at = room_0(from.size * 3)
    var to = at
    var i = 0
    while (i < from.size) {
        var c = from[i++].code
        if (c < 128) { putByte_0(to++, c); continue }
        if (c < 2048) { putByte_0(to++, 192 or (c shr 6)); putByte_0(to++, 128 or (c and 63)); continue }
        if (c in 0xD800..0xDFFF) {
            val low = if (c < 0xDC00 && i < from.size) from[i].code - 0xDC00 else -1
            if (low in 0..1023) {
                i++
                c = 0x10000 + ((c - 0xD800) shl 10) + low
                putInt_0(to, 0x808080F0.toInt() or (c shr 18) or ((c shr 12 and 63) shl 8) or ((c shr 6 and 63) shl 16) or ((c and 63) shl 24)); to += 4
                continue
            }
            c = 0xFFFD
        }
        putByte_0(to++, 224 or (c shr 12)); putByte_0(to++, 128 or (c shr 6 and 63)); putByte_0(to++, 128 or (c and 63))
    }
    top_0 = to
    return pair_0(at, to - at)
}

internal inline fun <T> list_0(x: List<T>, size: Int, put: (Int, T) -> Unit): Long {
    var at = room_0(x.size * size)
    val r = pair_0(at, x.size)
    for (one in x) { put(at, one); at += size }
    return r
}

internal fun toBytes_0(at: Int, length: Int): ByteArray {
    val r = ByteArray(length) { Pointer((at + it).toUInt()).loadByte() }
    free_0(at, length)
    return r
}

// C# has made the bytes out of a text, so they are right.
internal fun toText_0(at: Int, length: Int): String {
    val r = CharArray(length)
    var i = 0
    while (i < length) {
        val c = Pointer((at + i).toUInt()).loadByte().toInt()
        if (c < 0) break
        r[i++] = c.toChar()
    }
    var n = i
    while (i < length) {
        val c = Pointer((at + i++).toUInt()).loadByte().toInt()
        if (c >= 0) { r[n++] = c.toChar(); continue }
        fun more(): Int = getByte_0(at + i++) and 63
        when {
            c < -32 -> r[n++] = ((c and 31 shl 6) or more()).toChar()
            c < -16 -> r[n++] = ((c and 15 shl 12) or (more() shl 6) or more()).toChar()
            else -> {
                val all = ((c and 7 shl 18) or (more() shl 12) or (more() shl 6) or more()) - 0x10000
                r[n++] = (0xD800 or (all shr 10)).toChar()
                r[n++] = (0xDC00 or (all and 1023)).toChar()
            }
        }
    }
    free_0(at, length)
    return r.concatToString(0, n)
}

internal inline fun <T> toList_0(at: Int, count: Int, size: Int, get: (Int) -> T): List<T> {
    val r = ArrayList<T>(count)
    for (i in 0..<count) r.add(get(at + i * size))
    free_0(at, count * size)
    return r
}

internal fun getText_0(at: Int): String = toText_0(getInt_0(at), getInt_0(at + 4))
internal fun getBytes_0(at: Int): ByteArray = toBytes_0(getInt_0(at), getInt_0(at + 4))
internal inline fun <T> getList_0(at: Int, size: Int, get: (Int) -> T): List<T> = toList_0(getInt_0(at), getInt_0(at + 4), size, get)
";
    }
}
