using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace WasmCore.Guests.Generator
{
    /// <summary>Writes the code between guests and the types with [Guest]: docs/guests.md.</summary>
    [Generator]
    public sealed class GuestGenerator : ISourceGenerator
    {
        static readonly DiagnosticDescriptor BadType = new DiagnosticDescriptor(
                "GUEST001",
                "A type cannot be given to guests",
                "'{0}' cannot be given to guests: {1}",
                "WasmCore",
                DiagnosticSeverity.Error,
                true
            ),
            LeftOut = new DiagnosticDescriptor(
                "GUEST002",
                "A member is not there for guests",
                "'{0}' is not there for guests: {1}; [GuestHidden] says that this is meant",
                "WasmCore",
                DiagnosticSeverity.Warning,
                true
            ),
            NoRepair = new DiagnosticDescriptor(
                "GUEST003",
                "A method cannot be repaired",
                "'{0}' cannot be repaired: {1}",
                "WasmCore",
                DiagnosticSeverity.Error,
                true
            );

        public void Initialize(GeneratorInitializationContext context) { }

        public void Execute(GeneratorExecutionContext context)
        {
            // In Swedish, Norwegian and Finnish the minus of a number is another letter, which no compiler takes.
            CultureInfo was = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                Generate(context);
            }
            finally
            {
                CultureInfo.CurrentCulture = was;
            }
        }

        static void Generate(GeneratorExecutionContext context)
        {
            Compilation compilation = context.Compilation;
            if (compilation.GetTypeByMetadataName("WasmCore.GuestAttribute") == null)
                return;
            Marked.Knows(compilation);
            List<Marked> marked = Marked.Find(compilation, (m, why) =>
                context.ReportDiagnostic(Diagnostic.Create(NoRepair, Place(m), m.ToDisplayString(), why))
            );
            if (marked.Count > 0)
            {
                SourceText more = SourceText.From(Marked.ForPlugins(marked), Encoding.UTF8);
                context.AddSource("Repairs.g.cs", more);
                // From here on they are classes like those of the game.
                compilation = compilation.AddSyntaxTrees(
                    CSharpSyntaxTree.ParseText(more, (CSharpParseOptions)context.ParseOptions)
                );
            }
            var found = new List<INamedTypeSymbol>();
            var offers = new List<INamedTypeSymbol>();
            Find(compilation.Assembly.GlobalNamespace, found, offers);
            if (found.Count == 0 && offers.Count == 0 && marked.Count == 0)
                return;
            void Error(ISymbol t, string reason)
            {
                context.ReportDiagnostic(Diagnostic.Create(BadType, Place(t), t.ToDisplayString(), reason));
            }

            var shapes = new Shapes();
            var writer = new Writer { IsUnity = compilation.GetTypeByMetadataName("UnityEngine.Debug") != null };
            var records = new List<Shape>();
            var classes = new List<Class>();
            var names = new Dictionary<string, ISymbol>();
            foreach (INamedTypeSymbol t in found.OrderBy(t => t.ToDisplayString(), System.StringComparer.Ordinal))
            {
                string reason = null,
                    root = Shapes.Given(t);
                if (t.IsGenericType)
                    reason = "it is generic; mark a class that extends it and is not";
                else if (t.ContainingType != null)
                    reason = "it stands inside of another type; put it outside";
                else if (t.IsStatic || t.IsAbstract && t.TypeKind == TypeKind.Interface)
                    reason =
                        "guests need an object of it; make a class that is not static, and has methods that use this one";
                else if (!t.DeclaringSyntaxReferences.All(IsPartial))
                    reason = "it has to be partial, because its other part is generated";
                else if (!Shapes.IsName(t.Name) || root != null && !Shapes.IsName(root))
                    reason = "guests cannot write its name";
                else if (root != null && Files.IsTaken(root))
                    reason = root + " means something else in JavaScript or in Lua; give it another name for guests";
                else if (root == "guest")
                    reason = "the world of the .wit file is called guest; give it another name for guests";
                else if (Clash(t, root) is string clash)
                    reason = clash;
                else if (root != null && t.TypeKind == TypeKind.Struct)
                    reason = "a struct is copied, so guests cannot begin with it: [Guest] without a name";
                else if (names.ContainsKey(Shapes.Kebab(t.Name)))
                    reason = "guests have another type with this name";
                else if (t.TypeKind == TypeKind.Struct)
                {
                    Shape s = shapes.Of(t, out reason);
                    if (s != null)
                        records.Add(s);
                }
                if (reason != null)
                {
                    Error(t, reason);
                    continue;
                }
                names.Add(Shapes.Kebab(t.Name), t);
                if (t.TypeKind == TypeKind.Class)
                    classes.Add(
                        WasmCore.Guests.Generator.Class.Of(
                            t,
                            shapes,
                            (member, why) =>
                                context.ReportDiagnostic(
                                    Diagnostic.Create(LeftOut, Place(member) ?? Place(t), member.ToDisplayString(), why)
                                ),
                            Error
                        )
                    );
                else
                    foreach (ISymbol lost in Shapes.LostOf(t))
                        context.ReportDiagnostic(
                            Diagnostic.Create(
                                LeftOut,
                                Place(lost),
                                lost.ToDisplayString(),
                                "guests' values are written field by field, and nobody can set this one"
                            )
                        );
            }
            var offered = new List<Class>();
            foreach (INamedTypeSymbol t in offers.OrderBy(t => t.ToDisplayString(), System.StringComparer.Ordinal))
            {
                string name =
                    Shapes.Mark(t, "GuestExportsAttribute").ConstructorArguments.FirstOrDefault().Value as string;
                string reason =
                    name == null || name.Length > 0 && !name.Contains(":") && !Shapes.IsName(name)
                        ? "a guest cannot write the name of its interface"
                    : Shapes.Mark(t) != null
                        ? "it cannot have [Guest] too: one is for what the game gives, the other for what a guest offers"
                    : t.IsGenericType || t.IsStatic || t.IsAbstract ? "it is generic, static or abstract"
                    : t.ContainingType != null ? "it stands inside of another type; put it outside"
                    : !t.DeclaringSyntaxReferences.All(IsPartial)
                        ? "it has to be partial, because its other part is generated"
                    : t.InstanceConstructors.Any(c => !c.IsImplicitlyDeclared) ? "the generator writes its constructor"
                    : t.GetMembers().Any(m => m.Name == "Has" || m.Name == "guestCalls")
                        ? "the generator writes members Has and guestCalls; give yours other names"
                    : null;
                if (reason != null)
                    Error(t, reason);
                else
                    offered.Add(WasmCore.Guests.Generator.Class.Offered(t, name, shapes, Error));
            }
            foreach (
                IGrouping<string, Class> twice in classes
                    .Concat(offered)
                    .Where(c => c.Root != null)
                    .GroupBy(c => c.Root)
            )
                if (twice.Count() > 1)
                    foreach (Class c in twice)
                        Error(c.Symbol, "two classes have the name " + c.Root + " for guests");

            var reach = new Reach(classes, shapes);
            writer.Objects = c =>
                reach.From(c).Where(s => s.Kind == Kind.Object).Select(s => (s.Code, reach.NamesOf(c)[s.Code].Wit));
            writer.IsGiven = reach.IsGiven;
            var files = new Files(reach);
            writer.Types = files.Types;
            writer.IsObject = c => classes.Any(d => d.Root != null && reach.From(d).Any(s => s.Code == c.Code));
            // A member that gives a Hero can give a Boss.
            writer.Below = c =>
                classes
                    .Where(d => SymbolEqualityComparer.Default.Equals(Shapes.Above(d.Symbol), c.Symbol))
                    .Select(d => d.Code);
            writer.Begin();
            foreach (Shape s in records)
                writer.Record(s);
            foreach (Class c in classes)
                writer.Class(c);
            foreach (Class c in offered)
                writer.Offered(c);
            foreach (Marked one in marked)
                writer.Repair(one);
            if (marked.Count > 0)
                writer.Repairs(
                    marked,
                    Class
                        .UsesOf(marked.Select(one => one.Member))
                        .Concat(
                            marked.Where(one => one.HasSelf).Select(one => Shapes.CodeOf(one.Symbol.ContainingType))
                        )
                        .Distinct()
                );
            writer.End();
            context.AddSource("Guests.g.cs", SourceText.From(writer.ToString(), Encoding.UTF8));
            context.AddSource(
                "GuestFiles.g.cs",
                SourceText.From(files.Write(classes.Where(c => c.Root != null), offered), Encoding.UTF8)
            );
        }

        // What the generator writes into a type, and what the type has already.
        static string Clash(INamedTypeSymbol t, string root)
        {
            foreach (SyntaxReference one in t.DeclaringSyntaxReferences)
                if (one.GetSyntax() is TypeDeclarationSyntax type && type.Modifiers.Any(m => m.Text == "file"))
                    return "it belongs to one file, and its other part is generated in another one";
            foreach (ISymbol m in t.GetMembers())
            {
                bool isAdd =
                    root != null
                    && m.Name == "AddTo"
                    && !(m is IMethodSymbol f && f.Parameters.FirstOrDefault()?.Type.Name != "Imports");
                if (isAdd || m.Name.StartsWith("GuestEnd") || Array.IndexOf(Writer.Own, m.Name) >= 0)
                    return "the generator writes a member " + m.Name + " too; give yours another name";
                if (
                    t.TypeKind == TypeKind.Struct
                    && m.DeclaringSyntaxReferences.Any(one =>
                        one.GetSyntax()
                            .AncestorsAndSelf()
                            .OfType<MemberDeclarationSyntax>()
                            .FirstOrDefault()
                            ?.Modifiers.Any(x => x.Text == "required") == true
                    )
                )
                    return m.Name + " is required, and a value of a guest is made without it at first";
            }
            return null;
        }

        static bool IsPartial(SyntaxReference one)
        {
            return one.GetSyntax() is TypeDeclarationSyntax type && type.Modifiers.Any(m => m.Text == "partial");
        }

        static void Find(INamespaceSymbol where, List<INamedTypeSymbol> found, List<INamedTypeSymbol> offers)
        {
            foreach (INamespaceOrTypeSymbol s in where.GetMembers())
                if (s is INamespaceSymbol inner)
                    Find(inner, found, offers);
                else
                    Find((INamedTypeSymbol)s, found, offers);
        }

        static void Find(INamedTypeSymbol t, List<INamedTypeSymbol> found, List<INamedTypeSymbol> offers)
        {
            if (Shapes.Mark(t) != null)
                found.Add(t);
            if (Shapes.Mark(t, "GuestExportsAttribute") != null)
                offers.Add(t);
            foreach (INamedTypeSymbol inner in t.GetTypeMembers())
                Find(inner, found, offers);
        }

        static Location Place(ISymbol s)
        {
            return s.Locations.FirstOrDefault(l => l.IsInSource);
        }
    }

    /// <summary>What a guest can reach from a class: each struct, enum and class that a member names, and what is behind those.</summary>
    sealed class Reach
    {
        readonly Dictionary<string, Class> classes = new Dictionary<string, Class>();
        readonly Shapes shapes;

        public Reach(IEnumerable<Class> all, Shapes shapes)
        {
            this.shapes = shapes;
            foreach (Class c in all)
                classes[c.Code] = c;
        }

        /// <summary>The class of an object, also of one in another assembly.</summary>
        public Class ClassOf(Shape s)
        {
            if (!classes.TryGetValue(s.Code, out Class c))
                classes[s.Code] = c = Class.Of(
                    (INamedTypeSymbol)s.Symbol,
                    shapes,
                    (member, why) => { },
                    (member, why) => { }
                );
            return c;
        }

        readonly Dictionary<string, List<Shape>> from = new Dictionary<string, List<Shape>>();

        public List<Shape> From(Class c)
        {
            if (from.TryGetValue(c.Code, out List<Shape> r))
                return r;
            r = new List<Shape>();
            Add(c, r, new HashSet<string>());
            return from[c.Code] = r;
        }

        // Records that some member gives, by their code.
        HashSet<string> given;

        /// <summary>Whether a guest gets this record from some member. An object in it is the guest's own then, also when the guest gives the record back. In a record that guests only give, an object is lent.</summary>
        public bool IsGiven(Shape record)
        {
            // In another assembly that gives it, its members take it so.
            if (
                ((INamedTypeSymbol)record.Symbol).GetMembers("GuestOwns").FirstOrDefault() is IFieldSymbol
                {
                    ConstantValue: true
                }
            )
                return true;
            if (given == null)
            {
                given = new HashSet<string>();
                foreach (Class c in classes.Values.ToArray())
                foreach (Member m in c.Members)
                    Give(m.Result);
            }
            return given.Contains(record.Code);
        }

        void Give(Shape s)
        {
            for (; s != null && (s.Kind == Kind.List || s.Kind == Kind.Option); )
                s = s.Of;
            if (s != null && s.Kind == Kind.Record && given.Add(s.Code))
                foreach (Field f in s.Fields)
                    Give(f.Shape);
        }

        // In how many of these files each type stands.
        Dictionary<string, int> roots;

        /// <summary>Whether the files of two classes that guests begin with both have the type.</summary>
        public bool IsShared(Shape s)
        {
            if (roots == null)
            {
                roots = new Dictionary<string, int>();
                foreach (Class c in classes.Values.ToArray())
                    if (c.Root != null)
                        foreach (Shape one in From(c))
                            roots[one.Code] = roots.TryGetValue(one.Code, out int n) ? n + 1 : 1;
            }
            return roots.TryGetValue(s.Code, out int count) && count > 1;
        }

        readonly Dictionary<string, Dictionary<string, (string Wit, string Script)>> names =
            new Dictionary<string, Dictionary<string, (string Wit, string Script)>>();

        /// <summary>The names of the types for the guests of a class, by their code. Functions and types share their names in a .wit file, and C# has properties that are called as their type is. Two types in different classes or namespaces can have one name.</summary>
        public Dictionary<string, (string Wit, string Script)> NamesOf(Class c)
        {
            if (names.TryGetValue(c.Code, out Dictionary<string, (string Wit, string Script)> r))
                return r;
            r = names[c.Code] = new Dictionary<string, (string Wit, string Script)>();
            List<Shape> all = From(c);
            var taken = new HashSet<string>();
            foreach (Shape s in all)
            {
                string script = s.Symbol.Name;
                if (all.Count(o => Shapes.Kebab(o.Symbol.Name) == Shapes.Kebab(s.Symbol.Name)) > 1)
                {
                    string more = (s.Symbol.ContainingType ?? (ISymbol)s.Symbol.ContainingNamespace)?.Name + script;
                    if (Shapes.IsName(more))
                        script = more;
                }
                if (Files.IsTaken(script))
                    script = char.ToUpperInvariant(c.Root[0]) + c.Root.Substring(1) + script;
                string plain = script,
                    wit;
                for (int i = 2; ; i++)
                {
                    wit = Shapes.Kebab(script);
                    if (c.Members.Any(m => m.Kebab == wit))
                        wit += s.Kind == Kind.Object ? "-object" : "-value";
                    if (!Files.IsTaken(script) && taken.Add(wit))
                        break;
                    script = plain + i;
                }
                r[s.Code] = (wit, script);
            }
            return r;
        }

        void Add(Class c, List<Shape> to, HashSet<string> seen)
        {
            foreach (Member m in c.Members)
            {
                foreach (Argument a in m.Arguments)
                    Add(a.Shape, to, seen);
                Add(m.Result, to, seen);
            }
        }

        void Add(Shape s, List<Shape> to, HashSet<string> seen)
        {
            for (; s != null && (s.Kind == Kind.List || s.Kind == Kind.Option); )
                s = s.Of;
            if (
                s == null
                || s.Kind != Kind.Record && s.Kind != Kind.Object && s.Kind != Kind.Enum
                || seen.Contains(s.Code)
            )
                return;
            if (s.Fields != null)
                foreach (Field f in s.Fields)
                    Add(f.Shape, to, seen);
            // An object in it can have led here again.
            if (seen.Add(s.Code))
                to.Add(s);
            if (s.Kind == Kind.Object)
                Add(ClassOf(s), to, seen);
        }
    }
}
