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

        /// <summary>At once: those that the network has, also when the program gave one up, until its answer came.</summary>
        public int RequestsAtOnce = 4,
            RequestsInMinute = 30;
        public int LettersInUrl = 2000,
            BytesOfHeaders = 8000,
            BytesSent = 16000,
            BytesReceived = 1000000;

        /// <summary>All bodies together that the program has not read to the end yet, or that the network still sends. A language with a garbage collector, such as JavaScript, lets go of them late. Beside them the network may hold the answers that are on their way, <see cref="RequestsAtOnce"/> times <see cref="BytesReceived"/>.</summary>
        public int BytesHeld = 4000000;

        /// <summary>How long one request may take. A program can ask for less.</summary>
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

        /// <summary>A longer answer is an error, so stop reading there.</summary>
        public int MaxBytes;
        public double Seconds;

        /// <summary>Set it in your function, to what ends this request in the network: it is called once when the program gave the request up or its time is over, from the thread of the program. The answer has to come all the same, with any error, and the request counts until then.</summary>
        public Action Stop;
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
            public byte[] Body = new byte[0];
            public int Length;
            public bool IsSent;
            public long Until;
            public WasiResponse Answer;
            public byte[] Headers;
            public Pending Wait;

            // While the network has it.
            public WasiRequest Request;
        }

        sealed class Came
        {
            public One To;
            public WasiResponse Answer;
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

        /// <summary>Gets a sentence for each request that the rules stop, for the log. The program only learns that it was denied. It may come some thousand times in a frame, so write no more than some lines of them.</summary>
        public Action<string> Refused;

        /// <param name="send">Sends a request and gives the answer, always and once, now or later and from any thread. It sets <see cref="WasiRequest.Stop"/>. It must not follow a redirect to another server, and must not add cookies of the game: the program sees what comes back.</param>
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
                if (one != null && one.IsSent && one.Answer == null && one.Until <= now)
                {
                    Set(one, new WasiResponse { Error = HttpError.Timeout });
                    Stop(one);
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
                }
                One one = next.To;
                // The second one for a request says nothing.
                if (one.Request == null)
                    continue;
                underWay--;
                sending -= Sent(one.Request);
                one.Request = null;
                // It may be late: the program let go of it, or its time was over.
                if (one.Answer == null && Place(one) >= 0)
                    Set(one, Checked(next.Answer));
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

        void Set(One one, WasiResponse answer)
        {
            if (answer.Body.Length > rules.BytesHeld - held - sending)
            {
                Refuse("bodies of more than " + rules.BytesHeld + " bytes together", HttpError.AnswerTooLong);
                answer = new WasiResponse { Error = HttpError.AnswerTooLong };
            }
            held += answer.Body.Length;
            one.Answer = answer;
            one.Headers = Lines(answer.Headers);
            news = true;
            one.Wait?.Done();
            one.Wait = null;
        }

        // What the game says is checked too: a program must not get more than the rules allow, whoever answers.
        WasiResponse Checked(WasiResponse a)
        {
            if (a == null)
                return new WasiResponse { Error = HttpError.InternalError };
            if (a.Error != HttpError.None)
                return new WasiResponse { Error = a.Error };
            if (a.Status < 100 || a.Status > 999)
                return new WasiResponse { Error = HttpError.ProtocolError };
            var r = new WasiResponse { Status = a.Status, Body = a.Body ?? new byte[0] };
            if (r.Body.Length > rules.BytesReceived)
                return new WasiResponse { Error = HttpError.AnswerTooLong };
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
                return new WasiResponse { Error = HttpError.AnswerHeadersTooLong };
            r.Headers = headers.ToArray();
            return r;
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
                if (isTooLong || more.Length > rules.BytesHeld - held - sending)
                    c.Spend(1000);
                if (isTooLong)
                    return Refuse("a body of more than " + rules.BytesSent + " bytes", HttpError.RequestTooLong);
                if (more.Length > rules.BytesHeld - held - sending)
                    return Refuse(
                        "bodies of more than " + rules.BytesHeld + " bytes together",
                        HttpError.RequestTooLong
                    );
                held += more.Length;
                c.Spend(100 + (more.Length >> 2));
                if (one.Length + more.Length > one.Body.Length)
                    Array.Resize(ref one.Body, Math.Min(rules.BytesSent, 2 * (one.Length + more.Length)));
                more.CopyTo(new Span<byte>(one.Body, one.Length, more.Length));
                one.Length += more.Length;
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
                double seconds = c.Long(3) < 0 ? 0 : c.Long(3) / 1e9;
                HttpError error = Check(lines, one, c.Int(4) != 0, Math.Min(seconds, rules.Seconds), out var request);
                if (error != HttpError.None)
                    return -(int)error;
                one.IsSent = true;
                one.Until = After(request.Seconds);
                send(request, answer =>
                {
                    var next = new Came { To = one, Answer = answer };
                    lock (door)
                    {
                        if (first == null)
                            first = next;
                        else
                            last.Next = next;
                        last = next;
                    }
                });
                // Behind it, for an exception of the game leaves nothing in the network.
                one.Request = request;
                underWay++;
                sending += Sent(request);
                return 0;
            });
            // state(request): 0 while nothing came, then the status, or -error.
            imports.Add("http", "state", "i:i", c =>
            {
                Take();
                return State(Find(c.Int(0)));
            });
            // read(request, what, from, to): bytes of the answer from a place on: its headers (what 0), or its body (1). How many, 0 at the end.
            imports.Add("http", "read", "iiiii:i", c =>
            {
                One one = Find(c.Int(0));
                if (one.Answer == null)
                    return 0;
                byte[] all = c.Int(1) == 0 ? one.Headers : one.Answer.Body;
                int from = c.Int(2),
                    count = Math.Min(c.Bytes(3).Length, all.Length - from);
                if (from < 0 || count <= 0)
                    return 0;
                c.Spend(100 + (count >> 2));
                c.Memory.Write(c.Int(3), new ReadOnlySpan<byte>(all, from, count));
                if (c.Int(1) != 0 && from + count == all.Length)
                    LetGo(one);
                return count;
            });
            // close(request): nobody wants it or its answer any more.
            imports.Add("http", "close", "i:", c =>
            {
                One one = Find(c.Int(0));
                open[c.Int(0) - 1] = null;
                LetGo(one);
                Stop(one);
                one.Wait?.Done();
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
                if (one.Answer == null)
                    one.Wait = c.Later();
                return 0;
            });
            return imports;
        }

        // The bytes of its bodies. A body is read once, from its begin to its end.
        void LetGo(One one)
        {
            held -= one.Length;
            one.Length = 0;
            one.Body = null;
            if (one.Answer == null)
                return;
            held -= one.Answer.Body.Length;
            one.Answer.Body = new byte[0];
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

        static int State(One one)
        {
            return one.Answer == null ? 0
                : one.Answer.Error != HttpError.None ? -(int)one.Answer.Error
                : one.Answer.Status;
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
                MaxBytes = rules.BytesReceived,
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

        static byte[] Lines(string[] all)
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
