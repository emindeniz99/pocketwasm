using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace WasmCore.Guests.Generator
{
    enum Kind
    {
        Bool,
        U8,
        S8,
        U16,
        S16,
        U32,
        S32,
        U64,
        S64,
        F32,
        F64,
        Text,
        Bytes,
        List,
        Option,
        Enum,
        Record,
        Object,

        // object: whatever a script has. Compiled guests have no such type.
        Any,
    }

    sealed class Field
    {
        public ISymbol Symbol;
        public string Name; // for scripts
        public Shape Shape;
        public int At; // in memory
        public int Register;
    }

    /// <summary>A type that can cross, with its layout in the canonical ABI.</summary>
    sealed class Shape
    {
        public Kind Kind;
        public ITypeSymbol Symbol;
        public string Code; // the type as C# writes it
        public string Word; // as a part of a name
        public Shape Of; // the element of a list, the value of an option
        public bool IsListClass;
        public List<Field> Fields;
        public string[] Cases; // names for scripts
        public int[] Values;
        public int Size,
            Align;
        public string Flat; // the registers: i, l, f, d

        public string Names
        {
            get { return string.Join(" ", Kind == Kind.Enum ? Cases : Fields.Select(f => f.Name)); }
        }
        public bool CountsFromZero
        {
            get { return !Values.Where((v, i) => v != i).Any(); }
        }

        // Whether there is an object of the game somewhere in it.
        public bool HasObject
        {
            get
            {
                return Kind == Kind.Object
                    || Of != null && Of.HasObject
                    || Fields != null && Fields.Any(f => f.Shape.HasObject);
            }
        }

        /// <summary>Whether only scripts can have it.</summary>
        public bool IsForScripts
        {
            get { return Kind == Kind.Any || Of != null && Of.IsForScripts; }
        }

        // The place of the value behind the byte that says whether there is one.
        public int Offset
        {
            get { return Up(1, Of.Align); }
        }

        public static int Up(int at, int align)
        {
            return (at + align - 1) / align * align;
        }
    }

    /// <summary>Which types can cross, and why another one cannot.</summary>
    sealed class Shapes
    {
        readonly Dictionary<string, Shape> known = new Dictionary<string, Shape>();
        readonly HashSet<string> open = new HashSet<string>();

        static readonly SymbolDisplayFormat Full = SymbolDisplayFormat.FullyQualifiedFormat;

        public static string CodeOf(ITypeSymbol t)
        {
            return t.ToDisplayString(Full);
        }

        /// <summary>A name as C# writes it: @event.</summary>
        public static string Id(string name)
        {
            return
                Microsoft.CodeAnalysis.CSharp.SyntaxFacts.GetKeywordKind(name)
                == Microsoft.CodeAnalysis.CSharp.SyntaxKind.None
                ? name
                : "@" + name;
        }

        public static string SpaceOf(ISymbol t)
        {
            return t.ContainingNamespace.ToDisplayString(
                Full.WithGlobalNamespaceStyle(SymbolDisplayGlobalNamespaceStyle.Omitted)
            );
        }

        public static bool IsHidden(ISymbol s)
        {
            return Mark(s, "GuestHiddenAttribute") != null;
        }

        /// <summary>The next class above it with [Guest], or null.</summary>
        public static INamedTypeSymbol Above(INamedTypeSymbol t)
        {
            do t = t.BaseType;
            while (t != null && Mark(t) == null);
            return t;
        }

        /// <summary>Whether the class has an == of its own, as each one of Unity has: an object that Destroy ended equals null there, though C# still has it.</summary>
        public static bool CanBeGone(ITypeSymbol t)
        {
            for (; t != null; t = t.BaseType)
                if (!t.GetMembers("op_Equality").IsEmpty)
                    return true;
            return false;
        }

        /// <summary>Whether using it does not compile: [Obsolete("...", true)].</summary>
        public static bool IsGone(ISymbol s)
        {
            return s.GetAttributes()
                .Any(a =>
                    a.AttributeClass?.Name == "ObsoleteAttribute"
                    && a.ConstructorArguments.Length > 1
                    && true.Equals(a.ConstructorArguments[1].Value)
                );
        }

        public static AttributeData Mark(ISymbol s, string name = "GuestAttribute")
        {
            return s.GetAttributes()
                .FirstOrDefault(a =>
                    a.AttributeClass != null
                    && a.AttributeClass.Name == name
                    && a.AttributeClass.ContainingNamespace.ToDisplayString() == "WasmCore"
                );
        }

        /// <summary>What stands in [Guest("...")], or null.</summary>
        public static string Given(ISymbol s)
        {
            AttributeData a = Mark(s);
            return a != null && a.ConstructorArguments.Length == 1 ? a.ConstructorArguments[0].Value as string : null;
        }

        /// <summary>The name for scripts: Gold is gold, HPMax is hpMax.</summary>
        public static string NameOf(ISymbol s)
        {
            if (Given(s) is string given)
                return given;
            string n = s.Name;
            int upper = 0;
            while (upper < n.Length && char.IsUpper(n[upper]))
                upper++;
            if (upper > 1 && upper < n.Length && char.IsLower(n[upper]))
                upper--;
            return n.Substring(0, upper).ToLowerInvariant() + n.Substring(upper);
        }

        /// <summary>The name in the interface file: hpMax is hp-max.</summary>
        public static string Kebab(string name)
        {
            var r = new StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c == '_')
                {
                    if (r.Length > 0 && r[r.Length - 1] != '-')
                        r.Append('-');
                    continue;
                }
                bool begins =
                    char.IsUpper(c)
                    && i > 0
                    && (!char.IsUpper(name[i - 1]) || i + 1 < name.Length && char.IsLower(name[i + 1]));
                if (begins && r.Length > 0 && r[r.Length - 1] != '-')
                    r.Append('-');
                r.Append(char.ToLowerInvariant(c));
            }
            return r.ToString().TrimEnd('-');
        }

        /// <summary>Whether scripts and interface files can have the name.</summary>
        public static bool IsName(string n)
        {
            return n.Length > 0
                && n.All(c => c < 128 && (char.IsLetterOrDigit(c) || c == '_'))
                && !char.IsDigit(n[0])
                && Kebab(n).Split('-').All(w => w.Length > 0 && !char.IsDigit(w[0]));
        }

        static readonly Dictionary<SpecialType, (Kind, int, string)> Simple = new Dictionary<
            SpecialType,
            (Kind, int, string)
        >
        {
            [SpecialType.System_Boolean] = (Kind.Bool, 1, "i"),
            [SpecialType.System_Byte] = (Kind.U8, 1, "i"),
            [SpecialType.System_SByte] = (Kind.S8, 1, "i"),
            [SpecialType.System_UInt16] = (Kind.U16, 2, "i"),
            [SpecialType.System_Int16] = (Kind.S16, 2, "i"),
            [SpecialType.System_UInt32] = (Kind.U32, 4, "i"),
            [SpecialType.System_Int32] = (Kind.S32, 4, "i"),
            [SpecialType.System_UInt64] = (Kind.U64, 8, "l"),
            [SpecialType.System_Int64] = (Kind.S64, 8, "l"),
            [SpecialType.System_Single] = (Kind.F32, 4, "f"),
            [SpecialType.System_Double] = (Kind.F64, 8, "d"),
        };

        public Shape Of(ITypeSymbol t, out string reason)
        {
            reason = null;
            // A type with ? where the file has nullable annotations.
            if (t.IsReferenceType && t.NullableAnnotation == NullableAnnotation.Annotated)
            {
                Shape inner = Of(t.WithNullableAnnotation(NullableAnnotation.NotAnnotated), out reason);
                return inner == null ? null : Option(inner, inner.Code);
            }
            string code = CodeOf(t);
            // Elements can have annotations of their own.
            string key = t.ToDisplayString(
                Full.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier)
            );
            if (known.TryGetValue(key, out Shape old))
                return old;
            Shape r = Make(t, code, out reason);
            if (r != null)
                known[key] = r;
            return r;
        }

        static Shape Option(Shape inner, string code)
        {
            var r = new Shape
            {
                Kind = Kind.Option,
                Of = inner,
                Code = code,
                Word = "Maybe" + inner.Word,
                Align = inner.Align,
                Flat = "i" + inner.Flat,
                Symbol = inner.Symbol,
            };
            r.Size = Shape.Up(r.Offset + inner.Size, r.Align);
            return r;
        }

        Shape Make(ITypeSymbol t, string code, out string reason)
        {
            reason = null;
            if (Simple.TryGetValue(t.SpecialType, out (Kind kind, int size, string flat) simple))
                return new Shape
                {
                    Kind = simple.kind,
                    Symbol = t,
                    Code = code,
                    Word = simple.kind.ToString(),
                    Size = simple.size,
                    Align = simple.size,
                    Flat = simple.flat,
                };
            if (t.SpecialType == SpecialType.System_String)
                return new Shape
                {
                    Kind = Kind.Text,
                    Symbol = t,
                    Code = code,
                    Word = "Text",
                    Size = 8,
                    Align = 4,
                    Flat = "ii",
                };
            if (t.SpecialType == SpecialType.System_Object)
                return new Shape
                {
                    Kind = Kind.Any,
                    Symbol = t,
                    Code = code,
                    Word = "Any",
                    Flat = "",
                    Align = 1,
                };
            var named = t as INamedTypeSymbol;
            if (named != null && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            {
                Shape inner = Of(named.TypeArguments[0], out reason);
                return inner == null ? null : Option(inner, code);
            }
            ITypeSymbol element = null;
            if (t is IArrayTypeSymbol array)
            {
                if (array.Rank != 1)
                {
                    reason = "an array with more than one dimension";
                    return null;
                }
                element = array.ElementType;
            }
            else if (
                named != null
                && named.Name == "List"
                && named.TypeArguments.Length == 1
                && named.ContainingNamespace.ToDisplayString() == "System.Collections.Generic"
            )
                element = named.TypeArguments[0];
            if (element != null)
            {
                Shape inner = Of(element, out reason);
                if (inner == null)
                    return null;
                bool bytes = inner.Kind == Kind.U8 && named == null;
                return new Shape
                {
                    Kind = bytes ? Kind.Bytes : Kind.List,
                    Symbol = t,
                    Of = inner,
                    Code = code,
                    Word = bytes ? "Bytes" : (named != null ? "ListOf" : "ArrayOf") + inner.Word,
                    IsListClass = named != null,
                    Size = 8,
                    Align = 4,
                    Flat = "ii",
                };
            }
            if (t.TypeKind == TypeKind.Enum)
                return Enum(named, code, out reason);
            if (named == null || t.TypeKind != TypeKind.Class && t.TypeKind != TypeKind.Struct || Mark(t) == null)
            {
                reason = "guests cannot have the type " + t.ToDisplayString() + Instead(t);
                return null;
            }
            // Its assembly has no functions for objects of it.
            if (Given(t) != null && !t.Locations.Any(l => l.IsInSource) && t.GetMembers("GuestAdd").IsEmpty)
            {
                reason = "guests begin with " + t.Name + " in another assembly, where nothing gives an object of it";
                return null;
            }
            if (t.TypeKind == TypeKind.Class)
                return new Shape
                {
                    Kind = Kind.Object,
                    Symbol = t,
                    Code = code,
                    Word = Word(t),
                    Size = 4,
                    Align = 4,
                    Flat = "i",
                };
            return Record(named, code, out reason);
        }

        // What to take in its place.
        static string Instead(ITypeSymbol t)
        {
            string name = t.Name;
            if (t.TypeKind == TypeKind.Delegate)
                return "; give guests a method that asks, or call a function of the script from C#";
            if (t.TypeKind == TypeKind.TypeParameter)
                return "; write the type itself";
            if (name == "Char")
                return "; take a string";
            if (name == "Decimal")
                return "; take a double, or a string that has each digit";
            if (name == "DateTime" || name == "DateTimeOffset" || name == "TimeSpan")
                return "; take a long, such as seconds";
            if (name == "IEnumerator" || name == "Coroutine" || name == "YieldInstruction")
                return "; give guests a Task that ends when it does";
            if (name.EndsWith("Dictionary") || name == "KeyValuePair" || t.IsTupleType || name == "Tuple")
                return "; take a struct with [Guest], or a list of one with a name and a value";
            if (t.AllInterfaces.Concat(new[] { t }).Any(i => i.Name == "IEnumerable"))
                return "; take an array or a List";
            if (!t.Locations.Any(l => l.IsInSource))
                return "; take a number, a text or a type of your own with [Guest]";
            if (t.TypeKind == TypeKind.Interface)
                return "; take a class or a struct with [Guest] that has what guests need of it";
            return t is INamedTypeSymbol { IsGenericType: true }
                ? "; take a class with [Guest] that is not generic"
                : ", which has no [Guest]";
        }

        // As a part of a name. The letter in front is for a type that is called Text or ArrayOfText as ours are.
        static string Word(ITypeSymbol t)
        {
            return "T_" + t.ToDisplayString().Replace("@", "").Replace("_", "__").Replace('.', '_');
        }

        static Shape Enum(INamedTypeSymbol t, string code, out string reason)
        {
            reason = null;
            var values = new List<int>();
            var names = new List<string>();
            foreach (IFieldSymbol f in t.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue))
            {
                object v = f.ConstantValue;
                long x = v is ulong u ? (long)u : System.Convert.ToInt64(v);
                if (x != (int)x)
                    reason = "the enum " + t.Name + " has values of more than 32 bits";
                // A second name for the same value.
                if (values.Contains((int)x))
                    continue;
                values.Add((int)x);
                names.Add(NameOf(f));
                if (!IsName(NameOf(f)))
                    reason = "the enum " + t.Name + " has the name " + f.Name + ", which guests cannot write";
            }
            if (names.Count == 0)
                reason = "the enum " + t.Name + " has no values";
            if (names.Select(Kebab).Distinct().Count() < names.Count)
                reason = "the enum " + t.Name + " has two names that are one for guests, such as A and a";
            if (names.Count > 256)
                reason = "the enum " + t.Name + " has more than 256 values";
            if (t.GetAttributes().Any(a => a.AttributeClass != null && a.AttributeClass.Name == "FlagsAttribute"))
                reason = "the enum " + t.Name + " has [Flags]: give a guest a bool for each";
            return reason != null
                ? null
                : new Shape
                {
                    Kind = Kind.Enum,
                    Symbol = t,
                    Code = code,
                    Word = Word(t),
                    Cases = names.ToArray(),
                    Values = values.ToArray(),
                    Size = 1,
                    Align = 1,
                    Flat = "i",
                };
        }

        /// <summary>The fields of a struct that cross: public ones that can be read and set.</summary>
        public static IEnumerable<ISymbol> FieldsOf(ITypeSymbol t)
        {
            foreach (ISymbol m in t.GetMembers())
            {
                if (m.IsStatic || m.DeclaredAccessibility != Accessibility.Public || IsHidden(m) || IsGone(m))
                    continue;
                if (m is IFieldSymbol f && !f.IsReadOnly && !f.IsConst)
                    yield return m;
                if (
                    m is IPropertySymbol p
                    && !p.IsIndexer
                    && p.GetMethod != null
                    && p.SetMethod != null
                    && !p.SetMethod.IsInitOnly
                    && p.GetMethod.DeclaredAccessibility == Accessibility.Public
                    && p.SetMethod.DeclaredAccessibility == Accessibility.Public
                    && !IsHidden(p.GetMethod)
                    && !IsHidden(p.SetMethod)
                )
                    yield return m;
            }
        }

        /// <summary>The public fields of a struct that guests do not get, although somebody could think so.</summary>
        public static IEnumerable<ISymbol> LostOf(ITypeSymbol t)
        {
            var there = new HashSet<ISymbol>(FieldsOf(t), SymbolEqualityComparer.Default);
            // A property that calculates has no field of its own, and nobody misses it.
            var own = new HashSet<ISymbol>(
                t.GetMembers().OfType<IFieldSymbol>().Select(f => f.AssociatedSymbol).Where(p => p != null),
                SymbolEqualityComparer.Default
            );
            return t.GetMembers()
                .Where(m =>
                    !m.IsStatic
                    && m.DeclaredAccessibility == Accessibility.Public
                    && !IsHidden(m)
                    && !there.Contains(m)
                    && (m is IFieldSymbol || own.Contains(m) && !IsHidden(((IPropertySymbol)m).SetMethod ?? m))
                );
        }

        Shape Record(INamedTypeSymbol t, string code, out string reason)
        {
            reason = null;
            if (!open.Add(code))
            {
                reason = "the struct " + t.Name + " has itself in it";
                return null;
            }
            var r = new Shape
            {
                Kind = Kind.Record,
                Symbol = t,
                Code = code,
                Word = Word(t),
                Fields = new List<Field>(),
                Align = 1,
                Flat = "",
            };
            foreach (ISymbol m in FieldsOf(t))
            {
                Shape shape = Of(m is IFieldSymbol f ? f.Type : ((IPropertySymbol)m).Type, out string why);
                if (shape == null)
                    reason = reason ?? "in the struct " + t.Name + " is " + m.Name + ": " + why;
                else if (shape.IsForScripts)
                    reason = reason
                        ?? "in the struct "
                            + t.Name
                            + " is "
                            + m.Name
                            + " of the type object, which only a member of a class can have";
                else if (!IsName(NameOf(m)))
                    reason = reason
                        ?? "the struct " + t.Name + " has the name " + m.Name + ", which guests cannot write";
                else
                {
                    r.Size = Shape.Up(r.Size, shape.Align);
                    r.Fields.Add(
                        new Field
                        {
                            Symbol = m,
                            Name = NameOf(m),
                            Shape = shape,
                            At = r.Size,
                            Register = r.Flat.Length,
                        }
                    );
                    r.Size += shape.Size;
                    r.Align = System.Math.Max(r.Align, shape.Align);
                    r.Flat += shape.Flat;
                }
            }
            open.Remove(code);
            r.Size = Shape.Up(r.Size, r.Align);
            if (reason == null && r.Fields.Count == 0)
                reason = "the struct " + t.Name + " has no public fields that can be set";
            if (reason == null && r.Fields.Count > 64)
                reason = "the struct " + t.Name + " has more than 64 fields";
            if (reason == null && r.Fields.Select(f => Kebab(f.Name)).Distinct().Count() < r.Fields.Count)
                reason = "the struct " + t.Name + " has two fields with one name for guests";
            return reason == null ? r : null;
        }
    }
}
