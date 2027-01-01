#if WASM_COMPONENTS
#if WASM_NO_VALIDATOR
// What only the check does stands behind a constant.
#pragma warning disable 162
#endif
using System;
using System.Collections.Generic;

namespace PocketWasm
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

        readonly Bag[] spaces = new Bag[12];
        internal readonly Bag Imports = new Bag(),
            Exports = new Bag();
        readonly ResourceList own = new ResourceList();

#if WASM_NO_VALIDATOR
        // So the compiler takes out what only the check does.
        const bool IsReal = true;
        internal const bool Rules = false;
#else
        // Whether what only a wrong file does is refused with a reason. Without it such a file fails somewhere else, or not at all.
        internal const bool Rules = true;

        bool IsReal
        {
            get { return inst != null; }
        }

        // To check it.
        public Scope(Definition definition, Scope outer, Budget budget)
            : this(definition, outer, budget, null, null, new Reader(definition.Bytes, 0, 0)) { }
#endif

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
                spaces[i] = new Bag();
        }

#if !WASM_NO_VALIDATOR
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
#endif

        CType Typed(CType type)
        {
            type.Count(Imports);
            type.Count(Exports);
            type.HasBorrow = false;
            type.HasResource |= own.Count > 0;
            budget.Take(type.Weight >> 2);
            return type;
        }

        public void Run()
        {
            for (int k = 0; k < definition.Sections.Count; k++)
            {
                Section section = definition.Sections[k];
                int id = section.Id;
                r.P = section.From;
                r.End = section.End;
                if (id == 1)
                {
                    Add(new Thing(Sort.Module, Rules ? section.Module.Shape : null, section.Module));
                    continue;
                }
                if (id == 4)
                {
                    CType its = null;
#if !WASM_NO_VALIDATOR
                    if (!IsReal)
                        its = new Scope(section.Component, this, budget).Check();
#endif
                    Add(new Thing(Sort.Component, its, new Closure(section.Component, this)));
                    continue;
                }
                // The names in it, which an instance reads once more each time.
                budget.Pay(r.End - r.P >> 4);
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
                            Add(new Thing(Sort.Type, Type()));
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
            Bag all = spaces[(int)sort];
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
            return IsFree(type, new Map());
        }

        static bool IsFree(CType type, Map own)
        {
            if (type == null || !type.HasResource)
                return false;
            if (type.Resource != null)
                return !own.Has(type.Resource);
            CType.Unknown(type.Own, own);
            if (IsFree(type.Result, own))
                return true;
            foreach (CType one in type.Of)
                if (IsFree(one, own))
                    return true;
            return type.Kind == Kind.Instance && AnyFree(type.Exports, own);
        }

        static bool AnyFree(Bag bag, Map own)
        {
            for (int i = 0; i < bag.Count; i++)
                if (IsFree(bag[i].Type, own))
                    return true;
            return false;
        }

        Sort CoreSort(int kind)
        {
            if (kind < 5)
                return (Sort)kind;
            if (kind < 0x10 || kind > 0x12)
                Lead("core sort");
            return Sort.CoreType + (kind - 0x10);
        }

        Sort ReadSort()
        {
            int kind = r.Byte();
            if (kind == 0)
                return CoreSort(r.Byte());
            if (kind == 2 || kind > 5)
                Lead("component external kind");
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
                var module = Next(Sort.Module);
                var arguments = new Bag();
                for (int i = r.Count(); i > 0; i--)
                {
                    string name = r.Name();
                    if (r.Byte() != 0x12)
                        Lead("instantiation arg kind");
                    if (!arguments.Add(name, Next(Sort.CoreInstance)) && Rules)
                        Fail.Invalid("duplicate module instantiation argument named `" + name + "`");
                }
                if (IsReal)
                    all = Make((Module)module.Real, arguments);
                else
                {
                    Module known = module.Real as Module;
                    budget.Pay(module.Type.Weight);
                    if (known != null)
                    {
                        if (!known.Links(arguments, out string missing))
                            Fail.Invalid("missing or incompatible module instantiation argument " + missing);
                    }
                    else if (!Links(module.Type, arguments))
                        Fail.Invalid("missing or incompatible module instantiation argument");
                    budget.Take(module.Type.Exports.Count * 100L);
                    all = module.Type.Exports;
                }
            }
            else if (how == 1)
                for (int i = r.Count(); i > 0; i--)
                {
                    string name = r.Name();
                    Thing one = At(CoreSort(r.Byte()), r.U());
                    budget.Take(100);
                    if (Rules && one.Sort > Sort.Tag)
                        Fail.Invalid("a core instance exports functions, tables, memories, globals and tags");
                    if (!all.Add(name, one) && Rules)
                        Fail.Invalid("export name `" + name + "` already defined");
                }
            else
                Lead("core instance");
            return new Thing(Sort.CoreInstance, CType.Giving(all, Kind.CoreInstance));
        }

        // A module that is imported: only the names of its imports are known, both in one.
        static bool Links(CType module, Bag arguments)
        {
            for (int i = 0; i < module.Imports.Count; i++)
            {
                string both = module.Imports.Name(i);
                int at = 0,
                    length = 0;
                while (both[at] != ':')
                    length = length * 10 + both[at++] - '0';
                Bag its = arguments.Find(both.Substring(at + 1, length))?.Type.Exports;
                if (!CType.Fits(its?.Find(both.Substring(at + 1 + length)), module.Imports[i], null))
                    return false;
            }
            return true;
        }

        Bag Make(Module module, Bag arguments)
        {
            var imports = new Imports();
            foreach (Item one in module.Imports)
            {
                // Six times through both names, until it is linked.
                budget.Pay(one.Module.Length + one.Name.Length >> 2);
                Thing have = arguments.Find(one.Module)?.Type.Exports.Find(one.Name);
                if (have != null)
                    imports.Add(one.Module, one.Name, (Extern)have.Real);
            }
            budget.Take((module.Imports.Length + module.Exports.Length) * 100L);
            Instance instance = inst.Tasks.Store.Start(module, imports);
            var all = new Bag();
            foreach (Item one in module.Exports)
            {
                budget.Pay(one.Name.Length >> 4);
                all.Add(one.Name, new Thing((Sort)one.Kind, null, instance.Export(one.Name)));
            }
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
                Add(new Thing(Sort.CoreType, Module.ReadModuleType(r, this, budget)));
                return;
            }
            if (form == 0)
                r.Byte();
            foreach (FuncType one in Module.ReadTypes(r))
                Add(new Thing(new Item { Function = one }) { Sort = Sort.CoreType });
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
            int how = Byte(1, "instance");
            if (how == 0)
            {
                Thing component = Next(Sort.Component);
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
                    if (!arguments.Add(name, one) && Rules)
                        Fail.Invalid("instantiation argument `" + name + "` conflicts with previous argument");
                }
                if (!IsReal)
                    return Result(component.Type, arguments);
                Thing made = Start(component, arguments);
                // One that came from outside, or whose type is told.
                return component.Type == null ? made : Seen(made, component);
            }
            var all = new Bag();
            CType type = CType.Giving(all);
            var names = new Names();
            for (int i = r.Count(); i > 0; i--)
            {
                string name = Name(out string[] extra);
                Thing one = At(ReadSort(), r.U());
                budget.Take(100);
                if (!IsReal)
                    // What such an instance exports gets no name by it, so no function in it can belong to a resource.
                    Take(name, extra, one, Fixed.Bag, names, "export");
                if (!all.Add(name, one) && Rules)
                    Fail.Invalid("export name `" + name + "` conflicts with previous name");
            }
            type.Count(all);
            type.HasBorrow = false;
            return new Thing(Sort.Instance, type);
        }

        // What an instance of a component gives, when only its type is known.
        Thing Result(CType type, Bag arguments)
        {
            Map known = CType.Unknown(type.Own, null);
            budget.Pay(type.Weight + arguments.Count);
            for (int i = 0; i < type.Imports.Count; i++)
            {
                string name = type.Imports.Name(i);
                Thing have = arguments.Find(name);
                if (have == null)
                    Fail.Invalid("missing import named `" + name + "`");
                if (have.Type != null)
                    budget.Pay(have.Type.Weight);
                if (!CType.Fits(have, type.Imports[i], known))
                    Fail.Invalid("type mismatch for import `" + name + "`");
            }
            for (int i = 0; i < type.Own.Count; i++)
                if (known[type.Own[i]] == null)
                    known[type.Own[i]] = Fresh(null);
            // A type that came in keeps the name that it has here.
            var types = new Map();
            for (int i = 0; i < type.Imports.Count; i++)
                Supply(arguments.Find(type.Imports.Name(i)), type.Imports[i], types);
            budget.Take(type.Weight * 100);
            CType r = CType.Giving(new Copy(known, types).Of(type.Exports));
            r.Count(r.Exports);
            r.HasBorrow = false;
            return new Thing(Sort.Instance, r);
        }

        static void Supply(Thing have, Thing want, Map types)
        {
            if (want.Sort == Sort.Type)
                types[want.Type] = have.Type;
            else if (want.Sort == Sort.Instance)
                for (int i = 0; i < want.Type.Exports.Count; i++)
                    Supply(have.Type.Exports.Find(want.Type.Exports.Name(i)), want.Type.Exports[i], types);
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
            return new Thing(Sort.Instance, CType.Giving(scope.Exports));
        }

        Thing Alias()
        {
            Sort sort = ReadSort();
            int how = r.Byte();
            bool inType = definition == null;
            if (how > 2)
                Lead("alias");
            if (how == 2)
            {
                if (
                    sort != Sort.CoreType
                    && sort != Sort.Type
                    && (inType || sort != Sort.Module && sort != Sort.Component)
                )
                    Lead("component outer alias kind");
                return Outer(r.U(), r.U(), sort);
            }
            if (Rules && (inType && (how == 1 || sort != Sort.Type && sort != Sort.Instance)))
                Fail.Invalid("aliases in types may only refer to types or instances");
            if (Rules && how == 1 && sort > Sort.Tag)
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
            int form = Byte(2, "component name");
            string name = r.Name();
            extra = new string[3];
            if (form < 2)
                return name;
            for (int i = r.Count(); i > 0; i--)
            {
                int what = Byte(2, "name option");
                if (extra[what] != null)
                    Fail.Malformed("duplicate option in name");
                extra[what] = r.Name();
            }
            return name;
        }

        void Import()
        {
            if (!IsReal)
            {
                Told(true);
                return;
            }
            string name = Name(out _);
            Thing one = Described();
            Thing have = link(name, one);
            if (have == null)
                Fail.Unlinkable("unknown import: " + name);
            if (have.Sort != one.Sort)
                Fail.Unlinkable("incompatible import type: " + name);
            one = Seen(have, one);
            Add(one);
            if (!Imports.Add(name, one) && Rules)
                Fail.Invalid("import name `" + name + "` conflicts with previous name");
        }

        // One that a type or a check knows only by its type.
        void Told(bool import)
        {
            string name = Name(out string[] extra);
            Thing one = Described();
            Take(name, extra, ref one, import);
            Add(one);
            if (!(import ? Imports : Exports).Add(name, one) && Rules)
                Fail.Invalid((import ? "import" : "export") + " name `" + name + "` conflicts with previous name");
        }

        void Export()
        {
            string name = Name(out string[] extra);
            Sort sort = ReadSort();
            if (Rules && sort < Sort.Func && sort != Sort.Module)
                Fail.Invalid("invalid leading byte for component external kind: a module, not a part of one");
            Thing one = At(sort, r.U());
            int typed = Byte(1, "optional component export type");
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
                else
                    one = Seen(one, want);
            }
            if (!IsReal)
                Take(name, extra, ref one, false);
            Add(one);
            if (!Exports.Add(name, one) && Rules)
                Fail.Invalid("export name `" + name + "` conflicts with previous name");
        }

        // What others see of a thing whose type is told: nothing that the type leaves out.
        Thing Seen(Thing one, Thing type)
        {
            if (one.Sort == Sort.Module || one.Sort == Sort.Component)
                return new Thing(one.Sort, type.Type, one.Real);
            if (one.Sort != Sort.Instance)
                return one;
            var all = new Bag();
            Bag wanted = type.Type.Exports;
            budget.Pay(wanted.Weight);
            budget.Take(wanted.Count * 100L);
            for (int i = 0; i < wanted.Count; i++)
            {
                string name = wanted.Name(i);
                Thing its = one.Type.Exports.Find(name);
                if (its == null || its.Sort != wanted[i].Sort)
                    Fail.Unlinkable("an instance gives nothing with the name " + name);
                all.Add(name, Seen(its, wanted[i]));
            }
            return new Thing(Sort.Instance, CType.Giving(all));
        }

        // What a type says of an import or export, with resources of its own.
        Thing Described()
        {
            int kind = r.Byte();
            switch (kind)
            {
                case 0:
                    if (r.Byte() != 0x11)
                        Lead("core module type");
                    return new Thing(Sort.Module, Expect(Next(Sort.CoreType), Kind.Module));
                case 1:
                    return new Thing(Sort.Func, TypeOf(Kind.Func));
                case 3:
                {
                    int bound = Byte(1, "type bound");
                    if (bound == 0)
                        return new Thing(Sort.Type, Next(Sort.Type).Type);
                    var its = new ResourceList();
                    its.Add(Fresh(null));
                    return new Thing(Sort.Type, CType.For(its[0])) { Own = its };
                }
                case 4:
                    return new Thing(Sort.Component, TypeOf(Kind.Component));
                case 5:
                {
                    CType type = TypeOf(Kind.Instance);
                    if (type.Own == null || type.Own.Count == 0)
                        return new Thing(Sort.Instance, type);
                    // Each instance has resources of its own.
                    var known = new Map();
                    var mine = new ResourceList();
                    for (int i = 0; i < type.Own.Count; i++)
                    {
                        Resource now = Fresh(null);
                        known[type.Own[i]] = now;
                        mine.Add(now);
                    }
                    budget.Take(type.Weight * 100);
                    type = new Copy(known, null).New(type);
                    type.Own = null;
                    return new Thing(Sort.Instance, type) { Own = mine };
                }
                default:
                    Lead("component external kind");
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
            if (Rules && (one.Type == null || one.Type.Kind != kind))
                Fail.Invalid("the type is not of the kind " + kind);
            return one.Type;
        }

        // ---- types

        // A type of a value: a number of 33 bits, below 0 for the simple ones.
        CType Value()
        {
            long x = r.S(33);
            if (x < 0)
            {
                if (x >= -13)
                    return Fixed.Types[(int)(-x) - 1];
                if (x != -28)
                    Lead("component value type");
                Without(true);
                return Fixed.Types[(int)Kind.ErrorContext];
            }
            if (x > int.MaxValue)
                Fail.Invalid("type index out of bounds");
            CType type = At(Sort.Type, (int)x).Type;
            if (Rules && type.Kind >= Kind.Resource)
                Fail.Invalid("type index " + x + " is not a defined type");
            return type;
        }

        CType Maybe()
        {
            int there = Byte(1, "optional type");
            return there == 0 ? null : Value();
        }

        // For what only a build with async can do.
        static void Without(bool isAsync)
        {
#if WASM_NO_ASYNC
            if (isAsync)
                Reader.Without("WASM_NO_ASYNC");
#endif
        }

        void Zero()
        {
            if (r.Byte() != 0)
                Fail.Malformed("zero byte required");
        }

        internal static void Lead(string what)
        {
            Fail.Malformed("invalid leading byte for " + what);
        }

        // A byte that is not above another one.
        int Byte(int most, string what)
        {
            int b = r.Byte();
            if (b > most)
                Lead(what);
            return b;
        }

        Thing Next(Sort sort)
        {
            return At(sort, r.U());
        }

        CType TypeOf(Kind kind)
        {
            return Expect(Next(Sort.Type), kind);
        }

        CType Type()
        {
            int form = r.Byte();
            if (form >= 0x73 && form < 0x80)
                return Fixed.Types[0x7F - form];
            switch (form)
            {
                case 0x64:
                    Without(true);
                    return Fixed.Types[(int)Kind.ErrorContext];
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
                    if (Rules && length == 0)
                        Fail.Invalid("a list of a fixed length must have one element at least");
                    if (Rules && length < 0)
                        Fail.Invalid("the type exceeds maximum byte size");
                    return new CType(Kind.FixedList, new[] { one }, null, (uint)length);
                }
                case 0x6B:
                    return new CType(Kind.Option, new[] { null, Value() }, Fixed.Option);
                case 0x6A:
                {
                    CType ok = Maybe(),
                        error = Maybe();
                    return new CType(Kind.Result, new[] { ok, error }, Fixed.Result);
                }
                case 0x69:
                case 0x68:
                    return new CType(form == 0x69 ? Kind.Own : Kind.Borrow, new[] { TypeOf(Kind.Resource) });
                case 0x66:
                case 0x65:
                {
                    Without(true);
                    CType one = Maybe();
                    if (Rules && one != null && one.HasBorrow)
                        Fail.Invalid("a stream or future cannot contain a `borrow` type");
                    if (Rules && one != null && one.Kind == Kind.Char && form == 0x66)
                        Fail.Invalid("`stream<char>` is not valid at this time");
                    return new CType(form == 0x66 ? Kind.Stream : Kind.Future, one == null ? null : new[] { one });
                }
                case 0x63:
                {
                    CType key = Value(),
                        value = Value();
                    if (Rules && (key.Kind > Kind.String || key.Kind == Kind.F32 || key.Kind == Kind.F64))
                        Fail.Invalid("invalid map key type");
                    if (Rules && value.HasHandle)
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
                    Lead("type definition");
                    return null;
            }
        }

        CType Many(int form)
        {
            int count = r.Count();
            budget.Take(count * 40L);
            if (Rules && count == 0)
                Fail.Invalid(
                    form == 0x72 ? "record type must have at least one field"
                    : form == 0x71 ? "variant type must have at least one case"
                    : form == 0x6F ? "tuple type must have at least one type"
                    : form == 0x6E ? "flags must have at least one entry"
                    : "enum type must have at least one variant"
                );
            if (Rules && form == 0x6E && count > 32)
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
                    Zero();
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
            Without(async);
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
            int results = Byte(1, "component function results");
            var type = new CType(Kind.Func, of, names) { IsAsync = async };
            type.HasBorrow = false;
            if (results == 0)
            {
                type.Count(type.Result = Value());
                if (Rules && type.HasBorrow)
                    Fail.Invalid("function result cannot contain a `borrow` type");
            }
            else
                Zero();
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
                        scope.Add(new Thing(Sort.Type, scope.Type()));
                        break;
                    case 2:
                        scope.Add(scope.Alias());
                        break;
                    case 3:
                        if (ofInstance)
                            goto default;
                        scope.Told(true);
                        break;
                    case 4:
                        scope.Told(false);
                        break;
                    default:
                        Lead("component or instance type declaration");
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
            if (Rules && definition == null)
                Fail.Invalid("resources can only be defined within a concrete component");
            int rep = r.Byte();
            if (Rules && rep == 0x7E)
                Fail.Invalid("resources can only be represented by `i32` here");
            if (Rules && rep != 0x7F)
                Fail.Invalid("resources can only be represented by `i32`");
            int there = Byte(1, "optional destructor");
            Thing drop = there == 0 ? null : Next(Sort.CoreFunc);
            if (drop != null)
                Signed(drop, "i:", "a destructor");
            Resource one = Fresh((Function)drop?.Real);
            one.Definer = this;
            return CType.For(one);
        }
    }
}
#endif
