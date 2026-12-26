#if WASM_COMPONENTS
using System;
using System.Collections.Generic;

namespace WasmCore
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
    }

    // Things by their names, in the order of the file.
    sealed class Bag
    {
        public readonly List<string> Names = new List<string>();
        public readonly Dictionary<string, Thing> Items = new Dictionary<string, Thing>(NameHash.Compare);

        public bool Add(string name, Thing one)
        {
            if (!Items.TryAdd(name, one))
                return false;
            Names.Add(name);
            return true;
        }

        public Thing Find(string name)
        {
            return Items.TryGetValue(name, out Thing one) ? one : null;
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
        public List<Resource> Own;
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
        public List<Resource> Own;

        // Whether a resource is in it, a handle that is only lent, or something that has to be named for others.
        public bool HasResource,
            HasBorrow,
            IsRigid;

        // Whether a handle, a stream, a future or an error context is in it.
        public bool HasHandle;

        // Whether a string or a list crosses with it, so that memory is needed for each value.
        public bool HasPlace;

        // How many types are in it when each is counted where it stands. Who goes through all of them pays for them.
        public long Weight = 1;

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
        public const long MostBytes = (1 << 28) - 1;
        static readonly CType[] none = new CType[0];
        static readonly string[] noNames = new string[0];

        public CType(Kind kind, CType[] of = null, string[] names = null, uint length = 0)
        {
            Kind = kind;
            Of = of ?? none;
            Names = names ?? noNames;
            Length = length;
            Weight += Names.Length;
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
            if (size > MostBytes && Length != 1)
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
        public static bool Same(CType a, CType b, Dictionary<object, object> known)
        {
            if (a == b)
                return known == null || a == null || !a.HasResource || Bound(a, b, known);
            if (a == null || b == null || a.Kind != b.Kind)
                return false;
            return Bound(a, b, known);
        }

        static bool Bound(CType a, CType b, Dictionary<object, object> known)
        {
            if (a.Kind == Kind.Resource)
                return Matches(a.Resource, b.Resource, known);
            if (a.Kind >= Kind.Instance)
                return Fits(a, b, known) && Fits(new Copy(known, null).Of(b), a, null);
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

        static bool Matches(Resource have, Resource want, Dictionary<object, object> known)
        {
            if (known == null || !known.TryGetValue(want, out object is_))
                return have == want;
            if (is_ != null)
                return is_ == have;
            known[want] = have;
            return true;
        }

        // ---- one that has at least what is wanted

        public static bool Fits(Thing have, Thing want, Dictionary<object, object> known)
        {
            if (have == null || have.Sort != want.Sort)
                return false;
            if (want.Core != null)
                return CoreFits(have.Core, want.Core);
            return have.Sort == Sort.Type || have.Sort == Sort.Func
                ? Same(have.Type, want.Type, known)
                : Fits(have.Type, want.Type, known);
        }

        public static bool Fits(CType have, CType want, Dictionary<object, object> known)
        {
            if (have == want && (known == null || !have.HasResource))
                return true;
            if (have.Kind != want.Kind)
                return false;
            if (have.Kind == Kind.Component)
            {
                // It may need less, and what it gives depends on what it gets.
                var gets = Unknown(have.Own, null);
                if (!All(want.Imports, have.Imports, gets))
                    return false;
                have = new Copy(gets, null).Of(have);
                known = Unknown(want.Own, known);
                foreach (Thing one in want.Imports.Items.Values)
                    if (one.Own != null)
                        foreach (Resource its in one.Own)
                            known[its] = its;
            }
            else if (have.Kind == Kind.Module)
            {
                if (!All(want.Imports, have.Imports, null))
                    return false;
            }
            else if (want.Own != null)
                known = Unknown(want.Own, known);
            return All(have.Exports, want.Exports, known);
        }

        static bool All(Bag have, Bag want, Dictionary<object, object> known)
        {
            foreach (string name in want.Names)
                if (!Fits(have.Find(name), want.Items[name], known))
                    return false;
            return true;
        }

        // Resources that nothing is known of yet.
        public static Dictionary<object, object> Unknown(List<Resource> all, Dictionary<object, object> known)
        {
            known = known ?? new Dictionary<object, object>();
            if (all != null)
                foreach (Resource one in all)
                    if (!known.ContainsKey(one))
                        known.Add(one, null);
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
        // Resources and types, and what comes in their place. Null: as before.
        readonly Dictionary<object, object> map;

        // What was made already, so that a type stays one object wherever it stands.
        readonly Dictionary<object, object> made = new Dictionary<object, object>();
        readonly bool renames;

        // types: with their new objects, for types that get a name.
        public Copy(Dictionary<object, object> map, Dictionary<object, object> types)
        {
            this.map = map ?? new Dictionary<object, object>();
            renames = types != null;
            if (renames)
                foreach (var one in types)
                    made.Add(one.Key, one.Value);
        }

        public void Name(CType was, CType now)
        {
            made[was] = now;
        }

        public CType Of(CType t)
        {
            if (t == null || !(t.HasResource || renames && t.IsRigid))
                return t;
            if (made.TryGetValue(t, out object done))
                return (CType)done;
            // Who has a name keeps it, so a type in which nothing changes stays the same object.
            int was = changes;
            changes = 0;
            CType r = New(t);
            if (changes == 0)
                r = t;
            changes += was + (r != t ? 1 : 0);
            made.Add(t, r);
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
            if (t.Kind == Kind.Resource && map.TryGetValue(t.Resource, out object now) && now != null)
            {
                r.Resource = (Resource)now;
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
            return r;
        }

        public Bag Of(Bag bag)
        {
            var r = new Bag();
            foreach (string name in bag.Names)
                r.Add(name, Of(bag.Items[name]));
            return r;
        }

        public Thing Of(Thing one)
        {
            CType type = Of(one.Type);
            if (type == one.Type)
                return one;
            changes++;
            return new Thing
            {
                Sort = one.Sort,
                Type = type,
                Core = one.Core,
                Real = one.Real,
                Own = one.Own,
            };
        }
    }
}
#endif
