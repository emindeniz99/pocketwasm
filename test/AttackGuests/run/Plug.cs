// Compiled guests.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using PocketWasm;

static class Plug
{
    static Instance Start(Module module, Game game, GuestHost host, Limits limits = null)
    {
        return new Instance(module, game.AddTo(new Imports(), host), new Store(limits ?? new Limits()));
    }

    static string End(Action act)
    {
        try
        {
            act();
            return "";
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message.Split('\n')[0];
        }
    }

    static void Numbers(Tests tests, Instance guest)
    {
        foreach (
            (string name, long x) in new[] { ("u32", 0xFFFFFFFFL), ("u8", 0x1FFL), ("u64", -1L), ("s16", 0x8000L) }
        )
            tests.Same(
                "the largest numbers, " + name,
                End(() => guest.Call(name, name == "u64" ? x : unchecked((int)x))),
                ""
            );
    }

    /// <summary>For a program that is compiled with checked arithmetic.</summary>
    public static int Checked(string folder, string known)
    {
        var tests = new Tests(known, "checked");
        Numbers(
            tests,
            Start(new Module(File.ReadAllBytes(Path.Combine(folder, "plug.wasm"))), new Game(), new GuestHost())
        );
        return tests.Done();
    }

    public static int All(string folder, string known)
    {
        var tests = new Tests(known, "plug");
        var module = new Module(File.ReadAllBytes(Path.Combine(folder, "plug.wasm")));
        var game = new Game();
        var host = new GuestHost();
        Instance guest = Start(module, game, host);

        tests.Same("a struct with a field at", guest.Call("shot"), 77005L);

        Numbers(tests, guest);

        // An object in a record is the guest's gift: it has none to drop afterwards.
        int before = host.Objects;
        string end = End(() => guest.Call("move", 100));
        tests.Same("objects given away in a record", end + (host.Objects - before), "0");
        guest.Call("drops", 30000);
        tests.Same("objects dropped again and again", host.Objects - before, host.Objects - before > 0 ? 100 : 0);

        // Halves of letters.
        guest.Call("say", 120, 6);
        tests.Check(
            "bytes that are no text",
            game.Said.Count == 1 && game.Said[0].StartsWith("a") && game.Said[0].Contains("b")
        );
        game.Page = "a\ud83db";
        guest = Start(module, game, host = new GuestHost());
        tests.Same("half a letter for a guest", guest.Call("load", 1), 5L);

        // The memory grows while the guest makes room, also with room in each call of its own.
        guest.Call("set", 4096, 1, 0);
        game.Page = new string('y', 60000);
        tests.Same(
            "memory grows while the guest makes room",
            End(() => tests.Same("the length then", guest.Call("load", 3), 60000L)),
            ""
        );
        guest.Call("set", 4096, 0, 0);

        // C# calls the guest before it gives its own answer, and the guest calls C# again.
        guest = Start(module, game, host = new GuestHost());
        Instance inner = guest;
        game.Back = n => n == 0 ? "end" : (char)inner.Call("call", n - 1) + "x";
        tests.Same("calls inside of calls", (char)guest.Call("call", 20), "e");
        tests.Same("calls inside of a function that can fail", guest.Call("try", 20), 0L);
        game.Back = n => (char)inner.Call("call", n) + "x";
        tests.Check(
            "C# and a guest by turns without end",
            End(() => guest.Call("call", 1)).StartsWith("WasmTrap"),
            End(() => guest.Call("call", 1))
        );
        game.Back = n => (char)inner.Call("try", n) + "x";
        tests.Check(
            "the same where it can fail",
            End(() => guest.Call("try", 1)).StartsWith("WasmTrap"),
            End(() => guest.Call("try", 1))
        );

        // Another plugin fails inside of a function that can fail.
        Instance other = Start(module, new Game(), new GuestHost());
        guest = Start(module, game, host = new GuestHost());
        game.Back = n => other.Call("trap") + "";
        end = End(() =>
            tests.Same("another plugin traps where a function can fail: the answer", guest.Call("try", 1), 1L)
        );
        tests.Same("another plugin traps where a function can fail", end, "");

        // Two plugins with one Imports each and one game.
        Instance second = Start(module, game, new GuestHost());
        long ada = guest.Call("find");
        second.Call("drops", 1);
        tests.Check("an object of another guest", End(() => second.Call("heal", ada, 1)).StartsWith("WasmTrap"));
        tests.Same("the same object in its own", guest.Call("heal", ada, 1), 8L);

        // What copies cost: the page has 1 MB, and a plugin asks for it without end.
        game.Page = new string('z', 1 << 20);
        guest = Start(module, game, host = new GuestHost(), new Limits { Fuel = 1000000, Bytes = 64 << 20 });
        var clock = Stopwatch.StartNew();
        end = End(() => guest.Call("load", 20));
        // Each call from outside begins with the fuel of the limits.
        double each = (1000000 - guest.Store.Fuel) / 20.0;
        tests.Check(
            "copies of answers cost fuel",
            each > 10000,
            "a page of 1 MB for "
                + each
                + " steps, "
                + (clock.ElapsedMilliseconds / 20.0)
                + " ms each: a million steps are "
                + (int)(1000000 / Math.Max(each, 1) * clock.ElapsedMilliseconds / 20)
                + " ms "
                + end
        );

        // Garbage of a call: the smallest object would make 240,000 bytes. .NET itself takes some thousand now and then.
        guest = Start(module, game, host = new GuestHost());
        guest.Call("low", 1000);
        long bytes = Allocated.Bytes;
        guest.Call("low", 10000);
        tests.Check(
            "garbage of a call with numbers",
            Allocated.Bytes - bytes < 10000,
            "bytes: " + (Allocated.Bytes - bytes)
        );
        guest.Call("drops", 1000);
        bytes = Allocated.Bytes;
        guest.Call("drops", 10000);
        tests.Check(
            "garbage of an object",
            Allocated.Bytes - bytes < 10000 * 48,
            "bytes: " + (Allocated.Bytes - bytes)
        );

        // Lists of records at random places, with lengths that nearly fit.
        guest = Start(module, game, host = new GuestHost { MaxBytes = 1 << 20 }, new Limits { Bytes = 16 << 20 });
        long hero = guest.Call("find");
        var random = new Random(8);
        int good = 0,
            traps = 0;
        string wrong = "";
        long most = 0;
        for (int i = 0; i < 100000; i++)
        {
            int size = guest.Memory.Read(0, 0).Length + (40 << 16);
            for (int k = 0; k < 12; k++)
                guest.Call(
                    "put",
                    8192 + 4 * random.Next(64),
                    random.Next(4) switch
                    {
                        0 => (int)hero,
                        1 => 8192 + 4 * random.Next(64),
                        2 => random.Next(-2, 9),
                        _ => size - random.Next(40),
                    }
                );
            int place() => random.Next(8) == 0 ? size - random.Next(-9, 40) : 8192 + random.Next(256);
            int count() => random.Next(12) == 0 ? random.Next() * (random.Next(2) * 2 - 1) : random.Next(6);
            bytes = Allocated.Bytes;
            end = End(() => guest.Call("dig", 1, place(), count(), 1, 2, place(), count()));
            most = Math.Max(most, Allocated.Bytes - bytes);
            if (end == "")
                good++;
            else if (end.StartsWith("WasmTrap"))
                traps++;
            else
                wrong = end;
        }
        tests.Check(
            "random places and lengths",
            wrong == "" && good > 1000 && traps > 1000 && most < 8 << 20,
            good + " good, " + traps + " traps, at most " + most + " bytes, " + wrong
        );
        // The guest can have given its hero away in a record.
        tests.Check("objects then", host.Objects <= 1);

        Later(tests, module);
        return tests.Done();
    }

    static void Later(Tests tests, Module module)
    {
        // A task that fails, in a function without [GuestCanFail]. The page says that the exception reaches the game; the plugin then has to end too.
        var game = new Game();
        var host = new GuestHost();
        Instance guest = Start(module, game, host);
        Execution run = guest.Begin("read");
        run.Run(100000);
        game.Texts[0].SetException(new InvalidOperationException("no such page"));
        string first = End(host.Update);
        tests.Same("a task that fails later reaches the game", first, "InvalidOperationException: no such page");
        string then = "it waits for ever";
        for (int i = 0; i < 100 && then == "it waits for ever"; i++)
        {
            host.Update();
            string end = End(() =>
            {
                if (run.Run(100000))
                    then = "done";
            });
            if (end != "")
                then = end;
        }
        tests.Check(
            "the plugin of a task that failed",
            then != "it waits for ever",
            then + ", and the host says that nothing waits: " + !host.IsWaiting
        );

        // The game stops a plugin that waits, and calls it again. The old answer comes.
        game = new Game();
        guest = Start(module, game, host = new GuestHost());
        run = guest.Begin("read");
        run.Run(100000);
        run.Stop();
        guest.Call("put", 304, 12345);
        game.Texts[0].SetResult("an answer");
        string after = End(host.Update);
        tests.Same("an answer for a call that was stopped", after + guest.Call("at", 304), "12345");

        // The room for an answer that comes later takes for ever.
        game = new Game();
        guest = Start(module, game, host = new GuestHost(), new Limits { Fuel = 1000000 });
        run = guest.Begin("read");
        run.Run(100000);
        guest.Call("set", 4096, 0, 1);
        game.Texts[0].SetResult("an answer");
        tests.Check("room without end for a late answer", End(host.Update).StartsWith("WasmTrap"));
        then = End(() => run.Run(100000));
        tests.Check(
            "the plugin after that",
            then != "" || run.IsDone,
            "it waits for ever; done: " + run.IsDone + " " + then
        );

        // Fuel ends while another call of the guest waits.
        game = new Game();
        guest = Start(module, game, host = new GuestHost());
        run = guest.Begin("read");
        run.Run(100000);
        guest.Store.Fuel = 1000;
        End(() => guest.Call("for ever"));
        guest.Store.Fuel = 1000000;
        game.Texts[0].SetResult("four");
        tests.Same(
            "a guest that waits while another call of it is stopped",
            End(host.Update) + End(() => run.Run(100000)) + (run.IsDone ? run.Result : -1),
            "4"
        );

        // Many plugins at once, each on its own thread.
        string wrong = "";
        Parallel.For(0, 8, i =>
        {
            var g = new Game();
            Instance one = Start(module, g, new GuestHost());
            for (int k = 0; k < 200; k++)
            {
                g.Page = new string((char)('a' + i), 100 + k);
                one.Call("set", 4096, 0, 0);
                if (one.Call("load", 1) != 100 + k || one.Memory[4096] != 'a' + i)
                    wrong = "thread " + i;
                one.Call("drops", 10);
            }
        });
        tests.Same("eight threads with a plugin each", wrong, "");
    }
}
