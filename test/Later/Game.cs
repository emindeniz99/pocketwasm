// The game of run.sh. It is built with Tiny before anybody has written what comes later, so nothing here may name a language or a kind of plugin. What it does have is what a team writes once: its own functions, and the parts of the core that a module can ask for.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using PocketWasm;
using PocketWasm.Scripts;

namespace LaterTests
{
    /// <summary>One plugin in the game.</summary>
    sealed class Game
    {
        readonly Store store = new Store(new Limits { Fuel = 20000000000, Bytes = 400 << 20 });
        readonly Services services;

        // Whom a plugin may ask, and who answers. In a game of Unity the component does it, with the field Servers.
        readonly WasiHttp http = new WasiHttp(new HttpRules { Hosts = new[] { "later.example" } }, (request, answer) =>
            answer(new WasiResponse { Status = 200, Body = Encoding.UTF8.GetBytes(request.Method + " " + request.Url) })
        );
        readonly StringBuilder said = new StringBuilder();
        readonly Stopwatch clock = Stopwatch.StartNew();

        // What still waits for the game, with the time when it goes on.
        readonly List<(double, Pending)> waits = new List<(double, Pending)>();
        readonly Instance plugin;
        int luck;

        /// <summary>What it printed, and what it gave.</summary>
        public string Said
        {
            get { return said.ToString(); }
        }

        /// <param name="between">Another module of the server that stands between the plugin and the game, or null.</param>
        /// <param name="files">The file system, which comes from the server too.</param>
        /// <param name="folder">Where the plugin may keep files.</param>
        /// <param name="asks">Whether it may ask servers. Without it the game is one that has no requests.</param>
        public Game(
            byte[] file,
            string name,
            byte[] between,
            byte[] files,
            string folder,
            string[] arguments,
            bool asks
        )
        {
            Directory.CreateDirectory(folder);
            services = new Services
            {
                Files = new Module(files),
                Folder = folder,
                Arguments = arguments,
                Write = (stream, bytes) => said.Append(Encoding.UTF8.GetString(bytes)),
                Sleep = (call, nanoseconds) => Later(call, nanoseconds / 1e6),
            };
            var imports = new Imports { MissingFunctionsTrap = true };
            services.AddTo(imports);
            if (asks)
                http.AddTo(imports);
            new Stacks(store).AddTo(imports);
            Lowered.AddTo(imports);
#if !WASM_NO_JOIN
            new Joiner { Imports = imports }.AddTo(imports);
#endif
            Own(imports);
            plugin = new Instance(new Module(file), imports, store);
            if (between != null)
                plugin.Link(
                    name,
                    new Instance(
                        new Module(between),
                        services.AddTo(new Imports().Add("env", "memory", plugin.Export("memory"))),
                        store
                    )
                );
            if (plugin.Export("_initialize") is Function)
                Call("_initialize");
        }

        void Later(Call call, double milliseconds)
        {
            waits.Add((clock.Elapsed.TotalMilliseconds + milliseconds, call.Later()));
        }

        // The game's own functions, under a name for modules and one for components. One without a signature takes numbers of 32 and of 64 bits.
        void Own(Imports imports)
        {
            foreach (string name in new[] { "game", "later:game/host@1.0.0" })
                imports
                    .Add(name, "luck", null, c => ++luck)
                    .Add(name, "say", null, c =>
                    {
                        said.Append(c.Int(0)).Append(' ');
                        return 0;
                    })
                    .Add(name, "give", "iii:", c =>
                    {
                        said.Append(c.Int(2)).Append(' ').Append(c.Text(0)).Append(' ');
                        return 0;
                    })
                    // An answer that takes its time, as from a server.
                    .Add(name, "ask", "i:i", c =>
                    {
                        Later(c, 2);
                        return 0;
                    });
        }

        public byte[] File(string name)
        {
            return services.ReadFile(name);
        }

        public void File(string name, byte[] bytes)
        {
            services.WriteFile(name, bytes);
        }

        /// <summary>Calls a function over many frames. A text among the arguments goes into the memory of the plugin as a place and a length.</summary>
        public long[] Call(string name, params object[] arguments)
        {
            var numbers = new List<long>();
            foreach (object one in arguments)
                if (one is string text)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(text);
                    int at = (int)plugin.Call("cabi_realloc", 0, 0, 1, bytes.Length);
                    plugin.Memory.Write(at, bytes);
                    numbers.Add(at);
                    numbers.Add(bytes.Length);
                }
                else
                    numbers.Add((long)one);
            Execution call = plugin.Begin(name, numbers.ToArray());
            // A frame has a million steps, and what waits gets its answer in the next one.
            int idle = 0;
            while (!call.Run(1000000))
                if (call.IsWaiting)
                {
                    http.Update();
                    if (!call.IsWaiting)
                        continue;
                    if (clock.Elapsed.TotalSeconds > 60)
                        throw new InvalidOperationException("it waits for nothing");
                    // The time until the next frame.
                    Thread.Sleep(1);
                    foreach ((double when, Pending one) in waits.ToArray())
                        if (when <= clock.Elapsed.TotalMilliseconds)
                        {
                            waits.Remove((when, one));
                            Answer(one);
                        }
                }
            return call.Results;
        }

        static void Answer(Pending one)
        {
            try
            {
                one.Done(42);
            }
            // The end of a sleep has no result.
            catch (WasmTrap)
            {
                one.Done();
            }
        }

        /// <summary>A text that the plugin gave as a place where another place and a length stand.</summary>
        public string Text(long at)
        {
            Memory m = plugin.Memory;
            return Encoding.UTF8.GetString(m.Read(m.ReadInt((int)at), m.ReadInt((int)at + 4)));
        }

        /// <summary>Runs a program and gives the number that it ends with.</summary>
        public long Run(string name)
        {
            try
            {
                long[] r = Call(name);
                return r.Length == 0 ? 0 : r[0];
            }
            catch (WasmTrap e) when (e.Kind == TrapKind.Exit)
            {
                return e.Code;
            }
            finally
            {
                Services.End(store);
            }
        }

        public void Close()
        {
            services.Close();
        }

        /// <summary>An event of tools/scripts, with the C# that a game with events has.</summary>
        public static string Event(byte[] file)
        {
            string answers = "";
            object question = null;
            var script = new JzScript(
                new Module(file),
                new Dictionary<string, Func<object[], object>>
                {
                    { "part", x => x[0] + "" == "answer" && x[1] + "" == "ok" ? 1.0 : 0.0 },
                    { "say", x => (answers += x[0] + "|" + x[1] + "|" + x[2]) + "!" },
                    {
                        "bytes",
                        x =>
                        {
                            double sum = 0;
                            foreach (byte b in (byte[])x[0])
                                sum += b;
                            return sum;
                        }
                    },
                    {
                        "ask",
                        x =>
                        {
                            question = x[1];
                            return null;
                        }
                    },
                }
            );
            script.Start();
            string got = script.Call("start", "{\"name\":\"Ada\",\"list\":[1,2,3.5]}", null) + "";
            script.Answer(question, "an answer");
            return got + " " + script.Call("hears");
        }
    }
}
