// The functions of src/PocketWasm/Sockets.cs against a server that is in this program too, at 127.0.0.1, and programs with the plugin sockets3.wasm.
//   sockets door DOOR.wasm [SEED COUNT]                 each function, and then so many calls with any numbers
//   sockets run WANT.txt PROGRAM.wasm PLUGIN.wasm...    a program that talks to that server. Ends with 1 when it says something else than WANT.txt
//   sockets any SEED COUNT ANY.wasm PLUGIN.wasm...      programs/any.rs over the network of Net.cs, with so many seeds: everything in another order and in pieces of other sizes
// Also a program for il2cpp and for the app of unity/Trial, so C# 9 and .NET Standard 2.1 only.
#if !UNITY_WEBGL
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using PocketWasm;
using Thread = System.Threading.Thread;
#if WASM_CONVERTED
using PocketWasm.Converted;
#endif

static class Program
{
    // ---- the server: a thread for each connection, whose first letter says what it does

    sealed class Server
    {
        public readonly int Tcp,
            Udp;
        public volatile int Ended,
            Given;

        // Until then one with W reads nothing.
        public readonly ManualResetEvent Reads = new ManualResetEvent(false);
        readonly TcpListener guests = new TcpListener(IPAddress.Loopback, 0);
        readonly Socket packets = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);

        public Server()
        {
            guests.Start();
            Tcp = ((IPEndPoint)guests.LocalEndpoint).Port;
            // Apple's systems send 9 KB at most before one asks for more.
            packets.SendBufferSize = 65536;
            packets.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            Udp = ((IPEndPoint)packets.LocalEndPoint).Port;
            Aside(() =>
            {
                for (; ; )
                {
                    Socket one = guests.AcceptSocket();
                    Aside(() => Talk(one));
                }
            });
            Aside(() =>
            {
                var b = new byte[65536];
                for (; ; )
                {
                    EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    int count = packets.ReceiveFrom(b, ref from);
                    packets.SendTo(b, 0, count, SocketFlags.None, from);
                }
            });
        }

        public void Close()
        {
            guests.Stop();
            packets.Close();
        }

        static void Aside(Action work)
        {
            var one = new Thread(() =>
            {
                try
                {
                    work();
                }
                catch (SocketException) { }
                catch (ObjectDisposedException) { }
            });
            one.IsBackground = true;
            one.Start();
        }

        // R: a reset. G: goes away. C: reads nothing for a second, and says at the end how many bytes came. W: the same, and it reads nothing before the test allows it. S: reads nothing for a second, and gives back then. Any other letter: gives back at once, and counts in Given the bytes that have gone.
        void Talk(Socket s)
        {
            var b = new byte[65536];
            try
            {
                int count = s.Receive(b, 0, 1, SocketFlags.None);
                bool counts = count > 0 && (b[0] == 'C' || b[0] == 'W'),
                    isSlow = count > 0 && b[0] == 'S';
                if (count > 0 && b[0] == 'W')
                    Reads.WaitOne(20000);
                else if (counts || isSlow)
                    Thread.Sleep(1000);
                if (counts)
                {
                    long all = count;
                    while ((count = s.Receive(b)) > 0)
                        all += count;
                    s.Send(Encoding.ASCII.GetBytes(all.ToString()));
                }
                if (count > 0 && b[0] == 'R')
                {
                    s.LingerState = new LingerOption(true, 0);
#if !NET
                    // Unity's library says good-bye when it closes one, and not here. In .NET it is the other way round.
                    s.Disconnect(false);
#endif
                }
                else if (count > 0 && b[0] != 'G')
                    for (; count > 0; count = s.Receive(b))
                    {
                        for (int at = 0; at < count; )
                            at += s.Send(b, at, count - at, SocketFlags.None);
                        if (!isSlow)
                            Interlocked.Add(ref Given, count);
                    }
            }
            finally
            {
                s.Close();
                Interlocked.Increment(ref Ended);
            }
        }
    }

    // ---- the door

    const int In = 1 << 20,
        Out = 2 << 20;
    static Instance door;
    static Sockets sockets;
    static int wrong,
        right;
    static double longest;
    static string slowest;

    static int Call(string name, params long[] arguments)
    {
        long from = Stopwatch.GetTimestamp();
        try
        {
            return (int)door.Call(name, arguments);
        }
        finally
        {
            double took = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
            if (took > longest)
            {
                longest = took;
                slowest = name + " " + string.Join(" ", arguments);
            }
        }
    }

    static void Check(string what, bool isRight, object came = null)
    {
        if (isRight)
            right++;
        else
        {
            wrong++;
            Console.WriteLine("WRONG " + what + (came != null ? ": " + came : ""));
        }
    }

    static void Is(string what, long came, long wanted)
    {
        Check(what, came == wanted, came + " and not " + wanted);
    }

    // A call that has to end in a trap with these words.
    static void Traps(string what, string words, Func<long> call)
    {
        try
        {
            long came = call();
            Check(what, false, "gives " + came);
        }
        catch (WasmTrap e)
        {
            Check(what, e.Message.Contains(words), e.Message);
        }
    }

    // Asks once in each "frame" of 2 ms, for 10 seconds at most.
    static int Until(Func<int> ask, int not = -1)
    {
        int r = not;
        for (int i = 0; i < 5000 && (r = ask()) == not; i++)
            Thread.Sleep(2);
        return r;
    }

    static int Put(int at, byte[] bytes)
    {
        door.Memory.Write(at, bytes);
        return bytes.Length;
    }

    static int Name(string text)
    {
        return Call("lookup", 0, Put(0, Encoding.UTF8.GetBytes(text)));
    }

    // 127.0.0.1 or ::1
    static byte[] Here(int port, bool isSix = false)
    {
        var r = new byte[isSix ? 22 : 6];
        r[0] = (byte)(port >> 8);
        r[1] = (byte)port;
        if (isSix)
            r[17] = 1;
        else
            (r[2], r[5]) = (127, 1);
        return r;
    }

    // The number of a connection, or the error.
    static int Connect(byte[] to)
    {
        int s = Call("open", 1, to.Length == 6 ? 4 : 6);
        if (s < 0)
            return s;
        int then = Call("connect", s, 0, Put(0, to));
        if (then == -1)
            then = Until(() => Call("ready", s, 2, 0), 0);
        if (then >= 0)
            return s;
        // What the rules stop never went out.
        if (then != -10013)
            Is("the error of a connection that failed stays", Call("ready", s, 2, 0), then);
        Call("close", s);
        return then;
    }

    static int Send(int s, string text)
    {
        return Call("send", s, Out, Put(Out, Encoding.ASCII.GetBytes(text)), 0, 0);
    }

    static string Read(int s, int count)
    {
        var all = new StringBuilder();
        for (int r; all.Length < count && (r = Until(() => Call("receive", s, In, count - all.Length, 0, 0))) != 0; )
            if (r < 0)
                return "error " + r;
            else
                all.Append(door.Memory.Text(In, r));
        return all.ToString();
    }

    static void Start(byte[] file, Sockets with = null, long fuel = 100000000)
    {
        sockets = with ?? new Sockets();
        door = new Instance(
            new Module(file),
            sockets.AddTo(new Imports()),
            new Store(new PocketWasm.Limits { Fuel = fuel })
        );
    }

    static void Streams(Server server, bool isSix)
    {
        string six = isSix ? ", version 6" : "";
        // A place to listen, and a guest of our own, for the server above knows version 4 only.
        int l = Call("open", 1, isSix ? 6 : 4);
        if (isSix && l == -10047)
        {
            Console.WriteLine("NOT TRIED: IPv6, which this machine does not have");
            return;
        }
        Is("bind" + six, Call("bind", l, 0, Put(0, Here(0, isSix))), 0);
        Is("listen" + six, Call("listen", l, 4), 0);
        Is("nobody came yet" + six, Call("accept", l), -1);
        Is("and nobody is there to read" + six, Call("ready", l, 1, 0), 0);
        Is("its own address" + six, Call("address", l, 0, 0, 22), isSix ? 22 : 6);
        byte[] at = door.Memory.Read(0, isSix ? 22 : 6).ToArray();
        int port = at[0] << 8 | at[1];
        Check("its port" + six, port > 0 && new ReadOnlySpan<byte>(at).SequenceEqual(Here(port, isSix)));
        int guest = Connect(at);
        Is("somebody came" + six, Until(() => Call("ready", l, 1, 0), 0), 1);
        int host = Call("accept", l);
        Check("accept" + six, guest > 0 && host > 0 && guest != host, guest + " " + host);
        int length = Call("address", host, 1, In, 22);
        byte[] other = door.Memory.Read(In, length).ToArray();
        length = Call("address", guest, 0, In, 22);
        Check(
            "each knows the address of the other" + six,
            door.Memory.Read(In, length).SequenceEqual(other) && length == at.Length
        );
        Is("an address needs room" + six, Call("address", guest, 1, In, 22), at.Length);
        Traps("an address without room" + six, "no room for an address", () => Call("address", guest, 1, In, 5));
        Is("a byte" + six, Send(guest, "x"), 1);
        Check("and it came" + six, Read(host, 1) == "x");
        // Half closed: the other way is still open.
        Is("a second one, where TCP does not look at the address" + six, Call("send", guest, Out, 1, 77, 7), 1);
        Check("and it came too" + six, Read(host, 1) == "x");
        Is("no more from here" + six, Call("shutdown", guest, 1), 0);
        Is("the other side hears it" + six, Until(() => Call("receive", host, In, 10, 0, 0)), 0);
        Is("and answers" + six, Send(host, "bye"), 3);
        Check("half closed" + six, Read(guest, 3) == "bye");
        foreach (int one in new[] { guest, host, l })
            Is("close" + six, Call("close", one), 0);
        // .NET and Unity's library both let it be taken again, though the last connection is not over for the system.
        l = Call("open", 1, isSix ? 6 : 4);
        Is("the same place again" + six, Call("bind", l, 0, Put(0, at)), 0);
        Is("and listen there" + six, Call("listen", l, 4), 0);
        Call("close", l);
        if (isSix)
            return;

        // How much goes before it is full is the affair of the system: here a megabyte, and on a phone more. So it gets as much as it takes, while the server reads nothing. It is full when a send says so and nothing is on its way any more.
        int s = Connect(Here(server.Tcp));
        Check("connect", s > 0, s);
        Call("setting", s, 6, 16384);
        Put(Out, new byte[100000]);
        int given = Send(s, "W"),
            last = 0;
        var watch = Stopwatch.StartNew();
        while (given < 1 << 28 && (last != -1 || Call("ready", s, 2, 0) != 0) && watch.Elapsed.TotalSeconds < 15)
            if ((last = Call("send", s, Out, 100000, 0, 0)) > 0)
                given += last;
            else if (last < -1)
                break;
        Check("full, and it does not wait", last == -1, last + " after " + given + " bytes");
        server.Reads.Set();
        Is("there is room again", Until(() => Call("ready", s, 2, 0), 0), 1);
        Is("one more", Send(s, "x"), 1);
        Is("the end of much", Call("shutdown", s, 1), 0);
        string counted = Read(s, (given + 1).ToString().Length);
        Check("all of it came", counted == (given + 1).ToString(), counted + " of " + (given + 1));
        Call("close", s);

        // A megabyte to a server that reads nothing for a second, and back.
        s = Connect(Here(server.Tcp));
        Call("setting", s, 6, 16384);
        var all = new byte[1 << 20];
        new Random(1).NextBytes(all);
        all[0] = (byte)'S';
        Put(Out, all);
        int sent = 0,
            came = 0,
            full = 0,
            end = -1;
        bool isSame = true,
            isShut = false;
        for (int i = 0; i < 5000 && end != 0; i++)
        {
            for (int r; sent < all.Length; sent += r)
                if ((r = Call("send", s, Out + sent, all.Length - sent, 0, 0)) < 0)
                {
                    full += r == -1 ? 1 : 1000000;
                    break;
                }
            if (sent == all.Length && !isShut)
                isShut = Call("shutdown", s, 1) == 0;
            while ((end = Call("receive", s, In, 100000, 0, 0)) > 0)
            {
                isSame &= came + end <= all.Length;
                isSame = isSame && door.Memory.Read(In, end).SequenceEqual(new ReadOnlySpan<byte>(all, came, end));
                came += end;
            }
            if (end < -1)
                break;
            Thread.Sleep(2);
        }
        Check(
            "a megabyte to a server that reads slowly, and back",
            sent == all.Length && came == all.Length && isSame && end == 0 && full < 1000000,
            sent + " " + came + " end " + end + ", full " + full
        );
        Call("close", s);

        int none = Call("open", 1, 4);
        Call("bind", none, 0, Put(0, Here(0)));
        Call("address", none, 0, 0, 22);
        at = door.Memory.Read(0, 6).ToArray();
        // It keeps the place. Else the system may give it to the one that calls, which then talks to itself.
        Is("nobody listens there", Connect(at), -10061);
        Call("close", none);

        s = Connect(Here(server.Tcp));
        Send(s, "G");
        Is("a server that goes away", Until(() => Call("receive", s, In, 10, 0, 0)), 0);
        Is("and stays away", Call("receive", s, In, 10, 0, 0), 0);
        Call("close", s);

        foreach (string first in new[] { "ready", "receive", "send" })
        {
            s = Connect(Here(server.Tcp));
            Send(s, "R");
            Is(
                "a server that resets, for " + first,
                first == "ready" ? Until(() => Math.Min(0, Call("ready", s, 1, 0)), 0)
                    : first == "receive" ? Until(() => Call("receive", s, In, 10, 0, 0))
                    : Until(() => Math.Min(0, Send(s, "x")), 0),
                -10054
            );
            // The system says it once. A second answer of "no more bytes" would be a whole file that is cut.
            Is("the reset is not forgotten, for reading", Call("receive", s, In, 10, 0, 0), -10054);
            Is("the reset is not forgotten, for writing", Send(s, "x"), -10054);
            Call("close", s);
        }

        // Who reads no more still sends. First nothing is on its way to here, and then something comes that nobody reads: a system may take that in another way.
        s = Connect(Here(server.Tcp));
        int before = server.Given;
        Send(s, "x");
        Is("its answer is there", Until(() => Call("ready", s, 1, 0), 0), 1);
        Is("no more to here", Call("shutdown", s, 0), 0);
        for (int i = 0; i < 3; i++)
        {
            string when = i == 0 ? ", when all was there" : ", when " + i + " came that nobody reads";
            Is("the answer has gone" + when, Until(() => server.Given - before, i), i + 1);
            // It is at this socket a moment later.
            Thread.Sleep(20);
            Is("nothing to read" + when, Call("receive", s, In, 10, 0, 0), 0);
            Is("the other way is open" + when, Call("ready", s, 2, 0), 1);
            Is("and it takes a byte" + when, Send(s, "z"), 1);
        }
        Call("close", s);

        int a = Connect(Here(server.Tcp)),
            b = Connect(Here(server.Tcp));
        string one_ = "",
            two = "";
        for (int i = 0; i < 20; i++)
        {
            Send(a, "a" + i % 10);
            Send(b, "b" + i % 10);
            one_ += Read(a, 2);
            two += Read(b, 2);
        }
        Check("two at once", one_.Replace("a", "") == two.Replace("b", "") && one_.Length == 40, one_ + " " + two);
        Call("close", a);
        Send(b, "c");
        Check("one of two closed", Read(b, 1) == "c");
        Call("close", b);
    }

    static void Packets(Server server)
    {
        int u = Call("open", 2, 4);
        Is("nothing came", Until(() => Call("ready", u, 2, 0), 0), 1);
        int length = Put(Out, new byte[1200]);
        Is("a packet", Call("send", u, Out, length, 0, Put(0, Here(server.Udp))), 1200);
        Is("its answer is there", Until(() => Call("ready", u, 1, 0), 0), 1);
        Is("a packet back", Call("receive", u, In, 2000, 0, 22), 1200);
        Check("from there", door.Memory.Read(0, 6).SequenceEqual(Here(server.Udp)));
        Is("and no other one", Call("receive", u, In, 2000, 0, 22), -1);
        Is("an empty packet", Call("send", u, Out, 0, 0, Put(0, Here(server.Udp))), 0);
        Is("an empty packet back", Until(() => Call("receive", u, In, 2000, 0, 0)), 0);
        Is("the largest packet", Call("send", u, Out, 65507, 0, Put(0, Here(server.Udp))), 65507);
        Is("the largest packet back", Until(() => Call("receive", u, In, 70000, 0, 0)), 65507);
        Is("a packet that is too large", Call("send", u, Out, 65508, 0, Put(0, Here(server.Udp))), -10040);
        Is("one that is far too large", Call("send", u, Out, 70000, 0, Put(0, Here(server.Udp))), -10040);
        Is("a side of its own", Call("connect", u, 0, Put(0, Here(server.Udp))), 0);
        Is("a packet without an address", Call("send", u, Out, 10, 0, 0), 10);
        Is("a packet in less room", Until(() => Call("receive", u, In, 4, 0, 0)), 4);
        Is("the rest of it is gone", Call("receive", u, In, 4, 0, 0), -1);
        Call("close", u);
    }

    static void Names()
    {
        int q = Name("localhost");
        Is("the answer is there", Until(() => Call("ready", q, 1, 0), 0), 1);
        int n = Call("addresses", q, In, 1000);
        bool isHere = false;
        for (int at = In; at < In + n; at += door.Memory[at] + 1)
            isHere |= door.Memory[at] == 6 && door.Memory.Read(at + 1, 6).SequenceEqual(Here(0));
        Check("a name", isHere, n);
        Is("once more", Call("addresses", q, In, 1000), n);
        Is("no room for an address", Call("addresses", q, In, 6), 0);
        Is("a question is no socket", Call("send", q, 0, 1, 0, 0), -10038);
        Is("its end", Call("close", q), 0);
        q = Name("127.0.0.1");
        Is("an address as a name", Until(() => Call("addresses", q, In, 1000)), 7);
        Call("close", q);
        q = Name("nobody.invalid");
        n = Until(() => Call("addresses", q, In, 1000));
        Check("a name that is not there", n == -11001 || n == -11002 || n == -11004, n);
        Call("close", q);
        // The next .NET may say it at once. Unity's library says that nobody has this name.
        q = Name(new string('a', 300));
        n = q > 0 ? Until(() => Call("addresses", q, In, 1000)) : q;
        Check("a name that is too long", n == -10022 || n == -11001, n);
    }

    static void Settings()
    {
        int s = Call("open", 1, 4);
        foreach (int which in new[] { 1, 5 })
        {
            Is("setting " + which, Call("setting", s, which, 1), 1);
            Is("setting " + which + ", read", Call("setting", s, which, -1), 1);
        }
        Is("the number of hops", Call("setting", s, 5, 33), 33);
        Is("off again", Call("setting", s, 1, 0), 0);
        foreach (int which in new[] { 2, 3, 4 })
        {
            int came = Call("setting", s, which, 42);
            Check("setting " + which, came == 42 || came < -10000, came);
        }
        foreach (int which in new[] { 6, 7 })
        {
            // Linux counts its own things too and says twice as much.
            int came = Call("setting", s, which, 65536),
                most = Call("setting", s, which, int.MaxValue);
            Check("a buffer of 64 KB, " + which, came == 65536 || came == 131072, came);
            Check("no buffer is larger than the rule, " + which, most > came && most <= 2 * sockets.MaxBuffer, most);
        }
        int u = Call("open", 2, 4);
#if NET
        // Not on a phone, which would ask its player.
        int where = Put(0, new byte[] { 0, 9, 255, 255, 255, 255 });
        int all = Call("send", u, Out, 1, 0, where);
        // A machine without a network says that there is no way to anybody.
        Check("to everybody at home, without the setting", all == -10013 || all == -10051, all);
#endif
        Is("to everybody at home", Call("setting", u, 8, 1), 1);
        foreach (int which in new[] { 0, 9, -1 })
            Is("no setting " + which, Call("setting", s, which, 1), -10042);
        Call("close", s);
        Call("close", u);
    }

    // Calls of Begin that wait, as a plugin with tasks has them.
    static void Waiting(Server server)
    {
        int s = Connect(Here(server.Tcp));
        Execution Wait(int socket, int what, double milliseconds)
        {
            Execution x = ((Function)door.Export("ready")).Begin(socket, what, (long)(milliseconds * 1e6));
            Check("it waits", !x.Run(1000) && x.IsWaiting);
            return x;
        }
        int Ends(Execution x)
        {
            var watch = Stopwatch.StartNew();
            while (!x.Run(1000) && watch.Elapsed.TotalSeconds < 10)
            {
                sockets.Update();
                Thread.Sleep(2);
            }
            return x.IsDone ? (int)x.Result : -77;
        }
        Is("so long and no longer", Ends(Wait(s, 1, 30)), 0);
        Execution one = Wait(s, 1, 1e7);
        sockets.Update();
        Check("nothing came", !one.Run(1000) && one.IsWaiting);
        door.Store.AnyOrder = true;
        Send(s, "x");
        Is("what waited goes on", Ends(one), 1);
        Read(s, 1);
        one = Wait(s, 1, 1e7);
        Call("close", s);
        Is("closed while it waits", Ends(one), -10004);
        s = Connect(Here(server.Tcp));
        one = Wait(s, 1, 1e7);
        Send(s, "R");
        Is("a reset while it waits", Ends(one), -10054);
        Call("close", s);
        Is("no time is no wait", Call("ready", s = Call("open", 2, 4), 1, 0), 0);
        Traps("a wait in a call that cannot", "Begin", () => Call("ready", s, 1, 1000));
        Call("close", s);
        door.Store.AnyOrder = false;
    }

    static void Limits(Server server, byte[] file)
    {
        var said = new List<string>();
        Start(file, new Sockets { MaxSockets = 3, Refused = said.Add });
        int l = Call("open", 1, 4);
        Call("bind", l, 0, Put(0, Here(0)));
        Call("listen", l, 4);
        Call("address", l, 0, 0, 22);
        byte[] at = door.Memory.Read(0, 6).ToArray();
        int a = Connect(at),
            b = Connect(at);
        Is("one more than the rule", Call("open", 1, 4), -10024);
        Is("a name counts too", Name("localhost"), -10024);
        Until(() => Call("ready", l, 1, 0), 0);
        Is("a guest more than the rule", Call("accept", l), -10024);
        Call("close", a);
        int host = Until(() => Call("accept", l));
        Check("room again", host > 0, host);
        Check("the log hears it", said.Count == 3 && said[0] == "more than 3 sockets at once", string.Join("|", said));

        // The program forgets its connections. What the game calls at its end closes them, and the other side hears it.
        Start(file);
        int ended = server.Ended;
        for (int i = 0; i < 5; i++)
            Send(Connect(Here(server.Tcp)), "x");
        sockets.Clear();
        Is("connections that nobody closed", Until(() => server.Ended - ended == 5 ? 5 : -1), 5);
        Traps("and their numbers are gone", "no socket has this number", () => Call("receive", 1, 0, 1, 0, 0));

        // A call costs more than its few instructions, and bytes cost for each.
        Start(file, null, 900);
        Traps("a call without fuel", "out of fuel", () => Call("open", 2, 4));
        Start(file, null, 9000);
        int u = Call("open", 2, 4);
        Is("a small packet", Call("send", u, Out, 10, 0, Put(0, Here(server.Udp))), 10);
        Traps("a large one without fuel for it", "out of fuel", () => Call("send", u, Out, 60000, 0, 6));
        sockets.Clear();

        // Nobody can take a question back, so one that the program gave up counts until its answer is there.
        Start(file, new Sockets { MaxSockets = 1 });
        int refused = 0;
        for (int i = 0; i < 200 && refused == 0; i++)
        {
            int q = Name("nobody" + i + ".invalid");
            if (q > 0)
            {
                Call("close", q);
                Traps("a question that was given up", "no socket has this number", () => Call("ready", q, 1, 0));
            }
            else if (q == -10024)
                refused++;
        }
        Check("questions that were given up count", refused > 0);
    }

    static void Rules(Server server, byte[] file)
    {
        int there = server.Tcp;
        var said = new List<string>();
        int To(params string[] hosts)
        {
            Start(file, new Sockets { Hosts = hosts, Refused = said.Add });
            int r = Connect(Here(there));
            sockets.Clear();
            return Math.Min(r, 1);
        }
        Is("everybody", To("*"), 1);
        Is("this address", To("127.0.0.1"), 1);
        Is("this address and port", To("other.example", "127.0.0.1:" + there), 1);
        said.Clear();
        foreach (
            string[] hosts in new[]
            {
                new string[0],
                null,
                new[] { "127.0.0.1:" + (there ^ 1) },
                new[] { "127.0.0.10" },
                new[] { "27.0.0.1" },
                new[] { "127.0.0.1:" + there + "0" },
                new[] { "http://127.0.0.1", "https://*", "http://*" },
                new[] { "localhost" },
                new string[] { null, "" },
            }
        )
            Is("not " + (hosts != null ? string.Join(",", hosts) : "null"), To(hosts), -10013);
        Is("the log hears each", said.Count, 9);
        Check("and which", said[0] == "the server 127.0.0.1:" + there, said[0]);

        foreach (string line in new[] { "LocalHost", "localhost:" + there })
        {
            Start(file, new Sockets { Hosts = new[] { line } });
            Is("a name on no line", Name("example.com"), -10013);
            Is("a part of a name", Name("local"), -10013);
            int q = Name("LOCALHOST");
            Is("before the answer", Connect(Here(there)), -10013);
            Until(() => Call("addresses", q, In, 1000));
            Call("close", q);
            int s = Connect(Here(there));
            Check("a name stands for its addresses, " + line, s > 0, s);
            Is("the port of " + line, Connect(Here(server.Udp)), line == "LocalHost" ? -10061 : -10013);
            sockets.Clear();
            Is("and not for the next program", Connect(Here(there)), -10013);
        }

        // The other way: a stranger sends a packet, or comes in.
        Start(file, new Sockets { Hosts = new[] { "127.0.0.1:" + server.Udp } });
        int u = Call("open", 2, 4);
        Is("a packet to somebody on no line", Call("send", u, Out, 1, 0, Put(0, Here(there))), -10013);
        Is("a packet to one on a line", Call("send", u, Out, 1, 0, Put(0, Here(server.Udp))), 1);
        Is("and its answer", Until(() => Call("receive", u, In, 10, 0, 22)), 1);
        Call("address", u, 0, 0, 22);
        int port = door.Memory[0] << 8 | door.Memory[1];
        using (var stranger = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
            stranger.SendTo(new byte[3], new IPEndPoint(IPAddress.Loopback, port));
        Is("a packet of a stranger came", Until(() => Call("ready", u, 1, 0), 0), 1);
        Is("and is thrown away", Call("receive", u, In, 10, 0, 22), -1);
        Is("for good", Call("ready", u, 1, 0), 0);
        int l = Call("open", 1, 4);
        Call("bind", l, 0, Put(0, Here(0)));
        Call("listen", l, 4);
        Call("address", l, 0, 0, 22);
        using (var stranger = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
        {
            stranger.Connect(new IPEndPoint(IPAddress.Loopback, door.Memory[0] << 8 | door.Memory[1]));
            Is("a stranger at the door", Until(() => Call("ready", l, 1, 0), 0), 1);
            Is("is not let in", Call("accept", l), -1);
            stranger.ReceiveTimeout = 5000;
            Is("and hears it", stranger.Receive(new byte[1]), 0);
        }
        sockets.Clear();
    }

    static void Damaged(byte[] file, int seed, int count)
    {
        Start(file);
        int s = Call("open", 1, 4),
            closed = Call("open", 2, 4),
            last = (int)door.Memory.Size;
        Call("close", closed);
        foreach (int number in new[] { 0, -1, closed, 1000, int.MinValue, int.MaxValue })
        foreach (string name in new[] { "connect", "ready", "send", "close", "accept", "addresses", "setting" })
            Traps(name + " of " + number, "no socket has this number", () =>
                Call(
                    name,
                    new long[] { number, 0, 6, 0, 0 }
                        .AsSpan(0, Takes(name))
                        .ToArray()
                )
            );
        int packets = Call("open", 2, 4);
        foreach (long[] place in new[] { new long[] { last - 5, 6 }, new long[] { -1, 6 }, new long[] { last, 6 } })
        {
            long at = place[0],
                length = place[1];
            string where = " at " + at;
            Traps("connect" + where, "out of bounds", () => Call("connect", s, at, length));
            Traps("bind" + where, "out of bounds", () => Call("bind", s, at, length));
            Traps("lookup" + where, "out of bounds", () => Call("lookup", at, length));
            Traps("send" + where, "out of bounds", () => Call("send", s, at, length, 0, 0));
            Traps("the address of send" + where, "out of bounds", () => Call("send", packets, 0, 1, at, length));
            Traps("receive" + where, "out of bounds", () => Call("receive", s, at, length, 0, 0));
            Traps("the address of receive" + where, "out of bounds", () => Call("receive", s, 0, 1, at, length));
        }
        foreach (string name in new[] { "send", "receive" })
        {
            Traps(name + " of less than nothing", "out of bounds", () => Call(name, s, 0, -1, 0, 0));
            Traps(name + " of all there is", "out of bounds", () => Call(name, s, 1, int.MaxValue, 0, 0));
        }
        Traps("an address of 7 bytes", "6 or 22 bytes", () => Call("connect", s, 0, 7));
        int q = Name("localhost");
        Until(() => Call("ready", q, 1, 0), 0);
        Traps("the addresses", "out of bounds", () => Call("addresses", q, last, 100));
        Traps("an address of its own", "out of bounds", () =>
        {
            int u = Call("open", 2, 4);
            Call("bind", u, 0, Put(0, Here(0)));
            return Call("address", u, 0, last - 1, 22);
        });
        Is("a third kind", Call("open", 3, 4), -10022);
        Is("a version 5", Call("open", 1, 5), -10022);
        Is("a fourth way to close", Call("shutdown", s, 3), -10022);
        Is("not connected, for receive", Call("receive", s, 0, 1, 0, 0), -10057);
        // Systems do not agree whether nothing is there yet or never will be: 0 and -1 on an iPad. The plugin for WASI knows itself what it connected.
        int ready = Call("ready", s, 2, 0);
        Check("not connected, for ready", ready == -10057 || ready == 0, ready);
        Is("no addresses of a socket", Call("addresses", s, 0, 1), -10038);
        int nobody = Call("accept", s);
        Check("accept where nobody listens", nobody < 0, nobody);

        // Any numbers: a number or a WasmTrap comes back, and nothing else, and soon.
        sockets.Hosts = new[] { "127.0.0.1" };
        var random = new Random(seed);
        string[] names =
            "open connect ready send receive shutdown close addresses bind listen accept address setting".Split(' ');
        for (int i = 0; i < count; i++)
        {
            string name = names[random.Next(names.Length)];
            var a = new long[Takes(name)];
            for (int k = 0; k < a.Length; k++)
                a[k] =
                    random.Next(4) == 0 ? random.Next(int.MinValue, int.MaxValue)
                    : random.Next(2) == 0 ? random.Next(-2, 40)
                    : (new[] { 0, 6, 22, 65536, In, last, last - 6 })[random.Next(7)];
            if (name == "ready")
                a[2] = 0;
            try
            {
                int r = Call(name, a);
                Check(name + " " + string.Join(" ", a), r >= 0 || r == -1 || r <= -995, r);
            }
            catch (WasmTrap) { }
        }
        sockets.Clear();
    }

    static int Takes(string name)
    {
        return ((Function)door.Export(name)).Signature.IndexOf(':');
    }

    static int Door(string[] a)
    {
        byte[] file = File.ReadAllBytes(a[1]);
        var server = new Server();
        Start(file);
        Streams(server, false);
        Streams(server, true);
        Packets(server);
        Names();
        Settings();
        Waiting(server);
        sockets.Clear();
        Limits(server, file);
        Rules(server, file);
        Damaged(file, a.Length > 2 ? int.Parse(a[2]) : 1, a.Length > 3 ? int.Parse(a[3]) : 5000);
        server.Close();
        // A server that holds a call up does it for a second.
        Check("no call waits", longest < 500, slowest + ": " + longest.ToString("0") + " ms");
        Console.WriteLine(
            "sockets: "
                + right
                + " right, "
                + wrong
                + " wrong, the longest call "
                + longest.ToString("0.0")
                + " ms, "
                + slowest
        );
        return wrong == 0 ? 0 : 1;
    }

    // ---- programs of WASI 0.3

    // A program and its plugins, whose names stand in a from this one on. Read once.
    sealed class Reader
    {
#if WASM_CONVERTED
        readonly ComponentModule all;

        public Reader(string[] a, int first)
        {
            var files = new byte[a.Length - first][];
            for (int i = 0; i < files.Length; i++)
                files[i] = File.ReadAllBytes(a[first + i]);
            var converter = new ComponentConverter(
                File.ReadAllBytes(Environment.GetEnvironmentVariable("CONVERTER")),
                files
            );
            while (!converter.Run(1000)) { }
            all = new ComponentModule(converter.Result);
        }

        public ComponentInstance Start(Services services, Func<Imports, Imports> give)
        {
            return new ComponentInstance(all, new ComponentImports(), give(services.AddTo(new Imports())));
        }
#else
        readonly ComponentFile program;
        readonly ComponentFile[] plugins;

        public Reader(string[] a, int first)
        {
            program = new ComponentFile(File.ReadAllBytes(a[first]));
            plugins = new ComponentFile[a.Length - first - 1];
            for (int i = 0; i < plugins.Length; i++)
                plugins[i] = new ComponentFile(File.ReadAllBytes(a[first + 1 + i]));
        }

        public ComponentInstance Start(Services services, Func<Imports, Imports> give)
        {
            services.More = (s, imports) => give(imports);
            return ComponentInstance.Start(services, program, plugins);
        }
#endif
    }

    static int Any(string[] a)
    {
        int seed = int.Parse(a[1]),
            count = int.Parse(a[2]),
            bad = 0;
        var files = new Reader(a, 3);
        var watch = Stopwatch.StartNew();
        for (int i = seed; i < seed + count; i++)
        {
            string end = Any(files, i);
            if (end == "end\n")
                continue;
            // The first few say enough.
            if (++bad < 4)
                Console.WriteLine("WRONG any, seed " + i + ": " + end);
        }
        Console.WriteLine(
            "sockets: any order, "
                + (count - bad)
                + " of "
                + count
                + " seeds from "
                + seed
                + " on are right, "
                + watch.ElapsedMilliseconds
                + " ms"
        );
        return bad > 0 ? 1 : 0;
    }

    // What the program says, and how it ends when that is not as it should.
    static string Any(Reader files, int seed)
    {
        var random = new Random(seed);
        var net = new Net(random);
        string said = "";
        Pending sleeper = null;
        double until = 0;
        var services = new Services
        {
            Arguments = new[] { "program", seed.ToString() },
            Write = (stream, bytes) =>
            {
                said += Encoding.UTF8.GetString(bytes);
                // It let go of everything a while ago.
                if (said == "end\n" && net.Count > 0)
                    said += net.Count + " sockets are still open";
            },
            Sleep = (call, time) =>
            {
                sleeper = call.Later();
                until = net.Now + time / 1e6;
            },
        };
        // How long the longest frame is, how often the app forgets to look at its sockets, how many steps a piece has, and whether a frame has one piece or goes on until all wait.
        double longest = random.Next(4) * 16.7,
            forgets = random.Next(2) * random.NextDouble() * 0.9;
        int steps = new[] { 30, 100, 300, 1000, 5000, 20000, 200000 }[random.Next(7)];
        bool isOne = random.Next(2) == 0;
        try
        {
            ComponentInstance one = files.Start(services, net.AddTo);
            ComponentCall call = one.Begin(one.RunName);
            for (int frame = 0; frame < 200000; frame++)
            {
                net.Now += longest > 0 ? random.NextDouble() * longest : 0.5;
                if (random.NextDouble() >= forgets)
                    net.Update();
                if (sleeper != null && until <= net.Now)
                {
                    sleeper.Done();
                    sleeper = null;
                }
                for (int rest = 200000; rest > 0; rest = isOne || call.IsWaiting ? 0 : rest)
                {
                    int piece = 1 + random.Next(steps);
                    rest -= piece + 100;
                    if (call.Run(piece))
                        return call.Result is Case r && r.Index == 1 ? said + "it ends with an error" : said;
                }
            }
            return said + "it does not end";
        }
        catch (WasmTrap e)
        {
            return e.Kind == TrapKind.Exit && e.Code == 0 ? said : said + e.Kind + " " + e.Message;
        }
    }

    static int Run(string[] a)
    {
        var server = new Server();
        var said = new StringBuilder();
        (Pending Call, double Until) sleeper = (null, 0);
        var services = new Services
        {
            Arguments = new[] { "program", "localhost:" + server.Tcp, "127.0.0.1:" + server.Udp },
            Write = (stream, bytes) => said.Append(Encoding.UTF8.GetString(bytes)),
            Sleep = (call, time) =>
                sleeper = (call.Later(), Stopwatch.GetTimestamp() + time / 1e9 * Stopwatch.Frequency),
        };
        // Few, so that one that stays open is soon one too many.
        sockets = new Sockets { MaxSockets = 10 };
        var watch = Stopwatch.StartNew();
        double frame = 0;
        string end;
        try
        {
            ComponentInstance one = new Reader(a, 2).Start(services, sockets.AddTo);
            ComponentCall call = one.Begin(one.RunName);
            while (watch.Elapsed.TotalSeconds < 30)
            {
                double from = watch.Elapsed.TotalMilliseconds;
                sockets.Update();
                if (sleeper.Call != null && sleeper.Until < Stopwatch.GetTimestamp())
                {
                    sleeper.Call.Done();
                    sleeper.Call = null;
                }
                if (call.Run(200000))
                    break;
                frame = Math.Max(frame, watch.Elapsed.TotalMilliseconds - from);
                Thread.Sleep(1);
            }
            end =
                !call.IsDone ? "it does not end"
                : call.Result is Case r && r.Index == 1 ? "it ends with an error"
                : "";
        }
        catch (WasmTrap e)
        {
            end = e.Kind == TrapKind.Exit && e.Code == 0 ? "" : e.Kind + " " + e.Message;
        }
        sockets.Clear();
        server.Close();
        bool isRight = end == "" && said.ToString() == File.ReadAllText(a[1]);
        if (!isRight)
            Console.WriteLine("WRONG " + end + "\n" + said);
        Console.WriteLine(
            "sockets: " + Path.GetFileName(a[2]) + (isRight ? " right, " : " wrong, ") + frame.ToString("0") + " ms"
        );
        return isRight ? 0 : 1;
    }

    static int Main(string[] a)
    {
        return a[0] == "door" ? Door(a)
            : a[0] == "any" ? Any(a)
            : Run(a);
    }
}
#endif
