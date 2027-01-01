using System;
using System.Collections.Generic;
using System.Text;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Extism
{
    /// <summary>
    /// Runs a plugin that was made with one of the kits of Extism (extism.org): a function of it takes bytes and gives bytes. The kernel is Extism's own module of 3 KB, extism-runtime.wasm, which comes to the game as any other file; what stands here is the part that Extism's hosts have around it.
    /// <para>One plugin at a time runs; make one of these for each.</para>
    /// </summary>
    public sealed class ExtismPlugin
    {
        const string Env = "extism:host/env",
            User = "extism:host/user";

        /// <summary>What the plugin finds with config_get.</summary>
        public readonly Dictionary<string, string> Config = new Dictionary<string, string>();

        /// <summary>What the plugin keeps between two calls, by name. Save it with the game if the plugin should find it again.</summary>
        public readonly Dictionary<string, byte[]> Variables = new Dictionary<string, byte[]>();

        /// <summary>How many bytes the variables may have together, with 48 for each.</summary>
        public int MostVariables = 1 << 20;

        /// <summary>Gets lines for the log: 0 for trace, then debug, info, warnings and errors.</summary>
        public Action<int, string> Log;

        /// <summary>The least important lines that the plugin should send.</summary>
        public int LogLevel = 2;

        /// <summary>Does what a plugin asks of the network: gets the request as JSON (url, method, headers) and its body, and says status and body to the function that it is given, at once or later. Later only works for a call that <see cref="Begin"/> made. Without it there is no network.</summary>
        public Action<string, byte[], Action<int, byte[]>> Http;

        /// <summary>The plugin itself.</summary>
        public Instance Instance { get; private set; }

        readonly Store store;
        readonly Instance kernel;
        readonly Function alloc,
            free,
            length;
        readonly Imports imports;
        readonly Module plugin;
        int status;

        public ExtismPlugin(Module kernel, Module plugin, Limits limits = null)
        {
            this.plugin = plugin;
            store = new Store(limits);
            this.kernel = new Instance(kernel, null, store);
            alloc = this.kernel.Function("alloc");
            free = this.kernel.Function("free");
            length = this.kernel.Function("length");
            imports = new Imports { MissingFunctionsTrap = true };
            imports.Add(Env, this.kernel);
            imports.Add(Env, "config_get", "l:l", c =>
                Config.TryGetValue(Take(c.Long(0)), out string value) ? New(value) : 0
            );
            imports.Add(Env, "var_get", "l:l", c =>
            {
                string name = Take(c.Long(0));
                // On Mono a plugin knows which names the table puts in one place, and then this looks at each.
                c.Spend(Variables.Count);
                return Variables.TryGetValue(name, out byte[] value) ? New(value) : 0;
            });
            imports.Add(Env, "var_set", "ll:", c =>
            {
                string name = Take(c.Long(0));
                if (c.Long(1) == 0)
                {
                    Variables.Remove(name);
                    return 0;
                }
                byte[] value = Bytes(c.Long(1));
                free.Call(c.Long(1));
                long all = 48 + name.Length + value.Length;
                foreach (var one in Variables)
                    all += one.Key == name ? 0 : 48 + one.Key.Length + one.Value.Length;
                c.Spend(Variables.Count * 10L);
                if (all > MostVariables)
                    throw new WasmTrap(TrapKind.Limit, "the variables of the plugin are full");
                Variables[name] = value;
                return 0;
            });
            string[] levels = { "trace", "debug", "info", "warn", "error" };
            for (int i = 0; i < levels.Length; i++)
            {
                int level = i;
                imports.Add(Env, "log_" + levels[i], "l:", c =>
                {
                    string line = Take(c.Long(0));
                    if (level >= LogLevel)
                        Log?.Invoke(level, line);
                    return 0;
                });
            }
            imports.Add(Env, "get_log_level", ":i", c => LogLevel);
            imports.Add(Env, "http_status_code", ":i", c => status);
            imports.Add(Env, "http_headers", ":l", c => 0);
            imports.Add(Env, "http_request", "ll:l", Request);
        }

        /// <summary>Gives the plugin a function of the game, before the first call. The kits give texts and bytes as a number of 64 bits: <see cref="Text"/> and <see cref="Bytes"/> read them, <see cref="New(string)"/> makes them.</summary>
        public ExtismPlugin Add(string name, string signature, HostFunction function, string module = User)
        {
            imports.Add(module, name, signature, function);
            return this;
        }

        /// <summary>Calls a function of the plugin with a text and gives the text that it answers.</summary>
        public string Call(string name, string input)
        {
            return Encoding.UTF8.GetString(Call(name, Encoding.UTF8.GetBytes(input)));
        }

        /// <summary>Calls a function of the plugin. An error that the plugin reports is a <see cref="WasmTrap"/> with its text.</summary>
        public byte[] Call(string name, byte[] input)
        {
            Function function = Ready(name, input);
            long code;
            try
            {
                code = function.Call();
            }
            catch (WasmTrap e) when (e.Kind != TrapKind.Limit && Error() != null)
            {
                throw new WasmTrap(TrapKind.Exception, Error(), e);
            }
            return Answer(code);
        }

        /// <summary>The same over many frames: run it, then <see cref="Answer"/> gives what the plugin answered.</summary>
        public Execution Begin(string name, byte[] input)
        {
            return Ready(name, input).Begin();
        }

        /// <summary>What the plugin answered.</summary>
        /// <param name="code">What the function returned. The kits return something else than 0 after an error.</param>
        public byte[] Answer(long code)
        {
            string error = Error();
            if (error != null || code != 0)
                throw new WasmTrap(TrapKind.Exception, error ?? "the plugin ended with " + code, null, (int)code);
            return kernel.Memory.Read((int)kernel.Call("output_offset"), (int)kernel.Call("output_length")).ToArray();
        }

        Function Ready(string name, byte[] input)
        {
            if (Instance == null)
            {
                new Wasi
                {
                    Write = (stream, bytes) => Log?.Invoke(stream == 1 ? 2 : 4, Encoding.UTF8.GetString(bytes)),
                }.AddTo(imports, plugin);
                Instance = new Instance(plugin, imports, store);
                // A library of C, Go or JavaScript wants one of these first, one of Haskell the last.
                foreach (string one in new[] { "__wasm_call_ctors", "_initialize" })
                    if (Instance.Export(one) is Function start && start.Signature == ":")
                    {
                        start.Call();
                        break;
                    }
                if (Instance.Export("hs_init") is Function haskell)
                    haskell.Call(new long[haskell.Signature.IndexOf(':')]);
            }
            if (
                !(Instance.Export(name) is Function function)
                || function.Signature != ":i" && function.Signature != ":"
            )
                throw new WasmTrap(TrapKind.Unlinkable, "the plugin has no function " + name + " for Extism");
            // Forgets the texts of the last call.
            kernel.Call("reset");
            kernel.Call("input_set", New(input), input.Length);
            return function;
        }

        string Error()
        {
            long at = kernel.Call("error_get");
            return at == 0 ? null : Text(at);
        }

        // ---- what a number of 64 bits means

        /// <summary>The bytes that a number of the plugin stands for.</summary>
        public byte[] Bytes(long handle)
        {
            // The kernel knows how long it is, and says 0 for a place that it did not give out.
            int size = (int)length.Call(handle);
            store.Fuel -= size >> 2;
            return kernel.Memory.Read((int)handle, size).ToArray();
        }

        /// <summary>The text that a number of the plugin stands for.</summary>
        public string Text(long handle)
        {
            return Encoding.UTF8.GetString(Bytes(handle));
        }

        /// <summary>A number for bytes, to give to the plugin.</summary>
        public long New(byte[] bytes)
        {
            if (bytes.Length == 0)
                return 0;
            long at = alloc.Call(bytes.Length);
            if (at == 0)
                throw new WasmTrap(TrapKind.Limit, "no memory for the texts of the plugin");
            kernel.Memory.Write((int)at, bytes);
            return at;
        }

        /// <summary>A number for a text, to give to the plugin.</summary>
        public long New(string text)
        {
            return New(Encoding.UTF8.GetBytes(text));
        }

        // Names and lines of the log are the host's: the kits do not free them.
        string Take(long handle)
        {
            string text = Text(handle);
            free.Call(handle);
            return text;
        }

        long Request(Call c)
        {
            string request = Take(c.Long(0));
            byte[] body = c.Long(1) == 0 ? new byte[0] : Bytes(c.Long(1));
            if (c.Long(1) != 0)
                free.Call(c.Long(1));
            if (Http == null)
                throw new WasmTrap(TrapKind.Trap, "the game gives its plugins no network");
            Pending later = null;
            long answer = 0;
            bool done = false;
            status = 0;
            Http(request, body, (code, bytes) =>
            {
                status = code;
                answer = New(bytes);
                done = true;
                later?.Done(answer);
            });
            if (!done)
                later = c.Later();
            return answer;
        }
    }
}
