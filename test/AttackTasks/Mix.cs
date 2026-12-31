// Many calls of honest components at a time (mix/), in slices of any size, with answers in any order: from inside of other calls, late, and from other threads. C# knows what each call has to give. The same program runs with the loader and after the converter (WASM_CONVERTED), and both print the same.
// FOLDER FROM COUNT [plain|busy]: FOLDER has plain.wasm, a component without async functions, and busy.wasm. Each number from FROM on is a game of its own.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;
#if WASM_CONVERTED
using PocketWasm.Converted;
#endif

sealed class Mix
{
    sealed class Door
    {
        public uint Number;
        public bool IsGone;
    }

    // A call of the game, or a stream through the component, and what it has to give.
    sealed class Deed
    {
        public ComponentCall Call;
        public string Wants,
            Gets,
            Error;
        public ComponentStream Into,
            From;
        public object[] Sends;
        public int Sent;
        public bool IsText,
            HasEnded;
        public readonly List<string> Got = new List<string>();
    }

    static string s_Problem;
    readonly Random random;
    readonly int seed,
        slice;
    readonly bool isBusy,
        isThreaded;
    readonly ComponentInstance one;
    readonly List<Deed> deeds = new List<Deed>();
    readonly List<(HostCall, string)> asked = new List<(HostCall, string)>();
    readonly List<Door> doors = new List<Door>();
    readonly List<System.Threading.Thread> threads = new List<System.Threading.Thread>();
    readonly List<(ComponentResource, string)> boxes = new List<(ComponentResource, string)>();
    int ended,
        nested;

    static string Answer(string a, uint n)
    {
        int k = a.Length == 0 ? 0 : (int)(n % (uint)a.Length);
        return a.Substring(k) + a.Substring(0, k) + (char)('A' + n % 26);
    }

    static string Text(Random from, int most)
    {
        var all = new char[from.Next(most)];
        for (int i = 0; i < all.Length; i++)
            all[i] = from.Next(12) == 0 ? (char)(0x4e00 + from.Next(500)) : (char)(97 + from.Next(26));
        return new string(all);
    }

    static string Turned(string s)
    {
        char[] all = s.ToCharArray();
        Array.Reverse(all);
        return new string(all);
    }

    Mix(byte[] file, int seed, bool isBusy)
    {
        this.seed = seed;
        this.isBusy = isBusy;
        random = new Random(seed * 7919 + 1);
        slice = new[] { 60, 700, 5000, 60000 }[random.Next(4)];
        isThreaded = random.Next(20) == 0;
        ComponentImports imports = new ComponentImports()
            .AddResource("t:mix/host", "door", x =>
            {
                Need(!((Door)x).IsGone, "a door ends twice");
                ((Door)x).IsGone = true;
            })
            .Add("t:mix/host", "[method]door.number", c => ((Door)c[0]).IsGone ? 0u : ((Door)c[0]).Number)
            .Add("t:mix/host", "open", c =>
            {
                doors.Add(new Door { Number = (uint)c[0] * 3 });
                return doors[doors.Count - 1];
            })
            .Add("t:mix/host", "ask", c =>
            {
                Inside();
                string answer = Answer((string)c[0], (uint)c[1]);
#if WASM_CONVERTED
                // Rust's functions without async have their variables on one stack, so only what ends the newest call first is right, and that is what the converter does. The loader follows the standard, which leaves that to the component.
                if (!isBusy && nested == 0 && !isCalling && random.Next(3) > 0)
                {
                    asked.Add((c.Later(), answer));
                    return null;
                }
#endif
                return answer;
            })
            .Add("t:mix/slow", "later", c =>
            {
                Inside();
                string answer = Answer((string)c[0], (uint)c[1]);
                c.Later();
                if (random.Next(8) == 0)
                    c.Done(answer);
                else
                    asked.Add((c, answer));
                return null;
            });
        var store = new Store(new Limits { Fuel = 1L << 40, Bytes = 256 << 20 });
#if WASM_CONVERTED
        one = new ComponentInstance(new ComponentModule(file), imports, (Services)null, store);
#else
        one = new ComponentInstance(new ComponentFile(file), imports, store);
#endif
    }

    bool isCalling;

    static void Need(bool isRight, string what)
    {
        if (!isRight)
            s_Problem = s_Problem ?? what;
    }

    // The game does more in a function that a component calls: another call into it, or something with a stream.
    void Inside()
    {
        if (nested == 0 && random.Next(6) == 0)
        {
            nested++;
            Work(random);
            nested--;
        }
        if (random.Next(4) == 0)
            Streams();
    }

    void Work(Random from)
    {
        string[] texts = Enumerable.Range(0, from.Next(5)).Select(i => Text(from, 40)).ToArray();
        object got = one.Call("work", texts, (uint)from.Next(12));
        Need(Show(got) == Show(texts.Select(Turned).ToArray()), "work inside of a call gives " + Show(got));
    }

    static string Show(object v)
    {
        return v is Array all ? "[" + string.Join(",", all.Cast<object>().Select(Show)) + "]" : v + "";
    }

    // What the game does as number i says. The order in which things happen comes from another source, for there the two ways of running a component differ.
    void Begin(int i)
    {
        var from = new Random(seed * 1000 + i);
        var deed = new Deed();
        string a = Text(from, from.Next(10) == 0 ? 3000 : 60);
        var n = (uint)from.Next(6);
        switch (from.Next(isBusy ? 10 : 5))
        {
            case 0:
            case 1:
                string[] texts = Enumerable.Range(0, from.Next(8)).Select(k => Text(from, 50)).ToArray();
                deed.Call = one.Begin("work", texts, (uint)from.Next(40));
                deed.Wants = Show(texts.Select(Turned).ToArray());
                break;
            case 2:
            case 3:
                deed.Call = one.Begin("chat", a, n);
                deed.Wants = a;
                for (uint k = 0; k < n; k++)
                    deed.Wants = Answer(deed.Wants, k) + k;
                deed.Wants += "/" + n * 3;
                break;
            case 4:
                deed.Call = one.Begin("chat", "never", 3u);
                if (from.Next(2) == 0)
                {
                    deed.Call.Stop();
                    deed.Wants = "InvalidOperationException: the call was stopped";
                    deed.Error = "";
                    break;
                }
#if WASM_CONVERTED
                // The loader ends the whole component then, as it says.
                deed.Call = one.Begin("chat", 5, 5);
#else
                deed.Call.Stop();
#endif
                deed.Wants = "ArgumentException";
                deed.Error = "";
                break;
            case 5:
            case 6:
                deed.Call = one.Begin("talk", a, n);
                deed.Wants = a;
                for (uint k = 0; k < n; k++)
                    deed.Wants = Answer(deed.Wants, k);
                if (n % 2 == 1)
                    deed.Wants = string.Join("|", Enumerable.Range(0, (int)n).Select(k => Answer(a + k, (uint)k)));
                break;
            case 7:
                deed.Call = one.Begin("soon", one.Stream("soon", 0, out deed.Into), n);
                deed.Sends = new object[] { a };
                deed.IsText = true;
                deed.Wants = a + Answer(n + "", n);
                break;
            case 8:
                deed.Call = one.Begin("pass", one.Stream("pass", 0, out deed.Into));
                var bytes = new byte[from.Next(700)];
                from.NextBytes(bytes);
                deed.Sends = bytes.Cast<object>().ToArray();
                deed.Wants = Show(bytes.Select(x => (byte)(x ^ 0x5A)).ToArray());
                break;
            default:
                deed.Call = one.Begin("words", one.Stream("words", 0, out deed.Into));
                deed.IsText = true;
                deed.Sends = Enumerable.Range(0, from.Next(12)).Select(k => (object)Text(from, 30)).ToArray();
                deed.Wants = Show(deed.Sends.Select(x => Turned((string)x)).ToArray());
                break;
        }
        deeds.Add(deed);
    }

    void Run(Deed deed)
    {
        if (deed.Gets != null)
            return;
        try
        {
            if (!deed.Call.Run(random.Next(1, slice)))
                return;
            if (deed.Call.Result is ComponentStream its)
            {
                deed.From = its;
                deed.Gets = "";
                return;
            }
            deed.Gets = Show(deed.Call.Result);
        }
        catch (Exception e) when (deed.Error != null)
        {
            deed.Gets = deed.Wants.StartsWith("InvalidOperationException")
                ? e.GetType().Name + ": " + e.Message
                : "ArgumentException";
            // The converter knows only after the call began that it was stopped, and which of the arguments is wrong.
            Need(e is InvalidOperationException || e is ArgumentException, "a mistake ends in " + e);
        }
        ended++;
    }

    void Streams()
    {
        if (deeds.Count == 0)
            return;
        Deed deed = deeds[random.Next(deeds.Count)];
        if (deed.Into != null && !deed.Into.IsClosed && !deed.Into.IsBusy)
        {
            int n = Math.Min(deed.Sends.Length - deed.Sent, random.Next(1, 150));
            if (n == 0)
                deed.Into.Close();
            else
            {
                IEnumerable<object> some = deed.Sends.Skip(deed.Sent).Take(n);
                deed.Into.Write(deed.IsText ? (Array)some.ToArray() : some.Select(x => (byte)x).ToArray());
                deed.Sent += n;
            }
        }
        if (deed.From == null || deed.HasEnded)
            return;
        Array got = deed.From.Read(random.Next(1, 200));
        if (got != null)
            foreach (object x in got)
                deed.Got.Add(x + "");
        else if (deed.From.IsClosed)
        {
            deed.HasEnded = true;
            deed.Gets = "[" + string.Join(",", deed.Got) + "]";
            ended++;
        }
    }

    void Give()
    {
        if (asked.Count == 0)
            return;
        int i = random.Next(asked.Count);
        (HostCall call, string answer) = asked[i];
        asked.RemoveAt(i);
        if (!isThreaded)
        {
            call.Done(answer);
            return;
        }
        var thread = new System.Threading.Thread(() => call.Done(answer));
        thread.Start();
        if (random.Next(2) == 0)
            thread.Join();
        else
            threads.Add(thread);
    }

    void Boxes()
    {
        if (boxes.Count == 0 || random.Next(3) == 0)
        {
            string a = Text(random, 30);
            boxes.Add(((ComponentResource)one.Call("t:mix/boxes#[constructor]box", a), a));
            return;
        }
        int i = random.Next(boxes.Count);
        (ComponentResource box, string text) = boxes[i];
        if (random.Next(2) == 0)
        {
            object got = one.Call("t:mix/boxes#[method]box.text", box);
            Need((string)got == text, "a box gives " + got + " and has " + text);
            return;
        }
        boxes.RemoveAt(i);
        one.Drop(box);
        gone++;
    }

    uint gone;

    string Play()
    {
        int count = 10 + seed % 20,
            begun = 0;
        for (int turn = 0; ended < count; turn++)
        {
            if (turn == 3000000)
                return "no end: "
                    + string.Join(
                        ", ",
                        deeds.Where(d => d.Gets == null || d.From != null && !d.HasEnded).Select(d => d.Wants).Take(3)
                    );
            if (begun < count && deeds.Count - ended < 9 && random.Next(6) == 0)
                Begin(begun++);
            if (deeds.Count > 0)
                Run(deeds[random.Next(deeds.Count)]);
            if (random.Next(3) == 0)
                Give();
            if (isBusy)
                Streams();
            if (random.Next(4) == 0)
                one.Run(random.Next(1, slice));
            if (random.Next(20) == 0)
            {
                isCalling = true;
                Boxes();
                if (random.Next(3) == 0)
                    Work(random);
                isCalling = false;
            }
            if (s_Problem != null)
                return s_Problem;
        }
        // What was given up still waits for its answer.
        while (asked.Count > 0)
            Give();
        // An answer that is still on its way is not lost.
        foreach (System.Threading.Thread thread in threads)
            thread.Join();
        isCalling = true;
        for (int i = 0; i < 100 && !one.Run(1000000); i++) { }
        foreach (Deed deed in deeds)
            if (deed.Gets != deed.Wants)
                return deed.Wants + " wanted, and got " + deed.Gets;
        object let = one.Call("t:mix/boxes#gone");
        return (uint)let != gone ? let + " boxes ended, and the game let go of " + gone
            : doors.Any(d => !d.IsGone) ? "a door is left"
            : s_Problem ?? "right " + deeds.Aggregate(17, (sum, d) => d.Gets.Aggregate(sum, (s, c) => s * 31 + c));
    }

    static int Main(string[] a)
    {
        int from = int.Parse(a[1]),
            count = int.Parse(a[2]),
            wrong = 0;
        foreach (string world in a.Length > 3 ? new[] { a[3] } : new[] { "plain", "busy" })
        {
            byte[] file = File.ReadAllBytes(a[0] + "/" + world + ".wasm");
            for (int seed = from; seed < from + count; seed++)
            {
                string end;
                s_Problem = null;
                try
                {
                    end = new Mix(file, seed, world == "busy").Play();
                }
                catch (Exception e)
                {
                    end =
                        e.GetType().Name
                        + " "
                        + e.Message.Split('\n')[0]
                        + (
                            Environment.GetEnvironmentVariable("WHERE") == null
                                ? ""
                                : (e as WasmTrap)?.Calls + e.StackTrace
                        );
                }
                if (!end.StartsWith("right"))
                    wrong++;
                Console.WriteLine(world + " " + seed + ": " + end);
            }
        }
        return wrong == 0 ? 0 : 1;
    }
}
