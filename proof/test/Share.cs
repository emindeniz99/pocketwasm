// The rules of Shared.tla on real calls that share one Stacks, in an order at random: begin, go on in slices, answers late, twice or never, a stop, an error of a C# function, and Stacks.Stop. share.wat is the module.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;

static class Share
{
    sealed class One
    {
        public Execution Run;
        public int Number;
        public bool IsBegun,
            // Its steps ran out in the middle of the module. Nobody else may go in then: README of plugins/components/join.
            IsInside;

        // How much had happened when it looked the last time.
        public int Saw;
        public readonly Pending[] Asks = new Pending[3];
        public readonly bool[] IsHere = new bool[3];
    }

    static string Go(Module module, int seed, bool anyOrder, ref long steps)
    {
        var random = new Random(seed);
        var all = new List<One>();
        // In the order in which they began: without AnyOrder the last one ends first.
        var pile = new List<One>();
        string wrong = null;
        int happened = 0,
            step = 0;
        bool isStopped = false;
        Memory memory = null;
        var store = new Store { AnyOrder = anyOrder };
        var stacks = new Stacks(store);
        int State(One x)
        {
            return memory.ReadInt(x.Number * 16);
        }
        var instance = new Instance(
            module,
            stacks.AddTo(
                new Imports()
                    .Add("", "lets", "i:i", c => random.Next(3) == 0 ? 1 : 0)
                    .Add("", "ask", "ii:i", c =>
                    {
                        int k = c.Int(1),
                            answer = c.Int(0) * 10 + k;
                        One of = all[c.Int(0) - 1];
                        happened++;
                        One other = all[random.Next(all.Count)];
                        // One that waits stands apart, so a C# function may stop it. The one that runs may not go now.
                        if (random.Next(15) == 0 && other.IsBegun && other.Run.IsWaiting && !other.IsInside)
                            other.Run.Stop();
                        if (random.Next(60) == 0)
                        {
                            stacks.Stop();
                            isStopped = true;
                        }
                        if (random.Next(25) == 0)
                            throw new InvalidOperationException("the game has an error");
                        if (random.Next(3) == 0)
                            return answer;
                        of.Asks[k] = c.Later();
                        of.IsHere[k] = random.Next(5) == 0;
                        if (of.IsHere[k])
                            of.Asks[k].Done(answer);
                        return 666;
                    })
            ),
            store
        );
        memory = instance.Memory;

        void Run(One x, long most)
        {
            if (x.Run.IsDone || all.Any(y => y != x && y.IsInside && !y.Run.IsDone) || x.Run.IsWaiting)
                return;
            if (x.IsBegun && !x.IsInside && x.Saw == happened)
                wrong = "call " + x.Number + " goes on, and nothing happened since it looked";
            if (!x.IsBegun)
                pile.Add(x);
            x.IsBegun = true;
            string said = "";
            try
            {
                x.Run.Run(most);
            }
            catch (Exception e)
            {
                said = e.GetType().Name + " " + e.Message;
                happened++;
            }
            x.IsInside = !x.Run.IsDone && !x.Run.IsWaiting;
            // What it did itself is news for the others only.
            happened++;
            x.Saw = happened;
            if (!x.Run.IsDone)
                return;
            if (said == "")
            {
                long[] r = x.Run.Results;
                if (r[0] != x.Number * 10 + 1 || r[1] != x.Number * 10 + 2)
                    wrong = "call " + x.Number + " got " + string.Join(", ", r);
            }
            else if (!said.StartsWith("InvalidOperationException") && !isStopped && State(x) != 4)
                wrong = "call " + x.Number + " ended, and its task is still there: " + said;
        }
        void Answer(One x, int k)
        {
            if (x.Asks[k] == null)
                return;
            bool isLate = false;
            try
            {
                x.Asks[k].Done(x.Number * 10 + k);
            }
            catch (InvalidOperationException)
            {
                isLate = true;
            }
            if (isLate != x.IsHere[k])
                wrong = "an answer, " + (x.IsHere[k] ? "the second" : "the first");
            x.IsHere[k] = true;
            happened++;
        }
        // Each goes on as long as it can. Few rounds are enough: a call only goes on when another one did something.
        void Rest(string when)
        {
            for (int round = 0; wrong == null; round++)
            {
                if (round > 200)
                    wrong = when + ": the calls wake each other for ever";
                One[] can = all.Where(x => !x.Run.IsDone && !x.Run.IsWaiting).ToArray();
                if (can.Length == 0)
                    break;
                foreach (One x in can)
                    Run(x, 1000000);
            }
        }

        for (step = 0; wrong == null && step < 120; step++)
        {
            steps++;
            int what = random.Next(100);
            if (all.Count == 0 || what >= 85 && all.Count < 8)
            {
                var one = new One { Number = all.Count + 1 };
                one.Run = instance.Begin("goes", one.Number);
                all.Add(one);
                continue;
            }
            One x = all[random.Next(all.Count)];
            if (what < 55)
                Run(x, random.Next(3) == 0 ? 1000000 : random.Next(300));
            else if (what < 80)
                Answer(x, random.Next(1, 3));
            else if (what < 83 && !x.Run.IsDone)
            {
                x.Run.Stop();
                x.IsInside = false;
                happened++;
            }
            else if (what == 83)
                store.Collect();
            else if (what == 84 && random.Next(4) == 0)
            {
                // All that wait for the game are gone, and their calls have to hear it.
                stacks.Stop();
                isStopped = true;
                happened++;
            }
        }
        Rest("in the middle");
        // No answer came for the others, and none has to come.
        One last = pile.LastOrDefault(x => !x.Run.IsDone);
        foreach (One x in all)
            if (wrong == null && !x.Run.IsDone && x.IsBegun && State(x) == 3 && (anyOrder || x == last))
                wrong = "the task of call " + x.Number + " is over, and it stands";
        for (int round = 0; round < 8 && wrong == null; round++)
        {
            foreach (One x in all)
            for (int k = 1; k < 3; k++)
                if (!x.IsHere[k])
                    Answer(x, k);
            Rest("at the end");
        }
        foreach (One x in all)
            if (wrong == null && !x.Run.IsDone)
                wrong = "call " + x.Number + " has all answers and never ends";
        return wrong == null ? null : "WRONG share " + seed + ", step " + step + ": " + wrong;
    }

    public static int All(string file, int first, int count)
    {
        var module = new Module(File.ReadAllBytes(file));
        long steps = 0;
        int bad = 0;
        for (int seed = first; seed < first + count; seed++)
        {
            string wrong = Go(module, seed, seed % 2 == 0, ref steps);
            if (wrong != null && ++bad <= 5)
                Console.WriteLine(wrong);
        }
        Console.WriteLine("share: " + count + " games of " + steps + " steps, " + bad + " wrong");
        return bad == 0 ? 0 : 1;
    }
}
