#if WASM_NO_SIMD && !WASM_NO_RELAXED_SIMD
#error WASM_NO_SIMD needs WASM_NO_RELAXED_SIMD too
#endif
#if WASM_NO_FUNCTION_REFERENCES && !WASM_NO_GC
#error WASM_NO_FUNCTION_REFERENCES needs WASM_NO_GC too
#endif
#if WASM_SWITCHING && (WASM_NO_GC || WASM_NO_EXCEPTIONS || WASM_NO_STACKS)
#error WASM_SWITCHING needs garbage collection, exceptions and stacks
#endif
#if WASM_SIGNATURES && WASM_NO_LOADER
#error WASM_SIGNATURES has no use with WASM_NO_LOADER
#endif
using System;
using System.Collections.Generic;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace PocketWasm
{
    // The bytes that stand for types in a module.
    static partial class Type
    {
        public const byte I32 = 0x7F,
            I64 = 0x7E,
            F32 = 0x7D,
            F64 = 0x7C,
            V128 = 0x7B,
            Func = 0x70,
            Extern = 0x6F,
            Exn = 0x69;

#if !WASM_NO_FUNCTION_REFERENCES
        public static bool IsReference(int t)
        {
#if WASM_SWITCHING
            return (t & 0xFF) <= NoCont;
#else
            return (t & 0xFF) <= NoExn;
#endif
        }
#else
        public static bool IsReference(byte t)
        {
            return t <= Func;
        }
#endif
    }

    sealed partial class FuncType
    {
        public readonly ValType[] Params,
            Results;

        // Two types are the same when their keys are.
        public readonly string Key;

        // The number in the store, which is the same for the same type of several modules.
        public int Id;

        public FuncType(ValType[] parameters, ValType[] results)
        {
            Params = parameters;
            Results = results;
            var key = new char[parameters.Length + 1 + results.Length];
            for (int i = 0; i < parameters.Length; i++)
                key[i] = (char)parameters[i];
            key[parameters.Length] = ':';
            for (int i = 0; i < results.Length; i++)
                key[parameters.Length + 1 + i] = (char)results[i];
#if !WASM_NO_FUNCTION_REFERENCES
            // References to types of the module are all one letter: only types without them have to differ here.
            for (int i = 0; i < parameters.Length; i++)
                if (parameters[i] > 0x1FF)
                    key[i] = (char)(parameters[i] & 0x1FF | 0x200);
            for (int i = 0; i < results.Length; i++)
                if (results[i] > 0x1FF)
                    key[parameters.Length + 1 + i] = (char)(results[i] & 0x1FF | 0x200);
#endif
            Key = new string(key);
#if !WASM_NO_SIMD
            Wide = Key.IndexOf((char)Type.V128) >= 0;
#endif
        }

#if !WASM_NO_SIMD
        // Whether a vector is in it. The compiler asks at each operation on a structure, which can have 10,000 fields.
        public readonly bool Wide;
#endif
    }

    /// <summary>What a module imports or exports.</summary>
    public enum ExternKind
    {
        Function,
        Table,
        Memory,
        Global,
        Tag,
    }

    // What is known of a function, table, memory, global or tag before it exists, or of an export.
    sealed class Item
    {
        public ExternKind Kind;

        // Of an import.
        public string Module;
        public string Name;

        // A function or a tag.
        public FuncType Function;

        // The type of a global or of what a table holds.
        public ValType Type;
        public bool Mutable;

        // A function that stands somewhere outside the code. Only those may ref.func name.
        public bool Named;

        // Pages or elements. No maximum: long.MaxValue.
        public long Min,
            Max;
#if !WASM_NO_MEMORIES
        // Of a memory or table: whether addresses have 64 bits, and the logarithm of the size of a page.
        public bool Wide;
        public int PageLog = 16;
#endif
#if WASM_ATOMICS
        public bool Shared;
#endif

        // Where the first value of a global stands in the file. An export: the number of what is exported.
        public int At;
    }

    sealed class Segment
    {
        // Active: into a table or memory while the module starts. Declared: only named, never used.
        public bool Active,
            Declared;
        public int Target;

        // Where the constant for the place stands in the file.
        public int Offset;

        // Data: the bytes. Elements: the first one, and how many.
        public int Start,
            Length;

        // Elements: whether each is a constant, not the number of a function.
        public bool Constants;
        public ValType Type;
    }

    /// <summary>A WebAssembly module that was read and checked. It has no state: <see cref="Instance"/> has.</summary>
    public sealed partial class Module
    {
        internal readonly byte[] Bytes;
#if !WASM_NO_TRACES

        /// <summary>What <see cref="WasmTrap.Calls"/> calls the module, such as "event 3". The game chooses it; <see cref="Loader"/> sets the name and the version.</summary>
        public string Name { get; set; }
#endif
        internal FuncType[] Types = new FuncType[0];
        internal Item[] Imports = new Item[0];

        // By kind, the imports first.
        internal readonly Item[][] Items = { new Item[0], new Item[0], new Item[0], new Item[0], new Item[0] };
        internal readonly int[] Imported = new int[5];
        internal Item[] Exports = new Item[0];
        internal readonly Dictionary<string, Item> ExportsByName = new Dictionary<string, Item>(NameHash.Compare);
        internal Segment[] Elements = new Segment[0],
            Data = new Segment[0];

        // The code that the last instance made of its functions.
        internal KeptCode Kept;

        // Two for each function that is not imported: where its code starts and ends.
        internal int[] Bodies = new int[0];
        internal int Start = -1,
            DataCount = -1;
#if WASM_COMPILED
        // Makes the compiled functions for an instance, or null.
        internal Func<Instance, Compiled> Native;
#endif

        /// <summary>Reads a module.</summary>
        /// <param name="bytes">The file. The module keeps this array and reads each function out of it at its first call, long after the check. So do not change it: when the next download goes into the same array, give a copy.</param>
        /// <param name="maxBytes">What the lists that it makes may take, about 100 bytes for each function, import, export and so on, and for a type more with each parameter and field. A file of a stranger can have millions of them.</param>
        /// <param name="check">Whether to check it as the standard asks. Without it a wrong module can disturb other modules of its store, though never C#:
        /// for modules that were checked on the machine that built them and are signed.</param>
        public Module(byte[] bytes, bool check = true, long maxBytes = 256 << 20)
            : this(bytes, check, maxBytes, 1L << 24) { }

        // work: how much the validator may do besides what the length of the file allows.
        internal Module(byte[] bytes, bool check, long maxBytes, long work)
        {
            Fail.IfNull(bytes, nameof(bytes));
            Bytes = bytes;
            left = maxBytes;
            try
            {
                Read(new Reader(bytes, 0, bytes.Length));
                Lists = maxBytes - left;
#if !WASM_NO_VALIDATOR
                if (check)
                    new Validator(this, work).Check();
#endif
            }
            catch (Exception e) when (!(e is WasmTrap))
            {
                throw Store.Converted(e);
            }
        }

        long left;

        // What the lists take, as maxBytes counts it.
        internal readonly long Lists;

        void Takes(long bytes)
        {
            if ((left -= bytes) < 0)
                Fail.Limit("the module has too many parts");
        }

        void Read(Reader r)
        {
            int all = Bytes.Length;
            if (all == 0)
                Fail.Malformed("unexpected end: the file is empty");
            if (r.Fixed(4) != 0x6D736100)
                Fail.Malformed(Fail.NoMagic);
            long version = r.Fixed(4);
            if (version != 1)
                Fail.Malformed(
                    version == 0x1000D
                        ? "unknown binary version: a component, for ComponentFile and WASM_COMPONENTS"
                        : "unknown binary version"
                );
            int before = 0,
                code = 0;
            while (r.P < all)
            {
                r.End = all;
                int id = r.Byte(),
                    size = r.Count(),
                    end = r.P + size;
                r.End = end;
                if (id == 0)
                {
                    r.Name();
                    r.P = end;
                    continue;
                }
#if WASM_PROPOSALS && !WASM_NO_GC
                if (id == 14)
                {
                    ReadEnvironment(r);
                    if (r.P != end)
                        Fail.Malformed("section size mismatch");
                    continue;
                }
#endif
                // Tags stand between memories and globals, the number of data segments before the code.
                int rank =
                    id == 13 ? 11
                    : id == 12 ? 19
                    : id * 2;
                if (id > 13)
                    Fail.Malformed("malformed section id");
                if (rank <= before)
                    Fail.Malformed("unexpected content after last section: a section twice or in the wrong order");
                before = rank;
                // Below 0 means that there is none, so a number above 2^31 must not become one of those.
                if (id == 8)
                {
                    Start = r.U();
                    if (Start < 0)
                        Fail.Invalid("unknown function");
                }
                else if (id == 12)
                {
                    DataCount = r.U();
                    if (DataCount < 0)
                        Fail.Malformed("data count and data section have inconsistent lengths");
                }
                else
                {
                    int count = r.Count();
                    Takes(count * 100L);
                    switch (id)
                    {
#if !WASM_NO_FUNCTION_REFERENCES
                        case 1:
                            ReadTypes(r, count);
                            break;
#else
                        case 1:
                            Types = new FuncType[count];
                            for (int i = 0; i < count; i++)
                                Takes((Types[i] = ReadType(r)).Key.Length * 8L);
                            break;
#endif
                        case 2:
                            ReadImports(r, count);
                            break;
                        case 3:
                            {
                                Item[] items = More(ExternKind.Function, count);
                                for (int i = items.Length - count; i < items.Length; i++)
                                    items[i] = new Item { Function = TypeAt(r.U()) };
                            }
                            break;
                        case 10:
                            Bodies = new int[count * 2];
                            code = count;
                            for (int i = 0; i < count; i++)
                            {
                                int n = r.Count();
                                Bodies[i * 2] = r.P;
                                Bodies[i * 2 + 1] = r.P += n;
                            }
                            break;
                        case 7:
                            ReadExports(r, count);
                            break;
                        case 9:
                            Elements = new Segment[count];
                            for (int i = 0; i < count; i++)
                                Elements[i] = ReadElements(r);
                            break;
                        case 11:
                            Data = new Segment[count];
                            for (int i = 0; i < count; i++)
                                Data[i] = ReadData(r);
                            break;
                        default:
                            {
                                ExternKind kind =
                                    id == 4 ? ExternKind.Table
                                    : id == 5 ? ExternKind.Memory
                                    : id == 6 ? ExternKind.Global
                                    : ExternKind.Tag;
                                Item[] items = More(kind, count);
                                for (int i = items.Length - count; i < items.Length; i++)
                                {
                                    Item one = items[i] = ReadItem(r, kind);
                                    if (kind == ExternKind.Global)
                                    {
                                        one.At = r.P;
                                        Constant(r, null);
                                    }
#if !WASM_NO_FUNCTION_REFERENCES
                                    if (kind == ExternKind.Table && one.At > 0)
                                    {
                                        one.At = r.P;
                                        Constant(r, null);
                                    }
#endif
                                }
                            }
                            break;
                    }
                }
                if (r.P != end)
                    Fail.Malformed("section size mismatch");
            }
#if WASM_PROPOSALS && !WASM_NO_GC
            CheckEnvironments();
#endif
#if WASM_NO_MEMORIES
            // Here and not in the validator, because without it the data of the second one would go into the first one.
            if (Items[2].Length > 1)
                Reader.Without("WASM_NO_MEMORIES");
#endif
            if (code != Items[0].Length - Imported[0])
                Fail.Malformed("function and code section have inconsistent lengths");
            if (DataCount >= 0 && DataCount != Data.Length)
                Fail.Malformed("data count and data section have inconsistent lengths");
        }

        Item[] More(ExternKind kind, int count)
        {
            Array.Resize(ref Items[(int)kind], Imported[(int)kind] + count);
            return Items[(int)kind];
        }

        FuncType ReadType(Reader r)
        {
            int form = r.Byte();
#if WASM_NO_GC
            if (form >= 0x4D && form <= 0x5F)
                Reader.Without("WASM_NO_GC");
#endif
            if (form != 0x60)
                Fail.Malformed("malformed type");
            ValType[] parameters = r.Types(),
                results = r.Types();
            if (parameters.Length > 1000 || results.Length > 1000)
                Fail.Limit("more than 1000 parameters or results");
            return new FuncType(parameters, results);
        }

        FuncType TypeAt(int i)
        {
            if ((uint)i >= (uint)Types.Length)
                Fail.Invalid("unknown type");
#if !WASM_NO_GC
            if (Types[i].Form != Type.Func)
                Fail.Invalid("type mismatch: no type of functions");
#endif
            return Types[i];
        }

        // module: where an import comes from, or null.
        Item ReadItem(Reader r, ExternKind kind, string module = null)
        {
            var item = new Item { Kind = kind, Module = module };
            if (kind == ExternKind.Function)
                item.Function = TypeAt(r.U());
            else if (kind == ExternKind.Global)
            {
                item.Type = r.ValueType();
                int mutable = r.Byte();
                if (mutable > 1)
                    Fail.Malformed("malformed mutability");
                item.Mutable = mutable == 1;
            }
            else if (kind == ExternKind.Tag)
            {
#if !WASM_NO_EXCEPTIONS
                if (r.Byte() != 0)
                    Fail.Malformed("malformed tag attribute");
                item.Function = TypeAt(r.U());
#else
                Reader.Without("WASM_NO_EXCEPTIONS");
#endif
            }
            else
            {
                if (kind == ExternKind.Table)
                {
#if !WASM_NO_FUNCTION_REFERENCES
                    // A table whose elements start as a constant. An import has none.
                    if (item.Module == null && r.Peek() == 0x40)
                    {
                        r.Byte();
                        if (r.Byte() != 0)
                            Fail.Malformed("malformed table");
                        item.At = 1;
                    }
#else
                    if (item.Module == null && r.P < Bytes.Length && Bytes[r.P] == 0x40)
                        Reader.Without("WASM_NO_FUNCTION_REFERENCES");
#endif
                    item.Type = r.ReferenceType();
                }
                // 1: a maximum. 2: shared. 4: 64 bits. 8: the size of a page.
                int flag = r.Byte();
#if WASM_ATOMICS
                if (kind == ExternKind.Memory && (flag & 2) != 0)
                {
                    if ((flag & 1) == 0)
                        Fail.Invalid("shared memory must have maximum");
                    item.Shared = true;
                    flag &= ~2;
                }
                if ((flag & 2) != 0)
                    Fail.Malformed("malformed limits flags");
#else
                if ((flag & 2) != 0 && flag < 16)
                    Fail.Malformed("malformed limits flags: a shared memory needs a build with WASM_ATOMICS");
#endif
#if !WASM_NO_MEMORIES
                if (flag > (kind == ExternKind.Memory ? 15 : 7))
                    Fail.Malformed("malformed limits flags");
                item.Wide = (flag & 4) != 0;
                item.Min = Limit(r, item.Wide);
                item.Max = (flag & 1) != 0 ? Limit(r, item.Wide) : long.MaxValue;
                if ((flag & 8) != 0)
                    item.PageLog = r.U();
#else
                if (flag >= 4 && flag < 16)
                    Reader.Without("WASM_NO_MEMORIES");
                if (flag > 1)
                    Fail.Malformed("malformed limits flags");
                item.Min = (uint)r.U();
                item.Max = flag == 1 ? (uint)r.U() : long.MaxValue;
#endif
            }
            return item;
        }

#if !WASM_NO_MEMORIES
        // What is larger than anything possible stays that.
        static long Limit(Reader r, bool wide)
        {
            long x = wide ? r.Large() : (uint)r.U();
            return x < 0 || x == long.MaxValue ? long.MaxValue - 1 : x;
        }
#endif

        Item ReadImport(Reader r)
        {
            int kind = r.Byte();
#if !WASM_PROPOSALS
            if (kind == 0x7F || kind == 0x7E)
                Reader.Proposal();
#endif
            if (kind > 4)
                Fail.Malformed("malformed import kind");
            // The names come later.
            return ReadItem(r, (ExternKind)kind, "");
        }

        void ReadImports(Reader r, int count)
        {
            var all = new List<Item>();
            for (int i = 0; i < count; i++)
            {
                string module = r.Name(),
                    name = r.Name();
#if WASM_PROPOSALS
                // Compact import section: one module name for many, and with 0x7E also one type.
                int form = r.End > r.P ? Bytes[r.P] : 0;
                if (name.Length == 0 && (form == 0x7F || form == 0x7E))
                {
                    r.P++;
                    int type = r.P;
                    if (form == 0x7E)
                        ReadImport(r);
                    int many = r.Count();
                    Takes(many * 100L);
                    for (int k = many; k > 0; k--)
                    {
                        string inner = r.Name();
                        int behind = r.P;
                        if (form == 0x7E)
                            r.P = type;
                        Item one = ReadImport(r);
                        if (form == 0x7E)
                            r.P = behind;
                        one.Module = module;
                        one.Name = inner;
                        all.Add(one);
                    }
                    continue;
                }
#endif
                Item item = ReadImport(r);
                item.Module = module;
                item.Name = name;
                all.Add(item);
            }
            Imports = all.ToArray();
            foreach (Item one in Imports)
                Imported[(int)one.Kind]++;
            for (int kind = 0; kind < 5; kind++)
            {
                Item[] items = More((ExternKind)kind, 0);
                int n = 0;
                foreach (Item one in Imports)
                    if ((int)one.Kind == kind)
                        items[n++] = one;
            }
        }

        void ReadExports(Reader r, int count)
        {
            Exports = new Item[count];
            for (int i = 0; i < count; i++)
            {
                var one = Exports[i] = new Item { Name = r.Name() };
                int kind = r.Byte();
                if (kind > 4)
                    Fail.Malformed("malformed export kind");
                one.Kind = (ExternKind)kind;
                one.At = r.U();
                if ((uint)one.At >= (uint)Items[kind].Length)
                    Fail.Invalid("unknown function, table, memory, global or tag in an export");
                if (kind == 0)
                    Refer(one.At);
                if (!ExportsByName.TryAdd(one.Name, one))
                    Fail.Invalid("duplicate export name");
            }
        }

        Segment ReadElements(Reader r)
        {
            int flag = r.U();
            if ((uint)flag > 7)
                Fail.Malformed("malformed elements segment kind");
            var s = new Segment
            {
                Active = (flag & 1) == 0,
                Declared = (flag & 3) == 3,
                Constants = (flag & 4) != 0,
                Type = Type.Func,
            };
#if !WASM_NO_FUNCTION_REFERENCES
            if (!s.Constants)
                s.Type |= Type.NotNull;
#endif
            if ((flag & 3) == 2)
                s.Target = r.U();
            if (s.Active)
            {
                s.Offset = r.P;
                Constant(r, null);
            }
            if ((flag & 3) != 0)
            {
                if (s.Constants)
                    s.Type = r.ReferenceType();
                else if (r.Byte() != 0)
                    Fail.Malformed("malformed element kind");
            }
            s.Length = r.Count();
            s.Start = r.P;
            for (int i = 0; i < s.Length; i++)
                if (s.Constants)
                    Constant(r, null);
                else
                    Refer(r.U());
            return s;
        }

        void Refer(int function)
        {
            if ((uint)function >= (uint)Items[0].Length)
                Fail.Invalid("unknown function");
            Items[0][function].Named = true;
        }

        Segment ReadData(Reader r)
        {
            int flag = r.U();
            if ((uint)flag > 2)
                Fail.Malformed("malformed data segment kind");
            var s = new Segment { Active = flag != 1 };
            if (flag == 2)
                s.Target = r.U();
            if (s.Active)
            {
                s.Offset = r.P;
                Constant(r, null);
            }
            s.Length = r.Count();
            s.Start = r.Skip(s.Length);
            return s;
        }

#if WASM_BROWSER && !WASM_NO_GC
        // Whether a constant makes an object, for Counter.
        internal bool MakesObjects;
#endif

        // Works out a constant. Without an instance it only finds its end and the functions in it.
        internal long Constant(Reader r, Instance instance)
        {
            // A module has hundreds of constants.
            long[] v = r.Values;
#if !WASM_NO_GC
            long[] high = r.Highs;
#endif
            for (int n = 0; ; )
            {
                if (n == v.Length)
                {
                    Array.Resize(ref r.Values, n * 2);
                    v = r.Values;
                }
#if !WASM_NO_GC
                if (n == high.Length)
                {
                    Array.Resize(ref r.Highs, n * 2);
                    high = r.Highs;
                }
#if !WASM_NO_SIMD
                if (n > 0)
                    high[n - 1] = r.High;
#endif
#endif
                int op = r.Byte();
                switch (op)
                {
                    case 0x0B:
                        return v[0];
                    case 0x41:
                        v[n++] = r.S(32);
                        break;
                    case 0x42:
                        v[n++] = r.S(64);
                        break;
                    case 0x43:
                        v[n++] = (int)r.Fixed(4);
                        break;
                    case 0x44:
                        v[n++] = r.Fixed(8);
                        break;
                    case 0x23:
                        {
                            int i = r.U();
                            v[n++] = instance == null ? 0 : instance.Global(i, r);
                        }
                        break;
#if !WASM_NO_FUNCTION_REFERENCES
                    case 0xD0:
                        r.HeapType();
                        v[n++] = 0;
                        break;
#else
                    case 0xD0:
                        r.ReferenceType();
                        v[n++] = 0;
                        break;
#endif
                    case 0xD2:
                        {
                            int i = r.U();
                            if (instance == null)
                            {
                                Refer(i);
                                n++;
                            }
                            else
                                v[n++] = instance.Items[0][i].Address;
                        }
                        break;
#if !WASM_NO_GC
                    case 0xFB:
#if WASM_BROWSER
                        // All but ref.i31 and the two that only change the type.
                        MakesObjects |= r.Peek() < 26 || r.Peek() > 28;
#endif
                        n = r.Object(instance, v, high, n);
                        break;
#else
                    case 0xFB:
                        Reader.Without("WASM_NO_GC");
                        break;
#endif
#if !WASM_NO_SIMD
                    case 0xFD:
                        if (r.U() != 12)
                            goto default;
                        v[n++] = r.Fixed(8);
                        r.High = r.Fixed(8);
                        break;
#endif
                    case 0x6A:
                    case 0x6B:
                    case 0x6C:
                    case 0x7C:
                    case 0x7D:
                    case 0x7E:
                        {
                            if (n < 2)
                                Fail.Invalid("type mismatch");
                            long x = v[--n],
                                y = v[n - 1];
                            y =
                                op == 0x6A || op == 0x7C ? y + x
                                : op == 0x6B || op == 0x7D ? y - x
                                : y * x;
                            v[n - 1] = op < 0x70 ? (int)y : y;
                        }
                        break;
                    default:
                        Fail.Invalid("constant expression required");
                        break;
                }
            }
        }

        /// <summary>The names of the exports, in the order of the file.</summary>
        public string[] ExportNames
        {
            get { return Names(Exports); }
        }

        /// <summary>What it imports, in the order of the file: the name of the module and the name there, two for each.</summary>
        public string[] ImportNames
        {
            get { return Names(Imports); }
        }

        /// <summary>The bytes of the first custom section with this name, or null. Tools put there what a game may want of the file and the engine does not.</summary>
        public byte[] Section(string name)
        {
            var r = new Reader(Bytes, 0, 0);
            return r.Find(name) ? Bytes.AsSpan(r.P, r.End - r.P).ToArray() : null;
        }

        static string[] Names(Item[] items)
        {
            bool imports = items.Length > 0 && items[0].Module != null;
            var r = new string[imports ? items.Length * 2 : items.Length];
            for (int i = 0; i < items.Length; i++)
                if (imports)
                {
                    r[i * 2] = items[i].Module;
                    r[i * 2 + 1] = items[i].Name;
                }
                else
                    r[i] = items[i].Name;
            return r;
        }
    }
}
