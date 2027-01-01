#if WASM_COMPONENTS
#if WASM_NO_PAUSE
#error WASM_COMPONENTS needs pausing: take WASM_NO_PAUSE out
#endif
#if WASM_NO_VALIDATOR
// What only the check does stands behind a constant.
#pragma warning disable 162
#endif
using System;
using System.Collections.Generic;

namespace PocketWasm
{
    /// <summary>
    /// A file of the Component Model: modules with their types, such as a compiler for WASI 0.2 or 0.3 makes. It was read and checked, and has no state: <see cref="ComponentInstance"/> has.
    /// </summary>
    public sealed class ComponentFile
    {
        internal readonly Definition Root;

        // What it needs and gives, or null when it was not checked.
        internal readonly CType Type;

        /// <summary>Whether a file is a component. Another one that begins like it is a <see cref="Module"/>.</summary>
        public static bool Is(byte[] bytes)
        {
            return bytes != null
                && bytes.Length >= 8
                && bytes[0] == 0
                && bytes[1] == 'a'
                && bytes[2] == 's'
                && bytes[3] == 'm'
                && bytes[6] == 1
                && bytes[7] == 0;
        }

        /// <summary>Reads a component.</summary>
        /// <param name="check">Whether to check it and its modules as the standard asks. Without it a wrong component fails later, or gives a wrong result.</param>
        /// <param name="maxBytes">What the lists that it makes may take. A file of a stranger can have millions of parts.</param>
        public ComponentFile(byte[] bytes, bool check = true, long maxBytes = 256 << 20)
        {
            if (bytes == null)
                throw new ArgumentNullException(nameof(bytes));
            try
            {
                var budget = new Budget(bytes.Length, maxBytes, null);
                Root = new Definition(bytes, 0, bytes.Length, check, budget, 0);
#if !WASM_NO_VALIDATOR
                if (check)
                    Type = new Scope(Root, null, budget).Check();
#else
                Type = null;
#endif
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                throw Store.Converted(e);
            }
        }

        /// <summary>The names of what it needs, in the order of the file.</summary>
        public string[] ImportNames
        {
            get { return Names(true); }
        }

        /// <summary>The names of what it gives: functions, and interfaces such as wasi:cli/run@0.2.0.</summary>
        public string[] ExportNames
        {
            get { return Names(false); }
        }

        string[] Names(bool imports)
        {
            Bag all = imports ? Type?.Imports : Type?.Exports;
            var r = new string[all?.Count ?? 0];
            for (int i = 0; i < r.Length; i++)
                r[i] = all.Name(i);
            return r;
        }
    }

    // What reading and checking may still take. The work of an instance counts for its store. Right components take up to 2 steps for each byte, and up to 10,000 when they are small. A step can take 0.2 microseconds.
    sealed class Budget
    {
        long work,
            bytes;
        readonly Store store;

        public Budget(long size, long bytes, Store store)
        {
            work = (1 << 20) + size * 32;
            this.bytes = bytes;
            this.store = store;
        }

        public void Pay(long steps)
        {
            if ((work -= steps) < 0)
                Fail.Limit("the component takes too much work");
        }

        public void Take(long count)
        {
            Pay(count >> 5);
            if (store != null)
                store.Charge(count, "a component");
            else if ((bytes -= count) < 0)
                Fail.Limit("the component has too many parts");
        }

        public Module Read(byte[] file, bool check)
        {
            var one = new Module(file, check, bytes);
            bytes -= one.Lists;
            return one;
        }
    }

    // A part of a component: what it is, where it starts and ends, and the module or component that it is.
    sealed class Section
    {
        public int Id,
            From,
            End;
        public Module Module;
        public Definition Component;
    }

    // The parts of a component as they stand in the file.
    sealed class Definition
    {
        public readonly byte[] Bytes;

        public readonly List<Section> Sections = new List<Section>();

        public const int MostDeep = 100;

        public Definition(byte[] bytes, int start, int end, bool check, Budget budget, int deep)
        {
            if (deep > MostDeep)
                Fail.Limit("components inside of components, too deep");
            Bytes = bytes;
            var r = new Reader(bytes, start, end);
            if (r.Fixed(4) != 0x6D736100)
                Fail.Malformed(Fail.NoMagic);
            long version = r.Fixed(4);
            if (version != 0x1000D)
                Fail.Malformed(
                    version == 1 ? "a module, not a component: new Module(file) reads it" : "unknown binary version"
                );
            while (r.P < end)
            {
                r.End = end;
                int id = r.Byte(),
                    size = r.Count(),
                    from = r.P;
                r.End = r.P + size;
                budget.Take(100);
                if (id == 0)
                    r.Name();
                else
                {
                    if (id > 12)
                        Fail.Malformed("malformed section id");
                    var one = new Section
                    {
                        Id = id,
                        From = from,
                        End = r.End,
                    };
                    Sections.Add(one);
                    if (id == 1)
                    {
                        var file = new byte[size];
                        Array.Copy(bytes, from, file, 0, size);
                        one.Module = budget.Read(file, check);
                    }
                    else if (id == 4)
                        one.Component = new Definition(bytes, from, r.End, check, budget, deep + 1);
                }
                r.P = r.End;
            }
        }
    }

    // A component as a thing that can be given to others: what it takes from the components around it is where it was defined.
    sealed class Closure
    {
        public readonly Definition Definition;
        public readonly Scope Outer;

        public Closure(Definition definition, Scope outer)
        {
            Definition = definition;
            Outer = outer;
        }
    }

    // Types of core WebAssembly that stand in a component. Those that name types outside of their own group are not known here.
    partial class Module
    {
        Module()
        {
            Bytes = new byte[0];
            left = 1 << 20;
        }

        // One type of a function, or a group of types.
        internal static FuncType[] ReadTypes(Reader r)
        {
            var one = new Module();
#if !WASM_NO_FUNCTION_REFERENCES
            one.ReadTypes(r, 1);
#else
            one.Types = new[] { one.ReadType(r) };
#endif
            return one.Types;
        }

        // What a module of this type needs and gives. The import of a function has the two names in one.
        internal static CType ReadModuleType(Reader r, Scope scope, Budget budget)
        {
            var all = new Module();
            var type = new CType(Kind.Module) { Imports = new Bag(), Exports = new Bag() };
            for (int i = r.Count(); i > 0; i--)
            {
                budget.Take(100);
                // Each new one copies the list.
                budget.Pay(all.Types.Length * 4L);
                int what = r.Byte();
                if (what == 0)
                {
                    string module = r.Name(),
                        name = r.Name();
                    if (!type.Imports.Add(Two(module, name), Described(all.ReadImport(r))))
                        Fail.Invalid("duplicate import name `" + module + ":" + name + "`");
                }
                else if (what == 1)
                    foreach (FuncType one in ReadTypes(r))
                        all.Append(one);
                else if (what == 2)
                {
                    if (r.Byte() != 0x10 || r.Byte() != 1)
                        Scope.Lead("outer alias kind");
                    all.Append(scope.Outer(r.U(), r.U(), Sort.CoreType, 1).Core?.Function);
                }
                else if (what == 3)
                {
                    string name = r.Name();
                    if (!type.Exports.Add(name, Described(all.ReadImport(r))))
                        Fail.Invalid("export name `" + name + "` already defined");
                }
                else
                    Scope.Lead("type definition");
            }
            type.Count(type.Imports);
            type.Count(type.Exports);
            return type;
        }

        void Append(FuncType one)
        {
            if (Scope.Rules && one == null)
                Fail.Invalid("the type is not a type of a function");
            Array.Resize(ref Types, Types.Length + 1);
            Types[Types.Length - 1] = one;
        }

        internal static string Two(string module, string name)
        {
            return module.Length + ":" + module + name;
        }

        static Thing Described(Item one)
        {
            if (one.Kind == ExternKind.Memory || one.Kind == ExternKind.Table)
            {
                if (Scope.Rules && one.Max < one.Min)
                    Fail.Invalid("size minimum must not be greater than maximum");
#if !WASM_NO_MEMORIES
                if (
                    one.Kind == ExternKind.Memory
                    && !one.Wide
                    && one.PageLog == 16
                    && (one.Min > 65536 || one.Max > 65536 && one.Max != long.MaxValue)
                )
                    Fail.Invalid("memory size must be at most 65536 pages");
#else
                if (
                    Scope.Rules
                    && (
                        one.Kind == ExternKind.Memory
                        && (one.Min > 65536 || one.Max > 65536 && one.Max != long.MaxValue)
                    )
                )
                    Fail.Invalid("memory size must be at most 65536 pages");
#endif
            }
            return new Thing(one);
        }

        // The type of a whole module.
        CType known;
        internal CType Shape
        {
            get
            {
                if (known != null)
                    return known;
                var type = new CType(Kind.Module) { Imports = new Bag(), Exports = new Bag() };
                foreach (Item one in Imports)
                    if (!type.Imports.Add(Two(one.Module, one.Name), new Thing(one)) && Scope.Rules)
                        Fail.Invalid("duplicate import name `" + one.Module + ":" + one.Name + "`");
                foreach (Item one in Exports)
                    type.Exports.Add(one.Name, new Thing(Items[(int)one.Kind][one.At]) { Sort = (Sort)one.Kind });
                type.Count(type.Imports);
                type.Count(type.Exports);
                return known = type;
            }
        }

        // Whether instances with these exports give all that it needs.
        internal bool Links(Bag arguments, out string missing)
        {
            missing = null;
            foreach (Item one in Imports)
            {
                Thing have = arguments.Find(one.Module)?.Type.Exports.Find(one.Name);
                if (have != null && CType.CoreFits(have.Core, one))
                    continue;
                missing = one.Module + "::" + one.Name;
                return false;
            }
            return true;
        }
    }
}
#endif
