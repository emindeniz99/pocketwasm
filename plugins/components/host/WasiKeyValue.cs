// wasi:keyvalue for components: values that a program finds again the next time. The draft 0.2.0-draft2, github.com/WebAssembly/wasi-keyvalue at aa972c86, which can still change, and the one before it, 0.2.0-draft. Its interface watcher, which a program gives, is not used.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
#if !WASM_COMPONENTS
using PocketWasm.Converted;
#endif

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Components
{
    /// <summary>The values of one program. They stay in memory: when <see cref="HasChanged"/>, keep <see cref="Save"/> where the game keeps the player's other things, once in a while and not for each change.</summary>
    public sealed class WasiValues
    {
        // A value and its key. Each change makes a new one, and the old one lets go of its bytes: a program can hold any number of them.
        internal sealed class Entry
        {
            public string Key;
            public byte[] Value;
        }

        readonly Dictionary<string, Entry> all = new Dictionary<string, Entry>();
        long bytes;

        public int MaxKeys = 200,
            MaxBytes = 64000,
            LettersInKey = 200;

        /// <summary>The program may read and not write.</summary>
        public bool IsReadOnly;

        /// <summary>Since the last <see cref="Save"/>.</summary>
        public bool HasChanged { get; private set; }

        public int Count
        {
            get { return all.Count; }
        }

        /// <summary>A value, or null. Do not change the bytes.</summary>
        public byte[] Get(string key)
        {
            return Find(key)?.Value;
        }

        internal Entry Find(string key)
        {
            return all.TryGetValue(key, out Entry r) ? r : null;
        }

        /// <summary>Sets a value, or removes it with null. False when it has no room.</summary>
        public bool Set(string key, byte[] value)
        {
            Entry old = Find(key);
            if (value == null)
            {
                if (old == null)
                    return true;
                all.Remove(key);
                bytes -= Size(key, old.Value);
            }
            else
            {
                long now = bytes + Size(key, value) - (old == null ? 0 : Size(key, old.Value));
                if (key.Length > LettersInKey || now > MaxBytes || old == null && all.Count >= MaxKeys)
                    return false;
                all[key] = new Entry { Key = key, Value = value };
                bytes = now;
            }
            if (old != null)
                old.Value = null;
            HasChanged = true;
            return true;
        }

        static long Size(string key, byte[] value)
        {
            return 2L * key.Length + value.Length;
        }

        public string[] Keys()
        {
            var r = new string[all.Count];
            int i = 0;
            // The dictionary's own list of keys would add 4 KB to a game.
            foreach (KeyValuePair<string, Entry> one in all)
                r[i++] = one.Key;
            return r;
        }

        /// <summary>All of it as text, for a file or a server.</summary>
        public string Save()
        {
            var r = new StringBuilder();
            foreach (KeyValuePair<string, Entry> one in all)
                r.Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(one.Key)))
                    .Append(' ')
                    .Append(Convert.ToBase64String(one.Value.Value))
                    .Append('\n');
            HasChanged = false;
            return r.ToString();
        }

        /// <summary>What <see cref="Save"/> gave, in place of what is here. False when the text is damaged or has more than the limits allow: then nothing changes.</summary>
        public bool Load(string text)
        {
            var read = new WasiValues
            {
                MaxKeys = MaxKeys,
                MaxBytes = MaxBytes,
                LettersInKey = LettersInKey,
            };
            try
            {
                foreach (string line in text.Split('\n'))
                {
                    if (line.Length == 0)
                        continue;
                    int blank = line.IndexOf(' ');
                    if (
                        blank < 0
                        || !read.Set(
                            Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(0, blank))),
                            Convert.FromBase64String(line.Substring(blank + 1))
                        )
                    )
                        return false;
                }
            }
            catch (FormatException)
            {
                return false;
            }
            all.Clear();
            foreach (KeyValuePair<string, Entry> one in read.all)
                all.Add(one.Key, one.Value);
            bytes = read.bytes;
            HasChanged = false;
            return true;
        }
    }

    public static class WasiKeyValue
    {
        // What a program saw of a value, and may change when it is still so. Null for a key that had none.
        sealed class Seen
        {
            public WasiValues Of;
            public string Key;
            public WasiValues.Entry Value;
        }

        static object Other(string why)
        {
            return Case.Error(new Case("other", why));
        }

        // Null when it is done, or the error.
        static object Put(WasiValues of, string key, byte[] value)
        {
            if (of.IsReadOnly)
                return Case.Error(new Case("access-denied"));
            return of.Set(key, value) ? null : Other("no room for this value");
        }

        /// <summary>Gives a program these stores, each by the name with which it opens it. Many programs open "default" or "".</summary>
        public static ComponentImports AddTo(ComponentImports imports, Dictionary<string, WasiValues> stores)
        {
            Add(imports, stores, "@0.2.0-draft2", false);
            Add(imports, stores, "@0.2.0-draft", true);
            return imports;
        }

        // isOld: the first draft, which published programs of 2025 ask for. Its numbers have no sign, get-many says nothing of a key that is not there, and it has no cas.
        static void Add(ComponentImports imports, Dictionary<string, WasiValues> stores, string version, bool isOld)
        {
            string store = "wasi:keyvalue/store" + version,
                atomics = "wasi:keyvalue/atomics" + version,
                batch = "wasi:keyvalue/batch" + version;
            // A component says itself what it gives, and nothing of the game runs in these functions: whatever goes wrong with a value is the component's.
            Action<string, string, Func<HostCall, object>> add = (where, name, function) =>
                imports.Add(where, name, c =>
                {
                    try
                    {
                        return function(c);
                    }
                    catch (Exception e) when (!(e is WasmTrap))
                    {
                        throw new WasmTrap(TrapKind.Trap, "wasi:keyvalue gets other values than its draft says", e);
                    }
                });
            imports.AddResource(store, "bucket").AddResource(atomics, "cas");
            add(store, "open", c =>
                stores.TryGetValue((string)c[0], out WasiValues one)
                    ? Case.Ok(one)
                    : Case.Error(new Case("no-such-store"))
            );
            add(store, "[method]bucket.get", c => Case.Ok(((WasiValues)c[0]).Get((string)c[1])));
            add(store, "[method]bucket.set", c => Put((WasiValues)c[0], (string)c[1], (byte[])c[2]) ?? Case.Ok(null));
            add(store, "[method]bucket.delete", c => Put((WasiValues)c[0], (string)c[1], null) ?? Case.Ok(null));
            add(store, "[method]bucket.exists", c => Case.Ok(((WasiValues)c[0]).Get((string)c[1]) != null));
            // All of them at once, so there is no cursor to go on from.
            add(store, "[method]bucket.list-keys", c =>
            {
                var of = (WasiValues)c[0];
                c.Spend(of.Count * 20L);
                return Case.Ok(new object[] { c[1] == null ? (object[])of.Keys() : new object[0], null });
            });

            // A number is its text, as in wasmtime.
            add(atomics, "increment", c =>
            {
                var of = (WasiValues)c[0];
                var key = (string)c[1];
                byte[] old = of.Get(key);
                string text = old == null ? "0" : Encoding.UTF8.GetString(old);
                CultureInfo all = CultureInfo.InvariantCulture;
                long number = 0;
                ulong large = 0;
                if (
                    isOld
                        ? !ulong.TryParse(text, NumberStyles.None, all, out large)
                        : !long.TryParse(text, NumberStyles.AllowLeadingSign, all, out number)
                )
                    return Other("this value is no number");
                object now = isOld ? unchecked(large + (ulong)c[2]) : (object)unchecked(number + (long)c[2]);
                return Put(of, key, Encoding.UTF8.GetBytes(Convert.ToString(now, all))) ?? Case.Ok(now);
            });
            // The key that stands in the store when there is one, for a program can hold any number of these too.
            Func<WasiValues, string, Seen> look = (of, key) =>
            {
                WasiValues.Entry one = of.Find(key);
                return new Seen
                {
                    Of = of,
                    Key = one == null ? key : one.Key,
                    Value = one,
                };
            };
            add(atomics, "[static]cas.new", c =>
            {
                var of = (WasiValues)c[0];
                var key = (string)c[1];
                return key.Length > of.LettersInKey ? Other("the key is too long") : Case.Ok(look(of, key));
            });
            // The value of now. When somebody changed it since, swap says so.
            add(atomics, "[method]cas.current", c => Case.Ok(((Seen)c[0]).Of.Get(((Seen)c[0]).Key)));
            add(atomics, "swap", c =>
            {
                var seen = (Seen)c[0];
                if (seen.Of.Find(seen.Key) != seen.Value)
                    return Case.Error(new Case("cas-failed", look(seen.Of, seen.Key)));
                return Put(seen.Of, seen.Key, (byte[])c[1]) is Case failed
                    ? Case.Error(new Case("store-error", failed.Value))
                    : Case.Ok(null);
            });

            add(batch, "get-many", c =>
            {
                var keys = (object[])c[1];
                var r = new object[keys.Length];
                for (int i = 0; i < r.Length; i++)
                {
                    byte[] one = ((WasiValues)c[0]).Get((string)keys[i]);
                    r[i] = isOld && one == null ? null : new object[] { keys[i], one };
                }
                return Case.Ok(r);
            });
            // Up to the first one that fails: those before it stay, as the draft allows.
            add(batch, "set-many", c =>
            {
                foreach (object[] one in (object[])c[1])
                    if (Put((WasiValues)c[0], (string)one[0], (byte[])one[1]) is object failed)
                        return failed;
                return Case.Ok(null);
            });
            add(batch, "delete-many", c =>
            {
                foreach (string key in (object[])c[1])
                    if (Put((WasiValues)c[0], key, null) is object failed)
                        return failed;
                return Case.Ok(null);
            });
        }
    }
}
