using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace PocketWasm
{
    /// <summary>A function of C# for modules. It returns the first result, or 0 when there is none; floating point as <see cref="Bits"/>.</summary>
    public delegate long HostFunction(Call call);

    /// <summary>What a function of C# sees of the call. It is valid until the function returns.</summary>
    public readonly partial struct Call
    {
        readonly Store store;
        readonly FuncType type;
        readonly int at;

        /// <summary>The instance that called, or null when C# did.</summary>
        public readonly Instance Caller;

        internal Call(Store store, Instance caller, FuncType type, int at)
        {
            this.store = store;
            Caller = caller;
            this.type = type;
            this.at = at;
            store.Drops(0);
        }

        // The module says how many there are when the import was added without a signature.
        long Argument(int i)
        {
            if ((uint)i >= (uint)type.Params.Length)
                Fail.Trap("the module gives a C# function fewer arguments than it needs");
            return store.Stack[at + i];
        }

        public int Int(int i)
        {
            return (int)Argument(i);
        }

        public long Long(int i)
        {
            return Argument(i);
        }

        public float Float(int i)
        {
            return Bits.Float(Argument(i));
        }

        public double Double(int i)
        {
            return Bits.Double(Argument(i));
        }

        /// <summary>The memory of the caller. When it has none, or C# is the caller, a memory of 0 bytes: whatever the module names in it ends in a <see cref="WasmTrap"/>.</summary>
        public Memory Memory
        {
            get { return Caller != null ? Caller.Main : store.NoMemory; }
        }

        /// <summary>Bytes in the memory of the caller: the arguments i and i + 1 are their place and how many they are. Use them before anything writes there. To write: <c>Memory.Write(Int(i), bytes)</c>. They can be a copy, because the memory lies in pieces. So they cost some fuel for their length, and a copy that does not fit beside what the store holds is a <see cref="TrapKind.Limit"/>.</summary>
        public ReadOnlySpan<byte> Bytes(int i)
        {
            int at = Int(i),
                length = Int(i + 1);
            Memory.Check(at, length);
            store.Spend((uint)length >> 4);
            return Memory.Read(at, length);
        }

        /// <summary>Takes fuel for work of the C# function whose size the module chose, about one for four bytes. Without it a module can make C# work for nothing.</summary>
        public void Spend(long steps)
        {
            // A length of the module that is more than 2^31. It would give the module fuel, and no array is so long.
            if (steps < 0)
                Fail.Trap("a length below zero");
            store.Spend(steps);
        }

        /// <summary>Text in the memory of the caller: the arguments i and i + 1 are its place and its length. It costs fuel for its length, and has to fit beside what the store holds.</summary>
        public string Text(int i)
        {
            ReadOnlySpan<byte> bytes = Bytes(i);
            store.Spend(bytes.Length >> 2);
            // Two bytes for a letter, beside the copy.
            store.Fits(bytes.Length * 3L);
            store.Drops(bytes.Length * 3L);
            return Encoding.UTF8.GetString(bytes);
        }

#if !WASM_NO_PAUSE
        /// <summary>
        /// Says that the result comes later: what the function returns does not count then, the module stops, and <see cref="Execution.Run"/> returns. Keep what this gives, and give it the result with <see cref="Pending.Done"/>.
        /// Read the arguments before, because a <see cref="Call"/> ends with the function. Only for calls that began with <see cref="Function.Begin"/>.
        /// </summary>
        public Pending Later()
        {
            return store.Wait(type, at);
        }

        // Waits for so many nanoseconds, where the call can wait.
        internal void Sleep(long time)
        {
            if (time > 0 && store.CanStop)
                Later().Ends = Stopwatch.GetTimestamp() + (long)(Math.Min(time / 1e9, 1e6) * Stopwatch.Frequency);
        }
#endif

        /// <summary>Gives a second or later result. Read the arguments before.</summary>
        public void SetResult(int i, long value)
        {
            if ((uint)i >= (uint)type.Results.Length)
                Fail.Trap("the module takes fewer results than a C# function gives");
            if (!Bits.Fits(value, type.Results[i]))
                Bits.TooLarge(value);
            store.Stack[at + i] = value;
        }
    }

    /// <summary>What a module may import.</summary>
    public sealed class Imports
    {
        // Nobody changes one: a copy of the imports has the same ones.
        sealed class Host
        {
            public readonly FuncType Type;
            public readonly HostFunction Function;

            public Host(FuncType type, HostFunction function)
            {
                Type = type;
                Function = function;
            }
        }

        readonly Dictionary<string, object> items = new Dictionary<string, object>(NameHash.Compare);

        /// <summary>With this a function that nobody gives is no error until the module calls it. Without it that holds for the functions that a module asks for: docs/doors.md.</summary>
        public bool MissingFunctionsTrap;

        public Imports() { }

#if WASM_GUESTS && (!WASM_NO_GUEST_PLUGINS || WASM_COMPILED)
        // What a class with [Guest] or a ScriptHost looks at in a module that takes its functions.
        internal Action<Module> Looks;
#endif

#if !WASM_NO_JOIN || !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        /// <summary>A copy: what one of the two gets later, the other one does not have.</summary>
        public Imports(Imports other)
        {
            if (other == null)
                return;
            foreach (var one in other.items)
                items.Add(one.Key, one.Value);
            MissingFunctionsTrap = other.MissingFunctionsTrap;
#if WASM_GUESTS && (!WASM_NO_GUEST_PLUGINS || WASM_COMPILED)
            Looks = other.Looks;
#endif
        }
#endif

        // A zero byte cannot make two names one: each name comes with the length of the first.
        static string Key(string module, string name)
        {
            return module.Length + ":" + module + name;
        }

        /// <summary>Gives a function of C#.</summary>
        /// <param name="signature">Parameters and results, such as "id:l": i, l, f and d for 32 and 64 bits, float and double; r and e for references to functions and numbers that C# gives out, where 0 is null. Null: whatever the module says; as a reference it can then give only 0 and what <c>Store.Reference</c> gave.</param>
        public Imports Add(string module, string name, string signature, HostFunction function)
        {
            Fail.IfNull(function, nameof(function));
            items[Key(module, name)] = new Host(signature == null ? null : Letters.Parse(signature), function);
            return this;
        }

        /// <summary>
        /// Every function of this module that nobody gives answers with <see cref="NotThere"/>, and is no error: a plugin of a later day tries a function, and takes another way when the app is too old for it.
        /// <see cref="Services"/> says this for its own.
        /// </summary>
        public Imports AddUnknown(string module)
        {
            items["?" + module] = this;
            return this;
        }

        /// <summary>What a function answers that this app does not have: "function not supported" of WASI. One that is there never gives it.</summary>
        public const int NotThere = -52;

        /// <summary>Gives an export of another instance, or something made in C#.</summary>
        public Imports Add(string module, string name, Extern item)
        {
            Fail.IfNull(item, nameof(item));
            items[Key(module, name)] = item;
            return this;
        }

        /// <summary>Gives all exports of an instance.</summary>
        public Imports Add(string module, Instance instance)
        {
            foreach (Item one in instance.Module.Exports)
                Add(module, one.Name, instance.Export(one.Name));
            return this;
        }

#if !WASM_NO_WASI || WASM_GUESTS && !WASM_NO_GUEST_PLUGINS
        internal bool Has(string module, string name)
        {
            return items.ContainsKey(Key(module, name));
        }
#endif

        /// <summary>Whether a module that wants this function would start with these imports. So also with <see cref="MissingFunctionsTrap"/> or <see cref="AddUnknown"/>, though nobody gives the function then. A game can look before it loads one: a plan of a server says what each plugin wants (samples/live-game). What <see cref="Services"/> and the like add only when a module starts is not known here; <see cref="Module.Parts"/> names it.</summary>
        /// <param name="signature">As for <see cref="Add(string, string, string, HostFunction)"/>. Null: with any.</param>
        public bool CanImport(string module, string name, string signature = null)
        {
            if (!items.TryGetValue(Key(module, name), out object found))
                return MissingFunctionsTrap
#if WASM_GUESTS && !WASM_NO_GUEST_PLUGINS
                    || module == "guest" && name == "again"
#endif
                    || items.ContainsKey("?" + module);
            FuncType type = found is Host host ? host.Type : (found as Function)?.Type;
            // A memory, a table or a global of this name is no function.
            if (type == null && !(found is Host))
                return false;
            return signature == null || type == null || Letters.Show(type) == signature;
        }

#if !WASM_NO_LOADER && !WASM_NO_URL
        /// <summary>Puts another function in the place of each one of C# that was given until now: samples/live-game writes down the last calls of a plugin so. change gets module, name and the type, such as "ii:i" or null for any, and then the function.</summary>
        public void Each(Func<string[], HostFunction, HostFunction> change)
        {
            // change may give something itself, and a copy of these imports keeps what it has. A list of the pairs, or Keys, would bring 10 KB of code of .NET into the app.
            var keys = new List<string>();
            foreach (var one in items)
                keys.Add(one.Key);
            foreach (string key in keys)
                if (items[key] is Host host)
                {
                    // Key made it: 4:gamepay.
                    int length = 0,
                        colon = 0;
                    while (key[colon] != ':')
                        length = length * 10 + key[colon++] - '0';
                    HostFunction next = change(
                        new[]
                        {
                            key.Substring(colon + 1, length),
                            key.Substring(colon + 1 + length),
                            host.Type == null ? null : Letters.Show(host.Type),
                        },
                        host.Function
                    );
                    Fail.IfNull(next, nameof(change));
                    items[key] = new Host(host.Type, next);
                }
        }
#endif

        // ---- what a module asks: docs/doors.md. Apps have this for years, so the form stays

        // What an import asks for, or null when it is no question. "HAS-gift" asks for "gift": HAS- before the name, whatever it is. A .wit file has no such name for a method, so "[static]hero.HAS-fly" asks for "[method]hero.fly" too.
        // So each language can ask that makes its functions of a .wit file, and no class with [Guest] makes a name with large letters. With another type it is a question of a later day, and like any function that is not here.
        static string Asked(Item one)
        {
            string name = one.Name;
            bool isMethod = name.StartsWith("[static]", StringComparison.Ordinal);
            int at = isMethod ? name.IndexOf('.') + 1 : 0;
            if (string.CompareOrdinal(name, at, "HAS-", 0, 4) != 0 || one.Function?.Key != ":\x7F")
                return null;
            name = name.Remove(at, 4);
            return Key(one.Module, isMethod ? "[method]" + name.Substring(8) : name);
        }

        // made: whether it is a new function for this instance alone. all: what else the module imports, with its questions.
        internal Extern Find(Store store, Item wanted, Item[] all, out bool made)
        {
            made = true;
            string key = Key(wanted.Module, wanted.Name);
            items.TryGetValue(key, out object found);
            if (
                found is Host host
                && wanted.Kind == ExternKind.Function
                && (host.Type ?? wanted.Function).Key == wanted.Function.Key
            )
                return new Function(store, store.Intern(wanted.Function), null, host.Function)
                {
                    Loose = host.Type == null,
                };
            // Only now: with this text and the object for the function below, each import of an event cost 300 bytes.
            string name = wanted.Module + "." + wanted.Name;
            if (found is Extern item)
            {
                if (item.Store != store)
                    Fail.Unlinkable("the import is of another store: " + name);
                made = false;
                if (item.Kind == wanted.Kind && item.Fits(wanted))
                    return item;
            }
#if WASM_GUESTS && !WASM_NO_GUEST_PLUGINS
            // What guest.kt asks for the words of an exception.
            else if (found == null && name == "guest.again" && wanted.Kind == ExternKind.Function)
                return new Function(
                    store,
                    store.Intern(wanted.Function),
                    null,
#if !WASM_NO_EXCEPTIONS
                    wanted.Function.Params.Length == 0 ? Store.Again :
#endif
                        Store.Told
                );
#endif
            else if (found == null && wanted.Kind == ExternKind.Function)
            {
                string its = Asked(wanted);
                // The answer of what stands in its place, or 2: a trap, and 3: the module needs it. One function for all, for each costs IL2CPP some 200 bytes.
                int says =
                    its != null ? (items.ContainsKey(its) ? 1 : 0)
                    : items.ContainsKey("?" + wanted.Module) ? NotThere
                    : MissingFunctionsTrap ? 2
                    : 3;
                if (says == 3)
                {
                    // What a module asks for may be missing. What it calls and never asks for, it needs.
                    // But a method of a class that is not here nobody can call, for nobody can have such an object: who asks for what gives it has asked enough.
                    const string drop = "[resource-drop]";
                    string of = wanted.Name.Split('.')[0];
                    if (of.StartsWith("[method]", StringComparison.Ordinal))
                        of = drop + of.Substring(8);
                    bool isOfNobody =
                        of.StartsWith(drop, StringComparison.Ordinal) && !items.ContainsKey(Key(wanted.Module, of));
                    // For each function that is missing. A list of the questions, made once, was no smaller.
                    foreach (Item one in all)
                    {
                        // The names too, for they are copied: a name can have as many letters as the file.
                        store.Spend(16L + one.Module.Length + one.Name.Length);
                        its = Asked(one);
                        if (its != null && (isOfNobody || its == key))
                            says = 2;
                    }
                }
                if (says < 3)
                    return new Function(store, store.Intern(wanted.Function), null, call =>
                    {
                        if (says == 2)
                            Fail.Trap("nothing gives the function " + name + ". A plugin can ask for it first");
                        return says;
                    });
            }
            Fail.Unlinkable(
                (found == null ? "unknown import: " : "incompatible import type: ")
                    + name
                    + (
                        wanted.Module == "wasi_snapshot_preview1" ? ". This is WASI: take the class Wasi or Services"
#if WASM_GUESTS
                        : wanted.Module.StartsWith("guest:", StringComparison.Ordinal)
                            ? ". A class of the game with [Guest] gives it, with AddTo. If it did, the plugin is for another version of the class"
                        : wanted.Module.StartsWith("guest", StringComparison.Ordinal)
                            ? ". A ScriptHost gives it, with AddTo. If it did, the engine is for another version of this package"
#endif
                        : wanted.Kind == ExternKind.Function
                            ? ". Imports.Add has to give it as \"" + Letters.Show(wanted.Function) + "\""
                        : ""
                    )
            );
            return null;
        }
    }
}
