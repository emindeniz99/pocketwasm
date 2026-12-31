// The steps of Waiting.tla on real calls, in an order at random: begin, go on, ask, answer late, twice or never, stop, a C# function that throws or stops another call. What the model says is the judge.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;

static class Walk
{
    sealed class One
    {
        public Execution Run;
        public int Number,
            Asked;
        public bool IsBegun;

        // The model: whether it waits, and for which question.
        public int Waits;
        public readonly Pending[] Asks = new Pending[3];
        public readonly bool[] IsHere = new bool[3];
    }

    static string Wrong(string what, int seed, int step)
    {
        return "WRONG walk " + seed + ", step " + step + ": " + what;
    }

    static string Try(Action act)
    {
        try
        {
            act();
            return "";
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }

    // Null when all was right.
    static string Go(Module module, int seed, bool anyOrder, ref long steps)
    {
        var random = new Random(seed);
        var all = new List<One>();
        // Those that began and are not over, the last one on top.
        var pile = new List<One>();
        One runs = null;
        string wrong = null;
        int number = 0,
            step = 0;
        Global inside = null;
        void Over(One x)
        {
            pile.Remove(x);
            // Whoever was in the middle left the module so. A game takes a new instance or a saved state then.
            if ((int)inside.Value == x.Number)
                inside.Value = 0;
        }
        // Store.IsTurnOf, as the model has it. Null: a call that cannot stop.
        bool IsTurn(One x)
        {
            One top = pile.LastOrDefault();
            return top == null || top == x || anyOrder || top.Waits != 0 && (x == null || !x.IsBegun);
        }
        var instance = new Instance(module, new Imports().Add("", "ask", "ii:i", c =>
        {
            int k = c.Int(1);
            runs.Asked = k;
            if (c.Int(0) != runs.Number)
                wrong = "a call has the number of another one";
            One other = all.Count == 0 ? null : all[random.Next(all.Count)];
            if (random.Next(6) == 0 && other != runs && !other.Run.IsDone)
            {
                // One that lies in the store cannot go now, and that is only the one that runs.
                string said = Try(other.Run.Stop);
                if (said != "" || !other.Run.IsDone)
                    wrong = "a C# function could not stop another call: " + said;
                Over(other);
            }
            if (random.Next(12) == 0)
                throw new InvalidOperationException("the game has an error");
            int answer = runs.Number * 10 + k;
            if (random.Next(3) == 0)
                return answer;
            runs.Asks[k] = c.Later();
            // With the answer at once the call goes on in the same Run.
            runs.IsHere[k] = random.Next(4) == 0;
            if (runs.IsHere[k])
                runs.Asks[k].Done(answer);
            else
                runs.Waits = k;
            // What it gives beside does not count.
            return 666;
        }));
        inside = (Global)instance.Export("inside");
        ((Global)instance.Export("any")).Value = anyOrder ? 1 : 0;
        instance.Store.AnyOrder = anyOrder;
        bool ends = false;
        for (step = 0; wrong == null && step < 2000; step++)
        {
            steps++;
            ends |= step > 300;
            all.RemoveAll(x => x.Run.IsDone && random.Next(4) == 0);
            if (ends && all.All(x => x.Run.IsDone))
                return null;
            int what = random.Next(ends ? 70 : 100);
            if (all.Count == 0 || what >= 90 && all.Count < 6)
            {
                all.Add(new One { Number = ++number, Run = instance.Begin("go", number) });
                continue;
            }
            One x = all[random.Next(all.Count)];
            if (what < 50)
            {
                bool isDone = x.Run.IsDone,
                    waits = x.Waits != 0 && !x.IsHere[x.Waits];
                if (!isDone && x.Run.IsWaiting != (waits || !IsTurn(x)))
                    wrong = "IsWaiting is " + x.Run.IsWaiting;
                if (isDone)
                    continue;
                bool may = !x.Run.IsWaiting;
                if (may)
                {
                    runs = x;
                    x.Waits = 0;
                    if (!x.IsBegun)
                        pile.Add(x);
                    x.IsBegun = true;
                }
                string said = Try(() => x.Run.Run(random.Next(3) == 0 ? 1000000 : random.Next(120)));
                if (!may && (said != "" || x.Run.IsDone))
                    wrong = "a call that waits did something: " + said;
                if (!x.Run.IsDone)
                    continue;
                Over(x);
                if (said == "")
                {
                    long[] r = x.Run.Results;
                    if (r == null || r.Length != 2 || r[0] != x.Number * 10 + 1 || r[1] != x.Number * 10 + 2)
                        wrong = "call " + x.Number + " got " + (r == null ? "nothing" : string.Join(", ", r));
                }
                else if (said != "InvalidOperationException")
                    wrong = "call " + x.Number + " ended with " + said;
            }
            else if (what < 70)
            {
                // Any question that was ever asked, also of a call that is over.
                int k = random.Next(1, 3);
                if (x.Asks[k] == null)
                    continue;
                string said = Try(() => x.Asks[k].Done(x.Number * 10 + k));
                if (said != (x.IsHere[k] ? "InvalidOperationException" : ""))
                    wrong = "an answer, " + (x.IsHere[k] ? "the second" : "the first") + ": " + said;
                x.IsHere[k] = true;
            }
            else if (what < 74)
            {
                if (x.Run.IsDone)
                    continue;
                x.Run.Stop();
                Over(x);
            }
            else if (what < 76)
                instance.Store.Collect();
            else if (what < 80)
            {
                bool may = IsTurn(null);
                long got = 0;
                string said = Try(() => got = instance.Call("plain"));
                if (may ? got != 7 : said != "InvalidOperationException")
                    wrong = "a plain call, which " + (may ? "may" : "may not") + ": " + said + got;
            }
        }
        return wrong != null ? Wrong(wrong, seed, step) : Wrong("calls that never end", seed, step);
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
        Console.WriteLine("walk: " + count + " walks of " + steps + " steps, " + bad + " wrong");
        return bad == 0 ? 0 : 1;
    }
}
