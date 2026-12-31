using System;
using System.Collections.Generic;
using System.Text;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Languages
{
    /// <summary>
    /// Loads libraries for a running program of C, C++ or Rust: modules that clang and Emscripten make with -shared or SIDE_MODULE, which work in the memory, the table and with the functions of the program. "Dynamic linking" of github.com/WebAssembly/tool-conventions, sections dylink.0 and the older dylink.
    /// <para>The program exports its memory, its table as __indirect_function_table, which can grow, __stack_pointer, malloc, and each function that a library may want.</para>
    /// <para>Threads, libraries that name other libraries (load those first) and unloading are not here.</para>
    /// </summary>
    public sealed class SideModules
    {
        // build.sh writes this line.
        const string Bytes =
            "AGFzbQEAAAABCwJgAX8Bf2ACf38AAh8CBG1haW4FdGFibGUBcAAABG1haW4GbWVtb3J5AgAAAwQDAAABByEDCWdyb3dUYWJsZQAACmdyb3dNZW1vcnkAAQR6ZXJvAAIKHgMJANBwIAD8DwALBgAgAEAACwsAIABBACAB/AsACw==";

        readonly Instance main,
            helper;
        readonly Store store;
        readonly Table table;
        readonly Function malloc;

        // Classes and boxed numbers, because IL2CPP makes machine code for each list of a struct.
        sealed class Loaded
        {
            public Instance Instance;
            public int Memory;
        }

        sealed class Variable
        {
            public string Name;
            public bool IsFunction;
            public Global Value;
        }

        // The program first, then each library.
        readonly List<Loaded> all = new List<Loaded>();

        // Function: its place in the table.
        readonly Dictionary<object, object> places = new Dictionary<object, object>();

        public SideModules(Instance program)
        {
            main = program;
            store = program.Store;
            table = program.Export("__indirect_function_table") as Table ?? throw Missing("__indirect_function_table");
            malloc = program.Export("malloc") as Function ?? throw Missing("malloc");
            if (program.Memory == null || !(program.Export("__stack_pointer") is Global))
                throw Missing("memory and __stack_pointer");
            helper = new Instance(
                new Module(Convert.FromBase64String(Bytes)),
                new Imports().Add("main", "table", table).Add("main", "memory", program.Memory),
                store
            );
            for (int i = 0; i < table.Length; i++)
                if (table[i] != null && !places.ContainsKey(table[i]))
                    places.Add(table[i], i);
            all.Add(new Loaded { Instance = program });
        }

        static WasmTrap Missing(string name)
        {
            return new WasmTrap(
                TrapKind.Unlinkable,
                "the program does not export " + name + ", so it takes no libraries"
            );
        }

        /// <summary>Loads a library and runs what it does at the start. Its functions are the exports of the instance; <see cref="Place"/> gives one as the program calls it, through a pointer.</summary>
        public Instance Load(byte[] file)
        {
            var module = new Module(file);
            var needs = new Needs(file);
            int at = 0;
            if (needs.Memory > 0)
            {
                // malloc gives places for 16 bytes; some libraries want more.
                int align = 1 << needs.MemoryAlign;
                at = (int)Calls.Call(malloc, (long)needs.Memory + align);
                if (at == 0)
                    throw new WasmTrap(TrapKind.Limit, "no memory for the library");
                at = at + align - 1 & -align;
                helper.Call("zero", at, needs.Memory);
            }
            int first = Grow(needs);
            var imports = new Imports(); // the names that the library asks for, and nothing else
            var variables = new List<Variable>();
            string[] names = module.ImportNames;
            for (int i = 0; i < names.Length; i += 2)
            {
                string from = names[i],
                    name = names[i + 1];
                if (from == "GOT.mem" || from == "GOT.func")
                {
                    var one = new Global(store, 'i', 0, true);
                    imports.Add(from, name, one);
                    variables.Add(
                        new Variable
                        {
                            Name = name,
                            IsFunction = from == "GOT.func",
                            Value = one,
                        }
                    );
                }
                else if (from == "env" && Own(name, at, first) is Extern own)
                    imports.Add(from, name, own);
                else if (from == "env" && Find(name, out _) is Extern found)
                    imports.Add(from, name, found);
                else if (Others != null)
                    Others(imports, from, name);
            }
            imports.MissingFunctionsTrap = true;
            var library = new Instance(module, imports, store);
            all.Add(new Loaded { Instance = library, Memory = at });
            foreach (Variable one in variables)
                one.Value.Value = one.IsFunction
                    ? Place(Find(one.Name, out _) as Function, one.Name)
                    : Address(one.Name);
            foreach (string start in new[] { "__wasm_apply_data_relocs", "__wasm_call_ctors", "_initialize" })
                if (library.Export(start) is Function f)
                    Calls.Call(f);
            return library;
        }

        /// <summary>Adds what the game gives for an import that neither the program nor a library has: the imports, the module's name and the name.</summary>
        public Action<Imports, string, string> Others;

        /// <summary>A function as a pointer of C: its place in the table.</summary>
        public int Place(Function function, string name = null)
        {
            if (function == null)
                throw new WasmTrap(TrapKind.Unlinkable, "nobody has the function " + name);
            if (places.TryGetValue(function, out object known))
                return (int)known;
            int at = (int)helper.Call("growTable", 1);
            if (at < 0)
                throw new WasmTrap(TrapKind.Limit, "no room in the table for the library");
            Put(at, function);
            places.Add(function, at);
            return at;
        }

        // C# cannot write into a table. A module can that imports the function with its own type, and has a segment for the place.
        void Put(int at, Function function)
        {
            string type = function.Signature;
            int colon = type.IndexOf(':');
            if (type.Length > 100)
                throw new WasmTrap(TrapKind.Unlinkable, "no pointer to a function with so many parameters");
            // Imports: a.f, the function; a.t, a table; a.i, a number. Elements: at a.i the function 0.
            byte[] rest =
            {
                2,
                22,
                3,
                1,
                97,
                1,
                102,
                0,
                0,
                1,
                97,
                1,
                116,
                1,
                0x70,
                0,
                0,
                1,
                97,
                1,
                105,
                3,
                0x7F,
                0,
                9,
                7,
                1,
                0,
                0x23,
                0,
                0x0B,
                1,
                0,
            };
            var file = new byte[13 + type.Length + rest.Length];
            new byte[] { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0, 1, (byte)(type.Length + 3), 1, 0x60, (byte)colon }.CopyTo(
                file,
                0
            );
            for (int i = 0; i < type.Length; i++)
            {
                int letter = "vdfli".IndexOf(type[i]);
                if (letter < 0 && i != colon)
                    throw new WasmTrap(TrapKind.Unlinkable, "no pointer to a function of the type " + type);
                file[13 + i] = i == colon ? (byte)(type.Length - colon - 1) : (byte)(0x7B + letter);
            }
            rest.CopyTo(file, 13 + type.Length);
            new Instance(
                new Module(file),
                new Imports().Add("a", "f", function).Add("a", "t", table).Add("a", "i", new Global(store, 'i', at)),
                store
            );
        }

        Extern Own(string name, int memory, int first)
        {
            switch (name)
            {
                case "memory":
                    return main.Memory;
                case "__indirect_function_table":
                    return table;
                case "__stack_pointer":
                    return main.Export(name);
                case "__memory_base":
                    return new Global(store, 'i', memory);
                case "__table_base":
                    return new Global(store, 'i', first);
                default:
                    return null;
            }
        }

        // The first of the program and its libraries that has the name.
        Extern Find(string name, out int from)
        {
            for (from = 0; from < all.Count; from++)
                if (all[from].Instance.Export(name) is Extern found)
                    return found;
            return null;
        }

        // Data of a library counts from its own memory.
        int Address(string name)
        {
            if (!(Find(name, out int from) is Global one))
                throw new WasmTrap(TrapKind.Unlinkable, "nobody has the variable " + name);
            return (int)one.Value + all[from].Memory;
        }

        // Room in the table, and memory and table as large as the library asks. Gives the first new place.
        int Grow(Needs needs)
        {
            int align = 1 << needs.TableAlign,
                from = table.Length,
                first = from + align - 1 & -align,
                want = Math.Max(first + needs.Table, needs.LeastTable);
            if (want > from && helper.Call("growTable", want - from) < 0)
                throw new WasmTrap(TrapKind.Limit, "no room in the table for the library");
            long pages = needs.LeastPages - main.Memory.Pages;
            if (pages > 0 && helper.Call("growMemory", pages) < 0)
                throw new WasmTrap(TrapKind.Limit, "no memory for the library");
            return first;
        }
    }

    /// <summary>What a library says that it needs: its section dylink.0 or dylink, and the least sizes of the memory and the table that it imports.</summary>
    sealed class Needs
    {
        public int Memory,
            MemoryAlign,
            Table,
            TableAlign,
            LeastTable;
        public long LeastPages;

        readonly byte[] file;
        int at = 8;

        public Needs(byte[] file)
        {
            this.file = file;
            bool found = false;
            // The core has read the file before, so its sections are in order.
            while (at < file.Length)
            {
                int id = Byte(),
                    end = Number() + at;
                if (id == 0 && !found)
                {
                    string name = Text();
                    found = name == "dylink.0" || name == "dylink";
                    // The newer one has parts, each with a number and a length; part 1 is what the older one begins with.
                    while (name == "dylink.0" && at < end)
                    {
                        int part = Byte(),
                            size = Number();
                        if (part == 1)
                            break;
                        at += size;
                    }
                    if (found && at < end)
                    {
                        Memory = Number();
                        MemoryAlign = Number();
                        Table = Number();
                        TableAlign = Number();
                        if (Memory < 0 || (uint)MemoryAlign > 16 || (uint)Table > 1 << 20 || (uint)TableAlign > 16)
                            throw new WasmTrap(TrapKind.Malformed, "the library asks for sizes that nobody has");
                    }
                }
                else if (id == 2)
                    Imports();
                at = end;
            }
            if (!found)
                throw new WasmTrap(TrapKind.Malformed, "no library: the file has no section dylink.0");
        }

        void Imports()
        {
            for (int count = Number(); count > 0; count--)
            {
                Text();
                Text();
                switch (Byte())
                {
                    case 1:
                        Byte();
                        LeastTable = (int)Limits();
                        break;
                    case 2:
                        LeastPages = Limits();
                        break;
                    case 0:
                        Number();
                        break;
                    case 3:
                        Byte();
                        Byte();
                        break;
                    default:
                        throw new WasmTrap(
                            TrapKind.Malformed,
                            "a library with an import of a kind that C does not have"
                        );
                }
            }
        }

        long Limits()
        {
            int kind = Byte(),
                least = Number();
            if (kind == 1)
                Number();
            else if (kind != 0)
                throw new WasmTrap(
                    TrapKind.Malformed,
                    "a library for a memory that is shared or has addresses of 64 bits"
                );
            return (uint)least;
        }

        int Byte()
        {
            return at < file.Length ? file[at++] : throw new WasmTrap(TrapKind.Malformed, "unexpected end");
        }

        int Number()
        {
            int r = 0;
            for (int shift = 0; ; shift += 7)
            {
                int b = Byte();
                r |= (b & 127) << shift;
                if (b < 128 || shift > 28)
                    return r;
            }
        }

        string Text()
        {
            int size = Number();
            if (size < 0 || size > file.Length - at)
                throw new WasmTrap(TrapKind.Malformed, "unexpected end");
            at += size;
            return Encoding.UTF8.GetString(file, at - size, size);
        }
    }
}
