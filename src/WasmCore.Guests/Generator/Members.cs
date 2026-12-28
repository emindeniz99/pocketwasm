using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace WasmCore.Guests.Generator
{
    enum Use
    {
        Get,
        Set,
        Call,
    }

    sealed class Argument
    {
        public string Name;
        public Shape Shape;
        public string Default; // as C# writes it, or null
    }

    /// <summary>One function for guests. A property is one or two.</summary>
    sealed class Member
    {
        public Use Use;
        public ISymbol Symbol;
        public string Name; // for scripts
        public List<Argument> Arguments = new List<Argument>();
        public Shape Result; // null for none
        public bool IsLater; // a Task
        public bool IsValueTask;
        public bool CanFail;

        // A class below has another member of this name, so the call says of which class it is.
        public bool IsCovered;

        // The name in the interface file.
        public string Kebab
        {
            get { return (Use == Use.Set ? "set-" : "") + Shapes.Kebab(Name); }
        }
    }

    /// <summary>A class with [Guest] and what guests see of it.</summary>
    sealed class Class
    {
        public INamedTypeSymbol Symbol;
        public string Root; // the name that guests begin with, or null
        public string Code;
        public string Interface; // of a class with [GuestExports]: the whole name
        public List<Member> Members = new List<Member>();

        /// <summary>One that the generator wrote for a method with [CanRepair]: scripts have another way.</summary>
        public bool IsForPlugins
        {
            get { return Shapes.SpaceOf(Symbol) == Marked.Space; }
        }

        // Types with [Guest] that its members name.
        public List<Shape> Uses = new List<Shape>();

        public static Class Of(
            INamedTypeSymbol t,
            Shapes shapes,
            Action<ISymbol, string> leftOut,
            Action<ISymbol, string> refused
        )
        {
            var r = new Class
            {
                Symbol = t,
                Root = Shapes.Given(t),
                Code = Shapes.CodeOf(t),
            };
            // What has this name already: the member, and whether guests have it.
            var seen = new Dictionary<string, (ISymbol Symbol, bool IsThere)>();
            var names = new HashSet<string>();
            // The members of a base class come first and keep their numbers, so an object can stand for one of its base class.
            var line = new List<INamedTypeSymbol>();
            for (INamedTypeSymbol b = t; b != null && b.SpecialType != SpecialType.System_Object; b = b.BaseType)
                line.Insert(0, b);
            foreach (INamedTypeSymbol b in line)
            foreach (ISymbol m in b.GetMembers())
            {
                if (
                    m.DeclaredAccessibility != Accessibility.Public
                    || m.IsImplicitlyDeclared
                    || m is INamedTypeSymbol
                    || m is IMethodSymbol { MethodKind: not MethodKind.Ordinary }
                    || m is IFieldSymbol { IsConst: true }
                )
                    continue;
                // What the generator wrote into a class of another assembly.
                if (
                    !b.Locations.Any(l => l.IsInSource) && (m.Name == "AddTo" || Array.IndexOf(Writer.Own, m.Name) >= 0)
                )
                    continue;
                // What every class has.
                if (m.IsOverride && Origin(m).ContainingType.SpecialType == SpecialType.System_Object)
                    continue;
                bool isMarked = Shapes.Mark(b) != null,
                    isHidden = Shapes.IsHidden(m);
                string key = m is IMethodSymbol method ? Signature(method) : m.Name;
                bool isKnown = seen.TryGetValue(key, out (ISymbol Symbol, bool IsThere) old);
                // An override has the number of what it overrides, and a call finds it by itself. What is hidden above stays so.
                if (isKnown && m.IsOverride)
                {
                    if (isHidden && old.IsThere)
                        refused(m, "guests have it from " + old.Symbol.ContainingType.Name + "; hide it there");
                    continue;
                }
                if (isHidden)
                {
                    seen[key] = (m, false);
                    continue;
                }
                if (isKnown && old.IsThere)
                    foreach (Member one in r.Members)
                        if (SymbolEqualityComparer.Default.Equals(one.Symbol, old.Symbol))
                            one.IsCovered = true;
                if (!isMarked)
                {
                    // Not for classes of others, such as MonoBehaviour: they have dozens.
                    if (b.Locations.Any(l => l.IsInSource) && !isKnown)
                        leftOut(
                            m,
                            b.IsGenericType
                                ? "its class "
                                    + b.Name
                                    + " is generic, and guests cannot have one; write a member into "
                                    + t.Name
                                    + " that uses it"
                                : "its class " + b.Name + " has no [Guest]"
                        );
                    continue;
                }
                var made = new List<Member>();
                string reason =
                    Shapes.IsGone(m) ? "it is obsolete, and using it is an error"
                    : isKnown && old.IsThere && Shapes.Given(m) == null
                        ? "guests have the one of "
                            + old.Symbol.ContainingType.Name
                            + " that it hides; give it another name with [Guest(\"...\")]"
                    : r.Read(m, shapes, made);
                foreach (Member one in made)
                {
                    if (reason == null && !Shapes.IsName(one.Name))
                        reason = "guests cannot write its name; give another one with [Guest(\"...\")]";
                    else if (reason == null && one.Name == "then" && one.Use == Use.Call)
                        reason =
                            "await in JavaScript would call it, for it asks each object for then; give another name with [Guest(\"...\")]";
                    else if (reason == null && !names.Add(one.Kebab))
                        reason = "guests have " + one.Name + " already; give another name with [Guest(\"...\")]";
                }
                if (!isKnown)
                    seen[key] = (m, reason == null);
                if (reason != null)
                    leftOut(m, reason);
                else
                    r.Members.AddRange(made);
            }
            foreach (Member m in r.Members)
            {
                foreach (Argument a in m.Arguments)
                    r.Add(a.Shape);
                r.Add(m.Result);
            }
            return r;
        }

        /// <summary>A class with [GuestExports]: every method that is partial is a function of the guest.</summary>
        public static Class Offered(INamedTypeSymbol t, string name, Shapes shapes, Action<ISymbol, string> refused)
        {
            // Without a name: what stands in the world itself.
            bool isWhole = name.Length == 0 || name.Contains(":");
            var r = new Class
            {
                Symbol = t,
                Root = isWhole ? null : name,
                Code = Shapes.CodeOf(t),
                Interface = isWhole ? name : "guest:" + Shapes.Kebab(name) + "/" + Shapes.Kebab(name),
            };
            var names = new HashSet<string>();
            foreach (IMethodSymbol m in t.GetMembers().OfType<IMethodSymbol>())
            {
                // One that has its body already is no business of the guest.
                if (
                    m.PartialImplementationPart != null
                    || m.PartialDefinitionPart != null
                    || !IsOpenPart(m, out string all)
                )
                    continue;
                string reason =
                    all != "public partial"
                        ? "it has to be public and partial, and nothing else"
                        : r.Read(m, shapes, r.Members);
                Member made = r.Members.LastOrDefault();
                if (reason == null && !Shapes.IsName(made.Name))
                    reason = "guests cannot write its name; give another one with [Guest(\"...\")]";
                else if (reason == null && !names.Add(made.Kebab))
                    reason = "there is a function " + made.Name + " already; give another name with [Guest(\"...\")]";
                else if (reason == null && made.IsLater)
                    reason = "a guest gives its result at once, so it cannot be a Task";
                else if (
                    reason == null
                    && (made.Arguments.Any(a => a.Shape.HasObject) || made.Result?.HasObject == true)
                )
                    reason = "an object of the game cannot go this way yet; give the guest a number or a text";
                if (reason != null)
                    refused(m, reason);
            }
            if (r.Members.Count == 0)
                refused(t, "it has no method such as public partial string Greet(string name);");
            foreach (Member m in r.Members)
            {
                foreach (Argument a in m.Arguments)
                    r.Add(a.Shape);
                r.Add(m.Result);
            }
            return r;
        }

        // Whether it is a partial method without a body, and its words before the type.
        static bool IsOpenPart(IMethodSymbol m, out string all)
        {
            var syntax =
                m.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax()
                as Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax;
            all = syntax == null ? "" : string.Join(" ", syntax.Modifiers.Select(x => x.Text));
            return syntax != null
                && all.Split(' ').Contains("partial")
                && syntax.Body == null
                && syntax.ExpressionBody == null;
        }

        static string Signature(IMethodSymbol m)
        {
            return m.Name + "(" + string.Join(",", m.Parameters.Select(p => Shapes.CodeOf(p.Type))) + ")";
        }

        static ISymbol Origin(ISymbol m)
        {
            while (m is IMethodSymbol { OverriddenMethod: { } above })
                m = above;
            return m;
        }

        void Add(Shape s)
        {
            if (s == null)
                return;
            if (s.Kind == Kind.List || s.Kind == Kind.Option)
                Add(s.Of);
            if (s.Kind != Kind.Record && s.Kind != Kind.Object || Uses.Any(u => u.Code == s.Code))
                return;
            Uses.Add(s);
            if (s.Fields != null)
                foreach (Field f in s.Fields)
                    Add(f.Shape);
        }

        /// <summary>One method alone, which can be static.</summary>
        public static Member Method(IMethodSymbol m, Shapes shapes, out string reason)
        {
            var one = new List<Member>();
            reason = new Class().Read(m, shapes, one, true);
            return one.FirstOrDefault();
        }

        /// <summary>The types with [Guest] that these name, and what is behind them.</summary>
        public static IEnumerable<string> UsesOf(IEnumerable<Member> all)
        {
            var r = new Class();
            foreach (Member m in all)
            {
                foreach (Argument a in m.Arguments)
                    r.Add(a.Shape);
                r.Add(m.Result);
            }
            return r.Uses.Select(u => u.Code);
        }

        // Why it cannot be there, or null.
        string Read(ISymbol m, Shapes shapes, List<Member> to, bool canBeStatic = false)
        {
            if (m.IsStatic && !canBeStatic)
                return "it is static, and guests have objects only; write a member that is not and uses it";
            if (m is IEventSymbol)
                return "it is an event; give guests a method that waits for it, such as Task<int> NextHit()";
            string name = Shapes.NameOf(m),
                reason;
            if (m is IFieldSymbol f)
            {
                Shape shape = shapes.Of(f.Type, out reason);
                if (shape != null)
                    Property(m, name, shape, true, !f.IsReadOnly, to);
                return reason;
            }
            if (m is IPropertySymbol p)
            {
                if (p.IsIndexer)
                    return "it is an indexer; give guests a method";
                Shape shape = shapes.Of(p.Type, out reason);
                if (shape != null)
                    Property(m, name, shape, IsOpen(p.GetMethod), IsOpen(p.SetMethod), to);
                return reason;
            }
            if (!(m is IMethodSymbol method))
                return "guests can use fields, properties and methods only";
            if (method.IsGenericMethod)
                return "it is generic";
            var r = new Member
            {
                Use = Use.Call,
                Symbol = m,
                Name = name,
                CanFail = Shapes.Mark(m, "GuestCanFailAttribute") != null,
            };
            foreach (IParameterSymbol a in method.Parameters)
            {
                if (a.RefKind != RefKind.None)
                    return "its parameter " + a.Name + " is ref, out or in";
                Shape shape = shapes.Of(a.Type, out reason);
                if (shape == null)
                    return "its parameter " + a.Name + ": " + reason;
                if (!Shapes.IsName(a.Name))
                    return "guests cannot write the name of its parameter " + a.Name;
                r.Arguments.Add(
                    new Argument
                    {
                        Name = a.Name,
                        Shape = shape,
                        Default = a.HasExplicitDefaultValue ? Default(a) : null,
                    }
                );
            }
            if (r.Arguments.Select(a => Shapes.Kebab(a.Name)).Distinct().Count() < r.Arguments.Count)
                return "two of its parameters have one name for guests";
            ITypeSymbol gives = method.ReturnType;
            if (
                gives is INamedTypeSymbol { Name: "Task" or "ValueTask" } task
                && task.ContainingNamespace.ToDisplayString() == "System.Threading.Tasks"
            )
            {
                r.IsLater = true;
                r.IsValueTask = task.Name == "ValueTask";
                gives = task.TypeArguments.FirstOrDefault();
            }
            if (gives != null && gives.SpecialType != SpecialType.System_Void)
            {
                r.Result = shapes.Of(gives, out reason);
                if (r.Result == null)
                    return "its result: " + reason;
            }
            to.Add(r);
            return null;
        }

        static bool IsOpen(IMethodSymbol m)
        {
            return m != null && m.DeclaredAccessibility == Accessibility.Public && !m.IsInitOnly && !Shapes.IsHidden(m);
        }

        static void Property(ISymbol m, string name, Shape shape, bool reads, bool writes, List<Member> to)
        {
            if (reads)
                to.Add(
                    new Member
                    {
                        Use = Use.Get,
                        Symbol = m,
                        Name = name,
                        Result = shape,
                    }
                );
            if (writes)
                to.Add(
                    new Member
                    {
                        Use = Use.Set,
                        Symbol = m,
                        Name = name,
                        Arguments =
                        {
                            new Argument { Name = "value", Shape = shape },
                        },
                    }
                );
        }

        static string Default(IParameterSymbol a)
        {
            object v = a.ExplicitDefaultValue;
            if (v == null)
                return "default(" + Shapes.CodeOf(a.Type) + ")";
            string text = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatPrimitive(v, true, false);
            // Not finite, or an enum.
            if (v is double d && (double.IsNaN(d) || double.IsInfinity(d)))
                text =
                    "double."
                    + (
                        double.IsNaN(d) ? "NaN"
                        : d > 0 ? "PositiveInfinity"
                        : "NegativeInfinity"
                    );
            if (v is float x && (float.IsNaN(x) || float.IsInfinity(x)))
                text =
                    "float."
                    + (
                        float.IsNaN(x) ? "NaN"
                        : x > 0 ? "PositiveInfinity"
                        : "NegativeInfinity"
                    );
            return v is string || v is bool ? text : "(" + Shapes.CodeOf(a.Type) + ")(" + text + ")";
        }
    }
}
