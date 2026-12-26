// The class Kinds for compiled guests: rust/src/lib.rs and c/guest.c with what wit-bindgen makes, and lies.wat, which is made by hand.
using System;
using System.IO;
using WasmCore;
using static Tests.Checks;

namespace Tests
{
    static class Compiled
    {
        static Kinds New()
        {
            var kinds = new Kinds();
            kinds.Heroes.Add("Ada", new Hero { Name = "Ada" });
            kinds.Heroes.Add("Boss", new Boss { Name = "Boss" });
            return kinds;
        }

        static Instance Start(byte[] file, Kinds kinds, GuestHost host = null, Limits limits = null)
        {
            return new Instance(new Module(file), kinds.AddTo(new Imports(), host), new Store(limits));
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
            host.MostObjects = 5;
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
            System.Threading.Tasks.Task.Run(() => kinds.Asked[0].SetResult(1)).Wait();
            Is(!run.Run(1000000), name + ", it waits for Update");
            host.Update();
            Is(!run.Run(1000000) && kinds.Asked.Count == 2, name + ", the second question");
            kinds.Asked[1].SetResult(null);
            kinds.Text2.SetResult("a page");
            for (int i = 0; i < 1000 && !run.Run(1000000); i++)
            {
                System.Threading.Thread.Sleep(1);
                host.Update();
            }
            Same(run.IsDone ? run.Result : -1, 0L, name + ", the line of the check after waiting");
            Same(string.Join("|", kinds.Log), "Buy?: yes/no|Sure?: ", name + ", what it asked");
            Exception e = Fails(() => guest.Begin("wait_bad").Run(1000000));
            Is(e is InvalidOperationException && e.Message == "no such page", name + ", a task that failed: " + e);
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
                Is(host.Objects <= host.MostObjects, name + ": more objects than it may hold");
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
    }
}
