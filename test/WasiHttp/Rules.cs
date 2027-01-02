using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PocketWasm;
#if WASM_CONVERTED
using PocketWasm.Converted;
#endif

// What WasiHttp.cs stops, called as a plugin does, but by a module that says anything.
static partial class Program
{
    static int tests,
        wrong;

    static void Same(string got, string want, string what)
    {
        tests++;
        if (got == want)
            return;
        wrong++;
        if (wrong < 20)
            Console.WriteLine("WRONG " + what + ": got " + got + ", want " + want);
    }

    static readonly string[] functions =
    {
        "open :i",
        "write iii:i",
        "send iiili:i",
        "state i:i",
        "read iiiii:i",
        "close i:",
        "stream il:i",
        "more il:",
        "wait l:",
        "answer i:",
    };

    // A module that passes each call on.
    static byte[] Through()
    {
        var b = new Build();
        for (int i = 0; i < functions.Length; i++)
        {
            string[] one = functions[i].Split(' ');
            b.Type(one[1].Split(':')[0], one[1].Split(':')[1]).Add(2, "http", one[0], 0, i);
        }
        for (int i = 0; i < functions.Length; i++)
        {
            var code = new List<byte>();
            for (int k = 0; k < functions[i].Split(' ')[1].IndexOf(':'); k++)
            {
                code.Add(0x20);
                code.Add((byte)k);
            }
            code.Add(0x10);
            code.Add((byte)i);
            b.Function(i, null, code.ToArray()).Export(functions[i].Split(' ')[0], 0, functions.Length + i);
        }
        return b.Add(5, 0, 2).Export("memory", 2, 0).Bytes();
    }

    sealed class Raw
    {
        public readonly List<WasiRequest> Sent = new List<WasiRequest>();
        public readonly List<Action<WasiResponse>> Answers = new List<Action<WasiResponse>>();
        public readonly List<string> Log = new List<string>();
        public readonly WasiHttp Http;
        public readonly Instance I;

        // How often the network was told that it can end one.
        public int Stops;

        public Raw(Module module, HttpRules rules, long fuel = 10000000)
        {
            Http = new WasiHttp(rules, (q, answer) =>
            {
                q.Stop = () => Stops++;
                Sent.Add(q);
                Answers.Add(answer);
            }) { Refused = Log.Add };
            I = new Instance(module, Http.AddTo(new Imports()), new Store(new Limits { Fuel = fuel }));
        }

        public int Write(long id, int length)
        {
            return (int)I.Call("write", id, 1000, length);
        }

        public int Send(long id, string head, long nanoseconds = long.MaxValue, bool body = false)
        {
            byte[] b = Encoding.UTF8.GetBytes(head);
            I.Memory.Write(0, b);
            return (int)I.Call("send", id, 0, b.Length, nanoseconds, body ? 1 : 0);
        }

        // More of the body as text, or the number when there is none.
        public string Read(long id, int room = 40000)
        {
            int n = (int)I.Call("read", id, 1, 77, 2000, room);
            return n > 0 && room > 0 ? I.Memory.Text(2000, n) : n + "";
        }

        // The URL that goes out, or the error.
        public string Try(string head)
        {
            long id = I.Call("open");
            int before = Sent.Count,
                r = Send(id, head);
            I.Call("close", id);
            // The network is done with it.
            if (Sent.Count > before)
                Answers[before](null);
            Http.Update();
            return r < 0 ? ((HttpError)(-r)).ToString()
                : Sent.Count == before + 1 ? Sent[before].Url
                : "nothing";
        }
    }

    static string Thrown(Action act)
    {
        try
        {
            act();
        }
        catch (Exception e)
        {
            return e.GetType().Name + " " + e.Message.Split('\n')[0];
        }
        return "nothing";
    }

    // The ways that a program in a usual language does not take.
    static void Rest(Module module, Func<HttpRules> rules)
    {
        Same(
            Thrown(() => new WasiHttp(null, (q, answer) => { })).Split(' ')[0]
                + " "
                + Thrown(() => new WasiHttp(rules(), null)).Split(' ')[0],
            "ArgumentNullException ArgumentNullException",
            "neither rules nor a network"
        );
        HttpRules all = rules();
        all.Methods = new[] { "CONNECT", "TRACE", "GET", "HEAD", "POST" };
        var raw = new Raw(module, all);
        const string rest = "\nhttps\napi.example.com\n";
        Same(
            raw.Try("CONNECT" + rest + "/\n") + " " + raw.Try("TRACE" + rest + "/\n"),
            "WrongMethod WrongMethod",
            "two that no list allows"
        );
        Same(raw.Try("GET" + rest + "\n"), "https://api.example.com/", "without a path");
        Same(raw.Try("GET" + rest + "/\x7f\n"), "WrongUrl", "a letter that nobody sees");
        Same(raw.Try("GET" + rest + "/\nx_a1\nb\n"), "https://api.example.com/", "a name with a sign in it");
        // A body without a byte: some libraries send one with each question.
        string bodies = "";
        foreach (string method in new[] { "GET", "HEAD", "POST" })
        {
            raw = new Raw(module, all);
            raw.Send(raw.I.Call("open"), method + rest + "/\n", long.MaxValue, true);
            bodies += (raw.Sent[0].Body == null ? "none" : raw.Sent[0].Body.Length + "") + " ";
        }
        Same(bodies, "none none 0 ", "an empty body");
        bodies = "";
        foreach (bool isWanted in new[] { true, false })
        {
            raw = new Raw(module, all);
            raw.Write(raw.I.Call("open"), 3);
            raw.Send(1, "GET" + rest + "/\n", -5, isWanted);
            bodies +=
                (raw.Sent[0].Body == null ? "none" : raw.Sent[0].Body.Length + "") + " " + raw.Sent[0].Seconds + " ";
        }
        Same(bodies, "3 0 none 0 ", "a question with a body, one that says it has none, and a time below 0");
        // Nobody listens to what is refused.
        raw = new Raw(module, all);
        raw.Http.Refused = null;
        Same(raw.Try("GET\nhttps\nevil.com\n/\n"), "Denied", "a log that nobody reads");

        // Waiting: not at all, for one that is there, and two programs at once.
        raw.I.Call("wait", 0);
        long id = raw.I.Call("open");
        raw.Send(id, "GET" + rest + "/\n");
        raw.Answers[0](new WasiResponse { Status = 200 });
        raw.I.Call("answer", id);
        Same(raw.I.Call("state", id) + "", "200", "an answer that is there");
        raw.I.Call("wait", 0);
#if !WASM_NO_PAUSE
        Execution first = raw.I.Begin("wait", long.MaxValue);
        Same(first.Run(1000) + " " + first.IsWaiting, "False True", "it waits");
        var other = new Instance(module, raw.Http.AddTo(new Imports()));
        Same(
            Thrown(() => other.Begin("wait", long.MaxValue).Run(1000)),
            "WasmTrap one program waits twice",
            "two that wait for all"
        );
        // The game stops the first one, and later ones wait as if it had never been there: a time that is short, and an answer.
        var last = new Raw(module, rules());
        Execution stopped = last.I.Begin("wait", long.MaxValue);
        stopped.Run(1000);
        stopped.Stop();
        Execution next = last.I.Begin("wait", 1000);
        string went = next.Run(1000) + " " + next.IsWaiting;
        System.Threading.Thread.Sleep(2);
        last.Http.Update();
        went += " " + next.Run(1000);
        last.Send(last.I.Call("open"), "GET" + rest + "/\n");
        next = last.I.Begin("wait", long.MaxValue);
        went += " " + next.Run(1000);
        last.Answers[0](null);
        last.Http.Update();
        Same(went + " " + next.Run(1000), "False True True False True", "waiting behind a call that was stopped");
        // One that waits for a single request goes on when somebody else closes that.
        id = raw.I.Call("open");
        Execution single = raw.I.Begin("answer", id);
        bool isDone = single.Run(1000);
        raw.I.Call("close", id);
        Same(isDone + " " + single.Run(1000), "False True", "a request that is closed while one waits for it");
        // The next program: the old one hears nothing any more, and its requests are gone.
        raw.Send(raw.I.Call("open"), "GET" + rest + "/\n");
        raw.Http.Clear();
        raw.Answers[1](new WasiResponse { Status = 200 });
        raw.Http.Update();
        Same(
            first.IsWaiting + " " + Thrown(() => new Instance(module, raw.Http.AddTo(new Imports())).Call("state", 1)),
            "True WasmTrap no request has this number",
            "Clear"
        );
        Same(new Instance(module, raw.Http.AddTo(new Imports())).Call("open") + "", "1", "numbers begin again");
#endif
    }

    // Which lines of the list are servers, and what each becomes. An empty line is what Unity's Inspector makes of a new one.
    static void Servers(Module module)
    {
        foreach (
            string line in new[]
            {
                "api.example.com > https://api.example.com",
                "API.example.com:443 > https://api.example.com",
                "https://api.example.com > https://api.example.com",
                "http://api.example.com:80 > http://api.example.com",
                "http://api.example.com:443 > http://api.example.com:443",
                "api.example.com:80 > https://api.example.com:80",
                "localhost:65535 > https://localhost:65535",
                "3com > https://3com",
                "1.example > https://1.example",
                "a.0b > https://a.0b",
                "my-api.example.com > https://my-api.example.com",
                "127.0.0.1:8080 > https://127.0.0.1:8080",
                "255.0.10.200 > https://255.0.10.200",
                "[::1]:99 > https://[::1]:99",
                "[::ffff:127.0.0.1] > https://[::ffff:127.0.0.1]",
                " > none",
                "  > none",
                "http:// > none",
                "https:// > none",
                "http://https:// > none",
                ":443 > none",
                "/ > none",
                "http:///evil.com > none",
                "api.example.com/ > none",
                " api.example.com > none",
                "api.example.com  > none",
                "*.example.com > none",
                "*:443 > none",
                "http:// * > none",
                "api..example.com > none",
                ".example.com > none",
                "example.com. > none",
                ". > none",
                "api.example.com: > none",
                "api.example.com:0 > none",
                "api.example.com:0443 > none",
                "api.example.com:65536 > none",
                "api.example.com:99999999999999999999 > none",
                "api.example.com:80:80 > none",
                "api.example.com:8a > none",
                "me@api.example.com > none",
                "api.example.com?a > none",
                "api.example.com#a > none",
                "api.example.com\\a > none",
                "bücher.example > none",
                "a_b.example > none",
                "127.1 > none",
                "2130706433 > none",
                "0x7f.1 > none",
                "a.0x7f > none",
                "010.0.0.1 > none",
                "127.0.0.256 > none",
                "127.0.0.0.1 > none",
                "example.1 > none",
                "[ > none",
                "[] > none",
                "[1] > none",
                "[::1 > none",
                "[::1]] > none",
                "[::1]a > none",
                "[::1%25eth0] > none",
                "[evil.com] > none",
            }
        )
        {
            int at = line.LastIndexOf(" > ", StringComparison.Ordinal);
            string one = line.Substring(0, at);
            // It goes out as the list has it, and as nothing when the list has nothing.
            var raw = new Raw(module, new HttpRules { Hosts = new[] { null, one }, RequestsInMinute = 1000 });
            bool isPlain = one.StartsWith("http://", StringComparison.Ordinal);
            string goes = raw.Try(
                "GET\n"
                    + (isPlain ? "http" : "https")
                    + "\n"
                    + one.Substring(isPlain ? 7 : 0).Replace("https://", "")
                    + "\n/!\n"
            );
            Same(goes.Replace("/!", ""), line.Substring(at + 3).Replace("none", "Denied"), "the server " + one);
            Same(
                HttpRules.IsServer(one) + "",
                !line.EndsWith("none", StringComparison.Ordinal) + "",
                "IsServer " + one
            );
            // Whatever is in the list, a module that names no server gets none.
            foreach (string how in new[] { "http", "https" })
            foreach (string empty in new[] { "", ":80", ":443", "/", "[]" })
                Same(raw.Try("GET\n" + how + "\n" + empty + "\n/evil.com/x\n"), "Denied", "no server, with " + one);
        }
        // What each list lets out of the same questions: a server of no list, with a port, without TLS, one of the list, and names that are none.
        const string asked =
            "https new.example|https new.example:8443|http new.example|http new.example:8080|https a.example|http a.example|https |https *|http *|https a_b.example|https new.example/a|https me@new.example|http https://new.example";
        foreach (
            string line in new[]
            {
                // Nobody touched it.
                "- > https://new.example https://new.example:8443 - - https://a.example -",
                "* > https://new.example https://new.example:8443 - - https://a.example -",
                "https://* > https://new.example https://new.example:8443 - - https://a.example -",
                "http://* > - - http://new.example http://new.example:8080 - http://a.example",
                "*,http://* > https://new.example https://new.example:8443 http://new.example http://new.example:8080 https://a.example http://a.example",
                "*,http://a.example > https://new.example https://new.example:8443 - - https://a.example http://a.example",
                "a.example > - - - - https://a.example -",
                "*.example > - - - - - -",
                "HTTP://* > - - - - - -",
                " > - - - - - -",
            }
        )
        {
            string list = line.Split(" > ")[0];
            var rules = new HttpRules { RequestsInMinute = 1000 };
            if (list != "-")
                rules.Hosts = list.Split(',', StringSplitOptions.RemoveEmptyEntries);
            var raw = new Raw(module, rules);
            var got = new List<string>();
            foreach (string one in asked.Split('|'))
                got.Add(raw.Try("GET\n" + one.Replace(" ", "\n") + "\n/\n").Replace("Denied", "-").TrimEnd('/'));
            Same(string.Join(" ", got), line.Split(" > ")[1] + " - - - - - - -", "what goes out with the list " + list);
        }
        Same(
            string.Join(
                " ",
                Array.ConvertAll(
                    new[] { "*", "https://*", "http://*", "*.example", "**", "ftp://*", "*:8443" },
                    HttpRules.IsServer
                )
            ),
            "True True True False False False False",
            "a line for any server"
        );
        var none = new Raw(module, new HttpRules { Hosts = null });
        Same(none.Try("GET\nhttps\napi.example.com\n/\n") + HttpRules.IsServer(null), "DeniedFalse", "no list");
    }

    // A request that the program gave up is under way until the network says that it is over, and the network hears of it once.
    static void UnderWay(Module module, Func<HttpRules> rules)
    {
        const string head = "GET\nhttps\napi.example.com\n/\n";
        var raw = new Raw(module, rules());
        // Send and close, again and again.
        string many = "";
        for (int i = 0; i < 6; i++)
        {
            long id = raw.I.Call("open");
            many += raw.Send(id, head) + " ";
            raw.I.Call("close", id);
        }
        Same(many + raw.Sent.Count + " " + raw.Stops, "0 0 0 0 -12 -12 4 4", "given up, and still under way");
        // The answer counts once.
        raw.Answers[0](new WasiResponse { Status = 200 });
        raw.Answers[0](new WasiResponse { Status = 200 });
        many = "";
        raw.Http.Update();
        for (int i = 0; i < 2; i++)
            many += raw.Send(raw.I.Call("open"), head) + " ";
        Same(many + raw.Stops, "0 -12 4", "one is over");
        // For the next program the network is as full as before, until the answers come.
        raw.Http.Clear();
        raw.Http.Clear();
        many = raw.Stops + " " + raw.Send(raw.I.Call("open"), head);
        foreach (Action<WasiResponse> answer in raw.Answers)
            answer(null);
        raw.Http.Update();
        Same(many + " " + raw.Send(raw.I.Call("open"), head), "5 -12 0", "Clear");
        // Its time is over: the program hears that now, and the network ends it.
        raw = new Raw(module, rules());
        long slow = raw.I.Call("open");
        raw.Send(slow, head, 0);
        System.Threading.Thread.Sleep(2);
        raw.Http.Update();
        many = raw.Stops + "";
        raw.I.Call("close", slow);
        Same(many + raw.Stops, "11", "a request whose time is over");
        // One that is answered is not stopped any more.
        raw = new Raw(module, rules());
        slow = raw.I.Call("open");
        raw.Send(slow, head);
        raw.Answers[0](null);
        raw.Http.Update();
        raw.I.Call("close", slow);
        Same(raw.Stops + "", "0", "a request that is over");

        // At random: when nothing is open or under way, all the room is there again, and not a byte more.
        var random = new Random(7);
        HttpRules few = rules();
        few.BytesHeld = 60000;
        few.BytesReceived = 30000;
        few.RequestsInMinute = int.MaxValue;
        raw = new Raw(module, few, long.MaxValue);
        for (int i = 0; i < 20000; i++)
        {
            long id = random.Next(1, 12);
            try
            {
                switch (random.Next(10))
                {
                    case 0:
                        raw.I.Call("open");
                        break;
                    case 1:
                    case 2:
                        raw.Write(id, random.Next(9000));
                        break;
                    case 3:
                        raw.Send(id, head.Replace("GET", "POST"), random.Next(3) == 0 ? 0 : long.MaxValue, true);
                        break;
                    case 4:
                        raw.I.Call("close", id);
                        break;
                    case 5:
                        raw.I.Call("read", id, 1, 0, 40000, random.Next(2) == 0 ? 40000 : random.Next(9000));
                        break;
                    case 8:
                        raw.I.Call("stream", id, random.Next(3) == 0 ? 0 : long.MaxValue);
                        break;
                    case 9:
                        if (raw.Sent.Count > 0)
                            raw.Sent[random.Next(raw.Sent.Count)]
                                .Part?.Invoke(new WasiResponse { Status = 200, Body = new byte[random.Next(9000)] });
                        break;
                    case 6:
                        if (random.Next(200) == 0)
                            raw.Http.Clear();
                        raw.Http.Update();
                        break;
                    default:
                        if (raw.Answers.Count == 0)
                            break;
                        int most = random.Next(raw.Answers.Count);
                        raw.Answers[most](new WasiResponse { Status = 200, Body = new byte[random.Next(35000)] });
                        if (random.Next(3) > 0)
                            raw.Answers.RemoveAt(most);
                        break;
                }
            }
            catch (WasmTrap) { }
            if (raw.Sent.Count > 100)
                raw.Sent.Clear();
        }
        foreach (Action<WasiResponse> answer in raw.Answers)
            answer(null);
        raw.Http.Update();
        raw.Http.Clear();
        many = "";
        for (int i = 0; i < 4; i++)
            many += raw.Write(raw.I.Call("open"), i < 3 ? 16000 : 12000) + " ";
        Same(many + raw.Write(raw.I.Call("open"), 1), "0 0 0 0 -18", "the room for bodies in the end");
    }

    static WasiResponse Body(string text, int status = 0)
    {
        return new WasiResponse
        {
            Status = status,
            Headers = new[] { "a", "b" },
            Body = text == null ? null : Encoding.UTF8.GetBytes(text),
        };
    }

    // An answer that the program takes as it comes.
    // What a program may ask when the game says nothing: all it wants, but for what would fill the memory and for a request that nobody answers.
    static void NoLimits(Module module)
    {
        const string head = "GET\nhttps\napi.example.com\n/\n";
        string times(string what, int count)
        {
            return what.Length == 0 ? "" : what.Replace("0 ", "").Length + " of " + count + " refused";
        }
        var raw = new Raw(module, new HttpRules(), long.MaxValue);
        string all = "";
        for (int i = 0; i < 900; i++)
            all += raw.Send(raw.I.Call("open"), head) + " ";
        Same(times(all, 900) + " " + raw.Log.Count, "0 of 900 refused 0", "900 requests at once");
        raw.Http.Clear();
        raw = new Raw(module, new HttpRules(), long.MaxValue);
        long id = raw.I.Call("open");
        all = "";
        for (int i = 0; i < 50; i++)
            all += raw.Write(id, 100000) + " ";
        Same(
            times(all, 50)
                + " "
                + raw.Send(id, head.Replace("GET", "POST"), long.MaxValue, true)
                + " "
                + raw.Sent[0].Body.Length,
            "0 of 50 refused 0 5000000",
            "a body of 5 MB"
        );
        raw.Answers[0](new WasiResponse { Status = 200, Body = new byte[20000000] });
        raw.Http.Update();
        Same(
            raw.I.Call("state", id) + " " + raw.I.Call("read", id, 1, 19999990, 2000, 9),
            "200 9",
            "an answer of 20 MB"
        );
        Same(new HttpRules().Seconds + "", "30", "one that nobody answers ends");
        // What waits has an end, whoever holds it: answers that are there, on their way, and bodies that go out.
        long next = raw.I.Call("open");
        raw.Send(next, head);
        raw.Sent[1].Part(new WasiResponse { Status = 200, Body = new byte[11000000] });
        raw.Http.Update();
        raw.Sent[1].Part(new WasiResponse { Body = new byte[2000000] });
        raw.Http.Update();
        Same(
            raw.I.Call("state", next) + " " + raw.Stops + " " + raw.Read(next) + " " + raw.Log[0],
            "-29 1 0 bodies of more than 32000000 bytes together",
            "33 MB that wait"
        );
        raw.Answers[1](null);
        raw.Http.Update();
        raw.I.Call("close", id);
        raw.I.Call("close", next);
        id = raw.I.Call("open");
        raw.Send(id, head);
        raw.Answers[2](new WasiResponse { Status = 200, Body = new byte[32000000] });
        raw.Http.Update();
        Same(raw.I.Call("state", id) + "", "200", "and all the room is there again");
    }

    // A whole answer that the network gives in pieces: the program knows nothing of it before its end.
    static void Whole(Module module, Func<HttpRules> rules)
    {
        const string head = "GET\nhttps\napi.example.com\n/\n";
        HttpRules few = rules();
        few.BytesReceived = 10;
        few.BytesHeld = 1000;
        Raw raw = null;
        long id = 0;
        WasiRequest Begin(HttpRules with)
        {
            raw = new Raw(module, with);
            id = raw.I.Call("open");
            raw.Send(id, head);
            return raw.Sent[0];
        }
        string State()
        {
            int n = (int)raw.I.Call("read", id, 1, 0, 2000, 9000);
            return raw.I.Call("state", id)
                + " "
                + raw.I.Call("read", id, 0, 0, 3000, 9)
                + " "
                + (n > 0 ? raw.I.Memory.Text(2000, n) : n + "");
        }
        WasiRequest q = Begin(few);
        Execution waits = raw.I.Begin("answer", id);
        string got = waits.Run(1000) + " ";
        got += q.Part(Body("one", 201)) + " " + q.Part(Body("two"));
        raw.Http.Update();
        got += " " + waits.Run(1000) + " " + State();
        raw.Answers[0](Body("!", 200));
        raw.Http.Update();
        Same(
            got + " " + waits.Run(1000) + " " + State(),
            "False True True False 0 0 0 True 201 4 onetwo!",
            "whole at its end"
        );
        // One that breaks off is an error, and nothing of it is there. Its room is free.
        q = Begin(few);
        q.Part(Body("one", 200));
        raw.Http.Update();
        raw.Answers[0](new WasiResponse { Error = HttpError.Terminated });
        raw.Http.Update();
        Same(State() + " " + raw.Stops, "-8 0 0 0", "one that breaks off");
        // Longer than the game allows, in two pieces that are not.
        q = Begin(few);
        q.Part(Body("0123456", 200));
        raw.Http.Update();
        got = State();
        q.Part(Body("7890"));
        raw.Http.Update();
        Same(got + ", " + State() + " " + raw.Stops, "0 0 0, -29 0 0 1", "one that is too long");
        raw.Answers[0](null);
        for (int i = 1; i < 4; i++)
        {
            id = raw.I.Call("open");
            raw.Send(id, head);
            raw.Answers[i](Body("0123456789", 200));
        }
        raw.Http.Update();
        Same(State(), "200 4 0123456789", "and its room is free");
        // The network goes on while the program waits for the end, and waits when the game does not look.
        few.BytesReceived = HttpRules.NoLimit;
        few.BytesHeld = 2000;
        q = Begin(few);
        got = "";
        for (int i = 0; i < 4; i++)
        {
            got += q.Part(Body(new string('a', 400), 200)) + " ";
            raw.Http.Update();
        }
        got += q.Part(Body(new string('a', 390))) + " ";
        int more = 0;
        while (more < 100 && q.Part(Body("")))
            more++;
        Same(got + more, "True True True True True 5", "who waits for whom");
        // While something comes it goes on, also longer than one wait may be. And then nothing does.
        few = rules();
        few.Seconds = 0.2;
        q = Begin(few);
        got = "";
        for (int i = 0; i < 5; i++)
        {
            System.Threading.Thread.Sleep(60);
            q.Part(Body("a", 200));
            raw.Http.Update();
            got += raw.I.Call("state", id);
        }
        System.Threading.Thread.Sleep(220);
        raw.Http.Update();
        Same(got + " " + State() + " " + raw.Stops, "00000 -10 0 0 1", "a slow one, and one that stops");
        // more is for pieces. Here it waits for the end, and not for a piece that read does not give.
        q = Begin(rules());
        q.Part(Body("one", 200));
        raw.Http.Update();
        waits = raw.I.Begin("more", id, long.MaxValue);
        got = waits.Run(1000) + " ";
        raw.Answers[0](Body("two", 200));
        raw.Http.Update();
        Same(got + waits.Run(1000) + " " + State(), "False True 200 4 onetwo", "more of a whole one");
    }

    static void InPieces(Module module, Func<HttpRules> rules)
    {
        const string head = "GET\nhttps\napi.example.com\n/\n";
        Raw raw = null;
        long id = 0;
        WasiRequest Begin(HttpRules with = null, long wish = long.MaxValue)
        {
            raw = new Raw(module, with ?? rules());
            id = raw.I.Call("open");
            string said = raw.I.Call("stream", id, wish) + " " + raw.Send(id, head);
            Same(said, "0 0", "it goes out");
            return raw.Sent[0];
        }
        string State()
        {
            return raw.I.Call("state", id) + "";
        }

        // Nothing, the head, two pieces, and the end: each is there as soon as the network gave it, without Update.
        WasiRequest q = Begin();
        string got = State() + " " + raw.Read(id) + "; ";
        q.Part(Body(null, 201));
        got += State() + " " + raw.I.Memory.Text(3000, (int)raw.I.Call("read", id, 0, 0, 3000, 9)) + " " + raw.Read(id);
        q.Part(Body("one"));
        q.Part(Body("two"));
        got += "; " + raw.Read(id, 0) + " " + raw.Read(id, 4) + " " + raw.Read(id) + " " + raw.Read(id);
        q.Part(Body("three"));
        raw.Answers[0](Body("four", 200));
        // Behind the end nothing counts.
        q.Part(Body("five"));
        raw.Answers[0](Body("six", 200));
        got += "; " + raw.Read(id) + " " + raw.Read(id) + " " + raw.Read(id) + " " + State() + " " + raw.Stops;
        Same(
            got.Replace("\n", ","),
            "0 -100; 201 a,b, -100; 6 onet wo -100; threefour 0 0 201 0",
            "an answer in pieces"
        );
        Same(
            raw.I.Call("stream", id, 0) + " " + raw.I.Call("stream", raw.I.Call("open"), 0),
            "-36 0",
            "stream comes before send"
        );

        // A network that knows nothing of pieces gives all at the end, also more than a whole answer may have.
        HttpRules few = rules();
        few.BytesReceived = 4;
        Begin(few);
        raw.Answers[0](Body("0123456789", 200));
        Same(State() + " " + raw.Read(id) + " " + raw.Read(id), "200 0123456789 0", "a network without pieces");

        // It breaks off: what came is there, and then the reason. So it is also when the head never came, or is none.
        q = Begin();
        q.Part(Body("one", 200));
        raw.Answers[0](new WasiResponse { Error = HttpError.Terminated });
        Same(
            State() + " " + raw.Read(id) + " " + raw.Read(id) + " " + raw.Read(id) + " " + State(),
            "200 one -8 -8 200",
            "an answer that breaks off"
        );
        Begin();
        raw.Answers[0](null);
        got = State() + " " + raw.Read(id) + " " + raw.Stops;
        q = Begin();
        q.Part(Body("one", 7));
        Same(got + " " + State() + " " + raw.Read(id) + " " + raw.Stops, "-39 -39 0 -36 -36 1", "no head");

        // The program lets go of it in the middle: the network hears that once, and it counts until the network says that it is over.
        few = rules();
        few.RequestsAtOnce = 1;
        few.BytesHeld = 20;
        few.BytesReceived = 20;
        q = Begin(few);
        q.Part(Body("0123456789", 200));
        raw.Http.Update();
        raw.I.Call("close", id);
        q.Part(Body("0123456789"));
        raw.Http.Update();
        id = raw.I.Call("open");
        got = raw.Stops + " " + raw.Send(id, head);
        raw.Answers[0](null);
        raw.Http.Update();
        got += " " + raw.Send(id, head);
        raw.Answers[1](Body("01234567890123456789", 200));
        Same(got + " " + State(), "1 -12 0 200", "given up in the middle");

        // A network that can wait hears when to do so, and when to go on. Each piece counts for something, or a server could fill the memory with single bytes.
        few = rules();
        few.BytesReceived = 2000;
        few.BytesHeld = 2000;
        q = Begin(few);
        got = q.Part(Body(new string('a', 500), 200)) + " " + q.Part(Body(new string('b', 600))) + " " + q.Part(null);
        raw.Http.Update();
        got += " " + q.Part(null) + " " + raw.Read(id).Length + " " + q.Part(null);
        int pieces = 0;
        while (q.Part(Body("c")))
            pieces++;
        Same(got + " " + pieces, "True False False False 1100 True 9", "a network that waits");

        // One that cannot gets an end when too much waits. What came is there.
        q = Begin(few);
        q.Part(Body(new string('a', 1500), 200));
        raw.Http.Update();
        q.Part(Body(new string('b', 501)));
        raw.Http.Update();
        q.Part(Body("c"));
        Same(
            raw.Stops
                + " "
                + State()
                + " "
                + raw.Read(id).Length
                + " "
                + raw.Read(id)
                + " "
                + string.Join(";", raw.Log),
            "1 200 1500 -29 bodies of more than 2000 bytes together",
            "more than may wait"
        );
        // Far more than that goes through when the program reads.
        q = Begin(few);
        int all = 0;
        for (int i = 0; i < 100; i++)
        {
            q.Part(Body(new string('a', 700), 200));
            all += raw.Read(id, 333).Length;
            q.Part(Body(new string('b', 7)));
            all += raw.Read(id).Length;
        }
        Same(all + " " + raw.Read(id) + " " + raw.Stops, "70700 -100 0", "more than may wait, and somebody reads");

        // The time: until the head, then between two pieces, and not while bytes wait for the program.
        void Wait(int milliseconds)
        {
            System.Threading.Thread.Sleep(milliseconds);
            raw.Http.Update();
        }
        few = rules();
        few.Seconds = 0.05;
        Begin(few);
        Wait(60);
        got = State() + " " + raw.Read(id) + " " + raw.Stops + "; ";
        q = Begin(few);
        for (int i = 0; i < 4; i++)
        {
            Wait(20);
            q.Part(Body("a", 200));
            got += raw.Read(id) + " ";
        }
        q.Part(Body("b"));
        Wait(60);
        Wait(60);
        got += raw.Read(id) + " " + raw.Read(id) + " ";
        Wait(60);
        got += raw.Read(id) + " " + State() + " " + raw.Stops + "; ";
        q = Begin(null, 20000000);
        Wait(30);
        q.Part(Body(null, 200));
        raw.Http.Update();
        got += State() + " " + raw.Read(id) + " ";
        Wait(30);
        Same(got + raw.Read(id), "-10 -10 1; a a a a b -100 -10 200 1; 200 -100 -10", "the time between two pieces");
#if !WASM_NO_PAUSE
        // Waiting for more: bytes, the end, the time, and somebody who closes it.
        q = Begin();
        q.Part(Body(null, 200));
        Execution more = raw.I.Begin("more", id, long.MaxValue);
        got = more.Run(1000) + " ";
        raw.Http.Update();
        got += more.Run(1000) + " ";
        q.Part(Body("a"));
        raw.Http.Update();
        got += more.Run(1000) + " " + raw.I.Begin("more", id, long.MaxValue).Run(1000) + raw.Read(id) + " ";
        more = raw.I.Begin("more", id, 10000000);
        got += more.Run(1000) + " ";
        Wait(20);
        got += more.Run(1000) + " " + raw.I.Begin("more", id, 0).Run(1000) + " ";
        more = raw.I.Begin("more", id, long.MaxValue);
        got += more.Run(1000) + " ";
        raw.I.Call("close", id);
        Same(got + more.Run(1000), "False False True Truea False True True False True", "waits for more");
        q = Begin();
        q.Part(Body(null, 200));
        raw.Answers[0](null);
        Same(
            raw.I.Begin("more", id, long.MaxValue).Run(1000) + " " + raw.Read(id),
            "True -39",
            "waits for more at the end"
        );
        // A piece ends the wait for anything, too.
        q = Begin();
        q.Part(Body(null, 200));
        raw.I.Call("wait", 0);
        more = raw.I.Begin("wait", long.MaxValue);
        got = more.Run(1000) + " ";
        q.Part(Body("a"));
        raw.Http.Update();
        Same(got + more.Run(1000), "False True", "a piece ends a wait");
#endif
    }

    static int Rules()
    {
        var module = new Module(Through());
        HttpRules New()
        {
            return new HttpRules
            {
                Hosts = new[]
                {
                    "api.example.com",
                    "Api.example.com:8443",
                    "http://localhost:8080",
                    "[::1]:99",
                    "http://plain.example.com",
                    "a|b",
                    "a;b",
                },
                RequestsAtOnce = 4,
                RequestsInMinute = 1000,
            };
        }
        var raw = new Raw(module, New());
        foreach (
            string line in new[]
            {
                "GET https api.example.com /a?b=c > https://api.example.com/a?b=c",
                "GET https API.Example.com:443 /a > https://api.example.com/a",
                "GET https api.example.com:8443 /a > https://api.example.com:8443/a",
                "GET http localhost:8080 / > http://localhost:8080/",
                "GET https [::1]:99 / > https://[::1]:99/",
                "GET https api.example.com ?a > https://api.example.com/?a",
                "GET https api.example.com /ü > https://api.example.com/%C3%BC",
                "GET https api.example.com /\"\\^{|}<`> > https://api.example.com/%22%5C%5E%7B%7C%7D%3C%60%3E",
                // The server stays the one of the list, whatever the path looks like.
                "GET https api.example.com //evil.com/x > https://api.example.com//evil.com/x",
                "GET https api.example.com @evil.com/x > https://api.example.com/@evil.com/x",
                "GET https api.example.com :1/x > https://api.example.com/:1/x",
                "GET http plain.example.com:80 / > http://plain.example.com/",
                "GET http plain.example.com:443 / > Denied",
                "GET https localhost:8080 / > Denied",
                "GET http api.example.com / > Denied",
                "GET http api.example.com:443 / > Denied",
                "GET https api.example.com:80 / > Denied",
                "GET https api.example.com:444 / > Denied",
                "GET https evil.com / > Denied",
                // Also when the list has such a name by mistake.
                "GET https a|b / > Denied",
                "GET https a;b / > Denied",
                "GET https api.example.com.evil.com / > Denied",
                "GET https api.example.com. / > Denied",
                "GET https xapi.example.com / > Denied",
                "GET https example.com / > Denied",
                "GET https me@api.example.com / > Denied",
                "GET https api.example.com@evil.com / > Denied",
                "GET https api.example.com:443@evil.com / > Denied",
                "GET https evil.com/api.example.com / > Denied",
                "GET https evil.com#api.example.com / > Denied",
                "GET https evil.com\\api.example.com / > Denied",
                "GET https api.example.com%00 / > Denied",
                "GET https ａpi.example.com / > Denied",
                "GET https http://localhost:8080 / > Denied",
                "GET https  / > Denied",
                "GET ftp api.example.com / > Denied",
                "GET HTTPS api.example.com / > Denied",
                "GET https api.example.com /a#b > WrongUrl",
                "GET https api.example.com /a\rb > WrongUrl",
                "GET https api.example.com /a\0b > WrongUrl",
                "CONNECT https api.example.com / > WrongMethod",
                "TRACE https api.example.com / > WrongMethod",
                "get https api.example.com / > WrongMethod",
                "GET\r https api.example.com / > WrongMethod",
                " https api.example.com / > WrongMethod",
                "GET https api.example.com /" + new string('a', 3000) + " > UrlTooLong",
            }
        )
        {
            int at = line.LastIndexOf(" > ", StringComparison.Ordinal);
            string[] p = line.Substring(0, at).Split(' ');
            Same(
                raw.Try(p[0] + "\n" + p[1] + "\n" + p[2] + "\n" + p[3] + "\n"),
                line.Substring(at + 3),
                line.Substring(0, Math.Min(60, line.Length))
            );
        }
        Same(raw.Try("GET\nhttps\napi.example.com\n/ x\n"), "WrongUrl", "a blank in a path");
        Same(raw.Try("GET\nhttps\napi.example.com\n"), "ProtocolError", "a head that ends early");
        Same(raw.Try("GET\nhttps\napi.example.com\n/\nx\n"), "ProtocolError", "a name without a value");
        const string good = "GET\nhttps\napi.example.com\n/\n",
            goes = "https://api.example.com/";
        foreach (
            string one in new[]
            {
                "x-a|b c|" + goes,
                "x-a||" + goes,
                "authorization|Bearer x|" + goes,
                "content-length|0|" + goes,
                "content-length|1|RequestTooLong",
                "Content-Length|00|RequestTooLong",
                "Host|evil.com|ProtocolError",
                "Transfer-Encoding|chunked|ProtocolError",
                "connection|close|ProtocolError",
                "upgrade|h2c|ProtocolError",
                "TE|trailers|ProtocolError",
                "x a|b|ProtocolError",
                "x:a|b|ProtocolError",
                "|b|ProtocolError",
                "x-a\r|b|ProtocolError",
                "x-a|b\r|ProtocolError",
                "x-a|b\0|ProtocolError",
                "x-a|\u00C3\u00BC|ProtocolError",
                "x-a|" + new string('b', 9000) + "|HeadersTooLong",
            }
        )
        {
            string[] p = one.Split('|');
            Same(raw.Try(good + p[0] + "\n" + p[1] + "\n"), p[2], "the header " + p[0]);
        }

        // Bodies.
        raw = new Raw(
            module,
            new HttpRules
            {
                Hosts = new[] { "api.example.com" },
                BytesSent = 1000,
                BytesHeld = 2500,
            }
        );
        long id = raw.I.Call("open");
        raw.I.Memory.Write(1000, new byte[] { 1, 2, 3 });
        Same(raw.Write(id, 3) + " " + raw.Write(id, 997) + " " + raw.Write(id, 1), "0 0 -18", "a body to its limit");
        Same(
            raw.Send(id, good.Replace("GET", "POST"), 1500000000, true)
                + " "
                + raw.Sent[0].Body.Length
                + raw.Sent[0].Body[1]
                + " "
                + raw.Sent[0].Seconds,
            "0 10002 1.5",
            "a body goes out"
        );
        Same(
            raw.Write(id, 1) + " " + raw.Send(id, good) + " " + raw.I.Call("state", id),
            "-36 -36 0",
            "nothing goes behind it"
        );
        // The network has the 1,000 bytes until its answer is there.
        long late = raw.I.Call("open"),
            more = raw.I.Call("open");
        string some = raw.Write(late, 1000) + " " + raw.Write(more, 501);
        raw.I.Call("close", id);
        some += " " + raw.Write(more, 501);
        raw.Answers[0](null);
        raw.Http.Update();
        Same(some + " " + raw.Write(more, 501), "0 -18 -18 0", "a body that the network has");
        raw.I.Call("close", late);
        raw.I.Call("close", more);
        long two = raw.I.Call("open"),
            three = raw.I.Call("open"),
            four = raw.I.Call("open");
        Same(
            raw.Write(two, 1000)
                + " "
                + raw.Write(three, 1000)
                + " "
                + raw.Write(four, 501)
                + " "
                + raw.Write(four, 500),
            "0 0 -18 0",
            "bodies together"
        );
        raw.I.Call("close", two);
        Same(raw.Write(four, 500).ToString(), "0", "a closed one is free");
#if !WASM_NO_PAUSE
        // Each refusal is a sentence for the log, so it takes steps like the work that it is: too long, and too much together.
        foreach (var (what, length) in new[] { (two = raw.I.Call("open"), 1001), (two, 1000) })
        {
            raw.Log.Clear();
            Execution one = raw.I.Begin("write", what, 1000, length);
            one.Run(100000);
            Same(raw.Log.Count + " " + (one.Steps > 1000), "1 True", "a refusal takes steps, " + length);
        }
#endif

        // Answers.
        string Answer(WasiResponse answer, HttpRules rules = null)
        {
            var r = new Raw(module, rules ?? New());
            long k = r.I.Call("open");
            r.Send(k, good);
            r.Answers[0](answer);
            // The second one does not count.
            r.Answers[0](new WasiResponse { Status = 299 });
            r.Http.Update();
            long s = r.I.Call("state", k);
            if (s < 0)
                return ((HttpError)(-s)).ToString();
            string all = s.ToString();
            for (int what = 0; what < 2; what++)
            for (int at = 0, n; (n = (int)r.I.Call("read", k, what, at, 5000, 7)) > 0; at += n)
                all += (at == 0 ? "|" : "") + r.I.Memory.Text(5000, n);
            return all.Replace("\n", ";") + "|" + r.I.Call("read", k, 1, 0, 5000, 7);
        }
        byte[] body = Encoding.UTF8.GetBytes("0123456789");
        Same(
            Answer(
                new WasiResponse
                {
                    Status = 200,
                    Headers = new[] { "a", "b", "c", "" },
                    Body = body,
                }
            ),
            "200|a;b;c;;|0123456789|0",
            "an answer, once"
        );
        Same(
            Answer(
                new WasiResponse
                {
                    Status = 204,
                    Headers = new[] { "a\n", "b", "a", "b\nc", "ü", "x", "y", null, "z" },
                    Body = null,
                }
            ),
            "204|0",
            "headers that are none"
        );
        Same(
            Answer(null) + Answer(new WasiResponse()) + Answer(new WasiResponse { Status = 1000 }),
            "InternalErrorProtocolErrorProtocolError",
            "no answer"
        );
        Same(Answer(new WasiResponse { Error = HttpError.TlsError, Status = 200 }), "TlsError", "an error");
        Same(
            Answer(
                new WasiResponse { Status = 200, Body = body },
                new HttpRules { Hosts = New().Hosts, BytesReceived = 9 }
            )
                + Answer(
                    new WasiResponse { Status = 200, Body = body },
                    new HttpRules { Hosts = New().Hosts, BytesHeld = 9 }
                )
                + Answer(
                    new WasiResponse { Status = 200, Headers = new[] { "a", "0123456789" } },
                    new HttpRules { Hosts = New().Hosts, BytesOfHeaders = 12 }
                ),
            "AnswerTooLongAnswerTooLongAnswerHeadersTooLong",
            "too much"
        );

        Same(
            Answer(
                new WasiResponse { Status = 200, Headers = new[] { "a", "\t", "b", "\x7f", "c", "\u0100", "d_e", "f" } }
            ) + Answer(new WasiResponse { Status = 200, Headers = null }),
            "200|a;\t;d_e;f;|0200|0",
            "which letters a value has"
        );
        Rest(module, New);
        Servers(module);
        UnderWay(module, New);
        InPieces(module, New);
        Whole(module, New);
        NoLimits(module);

        // How many.
        raw = new Raw(
            module,
            new HttpRules
            {
                Hosts = New().Hosts,
                RequestsAtOnce = 2,
                RequestsInMinute = 4,
            }
        );
        string many = "";
        for (int i = 0; i < 3; i++)
            many += raw.Send(raw.I.Call("open"), good) + " ";
        raw.Answers[0](new WasiResponse { Status = 200 });
        raw.Answers[1](new WasiResponse { Status = 200 });
        raw.Http.Update();
        for (int i = 0; i < 3; i++)
            many += raw.Send(raw.I.Call("open"), good) + " ";
        for (int i = 2; i < 4; i++)
            raw.Answers[i](new WasiResponse { Status = 200 });
        raw.Http.Update();
        many += raw.Send(raw.I.Call("open"), good);
        Same(many, "0 0 -12 0 0 -12 -12", "at once and in a minute");
        Same(
            string.Join("; ", raw.Log),
            "more than 2 requests at once; more than 2 requests at once; more than 4 requests in a minute",
            "what the log says"
        );
        many = "";
        for (int i = 0; i < 1010; i++)
            many = raw.I.Call("open").ToString();
        Same(many, "-12", "requests that nobody closes");
        raw.I.Call("close", 500);
        Same(raw.I.Call("open") + " " + raw.I.Call("open"), "500 -12", "one that was closed makes room for one");

        // The next minute, without waiting for it.
        typeof(WasiHttp)
            .GetField("minute", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .SetValue(raw.Http, 0L);
        Same(raw.Send(500, good) + "", "0", "a minute later");

        // An answer for a request that the program let go of takes nothing of what bodies may have together.
        raw = new Raw(module, new HttpRules { Hosts = New().Hosts, BytesHeld = 1000 });
        for (int i = 0; i < 3; i++)
        {
            id = raw.I.Call("open");
            raw.Send(id, good);
            raw.I.Call("close", id);
            raw.Answers[i](new WasiResponse { Status = 200, Body = new byte[600] });
            raw.Http.Update();
        }
        id = raw.I.Call("open");
        raw.Send(id, good);
        raw.Answers[3](new WasiResponse { Status = 200, Body = new byte[600] });
        raw.Http.Update();
        Same(raw.I.Call("state", id) + "", "200", "bodies that nobody waits for");

        // Frames pass while the program writes its request: its time begins when it is sent. And after an answer no time counts.
        raw = new Raw(module, new HttpRules { Hosts = New().Hosts, Seconds = 0.02 });
        id = raw.I.Call("open");
        raw.Http.Update();
        string timed = raw.Send(id, good) + " " + raw.I.Call("state", id);
        raw.Answers[0](new WasiResponse { Status = 200 });
        raw.Http.Update();
        System.Threading.Thread.Sleep(30);
        raw.Http.Update();
        Same(timed + " " + raw.I.Call("state", id), "0 0 200", "no time before it is sent, and none after its answer");

        // Time, another thread, and an answer that nobody waits for any more.
        raw = new Raw(module, new HttpRules { Hosts = New().Hosts, Seconds = 0.03 });
        id = raw.I.Call("open");
        two = raw.I.Call("open");
        raw.Send(id, good);
        raw.Send(two, good, 0);
        System.Threading.Thread.Sleep(5);
        raw.Http.Update();
        string times = raw.I.Call("state", id) + " " + raw.I.Call("state", two);
        System.Threading.Thread.Sleep(40);
        raw.Http.Update();
        raw.Answers[0](new WasiResponse { Status = 200 });
        raw.Http.Update();
        Same(times + " " + raw.I.Call("state", id), "0 -10 -10", "times");
        raw = new Raw(module, New());
        id = raw.I.Call("open");
        raw.Send(id, good);
        Execution wait = raw.I.Begin("answer", id),
            until = null;
        bool early = wait.Run(1000);
        var thread = new System.Threading.Thread(() => raw.Answers[0](new WasiResponse { Status = 201 }));
        thread.Start();
        thread.Join();
        early |= wait.Run(1000);
        raw.Http.Update();
        Same(early + " " + wait.Run(1000) + " " + raw.I.Call("state", id), "False True 201", "waits for one");
        // The answer came between the question and the wait: the wait must not miss it.
        Same(raw.I.Begin("wait", long.MaxValue).Run(1000).ToString(), "True", "a wait after an answer");
        until = raw.I.Begin("wait", 20000000);
        early = until.Run(1000);
        raw.Http.Update();
        early |= until.Run(1000);
        System.Threading.Thread.Sleep(30);
        raw.Http.Update();
        Same(early + " " + until.Run(1000), "False True", "a wait for some time");
        id = raw.I.Call("open");
        raw.Send(id, good);
        raw.I.Call("close", id);
        raw.Answers[1](new WasiResponse { Status = 200 });
        raw.Http.Update();
        Same(raw.I.Call("open").ToString(), id.ToString(), "a closed one that is answered");

        // Any numbers. It ends in a WasmTrap or goes on, and what goes out has a server of the list.
        var random = new Random(1);
        long[] places = { 0, 1, 2, 3, 1000, 65535, 131071, 131072, int.MaxValue, int.MinValue, -1, uint.MaxValue };
        int all0 = 0;
        for (int round = 0; round < 300; round++)
        {
            raw = new Raw(module, New());
            raw.I.Memory.Write(0, Encoding.UTF8.GetBytes(good));
            for (int i = 0; i < 100; i++)
            {
                string[] f = functions[random.Next(functions.Length - 3)].Split(' ');
                var with = new long[f[1].IndexOf(':')];
                for (int k = 0; k < with.Length; k++)
                    with[k] = random.Next(3) == 0 ? places[random.Next(places.Length)] : random.Next(40);
                // The right head now and then, or nothing ever goes out.
                if (f[0] == "send" && random.Next(2) == 0)
                    with = new long[] { random.Next(5), 0, good.Length, with[3], with[4] };
                tests++;
                try
                {
                    raw.I.Call(f[0], with);
                    if (raw.Answers.Count > 0 && random.Next(3) == 0)
                    {
                        int which = random.Next(raw.Answers.Count);
                        var gives = new WasiResponse { Status = random.Next(1100), Body = new byte[random.Next(100)] };
                        if (raw.Sent[which].Part != null && random.Next(2) == 0)
                            raw.Sent[which].Part(gives);
                        else
                            raw.Answers[which](gives);
                    }
                    raw.Http.Update();
                }
                catch (WasmTrap) { }
                catch (Exception e)
                {
                    wrong++;
                    Console.WriteLine("WRONG " + f[0] + " " + string.Join(" ", with) + ": " + e);
                }
            }
            all0 += raw.Sent.Count;
            foreach (WasiRequest q in raw.Sent)
                Same(q.Url.StartsWith("https://api.example.com/", StringComparison.Ordinal).ToString(), "True", q.Url);
        }
        Same((all0 > 20).ToString(), "True", "random calls send something");
        Console.WriteLine("rules: " + tests + " tests, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }

    // A program and its plugins with some bytes changed: it ends in a WasmTrap or goes on, soon, and asks no other server.
    static int Damage(string[] a)
    {
        int count = int.Parse(a[1]),
            ends = 0,
            traps = 0;
        var random = new Random(int.Parse(a[2]));
        var files = new List<byte[]>();
        for (int i = 3; i < a.Length; i++)
            files.Add(File.ReadAllBytes(a[i]));
        double slowest = 0;
        for (int round = 0; round < count; round++)
        {
            var some = new List<byte[]>();
            foreach (byte[] one in files)
                some.Add((byte[])one.Clone());
            for (int k = random.Next(1, 4); k > 0; k--)
            {
                byte[] target = some[random.Next(some.Count)];
                target[random.Next(8, target.Length)] = (byte)random.Next(256);
            }
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var http = new WasiHttp(
                new HttpRules { Hosts = new[] { "http://127.0.0.1:8080" }, Seconds = 0.05 },
                (q, answer) =>
                {
                    if (!q.Url.StartsWith("http://127.0.0.1:8080/", StringComparison.Ordinal))
                        throw new Exception("asks " + q.Url);
                    Fake(q, answer);
                }
            );
            var services = new Services
            {
                Files = FileSystem(),
                Arguments = new[] { "asks", "http://127.0.0.1:8080", "http://localhost:8080" },
                Write = (stream, bytes) => { },
            };
            tests++;
            try
            {
                ComponentInstance one = Start(
                    http,
                    services,
                    some,
                    true,
                    new Limits { Fuel = 20000000, Bytes = 32 << 20 }
                );
                ComponentCall run = one.Begin(one.RunName);
                while (!run.Run(100000) && watch.Elapsed.TotalSeconds < 3)
                {
                    Fakes();
                    http.Update();
                }
                ends++;
            }
            catch (WasmTrap)
            {
                traps++;
            }
            catch (Exception e)
            {
                wrong++;
                Console.WriteLine("WRONG " + round + ": " + e);
            }
            later.Clear();
            slowest = Math.Max(slowest, watch.Elapsed.TotalSeconds);
        }
        Console.WriteLine(
            "damaged: "
                + tests
                + " tests, "
                + traps
                + " stopped, "
                + ends
                + " ran, "
                + wrong
                + " wrong, the slowest took "
                + slowest.ToString("F1")
                + " s"
        );
        return wrong == 0 ? 0 : 1;
    }
}
