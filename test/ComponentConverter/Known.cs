// Async functions of a component for a game that knows them (known.wat): ordinary functions of an ordinary module, with nothing beside the core.
#if !WASM_NO_PAUSE && !WASM_NO_STACKS
using System;
using System.Collections.Generic;
using System.Linq;
using PocketWasm;

static class Known
{
    static readonly Dictionary<long, Pending> asked = new Dictionary<long, Pending>();
    static readonly List<long> said = new List<long>();

    // What the function "ask" does.
    static Func<Call, long> ask;

    static Instance Make(byte[] joined, bool anyOrder = false)
    {
        asked.Clear();
        said.Clear();
        ask = c =>
        {
            asked[c.Int(0)] = c.Later();
            return 0;
        };
        var store = new Store { AnyOrder = anyOrder };
        const string host = "test:game/host@1.0.0";
        Imports imports = new Stacks(store)
            .AddTo(new Imports())
            .Add(host, "ask", "i:i", c => ask(c))
            .Add(host, "say", "i:", c =>
            {
                said.Add(c.Int(0));
                return 0;
            });
        return new Instance(new Module(joined), imports, store);
    }

    // Until it is done or waits.
    static string Run(Execution e, long slice = 100000)
    {
        while (!e.Run(slice))
            if (e.IsWaiting)
                return "waits";
        return string.Join(" ", e.Results);
    }

    static void Answer(long question, long x)
    {
        asked[question].Done(x);
        asked.Remove(question);
    }

    public static void Test(byte[] joined, Action<string, string, string> same, Func<Action, string> error)
    {
        Instance one = Make(joined);
        same(
            string.Join(" ", new Module(joined).ImportNames.Where((x, i) => i % 2 == 0).Distinct().OrderBy(x => x)),
            "stacks-1 test:game/host@1.0.0",
            "nothing beside the core and the functions of the game"
        );
        same(one.Call("add", 2, 3) + "", "5", "a plain call");
        same(
            Run(one.Begin("three")),
            "7 1099511627776 " + BitConverter.SingleToInt32Bits(1.5f),
            "a result of three numbers"
        );
        int at = (int)one.Call("two", 5);
        same(one.Memory.ReadInt(at) + " " + one.Memory.ReadInt(at + 4), "5 9", "a result in the memory");
        one.Call("cabi_post_two", at);
        same(one.Memory.ReadInt(at) + "", "0", "the game has read it");
        same(
            error(() => one.Call("late", 1)).Contains("can only wait in a call that Begin made") + "",
            "True",
            "a plain call that wants to wait"
        );

        foreach (long slice in new long[] { 100000, 7, 1 })
        {
            // Calls that wait are a pile, unless the store says otherwise.
            one = Make(joined);
            Execution a = one.Begin("late", 10);
            same(Run(a, slice), "waits", "a function of the game takes its time");
            same(one.Call("add", 2, 3) + "", "5", "a call meanwhile");
            Execution b = one.Begin("late", 20);
            same(Run(b, slice), "waits", "a second one");
            Answer(10, 100);
            same(Run(b, slice) + " " + a.IsWaiting, "waits True", "the second one stands above the first one");
            Answer(20, 200);
            same(Run(b, slice) + " " + Run(a, slice), "201 101", "both");

            // The second call does the work of the first one, which hears of it.
            one = Make(joined, true);
            a = one.Begin("late", 10);
            b = one.Begin("late", 20);
            same(Run(a, slice) + " " + Run(b, slice), "waits waits", "two in any order");
            Answer(10, 100);
            same(Run(b, slice) + " " + Run(a, slice), "waits 101", "the first one, by the turns of the second one");
            Answer(20, 200);
            same(Run(b, slice), "201", "and the second one");

            // What a call leaves behind goes on in the next one, or in "all tasks".
            one = Make(joined);
            same(Run(one.Begin("leaves", 3), slice), "3", "it gives its result first");
            Execution rest = one.Begin("all tasks");
            for (int i = 0; i < 3; i++)
            {
                same(
                    Run(rest, slice) + " " + string.Join(",", said),
                    "waits "
                        + (
                            i == 0 ? ""
                            : i == 1 ? "50"
                            : "50,51"
                        ),
                    "and goes on"
                );
                Answer(i, 50 + i);
            }
            same(Run(rest, slice) + " " + string.Join(",", said), " 50,51,52", "to its end");
            same(Run(one.Begin("all tasks"), slice), "", "nothing is left");
        }

        // From a function of the game that the component called.
        one = Make(joined);
        ask = c => one.Call("add", c.Int(0), 40);
        same(Run(one.Begin("late", 2)), "43", "a call in the middle of another one");
        // Nobody else gets a turn there, not even one that could go on: the component stands in the middle of its work.
        one = Make(joined);
        same(Run(one.Begin("yields")), "1", "one that gives its turn away after its result");
        ask = c =>
        {
            int before = said.Count;
            return one.Call("add", before, 40) + (said.Count - before) * 100;
        };
        same(Run(one.Begin("late", 2)) + " " + said.Count, "42 1", "a turn before the call, and none in the middle");
        ask = c =>
        {
            ask = d =>
            {
                d.Later();
                return 0;
            };
            return one.Call("late", 5);
        };
        same(error(() => Run(one.Begin("late", 2))).Split(':')[0], "Trap", "one in the middle that wants to wait");
    }
}
#endif
