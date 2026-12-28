using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace WasmCore.Guests.Generator
{
    /// <summary>A method with [CanRepair]: the game writes its head and, under another name, its code. The generator writes what stands between: docs/repairs.md.</summary>
    sealed class Marked
    {
        /// <summary>The attribute stands in samples/repairs/Repairs.cs, which a game copies. Without it nothing of this is written.</summary>
        public const string Attribute = "LiveGame.CanRepairAttribute",
            Old = "Old",
            Space = "LiveGame.Generated";

        public IMethodSymbol Symbol;

        /// <summary>The name for who repairs it, such as Shop.Price.</summary>
        public string Name;
        public Member Member;

        /// <summary>The class in which what one call has stands. It is a part of the class of the method, so it can call its code.</summary>
        public string Call
        {
            get { return Symbol.Name + "Repair"; }
        }

        /// <summary>ShopPrice: its name in C#, and shop-price in the files for plugins.</summary>
        public string Joined
        {
            get { return string.Concat(Name.Split('.').Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1))); }
        }

        /// <summary>Whether a script gets the object itself as the first argument.</summary>
        public bool HasSelf
        {
            get { return !Symbol.IsStatic && Shapes.Mark(Symbol.ContainingType) != null; }
        }

        static bool Is(ISymbol s)
        {
            return s.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == Attribute);
        }

        /// <summary>All of them, and an error for each that cannot be.</summary>
        public static List<Marked> Find(Compilation compilation, Action<ISymbol, string> refused)
        {
            var all = new List<Marked>();
            if (compilation.GetTypeByMetadataName(Attribute) == null)
                return all;
            void Look(INamespaceOrTypeSymbol at)
            {
                foreach (ISymbol m in at.GetMembers())
                    if (m is INamespaceOrTypeSymbol inner)
                        Look(inner);
                    else if (m is IMethodSymbol method && method.PartialDefinitionPart == null && Is(method))
                        all.Add(new Marked { Symbol = method });
            }
            Look(compilation.Assembly.GlobalNamespace);
            all.Sort((a, b) => string.CompareOrdinal(a.Symbol.ToDisplayString(), b.Symbol.ToDisplayString()));
            var shapes = new Shapes();
            var names = new HashSet<string>();
            all.RemoveAll(one =>
            {
                string reason = one.Read(shapes);
                if (reason == null && !names.Add(Shapes.Kebab(one.Joined)))
                    reason =
                        "another marked function has the name "
                        + one.Name
                        + "; give this one its own: [CanRepair(\"name\")]";
                if (reason != null)
                    refused(one.Symbol, reason);
                return reason != null;
            });
            return all;
        }

        // Why it cannot be repaired, or null.
        string Read(Shapes shapes)
        {
            INamedTypeSymbol t = Symbol.ContainingType;
            Name =
                Symbol
                    .GetAttributes()
                    .First(a => a.AttributeClass?.ToDisplayString() == Attribute)
                    .ConstructorArguments.FirstOrDefault()
                    .Value as string
                ?? t.Name + "." + Symbol.Name;
            var syntax = Symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() as MethodDeclarationSyntax;
            if (
                syntax == null
                || !syntax.Modifiers.Any(m => m.Text == "partial")
                || syntax.Body != null
                || syntax.ExpressionBody != null
            )
                return "write its head alone, partial and with a ; at its end, and its code in "
                    + Old
                    + Symbol.Name
                    + " with the same parameters";
            // An older form of C# has partial methods without these words, and then they cannot give anything.
            if (
                !syntax.Modifiers.Any(m =>
                    m.Text == "public" || m.Text == "private" || m.Text == "protected" || m.Text == "internal"
                )
            )
                return "say who may call it: public, internal, protected or private";
            if (t.TypeKind != TypeKind.Class)
                return "it stands in no class";
            if (t.ContainingType != null || t.IsGenericType)
                return "its class is generic or stands inside of another one";
            if (
                !t.DeclaringSyntaxReferences.All(one =>
                    one.GetSyntax() is TypeDeclarationSyntax type && type.Modifiers.Any(m => m.Text == "partial")
                )
            )
                return "its class has to be partial, because its other part is generated";
            if (!Name.Split('.').All(Shapes.IsName))
                return "nobody can write its name "
                    + Name
                    + " in a file for plugins; give another one: [CanRepair(\"name\")]";
            if (t.GetMembers(Symbol.Name).Length > 1)
                return "there is another method " + Symbol.Name + "; mark one that has its name alone";
            if (!t.GetMembers(Call).IsEmpty)
                return "the generator writes a class " + Call + " here; give yours another name";
            Member = Class.Method(Symbol, shapes, out string reason);
            if (reason != null)
                return reason;
            if (Member.IsLater)
                return "it gives a Task; mark the method that says what happens, and not the one that waits";
            ISymbol[] old = t.GetMembers(Old + Symbol.Name).ToArray();
            if (
                old.Length != 1
                || !(old[0] is IMethodSymbol code)
                || code.IsStatic != Symbol.IsStatic
                || code.IsGenericMethod
                || !SymbolEqualityComparer.Default.Equals(code.ReturnType, Symbol.ReturnType)
                || !code
                    .Parameters.Select(p => (Shapes.CodeOf(p.Type), p.RefKind))
                    .SequenceEqual(Symbol.Parameters.Select(p => (Shapes.CodeOf(p.Type), p.RefKind)))
            )
                return "its code is not there: write it as "
                    + (Symbol.IsStatic ? "static " : "")
                    + Symbol.ReturnType.ToMinimalDisplayString(SemanticModelOf(syntax), syntax.SpanStart)
                    + " "
                    + Old
                    + Symbol.Name
                    + syntax.ParameterList.ToString();
            return null;
        }

        [ThreadStatic]
        static Compilation compiled;

        static SemanticModel SemanticModelOf(SyntaxNode node)
        {
            return compiled.GetSemanticModel(node.SyntaxTree);
        }

        /// <summary>Two classes for compiled plugins, with the marks that others have: what a plugin offers in place of these methods, and their old code with what cannot go the first way. The generator then sees them like those of the game.</summary>
        public static string ForPlugins(List<Marked> all)
        {
            var r = new StringBuilder(
                "// Written by the generator of WasmCore for the methods with [CanRepair].\n#pragma warning disable\n#if !WASM_NO_GUEST_PLUGINS\nnamespace "
                    + Space
                    + "\n{\n    /// <summary>What a plugin can repair. Copy the lines of those that it does, for it has to have each function that stands in its file.</summary>\n    [global::WasmCore.GuestExports(\"repairs\")]\n    internal sealed partial class RepairsOfPlugin\n    {\n"
            );
            foreach (Marked one in all)
                r.Append(
                    "        /// <summary>"
                        + one.Name
                        + (
                            one.Member.Result?.HasObject == true
                                ? ". Its answer goes to old." + Shapes.Kebab(one.Joined) + "-give"
                                : ""
                        )
                        + "</summary>\n        public partial "
                        + (one.Gives ? one.Member.Result.Code : "void")
                        + " "
                        + one.Joined
                        + "("
                        + List(one.Member.Arguments.Where(a => !a.Shape.HasObject))
                        + ");\n"
                );
            r.Append(
                "    }\n    /// <summary>The code of the game, for a plugin that repairs it, and the objects of the call.</summary>\n    [global::WasmCore.Guest(\"old\")]\n    internal sealed partial class OldCode\n    {\n        readonly global::LiveGame.Repairs repairs;\n        public OldCode(global::LiveGame.Repairs repairs) { this.repairs = repairs; }\n"
            );
            foreach (
                INamedTypeSymbol t in all.Where(one => one.HasSelf)
                    .Select(one => one.Symbol.ContainingType)
                    .Distinct(SymbolEqualityComparer.Default)
                    .Cast<INamedTypeSymbol>()
            )
                r.Append(
                    "        /// <summary>The "
                        + t.Name
                        + " whose method the plugin repairs.</summary>\n        public "
                        + Shapes.CodeOf(t)
                        + " This"
                        + t.Name
                        + "() { return ("
                        + Shapes.CodeOf(t)
                        + ")repairs.Now().On; }\n"
                );
            foreach (Marked one in all)
            {
                Member m = one.Member;
                string now = "((" + Shapes.CodeOf(one.Symbol.ContainingType) + "." + one.Call + ")repairs.Now())";
                r.Append(
                    "        /// <summary>The code of "
                        + one.Name
                        + ".</summary>\n        public "
                        + (m.Result == null ? "void" : m.Result.Code)
                        + " "
                        + one.Joined
                        + "("
                        + List(m.Arguments)
                        + ") { "
                        + (m.Result == null ? "" : "return ")
                        + now
                        + ".Old("
                        + string.Join(", ", m.Arguments.Select(a => Shapes.Id(a.Name)))
                        + "); }\n"
                );
                for (int i = 0; i < m.Arguments.Count; i++)
                    if (m.Arguments[i].Shape.HasObject)
                        r.Append(
                            "        public "
                                + m.Arguments[i].Shape.Code
                                + " "
                                + one.Joined
                                + char.ToUpperInvariant(m.Arguments[i].Name[0])
                                + m.Arguments[i].Name.Substring(1)
                                + "() { return "
                                + now
                                + ".A"
                                + i
                                + "; }\n"
                        );
                if (m.Result != null && !one.Gives)
                    r.Append(
                        "        public void "
                            + one.Joined
                            + "Give("
                            + m.Result.Code
                            + " value) { "
                            + now
                            + ".Gives(value); }\n"
                    );
            }
            return r.Append("    }\n}\n#endif\n").ToString();
        }

        static string List(IEnumerable<Argument> all)
        {
            return string.Join(", ", all.Select(a => a.Shape.Code + " " + Shapes.Id(a.Name)));
        }

        /// <summary>Whether the result can come from the plugin with the call itself.</summary>
        public bool Gives
        {
            get { return Member.Result != null && !Member.Result.HasObject; }
        }

        public static void Knows(Compilation compilation)
        {
            compiled = compilation;
        }
    }

    sealed partial class Writer
    {
        /// <summary>The method itself, and the class with what one call of it has.</summary>
        public void Repair(Marked one)
        {
            Member m = one.Member;
            INamedTypeSymbol t = one.Symbol.ContainingType;
            bool isStatic = one.Symbol.IsStatic;
            string result = m.Result?.Code,
                self = Shapes.CodeOf(t),
                old = Marked.Old + one.Symbol.Name;
            string[] names = m.Arguments.Select((a, i) => "a" + i).ToArray();
            string heads = string.Join(", ", m.Arguments.Select((a, i) => a.Shape.Code + " " + names[i])),
                all = string.Join(", ", names);
            string more = heads == "" ? "" : ", " + heads,
                rest = all == "" ? "" : ", " + all;
            var syntax = (Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax)
                one.Symbol.DeclaringSyntaxReferences[0].GetSyntax();
            Part(t, null, () =>
            {
                Line(
                    string.Join(" ", syntax.Modifiers.Select(w => w.Text))
                        + " "
                        + (result ?? "void")
                        + " "
                        + Shapes.Id(one.Symbol.Name)
                        + "("
                        + heads
                        + ")"
                );
                Line("{");
                // One look at a field when nobody repairs it. All these fields stand in one class that has no start, so they lie side by side.
                string now = "global::LiveGame.MarkedMethods." + one.Joined;
                Line(
                    "if ("
                        + now
                        + " != null && "
                        + one.Call
                        + ".Takes("
                        + (isStatic ? "null" : "this")
                        + rest
                        + (result == null ? "" : ", out " + result + " r")
                        + "))"
                );
                Line("    return" + (result == null ? "" : " r") + ";");
                Line((result == null ? "" : "return ") + old + "(" + all + ");");
                Line("}");
                Line(Hide + "internal sealed class " + one.Call + " : global::LiveGame.RepairedCall");
                Line("{");
                for (int i = 0; i < names.Length; i++)
                    Line("internal " + m.Arguments[i].Shape.Code + " A" + i + ";");
                if (result != null)
                    Line(result + " result, before;");
                Line(
                    "internal static bool Takes("
                        + self
                        + " on"
                        + more
                        + (result == null ? "" : ", out " + result + " r")
                        + ")"
                );
                Line("{");
                Line("var c = new " + one.Call + "();");
                Line("c.On = on;");
                for (int i = 0; i < names.Length; i++)
                    Line("c.A" + i + " = a" + i + ";");
                Line("bool takes = " + now + ".Run(c, " + (result == null ? "true" : "false") + ");");
                if (result != null)
                    // One that failed after the old code had run: that has done its work once, and is not done again.
                    Line("r = c.HasResult ? c.result : c.before;");
                Line("return takes;");
                Line("}");
                Line("internal " + (result ?? "void") + " Old(" + heads + ")");
                Line("{");
                Line("Begins();");
                string call = (isStatic ? self : "((" + self + ")On)") + "." + old + "(" + all + ")";
                Line(result == null ? call + ";" : "before = " + call + ";");
                Line("HasRun = true;");
                if (result != null)
                    Line("return before;");
                Line("}");
                if (result != null)
                {
                    Line("internal void Gives(" + result + " value)");
                    Line("{");
                    Line("result = value;");
                    Line("HasResult = true;");
                    Line("}");
                }
                Half(Scripts, () => ForScripts(one));
                Half(Plugins, () => ForPlugins(one));
                Line("}");
            });
        }

        void ForScripts(Marked one)
        {
            Member m = one.Member;
            Line("public override void Pack(int what, " + G + "Packed p)");
            Line("{");
            Line("if (what == Arguments)");
            Line("{");
            variables = 0;
            // One value behind the other, as arguments of a call stand.
            if (one.HasSelf)
                Line("p.Give((" + G + "IGuest)On);");
            for (int i = 0; i < m.Arguments.Count; i++)
                Give(m.Arguments[i].Shape, "A" + i);
            Line("}");
            Line("else if (what == OldCode)");
            Line("{");
            variables = 0;
            var names = new List<string>();
            foreach (Argument a in m.Arguments)
            {
                string v = Variable();
                names.Add(v);
                Line("p.Next();");
                Line(a.Shape.Code + " " + v + " = " + Take(a.Shape, "p") + ";");
            }
            string call = "Old(" + string.Join(", ", names) + ")";
            if (m.Result == null)
            {
                Line(call + ";");
                Line("p.GiveNull();");
            }
            else
            {
                Line(m.Result.Code + " r = " + call + ";");
                Give(m.Result, "r");
            }
            Line("}");
            if (m.Result != null)
            {
                Line("else");
                Line("    Gives(" + Take(m.Result, "p.Next()") + ");");
            }
            Line("}");
        }

        void ForPlugins(Marked one)
        {
            Member m = one.Member;
            Line("public override void Run(object plugin)");
            Line("{");
            string call =
                "((global::"
                + Marked.Space
                + ".RepairsOfPlugin)plugin)."
                + one.Joined
                + "("
                + string.Join(
                    ", ",
                    m.Arguments.Select((a, i) => (a, i)).Where(x => !x.a.Shape.HasObject).Select(x => "A" + x.i)
                )
                + ")";
            Line(one.Gives ? "Gives(" + call + ");" : call + ";");
            Line("}");
        }

        /// <summary>The list of all marked methods of this assembly: a field for each one, and their names in one text. A class or a line of code for each would be several times as much.</summary>
        public void Repairs(List<Marked> all, IEnumerable<string> types)
        {
            Line("namespace LiveGame");
            Line("{");
            Line(
                "/// <summary>The methods with [CanRepair] of this assembly, for new Repairs(new MarkedMethods()).</summary>"
            );
            Line("internal sealed class MarkedMethods : Marked");
            Line("{");
            Line("internal static Repair " + string.Join(", ", all.Select(one => one.Joined)) + ";");
            Line("public override string Names");
            Line("{");
            Line("get { return " + Quote(string.Join("\n", all.Select(one => one.Name))) + "; }");
            Line("}");
            Line("public override ref Repair At(int number)");
            Line("{");
            Line("switch (number)");
            Line("{");
            for (int i = 0; i < all.Count; i++)
                Line((i == all.Count - 1 ? "default" : "case " + i) + ": return ref " + all[i].Joined + ";");
            Line("}");
            Line("}");
            Half(Plugins, () =>
            {
                string space = "global::" + Marked.Space + ".";
                Line("public override object Offered(" + W + "Instance plugin, " + W + "GuestHost host)");
                Line("{");
                Line("return new " + space + "RepairsOfPlugin(plugin, true, host);");
                Line("}");
                Line("public override void AddOld(" + W + "Imports imports, Repairs repairs, " + W + "GuestHost host)");
                Line("{");
                Line("new " + space + "OldCode(repairs).AddTo(imports, host);");
                Line("}");
            });
            Half(Scripts, () =>
            {
                Line("public override " + G + "GuestType[] Types()");
                Line("{");
                Line(
                    "return new "
                        + G
                        + "GuestType[] { "
                        + string.Join(", ", types.Select(u => u + ".GuestType"))
                        + " };"
                );
                Line("}");
            });
            Line("}");
            Line("}");
        }
    }
}
