#if WASM_COMPONENTS
using System;
using System.Collections.Generic;

namespace PocketWasm
{
    // The first thirteen in the order of their bytes in a file, from 0x7F down.
    enum Kind
    {
        Bool,
        S8,
        U8,
        S16,
        U16,
        S32,
        U32,
        S64,
        U64,
        F32,
        F64,
        Char,
        String,
        ErrorContext,
        List,
        FixedList,
        Map,
        Record,
        Tuple,
        Flags,
        Variant,
        Enum,
        Option,
        Result,
        Own,
        Borrow,
        Stream,
        Future,
        Resource,
        Func,
        Instance,
        Component,
        Module,
        CoreInstance,
    }

    // What a component can define, import and export, each with its own numbers. The first five as in ExternKind.
    enum Sort
    {
        CoreFunc,
        Table,
        Memory,
        Global,
        Tag,
        CoreType,
        Module,
        CoreInstance,
        Func,
        Type,
        Component,
        Instance,
    }

    // The identity of a resource type. While a component is checked it stands for one that is not known yet.
    sealed class Resource
    {
        // The instance of a component that defines it, and its destructor. A resource of C# has the action instead.
        public Inst Home;
        public Function Drop;
        public Action<object> Dropped;

        // Where it is defined, while a component is read.
        public Scope Definer;
    }

    // The lists and maps of this folder are classes of their own. IL2CPP makes a game pay for each place that uses one of .NET's.

    // Objects by others.
    sealed class Map
    {
        readonly Dictionary<object, object> all = new Dictionary<object, object>();

        public bool Has(object key)
        {
            return all.ContainsKey(key);
        }

        // Null also when there is none.
        public object this[object key]
        {
            get
            {
                all.TryGetValue(key, out object one);
                return one;
            }
            set { all[key] = value; }
        }
    }

    // Not Resources, a class of Unity.
    sealed class ResourceList
    {
        Resource[] all = new Resource[2];

        public int Count { get; private set; }

        public void Add(Resource one)
        {
            if (Count == all.Length)
                Array.Resize(ref all, Count * 2);
            all[Count++] = one;
        }

        public Resource this[int i]
        {
            get { return all[i]; }
        }
    }

    // Things by their numbers, and by their names when they have some, in the order of the file.
    sealed class Bag
    {
        string[] names;
        Thing[] all = new Thing[4];
        Dictionary<string, object> places;

        public int Count { get; private set; }

        // What it costs to go through those with a name.
        public long Weight { get; private set; }

        public void Add(Thing one)
        {
            if (Count == all.Length)
                Array.Resize(ref all, Count * 2);
            all[Count++] = one;
        }

        public bool Add(string name, Thing one)
        {
            if (places == null)
            {
                places = new Dictionary<string, object>(NameHash.Compare);
                names = new string[4];
            }
            if (!places.TryAdd(name, one))
                return false;
            if (Count == names.Length)
                Array.Resize(ref names, Count * 2);
            names[Count] = name;
            Weight += Steps(name);
            Add(one);
            return true;
        }

        public Thing Find(string name)
        {
            object one = null;
            places?.TryGetValue(name, out one);
            return (Thing)one;
        }

        public string Name(int i)
        {
            return names[i];
        }

        // What it costs to compare a name or to look for it. A file writes it down once, and can use it a thousand times.
        public static int Steps(string name)
        {
            return 1 + (name.Length >> 4);
        }

        public Thing this[int i]
        {
            get { return all[i]; }
        }
    }

    // What never changes and has to be made. In a class of its own, because a class with such fields costs each call of its static functions a look whether they are there.
    static class Fixed
    {
        public static readonly CType[] NoTypes = new CType[0];
        public static readonly string[] NoNames = new string[0],
            Option =  { "none", "some" },
            Result =  { "ok", "error" };
        public static readonly object[] NoValues = new object[0];
        public static readonly long[] NoRegisters = new long[0];
        public static readonly object Yes = true,
            No = false;

        // The types without a part, by their kind.
        public static readonly CType[] Types = Plain();
        public static readonly CType Drops = new CType(Kind.Func, new[] { Types[(int)Kind.U32] }, new[] { "rep" });
        public static readonly CType[] Texts = { Types[(int)Kind.String] };
        public static readonly Options Options = new Options();
        public static readonly Item Item = new Item();
        public static readonly Bag Bag = new Bag();
        public static readonly Func<bool> Always = () => true;
        public static readonly Action<object> Nothing = x => { };
#if !WASM_NO_ASYNC

        // The result of a call that was given up.
        public static readonly object Cancelled = new object();
#endif

        static CType[] Plain()
        {
            var all = new CType[(int)Kind.ErrorContext + 1];
            for (int i = 0; i < all.Length; i++)
                all[i] = new CType((Kind)i);
            return all;
        }
    }

    // An entry of an index space: what is known of it before it exists, and what it is when a component runs.
    sealed class Thing
    {
        public Sort Sort;

        // Of what belongs to components. A type is the type itself.
        public CType Type;

        // Of what belongs to modules: a function, table, memory, global, tag, or a type of a function.
        public Item Core;

        // An Extern, a Module, a Closure or a ComponentFunction. Null while a component is checked.
        public object Real;

        // The resources that this import or export introduces.
        public ResourceList Own;

        public Thing(Sort sort, CType type, object real = null)
        {
            Sort = sort;
            Type = type;
            Real = real;
        }

        public Thing(Item core, object real = null)
        {
            Sort = (Sort)core.Kind;
            Core = core;
            Real = real;
        }
    }

    // A type of components: of values, functions, instances, components and modules. Two types are the same when they look the same, but a type that has a name for others also is an object of its own: see Scope.Visible.
    sealed class CType
    {
        public readonly Kind Kind;

        // Of fields, cases, flags and parameters.
        public readonly string[] Names;

        // Of fields, cases (null: none), parameters, elements. A result has two, a handle its resource.
        public readonly CType[] Of;

        // What a function gives, or null.
        public CType Result;
        public bool IsAsync;

        // Of a list with a fixed length.
        public readonly uint Length;
        public Resource Resource;

        // Of an instance, a component and a module.
        public Bag Imports,
            Exports;

        // The resources that a type of an instance or a component introduces.
        public ResourceList Own;

        // Whether a resource is in it, a handle that is only lent, or something that has to be named for others.
        public bool HasResource,
            HasBorrow,
            IsRigid;

        // Whether a handle, a stream, a future or an error context is in it.
        public bool HasHandle;

        // Whether a string or a list crosses with it, so that memory is needed for each value.
        public bool HasPlace;

        // How many types and names are in it when each is counted where it stands, a long name as several. Who goes through all of them pays for them.
        public long Weight = 1;

        // How deep types stand in each other here. Many functions go down one call for each, and so does a value, on the stack of the thread. wasmtime has the same limit.
        public int Deep = 1;
        public const int MostDeep = 100;

        // In a memory with addresses of 32 and of 64 bits.
        readonly long size,
            wideSize;
        readonly int align = 4,
            wideAlign = 4,
            value,
            wideValue;
        readonly string flat,
            wideFlat;

        public const int MostWeight = 1000000,
            MostFlat = 16;
        public const long MaxBytes = (1 << 28) - 1;

        public CType(Kind kind, CType[] of = null, string[] names = null, uint length = 0)
        {
            Kind = kind;
            Of = of ?? Fixed.NoTypes;
            Names = names ?? Fixed.NoNames;
            Length = length;
            foreach (string one in Names)
                Weight += Bag.Steps(one);
            foreach (CType one in Of)
                if (one != null)
                    Count(one);
            HasBorrow |= kind == Kind.Borrow;
            HasResource |= kind == Kind.Resource;
            HasHandle |= kind >= Kind.Own && kind <= Kind.Future || kind == Kind.ErrorContext;
            HasPlace |= kind == Kind.String || kind == Kind.List || kind == Kind.Map;
            IsRigid |=
                kind == Kind.Resource
                || kind == Kind.Record
                || kind == Kind.Flags
                || kind == Kind.Variant
                || kind == Kind.Enum;
            if (kind >= Kind.Resource)
                return;
            size = Layout(false, ref align, ref value, out flat);
            wideSize = Layout(true, ref wideAlign, ref wideValue, out wideFlat);
        }

        public static CType For(Resource resource)
        {
            return new CType(Kind.Resource) { Resource = resource };
        }

        // What an instance gives.
        public static CType Giving(Bag exports, Kind kind = Kind.Instance)
        {
            return new CType(kind) { Exports = exports };
        }

        // Adds what it needs or gives, if anything: the names, and the types in it.
        public void Count(Bag all)
        {
            Weight += all.Weight;
            for (int i = 0; i < all.Count; i++)
                if (all[i].Type != null)
                    Count(all[i].Type);
        }

        // Adds what stands in this type.
        public void Count(CType one)
        {
            HasResource |= one.HasResource;
            HasBorrow |= one.HasBorrow;
            HasHandle |= one.HasHandle;
            // The values of a stream cross later, with options of their own.
            HasPlace |= one.HasPlace && Kind != Kind.Stream && Kind != Kind.Future;
            IsRigid |= one.IsRigid;
            if ((Weight += one.Weight) > MostWeight)
                Fail.Limit("a type of a component is too large");
            if (one.Deep >= Deep && (Deep = one.Deep + 1) > MostDeep)
                Fail.Limit("types inside of types, too deep");
        }

        public long Size(bool wide)
        {
            return wide ? wideSize : size;
        }

        public int Align(bool wide)
        {
            return wide ? wideAlign : align;
        }

        // The types of core WebAssembly that a value takes as parameters: i, l, f and d. One more than 16 stands for any number above it.
        public string Flat(bool wide)
        {
            return wide ? wideFlat : flat;
        }

        public static long AlignTo(long at, int align)
        {
            return at + align - 1 & -align;
        }

        // How many bytes say which case it is.
        public int Selector
        {
            get
            {
                return Of.Length <= 256 && Names.Length <= 256 ? 1
                    : Of.Length <= 65536 && Names.Length <= 65536 ? 2
                    : 4;
            }
        }

        // Where the value of a case starts, behind the bytes that say which one it is.
        public int ValueAt(bool wide)
        {
            return wide ? wideValue : value;
        }

        long Layout(bool wide, ref int align, ref int value, out string flat)
        {
            long s = 0;
            int a = 1;
            flat = "i";
            switch (Kind)
            {
                case Kind.Bool:
                case Kind.S8:
                case Kind.U8:
                    return align = 1;
                case Kind.S16:
                case Kind.U16:
                    return align = 2;
                case Kind.S64:
                case Kind.U64:
                    flat = "l";
                    return align = 8;
                case Kind.F32:
                    flat = "f";
                    return 4;
                case Kind.F64:
                    flat = "d";
                    return align = 8;
                case Kind.String:
                case Kind.List:
                case Kind.Map:
                    flat = wide ? "ll" : "ii";
                    align = wide ? 8 : 4;
                    return align * 2;
                case Kind.Flags:
                    return align =
                        Names.Length <= 8 ? 1
                        : Names.Length <= 16 ? 2
                        : 4;
                case Kind.FixedList:
                    flat = "";
                    for (long i = 0; i < Length && flat.Length <= MostFlat; i++)
                        flat += Of[0].Flat(wide);
                    align = Of[0].Align(wide);
                    return Checked(Length * Of[0].Size(wide));
                case Kind.Record:
                case Kind.Tuple:
                    flat = "";
                    foreach (CType one in Of)
                    {
                        a = Math.Max(a, one.Align(wide));
                        s = Checked(AlignTo(s, one.Align(wide)) + one.Size(wide));
                        if (flat.Length <= MostFlat)
                            flat += one.Flat(wide);
                    }
                    align = a;
                    return Checked(AlignTo(s, a));
                case Kind.Variant:
                case Kind.Enum:
                case Kind.Option:
                case Kind.Result:
                    var all = new char[MostFlat];
                    int n = 0;
                    foreach (CType one in Of)
                    {
                        if (one == null)
                            continue;
                        s = Math.Max(s, one.Size(wide));
                        a = Math.Max(a, one.Align(wide));
                        string its = one.Flat(wide);
                        for (int i = 0; i < its.Length && i < MostFlat; i++)
                            if (i == n)
                                all[n++] = its[i];
                            else if (all[i] != its[i])
                                all[i] =
                                    (all[i] == 'i' || all[i] == 'f') && (its[i] == 'i' || its[i] == 'f') ? 'i' : 'l';
                    }
                    flat += new string(all, 0, n);
                    value = (int)AlignTo(Selector, a);
                    align = Math.Max(a, Selector);
                    return Checked(AlignTo(value + s, align));
                default:
                    return 4;
            }
        }

        // A pair of a map has the length 1: only what somebody writes down has a limit.
        long Checked(long size)
        {
            if (size > MaxBytes && Length != 1)
                Fail.Invalid("the type exceeds maximum byte size");
            return size;
        }

        // ---- functions

        // The type that a module sees. lower: it calls the function; else it is the function.
        public string Flatten(bool lower, bool async, bool callback, bool wide)
        {
            string takes = "",
                gives = Result == null ? "" : Result.Flat(wide),
                pointer = wide ? "l" : "i";
            foreach (CType one in Of)
                if (takes.Length <= MostFlat)
                    takes += one.Flat(wide);
            if (takes.Length > (lower && async ? 4 : MostFlat))
                takes = pointer;
            if (!async)
            {
                if (gives.Length > 1)
                {
                    if (lower)
                    {
                        takes += pointer;
                        gives = "";
                    }
                    else
                        gives = pointer;
                }
            }
            else if (lower)
            {
                if (gives.Length > 0)
                    takes += pointer;
                gives = "i";
            }
            else
                gives = callback ? "i" : "";
            return takes + ":" + gives;
        }

        // ---- the same type

        // known: resources that are not known yet, with those that they turned out to be. May be null.
        public static bool Same(CType a, CType b, Map known)
        {
            if (a == b)
                return known == null || a == null || !a.HasResource || Bound(a, b, known);
            if (a == null || b == null || a.Kind != b.Kind)
                return false;
            return Bound(a, b, known);
        }

        static bool Bound(CType a, CType b, Map known)
        {
            if (a.Kind == Kind.Resource)
                return Matches(a.Resource, b.Resource, known);
            if (a.Kind >= Kind.Instance)
                return Fits(a, b, known, true);
            if (
                a.Of.Length != b.Of.Length
                || a.Names.Length != b.Names.Length
                || a.Length != b.Length
                || a.IsAsync != b.IsAsync
            )
                return false;
            for (int i = 0; i < a.Names.Length; i++)
                if (a.Names[i] != b.Names[i])
                    return false;
            for (int i = 0; i < a.Of.Length; i++)
                if (!Same(a.Of[i], b.Of[i], known))
                    return false;
            return Same(a.Result, b.Result, known);
        }

        static bool Matches(Resource have, Resource want, Map known)
        {
            if (known == null || !known.Has(want))
                return have == want;
            if (known[want] != null)
                return known[want] == have;
            known[want] = have;
            return true;
        }

        // ---- one that has at least what is wanted

        public static bool Fits(Thing have, Thing want, Map known, bool exact = false)
        {
            if (have == null || have.Sort != want.Sort)
                return false;
            if (want.Core != null)
                return CoreFits(have.Core, want.Core);
            // A component inside of another one that was not looked at.
            if (have.Type == null)
                return false;
            return have.Sort == Sort.Type || have.Sort == Sort.Func
                ? Same(have.Type, want.Type, known)
                : Fits(have.Type, want.Type, known, exact);
        }

        // exact: it has nothing more. As many resources of its own too, so that no two of them turn out to be one. To look from both sides in place of it takes twice as long for each type inside of a type.
        static bool Fits(CType have, CType want, Map known, bool exact)
        {
            if (have == want && (known == null || !have.HasResource))
                return true;
            if (have.Kind != want.Kind || exact && (have.Own?.Count ?? 0) != (want.Own?.Count ?? 0))
                return false;
            if (have.Kind == Kind.Component)
            {
                // It may need less, and what it gives depends on what it gets.
                var gets = Unknown(have.Own, null);
                if (!All(want.Imports, have.Imports, gets, exact))
                    return false;
                have = new Copy(gets, null).Of(have);
                known = Unknown(want.Own, known);
                for (int i = 0; i < want.Imports.Count; i++)
                {
                    ResourceList own = want.Imports[i].Own;
                    for (int k = 0; own != null && k < own.Count; k++)
                        known[own[k]] = own[k];
                }
            }
            else if (have.Kind == Kind.Module)
            {
                if (!All(want.Imports, have.Imports, null, exact))
                    return false;
            }
            else if (want.Own != null)
                known = Unknown(want.Own, known);
            return All(have.Exports, want.Exports, known, exact);
        }

        static bool All(Bag have, Bag want, Map known, bool exact)
        {
            if (exact && have.Count != want.Count)
                return false;
            for (int i = 0; i < want.Count; i++)
                if (!Fits(have.Find(want.Name(i)), want[i], known, exact))
                    return false;
            return true;
        }

        // ResourceList that nothing is known of yet.
        public static Map Unknown(ResourceList all, Map known)
        {
            known = known ?? new Map();
            for (int i = 0; all != null && i < all.Count; i++)
                if (!known.Has(all[i]))
                    known[all[i]] = null;
            return known;
        }

        // As the instance of a module will ask it. A type of a function with references to other types looks like any other of this kind here.
        public static bool CoreFits(Item have, Item want)
        {
            if (have == null || have.Kind != want.Kind)
                return false;
            switch (have.Kind)
            {
                case ExternKind.Function:
                case ExternKind.Tag:
                    return have.Function.Key == want.Function.Key;
                case ExternKind.Global:
                    return have.Type == want.Type && have.Mutable == want.Mutable;
                default:
#if !WASM_NO_MEMORIES
                    if (have.Wide != want.Wide || have.PageLog != want.PageLog)
                        return false;
#endif
                    return have.Type == want.Type && Extern.Inside(have.Min, have.Max, want);
            }
        }

        // Numbers whose bytes in memory are their value, so that a list of them is copied as a whole.
        public static bool IsNumber(Kind kind)
        {
            return kind > Kind.Bool && kind < Kind.Char;
        }
    }

    // Makes a type again with other resources in it, or with other types for some.
    sealed class Copy
    {
        // ResourceList and types, and what comes in their place. Null: as before.
        readonly Map map;

        // What was made already, so that a type stays one object wherever it stands.
        readonly Map made;
        readonly bool renames;

        // types: with their new objects, for types that get a name. This one adds to them.
        public Copy(Map map, Map types)
        {
            this.map = map ?? new Map();
            renames = types != null;
            made = types ?? new Map();
        }

        public CType Of(CType t)
        {
            if (t == null || !(t.HasResource || renames && t.IsRigid))
                return t;
            if (made.Has(t))
                return (CType)made[t];
            // Who has a name keeps it, so a type in which nothing changes stays the same object.
            int was = changes;
            changes = 0;
            CType r = New(t);
            if (changes == 0)
                r = t;
            changes += was + (r != t ? 1 : 0);
            made[t] = r;
            return r;
        }

        // How many parts of a type became other ones.
        int changes;

        // A new object for a type itself, also when nothing in it is another one.
        public CType New(CType t)
        {
            var of = new CType[t.Of.Length];
            for (int i = 0; i < of.Length; i++)
                if ((of[i] = Of(t.Of[i])) != t.Of[i])
                    changes++;
            var r = new CType(t.Kind, of, t.Names, t.Length)
            {
                Result = Of(t.Result),
                IsAsync = t.IsAsync,
                Resource = t.Resource,
                Own = t.Own,
            };
            if (t.Kind == Kind.Resource && map[t.Resource] != null)
            {
                r.Resource = (Resource)map[t.Resource];
                changes++;
            }
            if (r.Result != null)
                r.Count(r.Result);
            if (r.Result != t.Result)
                changes++;
            if (t.Imports != null)
                r.Imports = Of(t.Imports);
            if (t.Exports != null)
                r.Exports = Of(t.Exports);
            r.HasResource = t.HasResource;
            r.IsRigid = t.IsRigid;
            r.Weight = t.Weight;
            r.Deep = t.Deep;
            return r;
        }

        public Bag Of(Bag bag)
        {
            var r = new Bag();
            for (int i = 0; i < bag.Count; i++)
                r.Add(bag.Name(i), Of(bag[i]));
            return r;
        }

        public Thing Of(Thing one)
        {
            CType type = Of(one.Type);
            if (type == one.Type)
                return one;
            changes++;
            return new Thing(one.Sort, type, one.Real) { Core = one.Core, Own = one.Own };
        }
    }
}
#endif
