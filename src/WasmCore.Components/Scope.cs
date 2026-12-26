#if WASM_COMPONENTS
using System;
using System.Collections.Generic;

namespace WasmCore
{
    // Goes through the definitions of a component one by one and keeps what they define, each kind with its own numbers. It does so twice: once to check a component, when nothing exists and only types are known, and once for each instance.
    // A type of a component or an instance is a scope of its own inside of the one where it stands.
    sealed partial class Scope
    {
        // The instance of the component, or null while it is checked.
        readonly Inst inst;

        // Null for a type of a component or an instance.
        readonly Definition definition;
        readonly Scope outer;
        readonly Budget budget;
        readonly bool isInstance;
        readonly int deep;

        // What an instance gets from outside, for its imports: Thing by name.
        readonly Func<string, Thing, Thing> link;
        readonly Reader r;

        readonly List<Thing>[] spaces = new List<Thing>[12];
        internal readonly Bag Imports = new Bag(),
            Exports = new Bag();
        readonly List<Resource> own = new List<Resource>();

        // The resources that are defined here, not imported.
        readonly List<Resource> defined = new List<Resource>();

        bool IsReal
        {
            get { return inst != null; }
        }

        // To check it.
        public Scope(Definition definition, Scope outer, Budget budget)
            : this(definition, outer, budget, null, null, new Reader(definition.Bytes, 0, 0)) { }

        // To make an instance.
        public Scope(Definition definition, Scope outer, Budget budget, Inst inst, Func<string, Thing, Thing> link)
            : this(definition, outer, budget, inst, link, new Reader(definition.Bytes, 0, 0)) { }

        // For a type in it.
        Scope(Scope outer, bool isInstance)
            : this(null, outer, outer.budget, null, null, outer.r)
        {
            this.isInstance = isInstance;
        }

        Scope(Definition definition, Scope outer, Budget budget, Inst inst, Func<string, Thing, Thing> link, Reader r)
        {
            this.definition = definition;
            this.outer = outer;
            this.budget = budget;
            this.inst = inst;
            this.link = link;
            this.r = r;
            if (outer != null)
                deep = outer.deep + 1;
            if (deep > Definition.MostDeep)
                Fail.Limit("components inside of components, too deep");
            for (int i = 0; i < spaces.Length; i++)
                spaces[i] = new List<Thing>();
        }

        public CType Check()
        {
            Run();
            return Typed(
                new CType(Kind.Component)
                {
                    Imports = Imports,
                    Exports = Exports,
                    Own = own,
                }
            );
        }

        CType Typed(CType type)
        {
            foreach (Thing one in Imports.Items.Values)
                if (one.Type != null)
                    type.Count(one.Type);
            foreach (Thing one in Exports.Items.Values)
                if (one.Type != null)
                    type.Count(one.Type);
            type.HasBorrow = false;
            type.HasResource |= own.Count > 0;
            budget.Take(type.Weight >> 2);
            return type;
        }

        public void Run()
        {
            int modules = 0,
                components = 0;
            foreach (int[] section in definition.Sections)
            {
                r.P = section[1];
                r.End = section[2];
                int id = section[0];
                if (id == 1)
                {
                    Module module = definition.Modules[modules++];
                    Add(
                        new Thing
                        {
                            Sort = Sort.Module,
                            Type = module.Shape,
                            Real = module,
                        }
                    );
                    continue;
                }
                if (id == 4)
                {
                    Definition one = definition.Components[components++];
                    Add(
                        new Thing
                        {
                            Sort = Sort.Component,
                            Type = IsReal ? null : new Scope(one, this, budget).Check(),
                            Real = new Closure(one, this),
                        }
                    );
                    continue;
                }
                if (id == 9 || id == 12)
                    Fail.Malformed("values and start functions of components are not known here");
                for (int i = r.Count(); i > 0; i--)
                {
                    budget.Take(id == 2 || id == 5 || id == 7 ? 400 : 100);
                    switch (id)
                    {
                        case 2:
                            Add(CoreInstance());
                            break;
                        case 3:
                            CoreType();
                            break;
                        case 5:
                            Add(Instance());
                            break;
                        case 6:
                            Add(Alias());
                            break;
                        case 7:
                            Add(new Thing { Sort = Sort.Type, Type = Type() });
                            break;
                        case 8:
                            Add(Canon());
                            break;
                        case 10:
                            Import();
                            break;
                        default:
                            Export();
                            break;
                    }
                }
                if (r.P != r.End)
                    Fail.Malformed("unexpected content after last item in section");
            }
        }

        // ---- the numbers

        void Add(Thing one)
        {
            spaces[(int)one.Sort].Add(one);
        }

        internal Thing At(Sort sort, int i)
        {
            List<Thing> all = spaces[(int)sort];
            if ((uint)i >= (uint)all.Count)
                Fail.Invalid("unknown " + sort + " " + (uint)i + ": index out of bounds");
            return all[i];
        }

        // Of a scope around this one. crossed: how many boundaries of components are crossed before this scope, for a type of a module inside of it.
        internal Thing Outer(int up, int i, Sort sort, int inside = 0)
        {
            Scope at = this;
            bool leaves = false;
            if ((uint)up > MostUp || up < inside)
                Fail.Invalid("invalid outer alias count of " + (uint)up);
            for (int k = up - inside; k > 0; k--)
            {
                leaves |= !at.isInstance;
                at = at.outer;
                if (at == null)
                    Fail.Invalid("invalid outer alias count of " + up);
            }
            Thing one = at.At(sort, i);
            if (leaves && sort == Sort.Type && !IsReal && IsFree(one.Type))
                Fail.Invalid("the outer type transitively refers to resources not defined in the current component");
            return one;
        }

        const uint MostUp = 1 << 20;

        // Whether a resource of a scope around the type is in it.
        bool IsFree(CType type)
        {
            if (!type.HasResource)
                return false;
            budget.Pay(type.Weight);
            return IsFree(type, new Dictionary<object, object>());
        }

        static bool IsFree(CType type, Dictionary<object, object> own)
        {
            if (type == null || !type.HasResource)
                return false;
            if (type.Resource != null)
                return !own.ContainsKey(type.Resource);
            CType.Unknown(type.Own, own);
            if (IsFree(type.Result, own))
                return true;
            foreach (CType one in type.Of)
                if (IsFree(one, own))
                    return true;
            return type.Kind == Kind.Instance && AnyFree(type.Exports, own);
        }

        static bool AnyFree(Bag bag, Dictionary<object, object> own)
        {
            foreach (string name in bag.Names)
                if (IsFree(bag.Items[name].Type, own))
                    return true;
            return false;
        }

        Sort CoreSort(int kind)
        {
            if (kind < 5)
                return (Sort)kind;
            if (kind < 0x10 || kind > 0x12)
                Fail.Malformed("invalid leading byte for core sort");
            return Sort.CoreType + (kind - 0x10);
        }

        Sort ReadSort()
        {
            int kind = r.Byte();
            if (kind == 0)
                return CoreSort(r.Byte());
            if (kind == 2 || kind > 5)
                Fail.Malformed("invalid leading byte for component external kind");
            return kind == 1 ? Sort.Func
                : kind == 3 ? Sort.Type
                : kind == 4 ? Sort.Component
                : Sort.Instance;
        }

        // ---- modules

        Thing CoreInstance()
        {
            var all = new Bag();
            int how = r.Byte();
            if (how == 0)
            {
                var module = At(Sort.Module, r.U());
                var arguments = new Dictionary<string, object>(NameHash.Compare);
                for (int i = r.Count(); i > 0; i--)
                {
                    string name = r.Name();
                    if (r.Byte() != 0x12)
                        Fail.Malformed("invalid leading byte for instantiation arg kind");
                    if (!arguments.TryAdd(name, At(Sort.CoreInstance, r.U()).Type))
                        Fail.Invalid("duplicate module instantiation argument named `" + name + "`");
                }
                if (IsReal)
                    all = Make((Module)module.Real, arguments);
                else
                {
                    Module known = module.Real as Module;
                    budget.Pay(module.Type.Imports.Names.Count);
                    if (known != null)
                    {
                        if (!known.Links(arguments, out string missing))
                            Fail.Invalid("missing or incompatible module instantiation argument " + missing);
                    }
                    else if (!Links(module.Type, arguments))
                        Fail.Invalid("missing or incompatible module instantiation argument");
                    budget.Take(module.Type.Exports.Names.Count * 100L);
                    all = module.Type.Exports;
                }
            }
            else if (how == 1)
                for (int i = r.Count(); i > 0; i--)
                {
                    string name = r.Name();
                    Thing one = At(CoreSort(r.Byte()), r.U());
                    budget.Take(100);
                    if (one.Sort > Sort.Tag)
                        Fail.Invalid("a core instance exports functions, tables, memories, globals and tags");
                    if (!all.Add(name, one))
                        Fail.Invalid("export name `" + name + "` already defined");
                }
            else
                Fail.Malformed("invalid leading byte for core instance");
            return new Thing
            {
                Sort = Sort.CoreInstance,
                Type = new CType(Kind.CoreInstance) { Exports = all },
            };
        }

        // A module that is imported: only the names of its imports are known, both in one.
        static bool Links(CType module, Dictionary<string, object> arguments)
        {
            var have = new Bag();
            foreach (var from in arguments)
            foreach (string name in ((CType)from.Value).Exports.Names)
                have.Add(from.Key.Length + ":" + from.Key + name, ((CType)from.Value).Exports.Items[name]);
            foreach (string name in module.Imports.Names)
                if (!CType.Fits(have.Find(name), module.Imports.Items[name], null))
                    return false;
            return true;
        }

        Bag Make(Module module, Dictionary<string, object> arguments)
        {
            var imports = new Imports();
            foreach (Item one in module.Imports)
            {
                Thing have = arguments.TryGetValue(one.Module, out object from)
                    ? ((CType)from).Exports.Find(one.Name)
                    : null;
                if (have != null)
                    imports.Add(one.Module, one.Name, (Extern)have.Real);
            }
            budget.Take(module.Exports.Length * 100L);
            var instance = new Instance(module, imports, inst.Tasks.Store);
            var all = new Bag();
            foreach (Item one in module.Exports)
                all.Add(one.Name, new Thing { Sort = (Sort)one.Kind, Real = instance.Export(one.Name) });
            return all;
        }

        void CoreType()
        {
            int form =
                r.P < r.End
                    ? definition != null
                        ? definition.Bytes[r.P]
                        : Peek()
                    : 0;
            if (form == 0x50)
            {
                r.Byte();
                Add(new Thing { Sort = Sort.CoreType, Type = Module.ReadModuleType(r, this, budget) });
                return;
            }
            if (form == 0)
                r.Byte();
            foreach (FuncType one in Module.ReadTypes(r))
                Add(
                    new Thing
                    {
                        Sort = Sort.CoreType,
                        Core = new Item { Function = one },
                    }
                );
        }

        int Peek()
        {
            Scope at = this;
            while (at.definition == null)
                at = at.outer;
            return at.definition.Bytes[r.P];
        }

        // ---- components

        Thing Instance()
        {
            int how = r.Byte();
            if (how > 1)
                Fail.Malformed("invalid leading byte for instance");
            if (how == 0)
            {
                Thing component = At(Sort.Component, r.U());
                var arguments = new Bag();
#if !WASM_NO_VALIDATOR
                var given = new Names();
#endif
                for (int i = r.Count(); i > 0; i--)
                {
                    string name = r.Name();
                    Thing one = At(ReadSort(), r.U());
#if !WASM_NO_VALIDATOR
                    if (!IsReal)
                        given.Add(name, "instantiation argument");
#endif
                    if (!arguments.Add(name, one))
                        Fail.Invalid("instantiation argument `" + name + "` conflicts with previous argument");
                }
                return IsReal ? Start(component, arguments) : Result(component.Type, arguments);
            }
            var all = new Bag();
            var type = new CType(Kind.Instance) { Exports = all };
            var names = new Names();
            for (int i = r.Count(); i > 0; i--)
            {
                string name = Name(out string[] extra);
                Thing one = At(ReadSort(), r.U());
                budget.Take(100);
                if (!IsReal)
                    Take(name, extra, one, nothing, names, "export");
                if (!all.Add(name, one))
                    Fail.Invalid("export name `" + name + "` conflicts with previous name");
                if (one.Type != null)
                    type.Count(one.Type);
            }
            type.HasBorrow = false;
            return new Thing { Sort = Sort.Instance, Type = type };
        }

        // What an instance of a component gives, when only its type is known.
        Thing Result(CType type, Bag arguments)
        {
            Dictionary<object, object> known = CType.Unknown(type.Own, null);
            budget.Pay(type.Weight + arguments.Names.Count);
            foreach (string name in type.Imports.Names)
            {
                Thing have = arguments.Find(name);
                if (have == null)
                    Fail.Invalid("missing import named `" + name + "`");
                if (have.Type != null)
                    budget.Pay(have.Type.Weight);
                if (!CType.Fits(have, type.Imports.Items[name], known))
                    Fail.Invalid("type mismatch for import `" + name + "`");
            }
            foreach (Resource one in type.Own)
                if (known[one] == null)
                    known[one] = Fresh(null);
            // A type that came in keeps the name that it has here.
            var types = new Dictionary<object, object>();
            foreach (string name in type.Imports.Names)
                Supply(arguments.Items[name], type.Imports.Items[name], types);
            budget.Take(type.Weight * 100);
            var r = new CType(Kind.Instance) { Exports = new Copy(known, types).Of(type.Exports) };
            foreach (Thing one in r.Exports.Items.Values)
                if (one.Type != null)
                    r.Count(one.Type);
            r.HasBorrow = false;
            return new Thing { Sort = Sort.Instance, Type = r };
        }

        static void Supply(Thing have, Thing want, Dictionary<object, object> types)
        {
            if (want.Sort == Sort.Type)
                types[want.Type] = have.Type;
            else if (want.Sort == Sort.Instance)
                foreach (string name in want.Type.Exports.Names)
                    Supply(have.Type.Exports.Items[name], want.Type.Exports.Items[name], types);
        }

        Thing Start(Thing component, Bag arguments)
        {
            var closure = component.Real as Closure;
            if (closure == null)
                Fail.Invalid("nothing gives the component");
            // Only without the check can a component get itself.
            if (++inst.Tasks.Deep > Definition.MostDeep)
                Fail.Limit("components that start components, too deep");
            Inst made = inst.Tasks.Enter(new Inst(inst.Tasks));
            var scope = new Scope(closure.Definition, closure.Outer, budget, made, (name, wanted) =>
                arguments.Find(name)
            );
            scope.Run();
            inst.Tasks.Deep--;
            inst.Tasks.Leave(inst);
            return new Thing
            {
                Sort = Sort.Instance,
                Type = new CType(Kind.Instance) { Exports = scope.Exports },
            };
        }

        Thing Alias()
        {
            Sort sort = ReadSort();
            int how = r.Byte();
            bool inType = definition == null;
            if (how > 2)
                Fail.Malformed("invalid leading byte for alias");
            if (how == 2)
            {
                if (
                    sort != Sort.CoreType
                    && sort != Sort.Type
                    && (inType || sort != Sort.Module && sort != Sort.Component)
                )
                    Fail.Malformed("invalid leading byte for component outer alias kind");
                return Outer(r.U(), r.U(), sort);
            }
            if (inType && (how == 1 || sort != Sort.Type && sort != Sort.Instance))
                Fail.Invalid("aliases in types may only refer to types or instances");
            if (how == 1 && sort > Sort.Tag)
                Fail.Invalid("a core instance has functions, tables, memories, globals and tags");
            int i = r.U();
            Thing one = At(how == 0 ? Sort.Instance : Sort.CoreInstance, i);
            string name = r.Name();
            Thing found = one.Type.Exports.Find(name);
            if (found == null || found.Sort != sort)
                Fail.Invalid(
                    (how == 1 ? "core instance " : "instance ") + i + " has no export named `" + name + "` of this kind"
                );
            return found;
        }

        // ---- what comes in and what goes out

        // The name of an import or export. extra: the interface that it implements, the end of its version, a name for the outside, each null when it is not there.
        string Name(out string[] extra)
        {
            int form = r.Byte();
            if (form > 2)
                Fail.Malformed("invalid leading byte for component name");
            string name = r.Name();
            extra = new string[3];
            if (form < 2)
                return name;
            for (int i = r.Count(); i > 0; i--)
            {
                int what = r.Byte();
                if (what > 2)
                    Fail.Malformed("invalid leading byte for name option");
                if (extra[what] != null)
                    Fail.Malformed("duplicate option in name");
                extra[what] = r.Name();
            }
            return name;
        }

        void Import()
        {
            string name = Name(out string[] extra);
            Thing one = Described();
            if (!IsReal)
                Take(name, extra, ref one, true);
            else
            {
                Thing have = link(name, one);
                if (have == null)
                    Fail.Unlinkable("unknown import: " + name);
                if (have.Sort != one.Sort)
                    Fail.Unlinkable("incompatible import type: " + name);
                one = have;
            }
            Add(one);
            if (!Imports.Add(name, one))
                Fail.Invalid("import name `" + name + "` conflicts with previous name");
        }

        void Export()
        {
            string name = Name(out string[] extra);
            Sort sort = ReadSort();
            if (sort < Sort.Func && sort != Sort.Module)
                Fail.Invalid("invalid leading byte for component external kind: a module, not a part of one");
            Thing one = At(sort, r.U());
            int typed = r.Byte();
            if (typed > 1)
                Fail.Malformed("invalid leading byte for optional component export type");
            if (typed == 1)
            {
                Thing want = Described();
                if (!IsReal)
                {
                    budget.Pay((one.Type?.Weight ?? 1) + (want.Type?.Weight ?? 1));
                    if (!CType.Fits(one, want, CType.Unknown(want.Own, null)))
                        Fail.Invalid("ascribed type of export is not compatible with item's type: `" + name + "`");
                    want.Real = one.Real;
                    one = want;
                }
            }
            if (!IsReal)
                Take(name, extra, ref one, false);
            Add(one);
            if (!Exports.Add(name, one))
                Fail.Invalid("export name `" + name + "` conflicts with previous name");
        }

        // What a type says of an import or export, with resources of its own.
        Thing Described()
        {
            int kind = r.Byte();
            switch (kind)
            {
                case 0:
                    if (r.Byte() != 0x11)
                        Fail.Malformed("invalid leading byte for core module type");
                    return new Thing { Sort = Sort.Module, Type = Expect(At(Sort.CoreType, r.U()), Kind.Module) };
                case 1:
                    return new Thing { Sort = Sort.Func, Type = Expect(At(Sort.Type, r.U()), Kind.Func) };
                case 3:
                {
                    int bound = r.Byte();
                    if (bound > 1)
                        Fail.Malformed("invalid leading byte for type bound");
                    if (bound == 0)
                        return new Thing { Sort = Sort.Type, Type = At(Sort.Type, r.U()).Type };
                    Resource resource = Fresh(null);
                    return new Thing
                    {
                        Sort = Sort.Type,
                        Type = new CType(Kind.Resource) { Resource = resource },
                        Own = new List<Resource> { resource },
                    };
                }
                case 4:
                    return new Thing { Sort = Sort.Component, Type = Expect(At(Sort.Type, r.U()), Kind.Component) };
                case 5:
                {
                    CType type = Expect(At(Sort.Type, r.U()), Kind.Instance);
                    if (type.Own == null || type.Own.Count == 0)
                        return new Thing { Sort = Sort.Instance, Type = type };
                    // Each instance has resources of its own.
                    var known = new Dictionary<object, object>();
                    var mine = new List<Resource>();
                    foreach (Resource one in type.Own)
                    {
                        Resource now = Fresh(null);
                        known.Add(one, now);
                        mine.Add(now);
                    }
                    budget.Take(type.Weight * 100);
                    type = new Copy(known, null).New(type);
                    type.Own = null;
                    return new Thing
                    {
                        Sort = Sort.Instance,
                        Type = type,
                        Own = mine,
                    };
                }
                default:
                    Fail.Malformed("invalid leading byte for component external kind");
                    return null;
            }
        }

        Resource Fresh(Function drop)
        {
            budget.Take(50);
            var one = new Resource { Home = inst, Drop = drop };
            own.Add(one);
            return one;
        }

        static CType Expect(Thing one, Kind kind)
        {
            if (one.Type == null || one.Type.Kind != kind)
                Fail.Invalid("the type is not of the kind " + kind);
            return one.Type;
        }

        // ---- types

        static readonly CType[] plain = Plain();

        static CType[] Plain()
        {
            var all = new CType[(int)Kind.ErrorContext + 1];
            for (int i = 0; i < all.Length; i++)
                all[i] = new CType((Kind)i);
            return all;
        }

        // A type of a value: a number of 33 bits, below 0 for the simple ones.
        CType Value()
        {
            long x = r.S(33);
            if (x < 0)
            {
                if (x >= -13)
                    return plain[(int)(-x) - 1];
                if (x != -28)
                    Fail.Malformed("invalid leading byte for component value type");
                return plain[(int)Kind.ErrorContext];
            }
            if (x > int.MaxValue)
                Fail.Invalid("type index out of bounds");
            CType type = At(Sort.Type, (int)x).Type;
            if (type.Kind >= Kind.Resource)
                Fail.Invalid("type index " + x + " is not a defined type");
            return type;
        }

        CType Maybe()
        {
            int there = r.Byte();
            if (there > 1)
                Fail.Malformed("invalid leading byte for optional type");
            return there == 0 ? null : Value();
        }

        static void Zero(int b)
        {
            if (b != 0)
                Fail.Malformed("zero byte required");
        }

        CType Type()
        {
            int form = r.Byte();
            if (form >= 0x73 && form < 0x80)
                return plain[0x7F - form];
            switch (form)
            {
                case 0x64:
                    return plain[(int)Kind.ErrorContext];
                case 0x72:
                case 0x71:
                case 0x6F:
                case 0x6E:
                case 0x6D:
                    return Many(form);
                case 0x70:
                    return new CType(Kind.List, new[] { Value() });
                case 0x67:
                {
                    CType one = Value();
                    int length = r.U();
                    if (length == 0)
                        Fail.Invalid("a list of a fixed length must have one element at least");
                    if (length < 0)
                        Fail.Invalid("the type exceeds maximum byte size");
                    return new CType(Kind.FixedList, new[] { one }, null, (uint)length);
                }
                case 0x6B:
                    return new CType(Kind.Option, new[] { null, Value() }, optionNames);
                case 0x6A:
                {
                    CType ok = Maybe(),
                        error = Maybe();
                    return new CType(Kind.Result, new[] { ok, error }, resultNames);
                }
                case 0x69:
                case 0x68:
                    return new CType(
                        form == 0x69 ? Kind.Own : Kind.Borrow,
                        new[] { Expect(At(Sort.Type, r.U()), Kind.Resource) }
                    );
                case 0x66:
                case 0x65:
                {
                    CType one = Maybe();
                    if (one != null && one.HasBorrow)
                        Fail.Invalid("a stream or future cannot contain a `borrow` type");
                    if (one != null && one.Kind == Kind.Char && form == 0x66)
                        Fail.Invalid("`stream<char>` is not valid at this time");
                    return new CType(form == 0x66 ? Kind.Stream : Kind.Future, one == null ? null : new[] { one });
                }
                case 0x63:
                {
                    CType key = Value(),
                        value = Value();
                    if (key.Kind > Kind.String || key.Kind == Kind.F32 || key.Kind == Kind.F64)
                        Fail.Invalid("invalid map key type");
                    if (value.HasHandle)
                        Fail.Invalid("map value type cannot contain a handle");
                    return new CType(Kind.Map, new[] { new CType(Kind.Tuple, new[] { key, value }, null, 1) });
                }
                case 0x40:
                case 0x43:
                    return Function(form == 0x43);
                case 0x41:
                case 0x42:
                    return Declared(form == 0x42);
                case 0x3F:
                    return Defined();
                default:
                    Fail.Malformed("invalid leading byte for type definition");
                    return null;
            }
        }

        // What such an instance exports gets no name by it, so no function in it can belong to a resource.
        static readonly Bag nothing = new Bag();

        static readonly string[] optionNames =  { "none", "some" },
            resultNames =  { "ok", "error" };

        CType Many(int form)
        {
            int count = r.Count();
            budget.Take(count * 40L);
            if (count == 0)
                Fail.Invalid(
                    form == 0x72 ? "record type must have at least one field"
                    : form == 0x71 ? "variant type must have at least one case"
                    : form == 0x6F ? "tuple type must have at least one type"
                    : form == 0x6E ? "flags must have at least one entry"
                    : "enum type must have at least one variant"
                );
            if (form == 0x6E && count > 32)
                Fail.Invalid("cannot have more than 32 flags");
            string[] names = form == 0x6F ? null : new string[count];
            var of = form >= 0x6D && form <= 0x6E ? null : new CType[count];
            for (int i = 0; i < count; i++)
            {
                if (names != null)
                    names[i] = r.Name();
                if (form == 0x71)
                {
                    of[i] = Maybe();
                    Zero(r.Byte());
                }
                else if (of != null)
                    of[i] = Value();
            }
            Labels(names);
            return new CType(
                form == 0x72 ? Kind.Record
                    : form == 0x71 ? Kind.Variant
                    : form == 0x6F ? Kind.Tuple
                    : form == 0x6E ? Kind.Flags
                    : Kind.Enum,
                of,
                names
            );
        }

        CType Function(bool async)
        {
            int count = r.Count();
            budget.Take(count * 40L);
            var names = new string[count];
            var of = new CType[count];
            for (int i = 0; i < count; i++)
            {
                names[i] = r.Name();
                of[i] = Value();
            }
            Labels(names);
            int results = r.Byte();
            if (results > 1)
                Fail.Malformed("invalid leading byte for component function results");
            var type = new CType(Kind.Func, of, names) { IsAsync = async };
            type.HasBorrow = false;
            if (results == 0)
            {
                type.Count(type.Result = Value());
                if (type.HasBorrow)
                    Fail.Invalid("function result cannot contain a `borrow` type");
            }
            else
                Zero(r.Byte());
            return type;
        }

        CType Declared(bool ofInstance)
        {
            var scope = new Scope(this, ofInstance);
            for (int i = r.Count(); i > 0; i--)
            {
                budget.Take(100);
                int what = r.Byte();
                switch (what)
                {
                    case 0:
                        scope.CoreType();
                        break;
                    case 1:
                        scope.Add(new Thing { Sort = Sort.Type, Type = scope.Type() });
                        break;
                    case 2:
                        scope.Add(scope.Alias());
                        break;
                    case 3:
                        if (ofInstance)
                            goto default;
                        scope.Import();
                        break;
                    case 4:
                        {
                            string name = scope.Name(out string[] extra);
                            Thing one = scope.Described();
                            scope.Take(name, extra, ref one, false);
                            scope.Add(one);
                            if (!scope.Exports.Add(name, one))
                                Fail.Invalid("export name `" + name + "` conflicts with previous name");
                        }
                        break;
                    default:
                        Fail.Malformed("invalid leading byte for component or instance type declaration");
                        break;
                }
            }
            return scope.Typed(
                new CType(ofInstance ? Kind.Instance : Kind.Component)
                {
                    Imports = ofInstance ? null : scope.Imports,
                    Exports = scope.Exports,
                    Own = scope.own,
                }
            );
        }

        CType Defined()
        {
            if (definition == null)
                Fail.Invalid("resources can only be defined within a concrete component");
            int rep = r.Byte();
            if (rep == 0x7E)
                Fail.Invalid("resources can only be represented by `i32` here");
            if (rep != 0x7F)
                Fail.Invalid("resources can only be represented by `i32`");
            int there = r.Byte();
            if (there > 1)
                Fail.Malformed("invalid leading byte for optional destructor");
            Thing drop = there == 0 ? null : At(Sort.CoreFunc, r.U());
            if (drop != null)
                Signed(drop, "i:", "a destructor");
            Resource one = Fresh((Function)drop?.Real);
            defined.Add(one);
            return new CType(Kind.Resource) { Resource = one };
        }
    }
}
#endif
