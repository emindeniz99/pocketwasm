// The start of an engine over many frames, with a library: what comes out is the same as at once, and nothing comes in between.
#if !WASM_BROWSER || !UNITY_WEBGL
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PocketWasm;
using static Tests.Checks;

namespace Tests
{
    static class Starts
    {
        static Instance New(Language l, ScriptHost s, long fuel = 2000000000)
        {
            var engine = new Instance(
                l.Module,
                Play.Imports(l, s),
                new Store(new Limits { Fuel = fuel, Bytes = 64 << 20 })
            );
            Play.Begin(engine);
            return engine;
        }

        // How many frames it takes.
        static int Go(ScriptHost s, Instance engine, string library, Action between = null)
        {
            int frames = 1;
            for (; !s.StartFor(engine, 0, library, "shop"); frames++)
            {
                between?.Invoke();
                if (frames > 100000)
                    throw new Exception("a start that does not end");
            }
            return frames;
        }

        public static void All(Language l)
        {
#if !WASM_NO_PAUSE
            // Every way over to C# and back, also answers of a method that called the engine: it fetches them in a second step, and a frame can end in between. With thousands of them some do.
            string library = l.Of(
                    "function own(x) { return x } var r = []; for (let i = 0; i < 400; i++) { const long = 'é'.repeat(i * 6); r.push(kinds.make('n' + long).name.length, kinds.find('Ada').name); try { kinds.pay(1e9) } catch (e) { r.push(e.message) } } { let n = 0; for (let i = 0; i < 5000; i++) n += Number(kinds.back2(i, [])); r.push(n) } console.log('ready')",
                    "function own(x) return x end r = {} for i = 0, 399 do local long = ('é'):rep(i * 6) r[#r + 1] = #kinds.make('n' .. long).name r[#r + 1] = kinds.find('Ada').name local ok, e = pcall(kinds.pay, 1e9) r[#r + 1] = e end n = 0 for i = 0, 4999 do n = n + tonumber(kinds.back2(i, {})) end r[#r + 1] = n print('ready')",
                    "def own(x): return x\nr = []\nfor i in range(400):\n  r += [len(kinds.make('n' + 'é' * (i * 6)).name), kinds.find('Ada').name]\n  try: kinds.pay(10 ** 9)\n  except GameError as e: r.append(str(e))\nr.append(sum([int(kinds.back2(i, [])) for i in range(5000)]))\nprint('ready')"
                ),
                all = l.Of("r.join()", "return table.concat(r, ',')", "','.join([str(x) for x in r])");
            string wanted = null;
            int objects = 0;
            foreach (bool many in new[] { false, true })
            {
                var kinds = new Kinds();
                kinds.Heroes.Add("Ada", new Hero { Name = "Ada" });
                ScriptHost s = new ScriptHost().Add(kinds);
                Instance engine = New(l, s);
                var printed = new List<string>();
                s.Printed += printed.Add;
                bool isIn = false;
                kinds.Back = n =>
                {
                    isIn = true;
                    s.Update();
                    Is(
                        !many || Fails(() => s.StartFor(engine, 1)) is InvalidOperationException,
                        l.Name + ", a start in itself"
                    );
                    // A method that the library calls can use what is there already.
                    return s.Call("own", n) + "";
                };
                if (many)
                {
                    int frames = Go(s, engine, library, () =>
                    {
                        s.Update();
                        Is(Fails(() => s.Run("")) is InvalidOperationException, l.Name + ", a script in the middle");
                        Is(Fails(s.Checkpoint) is InvalidOperationException, l.Name + ", Checkpoint in the middle");
                    });
                    Is(frames > 5, l.Name + ", a start in " + frames + " frames");
                }
                else
                {
                    s.Start(engine);
                    s.Run(library);
                }
                Same(string.Join("|", printed) + isIn, "readyTrue", l.Name + ", the library ran once");
                string got = s.Run(all) + "";
                Same(got, wanted ?? got, l.Name + ", a library over many frames");
                wanted = got;
                engine.Call("guest_collect");
                Same(s.Objects, many ? objects : s.Objects, l.Name + ", its objects");
                objects = s.Objects;
            }
            Wrong(l);
            NextFrame(l);
#endif
            StoppedAtOnce(l);
            Kept(l);
#if !WASM_NO_SNAPSHOTS
            Started(l);
#endif
        }

        // Three steps are too few for the first call into the engine, guest_room. Nothing of the engine has started then, so no script may go into it, and the host is free.
        static void StoppedAtOnce(Language l)
        {
            foreach (bool many in new[] { false, true })
            {
#if WASM_NO_PAUSE
                if (many)
                    continue;
#endif
                var limits = new Limits { Fuel = 2000000000, Bytes = 64 << 20 };
                var scripts = new ScriptHost().Add(new Kinds());
                Func<Instance> made = () =>
                {
                    limits.Fuel = 2000000000;
                    var engine = new Instance(l.Module, Play.Imports(l, scripts), new Store(limits));
                    Play.Begin(engine);
                    return engine;
                };
                Instance first = made();
                limits.Fuel = 3;
                Traps(
                    TrapKind.Limit,
                    "out of fuel",
                    () =>
                    {
#if !WASM_NO_PAUSE
                        if (many)
                            scripts.StartFor(first, 1);
                        else
#endif
                        scripts.Start(first);
                    },
                    l.Name + ", a start with 3 steps, over many frames: " + many
                );
                limits.Fuel = 2000000000;
                Same(
                    Fails(() => scripts.Run(""))?.Message,
                    "the engine has not started: call Start or StartRestored",
                    l.Name + ", a script behind a start that was stopped at once"
                );
                scripts.Start(made());
                Same(
                    scripts.Run(l.Of("6 * 7", "return 6 * 7", "6 * 7")) + "",
                    "42",
                    l.Name + ", another engine behind it"
                );
            }
        }

#if !WASM_NO_SNAPSHOTS
        // A server sends an engine that has started already, and an app that knows only Start takes it. The file of tools/started stands where a state stands: its own test has such files.
        static void Started(Language l)
        {
            string gold = l.Of("gold", "return gold", "gold");
            var first = new ScriptHost().Add(new Kinds());
            Instance engine = New(l, first);
            first.Start(engine);
            first.Run(l.Of("var gold = 7", "gold = 7", "gold = 7"));
            byte[] state = engine.Save();
            Func<ScriptHost, Instance> again = s =>
                Instance.FromState(
                    state,
                    l.Module,
                    Play.Imports(l, s),
                    new Store(new Limits { Fuel = 2000000000, Bytes = 64 << 20 })
                );
            var scripts = new ScriptHost().Add(new Kinds());
            scripts.Start(again(scripts));
            Same(scripts.Run(gold) + "", "7", l.Name + ", Start with an engine that has started");
            scripts.Checkpoint();
            Same(
                scripts.Run(l.Of("kinds.make('Ada').name", "return kinds.make('Ada').name", "kinds.make('Ada').name"))
                    + "",
                "Ada",
                l.Name + ", the game's functions there"
            );
#if !WASM_NO_PAUSE
            scripts = new ScriptHost().Add(new Kinds());
            Go(scripts, again(scripts), null);
            Same(scripts.Run(gold) + "", "7", l.Name + ", StartFor with an engine that has started");
            scripts = new ScriptHost().Add(new Kinds());
            Go(scripts, again(scripts), l.Of("gold += 1", "gold = gold + 1", "gold += 1"));
            Same(scripts.Run(gold) + "", "8", l.Name + ", its library runs, once");
#endif
            // Its scripts would call the wrong members. The host takes a new engine behind that.
            foreach (bool many in new[] { false, true })
            {
#if WASM_NO_PAUSE
                if (many)
                    continue;
#endif
                scripts = new ScriptHost();
                Instance old = again(scripts);
                Exception e = Fails(() =>
                {
#if !WASM_NO_PAUSE
                    if (many)
                        scripts.StartFor(old, 1);
                    else
#endif
                    scripts.Start(old);
                });
                Is(
                    e is WasmTrap && e.Message.Contains("started for another version of the game"),
                    l.Name + ", an engine that was started for other classes: " + e
                );
                scripts.Start(New(l, scripts));
                Same(scripts.Run(l.Of("1", "return 1", "1")) + "", "1", l.Name + ", a new engine behind it");
            }
        }
#endif

#if !WASM_NO_PAUSE
        static void Wrong(Language l)
        {
            string endless = l.Of("for (;;);", "while true do end", "while True: pass"),
                one = l.Of("1", "return 1", "1");
            // All frames together have the steps of one call. No script runs in an engine that was stopped so.
            ScriptHost s = new ScriptHost();
            Instance engine = New(l, s, 40000000);
            var e = Fails(() => Go(s, engine, endless)) as ScriptError;
            Is(e != null && e.InnerException is WasmTrap, l.Name + ", a library without an end: " + e);
            Is(Fails(() => s.Run(one)) is ScriptError, l.Name + ", a script after it");
            s = new ScriptHost();
            engine = New(l, s, 50000);
            // Python comes started.
            Is(
                l.Name == "Python" || Fails(() => Go(s, engine, null)) is WasmTrap,
                l.Name + ", a start with too few steps"
            );
            Is(l.Name == "Python" || Fails(() => s.Run(one)) is ScriptError, l.Name + ", a script after that");
            // A mistake in the library is one of that script alone.
            s = new ScriptHost();
            engine = New(l, s);
            e = Fails(() => Go(s, engine, "nobody()")) as ScriptError;
            Is(e != null && e.Message.StartsWith("shop:1"), l.Name + ", a mistake in a library: " + e);
            Same(s.Run(one) + "", "1", l.Name + ", a script behind it");
            Is(Fails(() => s.StartFor(engine, 1)) is InvalidOperationException, l.Name + ", a second start");
            // The game loads its component anew in the middle of a start: the other engine is refused as it is behind one, and the first one goes on.
            s = new ScriptHost();
            engine = New(l, s);
            Instance another = New(l, s);
            bool isDone = s.StartFor(engine, 0, one, "shop");
            Is(
                Fails(() => s.StartFor(another, 0, one, "shop")) is InvalidOperationException,
                l.Name + ", another engine in the middle of a start"
            );
            if (!isDone)
                Go(s, engine, one);
            Same(s.Run(one) + "", "1", l.Name + ", the first engine goes on");
            // What a listener throws does not go through the engine.
            s = new ScriptHost();
            engine = New(l, s);
            s.Printed += x => throw new InvalidOperationException("the listener");
            Same(
                Fails(() => Go(s, engine, l.Of("console.log(1)", "print(1)", "print(1)")))?.Message,
                "the listener",
                l.Name + ", an exception of a listener"
            );
            Same(s.Run(one) + "", "1", l.Name + ", a script behind that");
        }

        // The page about scripts: a script that does much stops by itself.
        static void NextFrame(Language l)
        {
            var play = new Play(l);
            play.Scripts.Run(
                l.Of(
                    "async function count() { for (let i = 1; i <= 300; i++) if (i % 100 == 0) { console.log(i); await kinds.ask('next frame', []) } console.log('done') }",
                    "function count() for i = 1, 300 do if i % 100 == 0 then print(i) kinds.ask('next frame', {}) end end print('done') end",
                    "async def count():\n  for i in range(1, 301):\n    if i % 100 == 0:\n      print(i)\n      await kinds.ask('next frame', [])\n  print('done')"
                )
            );
            play.Scripts.Call("count");
            string said = "";
            for (int frame = 0; frame < 5; frame++)
            {
                said += string.Join(" ", play.Printed) + "|";
                play.Printed.Clear();
                foreach (TaskCompletionSource<int?> one in play.Kinds.Asked)
                    one.TrySetResult(1);
                play.Scripts.Update();
            }
            Same(said, "100|200|300|done||", l.Name + ", a script that waits for the next frame");
        }
#endif

        // A saved start in halves: another thread reads the file, and the first start goes on over many frames until it is saved.
        static void Kept(Language l)
        {
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START && !WASM_NO_PAUSE
            string folder = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "kept-" + Guid.NewGuid().ToString("N")
            );
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                foreach (string what in new[] { "first", "again", "again, not prepared", "refused", "again" })
                {
                    string name = l.Name + ", a start in halves, " + what;
                    ScriptHost s = new ScriptHost().Add(new Kinds());
                    Imports imports = Play.Imports(l, s);
                    var saved = new SavedStart(folder + "/engine", 1);
                    Func<Store> store = () => new Store(new Limits { Fuel = 2000000000 });
                    if (!what.Contains("not prepared"))
                        Task.Run(() => saved.Preload(l.Module, imports, store)).Wait();
                    int looks = 0;
                    Instance engine = saved.Restore(l.Module, imports, store, x =>
                    {
                        looks++;
                        s.StartRestored(x);
                        if (what == "refused")
                            throw new WasmTrap(TrapKind.Unlinkable, "of another day");
                    });
                    Is(
                        engine != null == what.StartsWith("again") && saved.WasRestored == (engine != null),
                        name + ": " + (engine != null)
                    );
                    Same(looks, what == "first" ? 0 : 1, name + ", who looked at it");
                    if (engine == null)
                    {
                        engine = new Instance(l.Module, imports, store());
                        Play.Begin(engine);
                        Go(s, engine, l.Of("var gold = 7", "gold = 7", "gold = 7"));
                        saved.Save(engine);
                        Is(saved.SaveError == null, name + ", saved: " + saved.SaveError);
                    }
                    Same(s.Run(l.Of("gold", "return gold", "gold")) + "", "7", name + ", the library");
                }
            }
            finally
            {
                System.IO.Directory.Delete(folder, true);
            }
#endif
        }
    }
}
#endif
