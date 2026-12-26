using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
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
            );

        public void Initialize(GeneratorInitializationContext context) { }

        public void Execute(GeneratorExecutionContext context)
        {
            Compilation compilation = context.Compilation;
            if (compilation.GetTypeByMetadataName("WasmCore.Generated.IGuest") == null)
                return;
            var found = new List<INamedTypeSymbol>();
            Find(compilation.Assembly.GlobalNamespace, found);
            if (found.Count == 0)
                return;
            void Error(ISymbol t, string reason)
            {
                context.ReportDiagnostic(Diagnostic.Create(BadType, Place(t), t.ToDisplayString(), reason));
            }

            var shapes = new Shapes();
            var writer = new Writer();
            var records = new List<Shape>();
            var classes = new List<Class>();
            var names = new Dictionary<string, ISymbol>();
            foreach (INamedTypeSymbol t in found.OrderBy(t => t.ToDisplayString(), System.StringComparer.Ordinal))
            {
                string reason = null,
                    root = Shapes.Given(t);
                if (t.IsGenericType)
                    reason = "it is generic";
                else if (t.ContainingType != null)
                    reason = "it stands inside of another type; put it outside";
                else if (t.IsStatic || t.IsAbstract && t.TypeKind == TypeKind.Interface)
                    reason = "guests need an object of it";
                else if (!t.DeclaringSyntaxReferences.All(IsPartial))
                    reason = "it has to be partial, because its other part is generated";
                else if (!Shapes.IsName(t.Name) || root != null && !Shapes.IsName(root))
                    reason = "guests cannot write its name";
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
                        WasmCore.Guests.Generator.Class.Of(t, shapes, (member, why) =>
                            context.ReportDiagnostic(
                                Diagnostic.Create(LeftOut, Place(member) ?? Place(t), member.ToDisplayString(), why)
                            )
                        )
                    );
            }
            foreach (IGrouping<string, Class> twice in classes.Where(c => c.Root != null).GroupBy(c => c.Root))
                if (twice.Count() > 1)
                    foreach (Class c in twice)
                        Error(c.Symbol, "two classes have the name " + c.Root + " for guests");

            var reach = new Reach(classes, shapes);
            foreach (Class c in classes.Where(c => c.Root != null))
            foreach (Shape s in reach.From(c).Where(s => s.Kind == Kind.Object))
            foreach (Member m in c.Members.Where(m => m.Kebab == Shapes.Kebab(s.Symbol.Name)))
                Error(m.Symbol, "guests have a type with this name; give the member another one with [Guest(\"...\")]");
            writer.Objects = c => reach.From(c).Where(s => s.Kind == Kind.Object).Select(s => s.Code);
            // A member that gives a Hero can give a Boss.
            writer.Below = c =>
                classes
                    .Where(d => SymbolEqualityComparer.Default.Equals(d.Symbol.BaseType, c.Symbol))
                    .Select(d => d.Code);
            writer.Begin();
            foreach (Shape s in records)
                writer.Record(s);
            foreach (Class c in classes)
                writer.Class(c);
            writer.End();
            context.AddSource("Guests.g.cs", SourceText.From(writer.ToString(), Encoding.UTF8));
            context.AddSource(
                "GuestFiles.g.cs",
                SourceText.From(new Files(reach).Write(classes.Where(c => c.Root != null)), Encoding.UTF8)
            );
        }

        static bool IsPartial(SyntaxReference one)
        {
            return one.GetSyntax() is TypeDeclarationSyntax type && type.Modifiers.Any(m => m.Text == "partial");
        }

        static void Find(INamespaceSymbol where, List<INamedTypeSymbol> found)
        {
            foreach (INamespaceOrTypeSymbol s in where.GetMembers())
                if (s is INamespaceSymbol inner)
                    Find(inner, found);
                else
                    Find((INamedTypeSymbol)s, found);
        }

        static void Find(INamedTypeSymbol t, List<INamedTypeSymbol> found)
        {
            if (Shapes.Mark(t) != null)
                found.Add(t);
            foreach (INamedTypeSymbol inner in t.GetTypeMembers())
                Find(inner, found);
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
                classes[s.Code] = c = Class.Of((INamedTypeSymbol)s.Symbol, shapes, (member, why) => { });
            return c;
        }

        public List<Shape> From(Class c)
        {
            var r = new List<Shape>();
            Add(c, r);
            return r;
        }

        void Add(Class c, List<Shape> to)
        {
            foreach (Member m in c.Members)
            {
                foreach (Argument a in m.Arguments)
                    Add(a.Shape, to);
                Add(m.Result, to);
            }
        }

        void Add(Shape s, List<Shape> to)
        {
            for (; s != null && (s.Kind == Kind.List || s.Kind == Kind.Option); )
                s = s.Of;
            if (
                s == null
                || s.Kind != Kind.Record && s.Kind != Kind.Object && s.Kind != Kind.Enum
                || to.Any(u => u.Code == s.Code)
            )
                return;
            if (s.Fields != null)
                foreach (Field f in s.Fields)
                    Add(f.Shape, to);
            to.Add(s);
            if (s.Kind == Kind.Object)
                Add(ClassOf(s), to);
        }
    }
}
