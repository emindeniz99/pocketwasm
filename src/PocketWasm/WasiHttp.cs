// HTTP for programs of WASI, over one function of the game. The plugins wasi2http.wasm and http3.wasm make the interfaces wasi:http of it. A game gives the rules.
#if !WASM_NO_SERVICES && !WASM_NO_HTTP && !WASM_NO_PAUSE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace PocketWasm
{
    /// <summary>What a program may ask of the network. At first it asks any server over https. For programs of strangers write a list into <see cref="Hosts"/>.</summary>
    public sealed class HttpRules
    {
        /// <summary>The servers: "*" is any, over https and with any port, and "http://*" any without TLS. Or each written out: "api.example.com", "api.example.com:8443", and one without TLS begins with "http://". Nothing else goes out, whatever a program tries, and with an empty list nothing at all. A line that is no server, see <see cref="IsServer"/>, allows nothing.</summary>
        public string[] Hosts = { "*" };

        /// <summary>Whether this line of <see cref="Hosts"/> names a server, or any: a name of ASCII letters, digits, hyphens and points, or an address such as 127.0.0.1 or [::1], perhaps with a port, and nothing behind it.</summary>
        public static bool IsServer(string line)
        {
            return line == "*" || line == "https://*" || line == "http://*" || Server(line) != null;
        }

        // Whether the list has this server, which comes from Server().
        internal bool Has(string server)
        {
            bool isSafe = server[4] == 's';
            for (int i = 0; Hosts != null && i < Hosts.Length; i++)
                if (
                    isSafe && Hosts[i] == "*"
                    || Hosts[i] == (isSafe ? "https://*" : "http://*")
                    || Server(Hosts[i]) == server
                )
                    return true;
            return false;
        }

        // The begin of the URL for a server: how, name and port, without the port that is the usual one. Null for all that a parser of URLs could take for another server than the next parser: UnityWebRequest, curl and browsers have one each.
        internal static string Server(string line)
        {
            string s = (line ?? "").ToLowerInvariant(),
                how = "https://";
            if (s.StartsWith("http://", StringComparison.Ordinal))
                how = "http://";
            if (s.StartsWith(how, StringComparison.Ordinal))
                s = s.Substring(how.Length);
            bool six = s.Length > 0 && s[0] == '[';
            int end = six ? s.IndexOf(']') + 1 : s.IndexOf(':');
            if (end < 0)
                end = s.Length;
            if (six ? !IsSix(s, end) : !IsName(s, end))
                return null;
            int port = 0;
            for (int i = end + 1; i < s.Length && port < 65536; i++)
                port = s[i] >= '0' && s[i] <= '9' ? port * 10 + s[i] - '0' : 65536;
            if (end < s.Length && (s[end] != ':' || port == 0 || port > 65535 || s[end + 1] == '0'))
                return null;
            return how + (port == (how.Length == 8 ? 443 : 80) ? s.Substring(0, end) : s);
        }

        static bool IsSix(string s, int end)
        {
            int colons = 0;
            for (int i = 1; i < end - 1; i++)
                if (s[i] == ':')
                    colons++;
                else if (!(s[i] >= '0' && s[i] <= '9' || s[i] >= 'a' && s[i] <= 'f' || s[i] == '.'))
                    return false;
            return colons > 1;
        }

        // Parts with points between them. When the last one is a number, four numbers: 010.1, 127.1 and 0x7f.1 are addresses too, and not everywhere the same.
        static bool IsName(string s, int end)
        {
            int parts = 0,
                numbers = 0,
                from = 0;
            bool isNumber = false;
            for (int i = 0; i <= end; i++)
            {
                if (i < end && s[i] != '.')
                {
                    if (!(s[i] >= 'a' && s[i] <= 'z' || s[i] >= '0' && s[i] <= '9' || s[i] == '-'))
                        return false;
                    continue;
                }
                if (i == from)
                    return false;
                bool isPlain = true;
                int value = 0;
                for (int k = from; k < i; k++)
                {
                    isPlain &= s[k] >= '0' && s[k] <= '9';
                    value = Math.Min(256, value * 10 + s[k] - '0');
                }
                isNumber = isPlain || i > from + 1 && s[from] == '0' && s[from + 1] == 'x';
                if (isPlain && value < 256 && (s[from] != '0' || i == from + 1))
                    numbers++;
                parts++;
                from = i + 1;
            }
            return !isNumber || parts == 4 && numbers == 4;
        }

        /// <summary>Those that a program may use. CONNECT and TRACE never go out.</summary>
        public string[] Methods = { "GET", "HEAD", "POST", "PUT", "DELETE", "OPTIONS", "PATCH" };

        /// <summary>For the numbers of requests and bytes here: as many as the program wants. What waits in memory ends at <see cref="BytesHeld"/> all the same.</summary>
        public const int NoLimit = int.MaxValue;

        /// <summary>At once: those that the network has, also when the program gave one up, until its answer came. For programs of strangers write numbers here, such as 4 and 30: a server of somebody else could hear of a loop without an end from each player.</summary>
        public int RequestsAtOnce = NoLimit,
            RequestsInMinute = NoLimit;
        public int LettersInUrl = 2000,
            BytesOfHeaders = 8000;

        /// <summary>Of the body of one request.</summary>
        public int BytesSent = NoLimit;

        /// <summary>Of one answer that the program gets as a whole. One that it takes in pieces can be longer and need not end.</summary>
        public int BytesReceived = NoLimit;

        /// <summary>All bodies together that wait in memory: those that the program has not read to the end yet, and those that the network still sends. So one body has no more than this either, unless the program takes it in pieces. One that comes faster than the program reads breaks off here; a network that can wait does so when half of it waits. A language with a garbage collector, such as JavaScript, lets go of them late.</summary>
        public int BytesHeld = 32000000;

        /// <summary>How long until the head of an answer is there, and then how long from one byte to the next. So a long answer comes to its end, and one that says something now and then stays open. A program can ask for less. A large body on a slow network needs more.</summary>
        public double Seconds = 30;
    }

    /// <summary>A request that is checked. The game sends it, and adds what the program must not see, such as a key.</summary>
    public sealed class WasiRequest
    {
        public string Method,
            Url;

        /// <summary>Names and values in turn. A value has one character for each byte.</summary>
        public string[] Headers;

        /// <summary>Null: there is none.</summary>
        public byte[] Body;

        /// <summary>A longer answer is an error, so stop reading there. When you call <see cref="Part"/> it is as much as you may hold before you give it.</summary>
        public int MaxBytes;

        /// <summary>How long until the head is there. Who calls <see cref="Part"/> need not count: Stop comes.</summary>
        public double Seconds;

        /// <summary>Set it in your function, to what ends this request in the network: it is called once when the program gave the request up, its time is over or too much came, from the thread of the program. The answer has to come all the same, with any error, and the request counts until then.</summary>
        public Action Stop;

        /// <summary>Takes the answer as it comes. Call this from any thread, first with Status and Headers as soon as they are there, and then with each new piece of the body in Body, an array that stays as it is. False: much waits for the program, so read no more from the network until <c>Part(null)</c>, which only asks, says true. A network that cannot wait goes on, and the program gets an error when it is too much. At the end give the answer as always: what came already need not be in it, and its Error says how it ended. Who does not look at this and gives the whole answer at the end is right too, but a program that wants an answer in pieces gets it late, and each answer stays with you until then.</summary>
        public Func<WasiResponse, bool> Part;
    }

    /// <summary>What came back, or why nothing did.</summary>
    public sealed class WasiResponse
    {
        public HttpError Error;
        public int Status;

        /// <summary>Names and values in turn.</summary>
        public string[] Headers = new string[0];
        public byte[] Body = new byte[0];
    }

    /// <summary>Those of the names in wasi:http that a game can tell apart, with their places there plus one.</summary>
    public enum HttpError
    {
        None = 0,
        DnsError = 2,
        NotFound = 3,
        Unavailable = 4,
        Refused = 7,
        Terminated = 8,
        Timeout = 10,
        LimitReached = 12,
        TlsError = 13,
        Denied = 16,
        RequestTooLong = 18,
        WrongMethod = 19,
        WrongUrl = 20,
        UrlTooLong = 21,
        HeadersTooLong = 22,
        AnswerHeadersTooLong = 27,
        AnswerTooLong = 29,
        ProtocolError = 36,
        InternalError = 39,
    }

    /// <summary>
    /// The network of one program. Make one, start the program with <see cref="Start"/>, run it with Begin and in pieces, and call <see cref="Update"/> in each frame: answers arrive there.
    /// </summary>
    public sealed class WasiHttp
    {
        sealed class One
        {
            // Of the request, and when that is sent of the answer: the bytes that wait to be read, from a place on.
            public byte[] Body = new byte[0];
            public int From,
                Length;

            // InPieces: the answer comes as it comes. IsOver: and nothing comes any more, for this reason.
            public bool IsSent,
                InPieces,
                IsOver;
            public HttpError Error;

            // Of the answer, or -error. 0 while there is none.
            public int Status;
            public byte[] Headers = new byte[0];

            // Until when something has to come, and how long that is between two pieces.
            public long Until,
                WaitUntil = long.MaxValue;
            public double Pause;
            public Pending Wait;

            // What came and was not looked at yet, with something for each piece. Under the lock.
            public int Coming;

            // While the network has it.
            public WasiRequest Request;
        }

        sealed class Came
        {
            public One To;
            public WasiResponse Answer;
            public bool IsPart;
            public Came Next;
        }

        readonly HttpRules rules;
        readonly Action<WasiRequest, Action<WasiResponse>> send;

        // By the number that the plugin has for it, from 1 on.
        readonly List<One> open = new List<One>();

        // What came from any thread, the first one first. A Queue would bring 5 KB of .NET into the app.
        readonly object door = new object();
        Came first,
            last;
        Pending waits;
        long waitsUntil,
            minute;
        int inMinute,
            held;

        // How many the network has, and the bytes of their bodies.
        int underWay,
            sending;
        bool news;

        // Each costs a small object here, so there is an end to it.
        const int MaxOpen = 1000;

        // What read says when nothing is there yet. No error has this number.
        const int NotYet = -100;

        /// <summary>Gets a sentence for each request that the rules stop, for the log. The program only learns that it was denied. It may come some thousand times in a frame, so write no more than some lines of them.</summary>
        public Action<string> Refused;

        /// <param name="send">Sends a request and gives the answer, always and once, now or later and from any thread. It sets <see cref="WasiRequest.Stop"/>, and gives what came before the end to <see cref="WasiRequest.Part"/>. It must not follow a redirect to another server, and must not add cookies of the game: the program sees what comes back.</param>
        public WasiHttp(HttpRules rules, Action<WasiRequest, Action<WasiResponse>> send)
        {
            this.rules = rules ?? throw new ArgumentNullException(nameof(rules));
            this.send = send ?? throw new ArgumentNullException(nameof(send));
        }

#if WASM_COMPONENTS
        /// <summary>As <see cref="ComponentInstance.Start"/>, with the network for the plugins that want it.</summary>
        public ComponentInstance Start(
            Services services,
            ComponentFile program,
            ComponentFile[] between,
            ComponentImports imports = null,
            Limits limits = null
        )
        {
            var store = new Store(limits);
            Imports all = AddTo(services.AddTo(new Imports()));
            ComponentImports functions = new ComponentImports()
                .Add("app:services/raw", all, "app")
                .Add("app:services/async-raw", all, "app")
                .Add("app:services/sockets", all, "sockets")
                .Add("app:services/async-sockets", all, "sockets")
                .Add("app:services/http", all, "http")
                .Add("app:services/async-http", all, "http");
            imports = imports ?? new ComponentImports();
            foreach (ComponentFile one in between)
                imports.Add(new ComponentInstance(one, functions, store));
            return new ComponentInstance(program, imports, store);
        }
#endif

        static long Now
        {
            get { return Stopwatch.GetTimestamp(); }
        }

        static long After(double seconds)
        {
            return Now + (long)(Math.Min(seconds, 1e6) * Stopwatch.Frequency) + 1;
        }

        /// <summary>Gives the answers that came and ends what took too long. Call it in each frame, from the thread that runs the program.</summary>
        public void Update()
        {
            Take();
            long now = Now;
            foreach (One one in open)
            {
                if (one == null)
                    continue;
                // Bytes that wait for the program are not the network's fault.
                if (one.IsSent && !one.IsOver && (one.Length == 0 || !one.InPieces) && one.Until <= now)
                    Set(one, new WasiResponse { Error = HttpError.Timeout }, false);
                if (one.WaitUntil <= now)
                    Wake(one);
            }
            if (waits != null && (news || waitsUntil <= now))
            {
                Pending w = waits;
                waits = null;
                news = false;
                w.Done();
            }
        }

        /// <summary>Lets go of all requests, for the next program, and stops them. An answer that still comes goes nowhere.</summary>
        public void Clear()
        {
            foreach (One one in open)
                if (one != null)
                    Stop(one);
            open.Clear();
            waits = null;
            news = false;
            held = 0;
        }

        // From any thread. Whether there is room for more.
        bool Put(One one, WasiResponse answer, bool isPart)
        {
            lock (door)
            {
                if (answer != null || !isPart)
                {
                    var next = new Came
                    {
                        To = one,
                        Answer = answer,
                        IsPart = isPart,
                    };
                    if (first == null)
                        first = next;
                    else
                        last.Next = next;
                    last = next;
                    one.Coming += Size(answer);
                }
                // The program reads a whole one only at its end, so nobody waits for that.
                return one.Coming + (one.InPieces ? one.Length : 0) <= rules.BytesHeld / 2;
            }
        }

        // A server can send a byte at a time, and each costs some objects here.
        static int Size(WasiResponse a)
        {
            return 100 + (a?.Body?.Length ?? 0);
        }

        void Take()
        {
            for (; ; )
            {
                Came next;
                lock (door)
                {
                    next = first;
                    if (next == null)
                        return;
                    first = next.Next;
                    next.To.Coming -= Size(next.Answer);
                }
                One one = next.To;
                // The second one for a request says nothing.
                if (one.Request == null)
                    continue;
                if (!next.IsPart)
                {
                    underWay--;
                    sending -= Sent(one.Request);
                    one.Request = null;
                }
                // It may be late: the program let go of it, or its time was over.
                if (!one.IsOver && Place(one) >= 0)
                    Set(one, next.Answer, next.IsPart);
            }
        }

        static int Sent(WasiRequest q)
        {
            return q.Body != null ? q.Body.Length : 0;
        }

        // The network may not know yet that nobody wants it.
        static void Stop(One one)
        {
            Action stop = one.Request?.Stop;
            if (stop == null)
                return;
            one.Request.Stop = null;
            stop();
        }

        // The answer, or a piece of one. What the game says is checked too: a program must not get more than the rules allow, whoever answers.
        void Set(One one, WasiResponse a, bool isPart)
        {
            HttpError error = a == null ? HttpError.InternalError : a.Error;
            bool isHead = one.Status == 0;
            if (isHead && error == HttpError.None)
                error = Head(one, a);
            byte[] more = a?.Body ?? new byte[0];
            if (error == HttpError.None && !one.InPieces && more.Length > rules.BytesReceived - one.Length)
                error = HttpError.AnswerTooLong;
            if (error == HttpError.None && more.Length > Room)
                error = (HttpError)(
                    -Refuse("bodies of more than " + rules.BytesHeld + " bytes together", HttpError.AnswerTooLong)
                );
            if (error == HttpError.None && more.Length > 0)
                Add(one, more);
            if (isHead && error == HttpError.None)
                one.Status = a.Status;
            // The program has nothing of a whole one yet.
            if (error != HttpError.None && (isHead || !one.InPieces))
            {
                LetGo(one);
                one.Headers = new byte[0];
                one.Status = -(int)error;
            }
            one.Error = error;
            one.IsOver = !isPart || error != HttpError.None;
            one.Until = After(one.Pause);
            if (one.InPieces || one.IsOver)
            {
                news = true;
                Wake(one);
            }
            if (error != HttpError.None)
                Stop(one);
        }

        // What the program may know: a whole answer only when all of it is there.
        static int State(One one)
        {
            return one.InPieces || one.IsOver ? one.Status : 0;
        }

        static void Wake(One one)
        {
            one.Wait?.Done();
            one.Wait = null;
            one.WaitUntil = long.MaxValue;
        }

        // No array of .NET is longer.
        static int Twice(int length)
        {
            return (int)Math.Min(2L * length, 0x7FFFFFC7);
        }

        // For bodies, beside those that are here or with the network.
        int Room
        {
            get { return rules.BytesHeld - held - sending; }
        }

        // Behind the bytes that wait.
        void Add(One one, byte[] more)
        {
            int length = one.Length + more.Length,
                end = one.From + one.Length;
            if (one.Length == 0)
            {
                one.Body = more;
                one.From = 0;
            }
            else
            {
                if (end + more.Length > one.Body.Length)
                {
                    var larger = new byte[Twice(length)];
                    Array.Copy(one.Body, one.From, larger, 0, one.Length);
                    one.Body = larger;
                    one.From = 0;
                    end = one.Length;
                }
                Array.Copy(more, 0, one.Body, end, more.Length);
            }
            one.Length = length;
            held += more.Length;
        }

        HttpError Head(One one, WasiResponse a)
        {
            if (a.Status < 100 || a.Status > 999)
                return HttpError.ProtocolError;
            var headers = new List<string>();
            int length = 0;
            for (int i = 0; a.Headers != null && i + 1 < a.Headers.Length; i += 2)
                if (IsToken(a.Headers[i]) && IsValue(a.Headers[i + 1]))
                {
                    headers.Add(a.Headers[i]);
                    headers.Add(a.Headers[i + 1]);
                    length += a.Headers[i].Length + a.Headers[i + 1].Length + 2;
                }
            if (length > rules.BytesOfHeaders)
                return HttpError.AnswerHeadersTooLong;
            one.Headers = Lines(headers);
            return HttpError.None;
        }

        // ---- the functions for the plugins: services.wit

        /// <summary>The functions of app:services/http and async-http, as the module "http". Start does this. For a component that the converter made a module of, give the imports to its instance.</summary>
        public Imports AddTo(Imports imports)
        {
            // open(): a number for a new request, or -error.
            imports.Add("http", "open", ":i", c =>
            {
                c.Spend(1000);
                int free = Place(null);
                if (free < 0 && open.Count >= MaxOpen)
                    return Refuse("more than " + MaxOpen + " requests that the program keeps", HttpError.LimitReached);
                if (free < 0)
                {
                    free = open.Count;
                    open.Add(null);
                }
                open[free] = new One();
                return free + 1;
            });
            // write(request, bytes): more of its body. 0 or -error.
            imports.Add("http", "write", "iii:i", c =>
            {
                One one = Find(c.Int(0));
                ReadOnlySpan<byte> more = c.Bytes(1);
                if (one.IsSent)
                    return -(int)HttpError.ProtocolError;
                bool isTooLong = more.Length > rules.BytesSent - one.Length;
                // For the sentence about it: a module can be refused again and again.
                if (isTooLong || more.Length > Room)
                    c.Spend(1000);
                if (isTooLong)
                    return Refuse("a body of more than " + rules.BytesSent + " bytes", HttpError.RequestTooLong);
                if (more.Length > Room)
                    return Refuse(
                        "bodies of more than " + rules.BytesHeld + " bytes together",
                        HttpError.RequestTooLong
                    );
                held += more.Length;
                c.Spend(100 + (more.Length >> 2));
                if (one.Length + more.Length > one.Body.Length)
                    Array.Resize(ref one.Body, Math.Min(rules.BytesSent, Twice(one.Length + more.Length)));
                more.CopyTo(new Span<byte>(one.Body, one.Length, more.Length));
                one.Length += more.Length;
                return 0;
            });
            // stream(request, nanoseconds): before send. The program takes the answer as it comes, and waits so long for a byte. 0 or -error.
            imports.Add("http", "stream", "il:i", c =>
            {
                One one = Find(c.Int(0));
                if (one.IsSent)
                    return -(int)HttpError.ProtocolError;
                one.InPieces = true;
                one.Pause = Seconds(c.Long(1));
                return 0;
            });
            // send(request, head, nanoseconds, body): head has the method, http or https, the authority, the path, and then names and values, each with a line end behind it. body: whether there is one. 0 or -error.
            imports.Add("http", "send", "iiili:i", c =>
            {
                One one = Find(c.Int(0));
                c.Spend(5000 + c.Bytes(1).Length * 8L);
                byte[] head = c.Bytes(1).ToArray();
                if (one.IsSent)
                    return -(int)HttpError.ProtocolError;
                if (head.Length > 2L * rules.LettersInUrl + rules.BytesOfHeaders + 1000)
                    return Refuse("too long a head", HttpError.HeadersTooLong);
                var lines = new List<string>();
                for (int i = 0, from = 0; i < head.Length; i++)
                    if (head[i] == '\n')
                    {
                        lines.Add(Letters(head, from, i - from));
                        from = i + 1;
                    }
                HttpError error = Check(lines, one, c.Int(4) != 0, Seconds(c.Long(3)), out var request);
                if (error != HttpError.None)
                    return -(int)error;
                one.IsSent = true;
                one.Until = After(request.Seconds);
                if (!one.InPieces)
                    one.Pause = request.Seconds;
                // Also of a whole one: so what comes counts for BytesHeld, and not only at its end.
                request.Part = part => Put(one, part, true);
                send(request, answer => Put(one, answer, false));
                // Behind it, for an exception of the game leaves nothing in the network.
                one.Request = request;
                underWay++;
                sending += Sent(request);
                return 0;
            });
            // state(request): 0 while nothing came, then the status, or -error. With stream as soon as the head is there.
            imports.Add("http", "state", "i:i", c =>
            {
                Take();
                return State(Find(c.Int(0)));
            });
            // read(request, what, from, to): bytes of the answer from a place on: its headers (what 0), or its body (1). How many, 0 at the end. With stream the body goes on where the last read ended, whatever the place: -100 when nothing is there yet, -error when it broke off, and with no room how many bytes wait.
            imports.Add("http", "read", "iiiii:i", c =>
            {
                One one = Find(c.Int(0));
                bool isBody = c.Int(1) != 0,
                    flows = isBody && one.InPieces;
                int from = c.Int(2),
                    room = c.Bytes(3).Length;
                if (flows)
                {
                    Take();
                    if (one.Status == 0)
                        return NotYet;
                    if (one.Length == 0)
                        return one.IsOver ? -(int)one.Error : NotYet;
                    if (room == 0)
                        return one.Length;
                    from = 0;
                }
                if (State(one) == 0)
                    return 0;
                int all = isBody ? one.Length : one.Headers.Length,
                    count = Math.Min(room, all - from);
                if (from < 0 || count <= 0)
                    return 0;
                c.Spend(100 + (count >> 2));
                c.Memory.Write(
                    c.Int(3),
                    isBody
                        ? new ReadOnlySpan<byte>(one.Body, one.From + from, count)
                        : new ReadOnlySpan<byte>(one.Headers, from, count)
                );
                if (flows && count < all)
                {
                    one.From += count;
                    one.Length -= count;
                    held -= count;
                }
                else if (isBody && from + count == all)
                {
                    LetGo(one);
                    one.Until = After(one.Pause);
                }
                return count;
            });
            // close(request): nobody wants it or its answer any more.
            imports.Add("http", "close", "i:", c =>
            {
                One one = Find(c.Int(0));
                open[c.Int(0) - 1] = null;
                LetGo(one);
                Stop(one);
                Wake(one);
                return 0;
            });
            // wait(nanoseconds): until something came, or this long. It may come back early.
            imports.Add("http", "wait", "l:", c =>
            {
                c.Spend(1000);
                Take();
                if (news || c.Long(0) <= 0)
                {
                    news = false;
                    return 0;
                }
                // One whose call was stopped waits no more.
                if (waits != null && !waits.IsOver)
                    throw new WasmTrap(TrapKind.Trap, "one program waits twice");
                waitsUntil = After(c.Long(0) / 1e9);
                waits = c.Later();
                return 0;
            });
            // answer(request): until this one has its answer, or somebody closes it. It may not be sent yet.
            imports.Add("http", "answer", "i:", c =>
            {
                c.Spend(1000);
                Take();
                One one = Find(c.Int(0));
                if (State(one) == 0)
                    one.Wait = c.Later();
                return 0;
            });
            // more(request, nanoseconds): until read has something to say, or this long.
            imports.Add("http", "more", "il:", c =>
            {
                c.Spend(1000);
                Take();
                One one = Find(c.Int(0));
                if (one.InPieces && one.Length > 0 || one.IsOver || c.Long(1) <= 0)
                    return 0;
                one.Wait = c.Later();
                one.WaitUntil = After(c.Long(1) / 1e9);
                return 0;
            });
            return imports;
        }

        // The bytes of its bodies. A body is read once, from its begin to its end.
        void LetGo(One one)
        {
            held -= one.Length;
            one.Length = one.From = 0;
            one.Body = null;
        }

        // What a program asks for, and no more than the rules allow.
        double Seconds(long nanoseconds)
        {
            return Math.Min(nanoseconds < 0 ? 0 : nanoseconds / 1e9, rules.Seconds);
        }

        // Not IndexOf, which brings comparers of .NET.
        int Place(One one)
        {
            for (int i = 0; i < open.Count; i++)
                if (open[i] == one)
                    return i;
            return -1;
        }

        One Find(int number)
        {
            One r = number > 0 && number <= open.Count ? open[number - 1] : null;
            return r ?? throw new WasmTrap(TrapKind.Trap, "no request has this number");
        }

        int Refuse(string why, HttpError error)
        {
            Refused?.Invoke(why);
            return -(int)error;
        }

        // ---- the checks. A plugin has done some of them, but a plugin is a download.

        HttpError Check(List<string> lines, One one, bool body, double seconds, out WasiRequest request)
        {
            request = null;
            if (lines.Count < 4 || (lines.Count & 1) != 0)
                return HttpError.ProtocolError;
            string method = lines[0],
                scheme = lines[1];
            if (!Has(rules.Methods, method) || method == "CONNECT" || method == "TRACE")
                return (HttpError)(-Refuse("the method " + method, HttpError.WrongMethod));
            if (scheme != "http" && scheme != "https")
                return (HttpError)(-Refuse("the scheme " + scheme, HttpError.Denied));
            string server = HttpRules.Server(scheme + "://" + lines[2]);
            if (server == null || !rules.Has(server))
                return (HttpError)(-Refuse("the server " + scheme + "://" + lines[2], HttpError.Denied));
            // Of the module's own text only the path goes out, and that begins with a slash.
            var url = new StringBuilder(server);
            string path = lines[3];
            if (path.Length == 0 || path[0] != '/')
                url.Append('/');
            foreach (char x in path)
                if (x <= ' ' || x == '#' || x == 127)
                    return HttpError.WrongUrl;
                else if (x > '~' || "\"<>\\^`{|}".IndexOf(x) >= 0)
                    url.Append('%').Append("0123456789ABCDEF"[x >> 4 & 15]).Append("0123456789ABCDEF"[x & 15]);
                else
                    url.Append(x);
            if (url.Length > rules.LettersInUrl)
                return (HttpError)(-Refuse("a URL of " + url.Length + " letters", HttpError.UrlTooLong));
            var headers = new List<string>();
            int size = 0;
            for (int i = 4; i < lines.Count; i += 2)
            {
                string name = lines[i],
                    value = lines[i + 1];
                if (!IsToken(name) || !IsValue(value) || IsOfConnection(name))
                    return HttpError.ProtocolError;
                // Networks differ: Unity refuses such a letter on iOS and sends other bytes for it on Android.
                foreach (char x in value)
                    if (x > 126)
                        return (HttpError)(
                            -Refuse("letters outside of ASCII in the header " + name, HttpError.ProtocolError)
                        );
                size += name.Length + value.Length + 2;
                // The body is whole, so its length is known. A program that says another one is wrong.
                if (string.Equals(name, "content-length", StringComparison.OrdinalIgnoreCase))
                {
                    if (value != one.Length.ToString(System.Globalization.CultureInfo.InvariantCulture))
                        return HttpError.RequestTooLong;
                    continue;
                }
                headers.Add(name);
                headers.Add(value);
            }
            if (size > rules.BytesOfHeaders)
                return (HttpError)(-Refuse("headers of " + size + " bytes", HttpError.HeadersTooLong));
            if (minute <= Now)
            {
                minute = After(60);
                inMinute = 0;
            }
            if (underWay >= rules.RequestsAtOnce)
                return (HttpError)(
                    -Refuse("more than " + rules.RequestsAtOnce + " requests at once", HttpError.LimitReached)
                );
            if (inMinute >= rules.RequestsInMinute)
                return (HttpError)(
                    -Refuse("more than " + rules.RequestsInMinute + " requests in a minute", HttpError.LimitReached)
                );
            inMinute++;
            byte[] content = null;
            // An empty body of a question is none: some libraries send one each time, and some servers refuse that.
            if (body && (one.Length > 0 || method != "GET" && method != "HEAD"))
                Array.Copy(one.Body, content = new byte[one.Length], one.Length);
            LetGo(one);
            request = new WasiRequest
            {
                Method = method,
                Url = url.ToString(),
                Headers = headers.ToArray(),
                Body = content,
                MaxBytes = one.InPieces ? rules.BytesHeld : Math.Min(rules.BytesReceived, rules.BytesHeld),
                Seconds = seconds,
            };
            return HttpError.None;
        }

        static bool IsToken(string s)
        {
            bool r = !string.IsNullOrEmpty(s);
            for (int i = 0; r && i < s.Length; i++)
                r =
                    s[i] >= 'a' && s[i] <= 'z'
                    || s[i] >= 'A' && s[i] <= 'Z'
                    || s[i] >= '0' && s[i] <= '9'
                    || "!#$%&'*+-.^_`|~".IndexOf(s[i]) >= 0;
            return r;
        }

        static bool IsValue(string s)
        {
            bool r = s != null;
            for (int i = 0; r && i < s.Length; i++)
                r = s[i] == '\t' || s[i] >= ' ' && s[i] != 127 && s[i] < 256;
            return r;
        }

        // What belongs to the connection is the game's: with these a program could send a second request inside of the first.
        static bool IsOfConnection(string name)
        {
            foreach (string one in OfConnection)
                if (string.Equals(name, one, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        static readonly string[] OfConnection =
            "connection host http2-settings keep-alive proxy-authenticate proxy-authorization proxy-connection te trailer transfer-encoding upgrade".Split(
                ' '
            );

        static bool Has(string[] all, string wanted)
        {
            foreach (string one in all)
                if (one == wanted)
                    return true;
            return false;
        }

        static string Letters(byte[] bytes, int from, int count)
        {
            var r = new char[count];
            for (int i = 0; i < r.Length; i++)
                r[i] = (char)bytes[from + i];
            return new string(r);
        }

        static byte[] Lines(List<string> all)
        {
            int length = 0,
                at = 0;
            foreach (string one in all)
                length += one.Length + 1;
            var r = new byte[length];
            foreach (string one in all)
            {
                foreach (char x in one)
                    r[at++] = (byte)x;
                r[at++] = (byte)'\n';
            }
            return r;
        }
    }
}
#endif
