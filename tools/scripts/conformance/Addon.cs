// PocketWasm for Node: a few functions with numbers; webassembly.mjs makes the object WebAssembly of them. Values cross in one block of memory that both sides see, 8 bytes each.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using PocketWasm;

// What JavaScript threw on its way through the core. The core lets it pass.
sealed class Thrown : Exception
{
    public nint Reference;
}

static unsafe class Addon
{
    const int Slots = 4096;

    [ThreadStatic]
    static nint env,
        dispatch;

    [ThreadStatic]
    static long* slots;

    [ThreadStatic]
    static List<object> things;

    [ThreadStatic]
    static Stack<int> free;

    static readonly nint node = NativeLibrary.GetMainProgramHandle();

    static nint Find(string name)
    {
        return NativeLibrary.GetExport(node, name);
    }

    static readonly delegate* unmanaged<nint, nint, nint*, nint*, nint*, nint*, int> getInfo = (delegate* unmanaged<
        nint,
        nint,
        nint*,
        nint*,
        nint*,
        nint*,
        int>)Find("napi_get_cb_info");
    static readonly delegate* unmanaged<nint, double, nint*, int> newDouble = (delegate* unmanaged<
        nint,
        double,
        nint*,
        int>)Find("napi_create_double");
    static readonly delegate* unmanaged<nint, nint, double*, int> getDouble = (delegate* unmanaged<
        nint,
        nint,
        double*,
        int>)Find("napi_get_value_double");
    static readonly delegate* unmanaged<nint, byte*, nuint, nint*, int> newText = (delegate* unmanaged<
        nint,
        byte*,
        nuint,
        nint*,
        int>)Find("napi_create_string_utf8");
    static readonly delegate* unmanaged<nint, byte*, byte*, int> throwError = (delegate* unmanaged<
        nint,
        byte*,
        byte*,
        int>)Find("napi_throw_error");
    static readonly delegate* unmanaged<nint, nint, int> throwValue = (delegate* unmanaged<nint, nint, int>)Find(
        "napi_throw"
    );
    static readonly delegate* unmanaged<nint, nint*, int> takeException = (delegate* unmanaged<nint, nint*, int>)Find(
        "napi_get_and_clear_last_exception"
    );
    static readonly delegate* unmanaged<nint, nint, uint, nint*, int> newReference = (delegate* unmanaged<
        nint,
        nint,
        uint,
        nint*,
        int>)Find("napi_create_reference");
    static readonly delegate* unmanaged<nint, nint, int> deleteReference = (delegate* unmanaged<nint, nint, int>)Find(
        "napi_delete_reference"
    );
    static readonly delegate* unmanaged<nint, nint, nint*, int> getReference = (delegate* unmanaged<
        nint,
        nint,
        nint*,
        int>)Find("napi_get_reference_value");
    static readonly delegate* unmanaged<nint, nint, nint, nuint, nint*, nint*, int> callFunction = (delegate* unmanaged<
        nint,
        nint,
        nint,
        nuint,
        nint*,
        nint*,
        int>)Find("napi_call_function");
    static readonly delegate* unmanaged<nint, nint*, int> getUndefined = (delegate* unmanaged<nint, nint*, int>)Find(
        "napi_get_undefined"
    );
    static readonly delegate* unmanaged<
        nint,
        void*,
        nuint,
        delegate* unmanaged<nint, nint, nint, void>,
        nint,
        nint*,
        int> newBuffer = (delegate* unmanaged<
        nint,
        void*,
        nuint,
        delegate* unmanaged<nint, nint, nint, void>,
        nint,
        nint*,
        int>)Find("napi_create_external_arraybuffer");
    static readonly delegate* unmanaged<nint, nint, int> detach = (delegate* unmanaged<nint, nint, int>)Find(
        "napi_detach_arraybuffer"
    );
    static readonly delegate* unmanaged<nint, nint, void**, nuint*, int> bufferInfo = (delegate* unmanaged<
        nint,
        nint,
        void**,
        nuint*,
        int>)Find("napi_get_arraybuffer_info");
    static readonly delegate* unmanaged<
        nint,
        byte*,
        nuint,
        delegate* unmanaged<nint, nint, nint>,
        nint,
        nint*,
        int> newFunction = (delegate* unmanaged<
        nint,
        byte*,
        nuint,
        delegate* unmanaged<nint, nint, nint>,
        nint,
        nint*,
        int>)Find("napi_create_function");
    static readonly delegate* unmanaged<nint, nint, byte*, nint, int> setNamed = (delegate* unmanaged<
        nint,
        nint,
        byte*,
        nint,
        int>)Find("napi_set_named_property");
    static readonly delegate* unmanaged<nint, nint*, int> openScope = (delegate* unmanaged<nint, nint*, int>)Find(
        "napi_open_handle_scope"
    );
    static readonly delegate* unmanaged<nint, nint, int> closeScope = (delegate* unmanaged<nint, nint, int>)Find(
        "napi_close_handle_scope"
    );

    static int Keep(object o)
    {
        if (free.TryPop(out int i))
        {
            things[i] = o;
            return i;
        }
        things.Add(o);
        return things.Count - 1;
    }

    static T Get<T>(nint value)
        where T : class
    {
        return (T)things[(int)Number(value)];
    }

    static double Number(nint value)
    {
        double d;
        getDouble(env, value, &d);
        return d;
    }

    static nint Value(double d)
    {
        nint r;
        newDouble(env, d, &r);
        return r;
    }

    static nint Value(string s)
    {
        byte[] b = Encoding.UTF8.GetBytes(s);
        nint r;
        fixed (byte* p = b)
            newText(env, p, (nuint)b.Length, &r);
        return r;
    }

    static nint Undefined
    {
        get
        {
            nint r;
            getUndefined(env, &r);
            return r;
        }
    }

    delegate nint Body(nint[] a);

    // Runs a function that JavaScript called, and makes its exceptions JavaScript's: a WasmTrap becomes an Error with its kind before the text.
    static nint Do(nint e, nint info, Body body)
    {
        nint before = env;
        env = e;
        try
        {
            nint count = 8;
            var a = new nint[8];
            fixed (nint* p = a)
                getInfo(e, info, &count, p, null, null);
            return body(a);
        }
        catch (Thrown t)
        {
            nint v;
            getReference(e, t.Reference, &v);
            deleteReference(e, t.Reference);
            throwValue(e, v);
        }
        // JavaScript holds the exception of a module by its number. When it comes back through a function of JavaScript, the core gets the same one again.
        catch (WasmTrap x) when (x.Kind == TrapKind.Exception)
        {
            Throw("Exception: " + Keep(x));
        }
        catch (Exception x)
        {
            Throw((x is WasmTrap t ? t.Kind.ToString() : x.GetType().Name) + ": " + x.Message);
        }
        finally
        {
            env = before == 0 ? e : before;
        }
        return 0;
    }

    static void Throw(string message)
    {
        fixed (byte* p = Encoding.UTF8.GetBytes(message + "\0"))
            throwError(env, null, p);
    }

    static string Limits(Item one)
    {
        return "\"min\":" + one.Min + ",\"max\":" + (one.Max > uint.MaxValue ? "null" : one.Max.ToString());
    }

    static string Describe(Module module, Item[] items)
    {
        var s = new StringBuilder("[");
        foreach (Item item in items)
        {
            // An export says only where the thing is.
            Item one = items == module.Exports ? module.Items[(int)item.Kind][item.At] : item;
            if (s.Length > 1)
                s.Append(',');
            s.Append("{\"module\":")
                .Append(Quote(item.Module))
                .Append(",\"name\":")
                .Append(Quote(item.Name))
                .Append(",\"kind\":\"")
                .Append(item.Kind.ToString().ToLowerInvariant())
                .Append('"');
            if (item.Kind == ExternKind.Function || item.Kind == ExternKind.Tag)
                s.Append(",\"type\":\"").Append(Letters.Show(one.Function)).Append('"');
            else if (item.Kind == ExternKind.Global)
                s.Append(",\"type\":\"")
                    .Append(Letters.Show(one.Type))
                    .Append("\",\"mutable\":")
                    .Append(one.Mutable ? "true" : "false");
            else
                s.Append(',').Append(Limits(one));
            s.Append('}');
        }
        return s.Append(']').ToString();
    }

    static string Quote(string s)
    {
        if (s == null)
            return "null";
        var r = new StringBuilder("\"");
        foreach (char c in s)
            if (c < 32 || c == '"' || c == '\\' || c > 126)
                r.Append("\\u").Append(((int)c).ToString("x4"));
            else
                r.Append(c);
        return r.Append('"').ToString();
    }

    static Store NewStore()
    {
        return new Store(new Limits { Fuel = 20000000000, Bytes = 3L << 30 });
    }

    // A buffer over the memory itself. The array stays where it is until JavaScript lets the buffer go.
    [UnmanagedCallersOnly]
    static void Unpin(nint e, nint data, nint hint)
    {
        GCHandle.FromIntPtr(hint).Free();
    }

    static nint Buffer(Memory m)
    {
        GCHandle pin = GCHandle.Alloc(m.Words, GCHandleType.Pinned);
        nint r;
        int code = newBuffer(
            env,
            (void*)pin.AddrOfPinnedObject(),
            (nuint)m.Words.Length * 4,
            &Unpin,
            GCHandle.ToIntPtr(pin),
            &r
        );
        if (code != 0)
            throw new Exception("napi_create_external_arraybuffer: " + code);
        return r;
    }

    // JavaScript's function number id: its arguments stand in the slots, and its results come there.
    static HostFunction Call(int id, FuncType type)
    {
        int parameters = type.Params.Length,
            results = type.Results.Length;
        return c =>
        {
            for (int i = 0; i < parameters; i++)
                slots[i] = Bits.Clean(c.Long(i), type.Params[i]);
            nint scope,
                f,
                r,
                a = 0;
            double again = -1;
            openScope(env, &scope);
            try
            {
                getReference(env, dispatch, &f);
                a = Value(id);
                if (callFunction(env, Undefined, f, 1, &a, &r) != 0)
                {
                    nint thrown;
                    takeException(env, &thrown);
                    var t = new Thrown();
                    nint reference;
                    newReference(env, thrown, 1, &reference);
                    t.Reference = reference;
                    throw t;
                }
                if (getDouble(env, r, &again) != 0)
                    again = -1;
            }
            finally
            {
                closeScope(env, scope);
            }
            if (again >= 0)
                throw (WasmTrap)things[(int)again];
            long first = slots[0];
            for (int i = 1; i < results; i++)
                c.SetResult(i, slots[i]);
            return first;
        };
    }

    // module(buffer): its number and what it imports and exports.
    [UnmanagedCallersOnly]
    static nint NewModule(nint e, nint info)
    {
        return Do(e, info, a =>
        {
            void* data;
            nuint length;
            bufferInfo(env, a[0], &data, &length);
            var module = new Module(new ReadOnlySpan<byte>(data, (int)length).ToArray());
            return Value(
                "{\"id\":"
                    + Keep(module)
                    + ",\"imports\":"
                    + Describe(module, module.Imports)
                    + ",\"exports\":"
                    + Describe(module, module.Exports)
                    + "}"
            );
        });
    }

    // instance(module, count): the slots hold one number for each import, the thing or, for a function of JavaScript, its number less than 0. Gives the numbers of its exports in the slots.
    [UnmanagedCallersOnly]
    static nint NewInstance(nint e, nint info)
    {
        return Do(e, info, a =>
        {
            var module = Get<Module>(a[0]);
            var imports = new Imports();
            Store store = null;
            for (int i = 0; i < module.Imports.Length; i++)
                if (slots[i] >= 0 && things[(int)slots[i]] is Extern x)
                {
                    if (store != null && x.Store != store)
                        throw new Exception("two stores");
                    store = x.Store;
                }
            store ??= NewStore();
            for (int i = 0; i < module.Imports.Length; i++)
            {
                Item one = module.Imports[i];
                if (slots[i] < 0)
                    imports.Add(one.Module, one.Name, null, Call((int)-slots[i], one.Function));
                else
                    imports.Add(
                        one.Module,
                        one.Name,
                        things[(int)slots[i]] is Func<Store, Extern> make ? make(store) : (Extern)things[(int)slots[i]]
                    );
            }
            var instance = new Instance(module, imports, store);
            var known = new Dictionary<Extern, int>();
            for (int i = 0; i < module.Exports.Length; i++)
            {
                Extern x = instance.Export(module.Exports[i].Name);
                if (!known.TryGetValue(x, out int id))
                    known[x] = id = Keep(x);
                slots[i] = id;
            }
            return Undefined;
        });
    }

    // call(function): arguments and results in the slots.
    [UnmanagedCallersOnly]
    static nint CallExport(nint e, nint info)
    {
        return Do(e, info, a =>
        {
            var f = Get<Function>(a[0]);
            var arguments = new long[f.Type.Params.Length];
            var results = new long[Math.Max(1, f.Type.Results.Length)];
            for (int i = 0; i < arguments.Length; i++)
                arguments[i] = slots[i];
            f.Call(arguments, results);
            for (int i = 0; i < f.Type.Results.Length; i++)
                slots[i] = results[i];
            return Undefined;
        });
    }

    [UnmanagedCallersOnly]
    static nint NewMemory(nint e, nint info)
    {
        return Do(e, info, a => Value(Keep(new Memory(NewStore(), (int)Number(a[0]), (int)Number(a[1])))));
    }

    [UnmanagedCallersOnly]
    static nint MemoryBuffer(nint e, nint info)
    {
        return Do(e, info, a => Buffer(Get<Memory>(a[0])));
    }

    [UnmanagedCallersOnly]
    static nint MemoryPages(nint e, nint info)
    {
        return Do(e, info, a => Value(Get<Memory>(a[0]).Pages));
    }

    [UnmanagedCallersOnly]
    static nint MemoryGrow(nint e, nint info)
    {
        return Do(e, info, a => Value(Get<Memory>(a[0]).Grow((long)Number(a[1]))));
    }

    [UnmanagedCallersOnly]
    static nint Detach(nint e, nint info)
    {
        return Do(e, info, a =>
        {
            detach(env, a[0]);
            return Undefined;
        });
    }

    // global(type as a character, mutable): its value stands in slot 0. It is made in the store of the first instance that takes it.
    [UnmanagedCallersOnly]
    static nint NewGlobal(nint e, nint info)
    {
        return Do(e, info, a =>
        {
            char type = (char)Number(a[0]);
            bool mutable = Number(a[1]) != 0;
            long value = slots[0];
            Global made = null;
            int id = 0;
            Func<Store, Extern> make = store =>
            {
                if (made == null)
                {
                    made = new Global(store, type, value, mutable);
                    things[id] = made;
                }
                return made;
            };
            id = Keep(make);
            return Value(id);
        });
    }

    [UnmanagedCallersOnly]
    static nint GetGlobal(nint e, nint info)
    {
        return Do(e, info, a =>
        {
            if (things[(int)Number(a[0])] is Global g)
            {
                slots[0] = g.Value;
                return Value(1);
            }
            return Value(0);
        });
    }

    [UnmanagedCallersOnly]
    static nint SetGlobal(nint e, nint info)
    {
        return Do(e, info, a =>
        {
            Get<Global>(a[0]).Value = slots[0];
            return Undefined;
        });
    }

    [UnmanagedCallersOnly]
    static nint TableLength(nint e, nint info)
    {
        return Do(e, info, a => Value(Get<Table>(a[0]).Length));
    }

    [UnmanagedCallersOnly]
    static nint TableGet(nint e, nint info)
    {
        return Do(e, info, a =>
        {
            Function f = Get<Table>(a[0])[(int)Number(a[1])];
            return Value(f == null ? "" : Keep(f) + " " + f.Signature);
        });
    }

    [UnmanagedCallersOnly]
    static nint Free(nint e, nint info)
    {
        return Do(e, info, a =>
        {
            int i = (int)Number(a[0]);
            things[i] = null;
            free.Push(i);
            return Undefined;
        });
    }

    // start(function that calls JavaScript's functions): the block of slots.
    [UnmanagedCallersOnly]
    static nint Start(nint e, nint info)
    {
        return Do(e, info, a =>
        {
            nint r;
            newReference(env, a[0], 1, &r);
            dispatch = r;
            nint buffer;
            newBuffer(env, slots, Slots * 8, null, 0, &buffer);
            return buffer;
        });
    }

    [UnmanagedCallersOnly(EntryPoint = "napi_register_module_v1")]
    static nint Register(nint e, nint exports)
    {
        env = e;
        things = new List<object> { null };
        free = new Stack<int>();
        slots = (long*)NativeMemory.AllocZeroed(Slots * 8);
        void Add(string name, delegate* unmanaged<nint, nint, nint> f)
        {
            fixed (byte* p = Encoding.UTF8.GetBytes(name + "\0"))
            {
                nint r;
                newFunction(e, p, (nuint)name.Length, f, 0, &r);
                setNamed(e, exports, p, r);
            }
        }
        Add("start", &Start);
        Add("module", &NewModule);
        Add("instance", &NewInstance);
        Add("call", &CallExport);
        Add("memory", &NewMemory);
        Add("buffer", &MemoryBuffer);
        Add("pages", &MemoryPages);
        Add("grow", &MemoryGrow);
        Add("detach", &Detach);
        Add("global", &NewGlobal);
        Add("getGlobal", &GetGlobal);
        Add("setGlobal", &SetGlobal);
        Add("tableLength", &TableLength);
        Add("tableGet", &TableGet);
        Add("free", &Free);
        return exports;
    }
}
