// The class Kinds for compiled guests: rust/src/lib.rs and c/guest.c with what wit-bindgen makes, and lies.wat, which is made by hand.
using System;
using System.Collections.Generic;
using System.IO;
using PocketWasm;
using static Tests.Checks;

namespace Tests
{
    static class Compiled
    {
        // partner.wat, which can live in the store of somebody else.
        public static PocketWasm.Module Partner;

#if !WASM_NO_GUEST_PLUGINS
        static Kinds New()
        {
            var kinds = new Kinds();
            kinds.Heroes.Add("Ada", new Hero { Name = "Ada" });
            kinds.Heroes.Add("Boss", new Boss { Name = "Boss" });
            return kinds;
        }

        public static Instance Start(byte[] file, Kinds kinds, GuestHost host = null, Limits limits = null)
        {
            var module = new Module(file);
            // Kotlin asks for the start of its hashes, and has a main.
            Imports imports = kinds.AddTo(new Imports(), host);
#if !WASM_NO_WASI
            new Wasi().AddTo(imports, module);
#elif !WASM_NO_SERVICES
            // plugins/languages/alone has put WASI into the plugin, and that asks this class.
            new Services().AddTo(imports);
#endif
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            Lowered.AddTo(imports);
#endif
            var guest = new Instance(module, imports, new Store(limits));
            if (guest.Export("_start") != null)
                guest.Call("_start");
            return guest;
        }

        public static void Good(string name, byte[] file)
        {
            Kinds kinds = New();
            var host = new GuestHost();
            Instance guest = Start(file, kinds, host);
            foreach (string part in new[] { "values", "members", "objects", "now" })
                Same(guest.Call(part), 0L, name + ", the line of the check in " + part);
            Same(kinds.Gold, 30.0, name + ", gold");
            Same(string.Join("|", kinds.Log), "from " + name, name + ", what it said");
            Same(host.Objects, 0, name + ", objects that stay");

            // More than it may hold at a time.
            host.MaxObjects = 5;
            guest.Call("forget", 100);
            Same(kinds.Count, 101, name + ", objects made");
            Same(host.Objects, 0, name + ", objects that stay after 100");
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            // Mono and IL2CPP look at the stack without knowing its types, so the last one can live a little longer there.
            if (Environment.Version.Major >= 5)
                Is(!kinds.Made.IsAlive, name + ", C# still holds an object that the guest dropped");

            // An exception of the game passes the module.
            Is(Fails(() => guest.Call("broken")) is InvalidOperationException, name + ", an exception of the game");
            Exception e = Fails(() => guest.Call("nothing"));
            Is(
                e is InvalidOperationException && e.Message.Contains("null"),
                name + ", a null where the type has none: " + e
            );
        }

        // What the first plugin holds, the second one could reach by its number.
        public static void Second(byte[] file)
        {
            Kinds kinds = New();
            var host = new GuestHost();
            Imports imports = kinds.AddTo(new Imports(), host);
            var module = new Module(file);
            Same(new Instance(module, imports).Call("objects"), 0L, "the first plugin of a host");
            Exception e = Fails(() => new Instance(module, imports).Call("objects"));
            Is(
                e is InvalidOperationException && e.Message.Contains("GuestHost for each instance"),
                "a second plugin with the host of the first: " + e
            );
            e = Fails(() => kinds.AddTo(new Imports(), host));
            Is(
                e is InvalidOperationException && e.Message.Contains("GuestHost for each instance"),
                "the host of the first for new imports: " + e
            );
        }

        // Its trap is an error like others for the plugin that asked, also in one store.
        public static void Partners(byte[] file)
        {
            foreach (bool one in new[] { false, true })
            {
                Kinds kinds = New();
                Instance guest = Start(file, kinds);
                var partner = new Instance(
                    Partner,
                    new Imports().Add("partner", "ask", ":", c => 0),
                    one ? guest.Store : new Store()
                );
                bool asked = false;
                kinds.Paying = () =>
                {
                    asked = true;
                    partner.Call("trap");
                };
                // The check gives the line where it went wrong: the plugin has the error, and has not ended.
                object line = null;
                Exception e = Fails(() => line = guest.Call("members"));
                Is(
                    asked && e == null && !Equals(line, 0L),
                    "the trap of a partner, one store " + one + ": line " + line + ", " + e
                );
                Same(guest.Call("values"), 0L, "the plugin after the trap of its partner, one store " + one);
            }
        }

        public static void Waits(string name, byte[] file)
        {
            Kinds kinds = New();
            var host = new GuestHost();
            Instance guest = Start(file, kinds, host);
            Traps(TrapKind.Trap, "Begin", () => guest.Call("wait"), name + ", waiting in a plain call");
            kinds.Asked.Clear();
            kinds.Log.Clear();
            Execution run = guest.Begin("wait");
            Is(!run.Run(1000000) && run.IsWaiting && host.IsWaiting, name + ", it waits");
            host.Update();
            Is(!run.Run(1000000), name + ", it still waits");
            // Another thread ends the task, but the guest hears of it in Update.
#if UNITY_WEBGL
            // A page has no other one.
            kinds.Asked[0].SetResult(1);
#else
            System.Threading.Tasks.Task.Run(() => kinds.Asked[0].SetResult(1)).Wait();
#endif
            Is(!run.Run(1000000), name + ", it waits for Update");
            host.Update();
            Is(!run.Run(1000000) && kinds.Asked.Count == 2, name + ", the second question");
            kinds.Asked[1].SetResult(null);
            kinds.Text2.SetResult("a page");
            for (int i = 0; i < 1000 && !run.Run(1000000); i++)
            {
                Kinds.Frame();
                host.Update();
            }
            Same(run.IsDone ? run.Result : -1, 0L, name + ", the line of the check after waiting");
            Same(string.Join("|", kinds.Log), "Buy?: yes/no|Sure?: ", name + ", what it asked");
            Exception e = Fails(() => guest.Begin("wait_bad").Run(1000000));
            Is(e is InvalidOperationException && e.Message == "no such page", name + ", a task that failed: " + e);
        }

        // The answer of one call lies in the plugin, and others take room there before the first one goes on.
        public static void Kept(string name, byte[] file)
        {
            Kinds kinds = New();
            var host = new GuestHost();
            Instance guest = Start(file, kinds, host);
            guest.Call("texts", 2);
            Execution first = guest.Begin("later");
            Is(!first.Run(1000000) && first.IsWaiting, name + ", a text that comes later");
            guest.Call("texts", 2);
            kinds.Text2.SetResult("a page, and nobody writes over it");
            host.Update();
            guest.Call("texts", 3);
            guest.Call("things", 3);
            Is(first.Run(1000000) && first.Result == 0, name + ", an answer that waited while others ran");
            // Room from Kotlin's own library makes it more than twice as dear.
            guest.Call("texts", 1000);
            long steps = (new Limits().Fuel - guest.Store.Fuel) / 1000;
            Is(steps < 1400, name + ", a text both ways takes " + steps + " steps");
        }

        // A boss that a plugin reads in each frame, and forgets to let go of.
        public static void Holds(string name, byte[] file)
        {
            Kinds kinds = New();
            var host = new GuestHost();
            string said = "";
            host.Warned = text => said += text + "|";
            Instance guest = Start(file, kinds, host);
            guest.Call("reads", 30000);
            Same(host.Objects, 1, name + ", one sword that it got 30,000 times");
            Same(said, "", name + ", a warning for it");
            // What it holds as often as that is still there when it lets go of one more.
            guest.Call("reads", 2);
            Same(host.Objects, 1, name + ", the sword after that");
            guest.Call("leaks", 998);
            Same(said, "", name + ", a warning at 999 objects");
            guest.Call("leaks", 100);
#if !UNITY_5_3_OR_NEWER
            // A released game has no code for it.
            Is(
                said.Contains("holds 1000 objects") && said.Contains("999 of them are Hero out of kinds.make"),
                name + ", the warning says whose objects it holds: " + said
            );
            Same(said.Split('|').Length, 2, name + ", how often it warns");
#endif
#if !UNITY_5_3_OR_NEWER
            // Another member gave the last one.
            said = "";
            var second = new GuestHost { Warned = text => said += text };
            Instance other = Start(file, kinds, second);
            other.Call("leaks", 999);
            other.Call("reads", 1);
            Is(said.Contains("999 of them are Hero out of kinds.make"), name + ", the member that gave most: " + said);
#endif
            Exception e = Fails(() => guest.Call("leaks", 10000));
            Is(
                e is WasmTrap trap && trap.Kind == TrapKind.Limit && host.Objects == host.MaxObjects,
                name + ", more than it may hold: " + e
            );
        }

        // What the language says about an exception that nobody caught.
        public static void Words(string name, byte[] file)
        {
            var limits = new Limits();
            Instance guest = Start(file, New(), null, limits);
            void Says(int how, params string[] words)
            {
                Exception e = Fails(() => guest.Call("fails", how));
                Is(
                    e is WasmTrap trap
                        && trap.Kind == TrapKind.Exception
                        && Array.TrueForAll(words, w => e.Message.Contains(w))
                        && e.Message.Length < 1100,
                    name + ", the words of exception " + how + ": " + e?.Message
                );
            }
            // It goes on after each, so that none stays on its way.
            for (int i = 0; i < 2; i++)
            {
                Says(0, "uncaught exception: ", "GuestFailed", "not enough gold");
                Says(1, "this object of the game is closed");
                Says(2, "IllegalStateException: größer 🛡, because of ", "IllegalArgumentException: my own words");
                Says(3, "IllegalStateException");
                Says(4, "IllegalStateException: xxx");
                Same(guest.Call("fails", 5), 7L, name + ", an exception that it catches after others");
                Same(guest.Call("texts", 2), 30L, name + ", a call after an exception");
            }
#if !WASM_NO_TRACES
            Exception last = Fails(() => guest.Call("fails", 2));
            Is(((WasmTrap)last).Calls.Contains("at "), name + ", the calls beside the words");
#endif
            Exception paused = Fails(() => guest.Begin("fails", 2).Run(1000000));
            Is(paused.Message.Contains("my own words"), name + ", the words out of a call that can pause: " + paused);
            // One that has no steps left for the words ends in one of the two ways, and the next call finds all in order.
            int without = 0,
                with = 0;
            for (long fuel = 200; fuel < 20000; fuel += 97)
            {
                limits.Fuel = fuel;
                Exception e = Fails(() => guest.Call("fails", 2));
                limits.Fuel = new Limits().Fuel;
                bool isException = e is WasmTrap trap && trap.Kind == TrapKind.Exception;
                Is(isException || (e as WasmTrap)?.Kind == TrapKind.Limit, name + ", with " + fuel + " steps: " + e);
                if (e.Message.Contains("my own words"))
                    with++;
                else
                    without++;
                if (fuel % 7 == 0)
                    Same(guest.Call("fails", 5), 7L, name + ", a call after one with " + fuel + " steps");
            }
            Is(with > 0 && without > 0, name + ", some have steps for the words: " + with + ", others not: " + without);
            Same(guest.Call("fails", 5), 7L, name + ", a call after all of them");
#if !WASM_NO_GC && !WASM_NO_SNAPSHOTS
            if (name == "kotlin")
                Is(Fails(() => guest.Save()).Message.Contains("garbage collection"), name + ", why it is in no state");
#endif
        }

        // words.wat: a plugin that lies about its words harms only itself.
        public static void Tells(byte[] file)
        {
            Instance guest = Start(file, New(), null, new Limits { Fuel = 10000000 });
            for (int how = 0; how < 8; how++)
            {
                Exception e = Fails(() => guest.Call("throws", how));
                Is(
                    e is WasmTrap trap
                        && trap.Kind == TrapKind.Exception
                        && e.Message == "uncaught exception" + (how == 0 ? ": words" : ""),
                    "words of kind " + how + ": " + e
                );
                long steps = 10000000 - guest.Store.Fuel;
                // Kind 4 does not end, and kind 7 goes as deep as it can.
                Is(how == 4 || how == 7 || steps < 1000, "words of kind " + how + " take " + steps + " steps");
                Same(guest.Call("throws", 9), 9L, "a call after words of kind " + how);
            }
            Is(Fails(() => guest.Call("again")).Message.Contains("guest_words alone"), "again outside of guest_words");
        }

        // The best of 40 rounds with 5,000 calls each.
        public static void Time(string name, byte[] file)
        {
            const int calls = 5000;
            Instance guest = Start(file, New(), null, new Limits { Fuel = 1L << 40 });
            foreach (string what in new[] { "numbers", "texts", "things", "forget" })
            {
                double best = double.MaxValue;
                for (int i = 0; i < 40; i++)
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    guest.Call(what, calls);
                    best = Math.Min(best, clock.Elapsed.TotalMilliseconds);
                }
                Console.WriteLine(
                    name
                        + ", "
                        + what
                        + ": "
                        + (best * 1000 / calls).ToString("F2")
                        + " us and "
                        + ((1L << 40) - guest.Store.Fuel) / calls
                        + " steps a call, "
                        + file.Length
                        + " bytes"
                );
            }
        }

        // An exception of the game passes the plugin, which cannot take its stack back. C# does it.
        public static void Fails5000(byte[] file)
        {
            Instance guest = Start(file, New());
            // A component that was made plain again has no such export.
            if (!(guest.Export("__stack_pointer") is Global stack))
                return;
            long rest = stack.Value;
            string last = "";
            for (int i = 0; i < 5000; i++)
                last = Fails(() => guest.Call("nothing")).Message;
            Is(last.Contains("null"), "a plugin after 5,000 exceptions of the game: " + last);
            // Below it lies data, so nothing would say at once that it ran over.
            Same(stack.Value, rest, "the plugin's own stack after 5,000 exceptions");
        }

        // Many calls of one plugin in slices, whose answers come at any moment. Each has to end as it does alone.
        public static void Turns(byte[] file)
        {
            Kinds kinds = New();
            var host = new GuestHost();
            Instance guest = Start(file, kinds, host);
            // One waits, and its answer comes while another one stands in the middle.
            Execution first = guest.Begin("wait");
            Is(!first.Run(1000000) && kinds.Asked.Count == 1, "the first call asks");
            Execution second = guest.Begin("values");
            Is(!second.Run(5000) && !second.IsWaiting, "the second one stands in the middle");
            kinds.Asked[0].SetResult(1);
            Is(Fails(host.Update) == null && host.IsWaiting && kinds.Asked.Count == 1, "the answer stays");
            Is(
                Fails(() => guest.Call("now")) is InvalidOperationException,
                "a plain call in the middle of another one"
            );
            while (!second.Run(5000)) { }
            Same(second.Result, 0L, "the line of the check in the second one");
            host.Update();
            Is(!first.Run(1000000) && kinds.Asked.Count == 2, "the first one goes on with its answer");
            first.Stop();

            var random = new Random(5);
            kinds = New();
            host = new GuestHost();
            guest = Start(file, kinds, host, new Limits { Fuel = long.MaxValue });
            var open = new List<Execution>();
            int ended = 0,
                begun = 0,
                turns = 0,
                answered = 0;
            // Ten million empty turns are a second, and on a busy machine a timer comes later than that.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (; ended < 100 && (turns < 10000000 || clock.ElapsedMilliseconds < 30000); turns++)
            {
                if (begun < 100 && open.Count < 10 && random.Next(20) == 0)
                    open.Add(guest.Begin(begun++ % 2 == 0 ? "ask" : "values"));
                if (answered < kinds.Asked.Count && random.Next(4) == 0)
                    kinds.Asked[answered++].SetResult(answered % 2 == 1 ? 1 : (int?)null);
                if (random.Next(3) == 0)
                    host.Update();
                Kinds.Due();
                if (open.Count == 0)
                    continue;
                Execution one = open[random.Next(open.Count)];
                if (!one.Run(random.Next(1, 20000)))
                    continue;
                ended++;
                open.Remove(one);
                Is(one.Result == 0, "a call by turns failed in line " + one.Result);
            }
            Same(ended, 100, "calls by turns that ended after " + turns + " slices");
            Same(host.Objects, 0, "objects after calls by turns");
        }

        public static void Lies(byte[] file)
        {
            void Lie(TrapKind kind, string message, string name)
            {
                Kinds kinds = New();
                var host = new GuestHost();
                Instance guest = Start(file, kinds, host, new Limits { Fuel = 100000000, Bytes = 16 << 20 });
                long before = GC.GetTotalMemory(false);
                Traps(kind, message, () => guest.Call(name), name);
                Is(host.Objects <= host.MaxObjects, name + ": more objects than it may hold");
                Is(kinds.Log.Count == 0, name + ": the game got it");
                // The game goes on, also with this guest.
                Same(guest.Call("honest"), (long)'t', name + ", afterwards");
            }

            const string outside = "out of bounds";
            Lie(TrapKind.Trap, outside, "text outside");
            Lie(TrapKind.Trap, outside, "text over the end");
            Lie(TrapKind.Limit, "bytes", "text without end");
            Lie(TrapKind.Limit, "bytes", "bytes of 2 GB");
            Lie(TrapKind.Trap, "not in its memory", "list outside");
            Lie(TrapKind.Trap, "not in its memory", "list without end");
            Lie(TrapKind.Limit, "bytes", "one list many times");
            Lie(TrapKind.Trap, "no such case", "no such case");
            Lie(TrapKind.Trap, "no such case", "case below zero");
            Lie(TrapKind.Trap, "no such case", "no such case in a list");
            Lie(TrapKind.Trap, "no such case", "neither there nor not");
            Lie(TrapKind.Trap, outside, "result outside");
            Lie(TrapKind.Trap, outside, "arguments outside");
            Lie(TrapKind.Trap, "holds no Hero", "object 0");
            Lie(TrapKind.Trap, "holds no Hero", "object that nobody gave");
            Lie(TrapKind.Trap, "holds no Hero", "object below zero");
            Lie(TrapKind.Trap, "holds no Hero", "object of another class");
            Lie(TrapKind.Trap, "holds no Hero", "object after it was dropped");
            Lie(TrapKind.Trap, "holds no object", "object dropped twice");
            Lie(TrapKind.Limit, "lets none go", "objects without end");
            Lie(TrapKind.Trap, outside, "room outside");
            Lie(TrapKind.Trap, "makes room", "room by calling");
            Lie(TrapKind.Trap, "unreachable", "room by a trap");
            Lie(TrapKind.Trap, outside, "room at the end");
            Instance right = Start(file, New());
            Same(right.Call("true"), 1L, "a number for true");
            Same(right.Call("small"), 255L, "a small number with more bits");
        }
#endif
    }
}
