// Run.cs: talks to server.mjs through door.wasm, once with each door. Arguments: door.wasm, the four ports, and perhaps another URL for a WebSocket with TLS. C# 9, so that il2cpp takes it too.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using PocketWasm;

static class Run
{
    static Instance door;
    static int wrong,
        calls;
    static double longest;
    const int In = 1 << 20,
        Out = 2 << 20;

    static long Call(string name, params long[] arguments)
    {
        long from = Stopwatch.GetTimestamp();
        long r = door.Call(name, arguments);
        calls++;
        longest = Math.Max(longest, (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency);
        return r;
    }

    static void Check(string what, bool isRight, object came = null)
    {
        Console.WriteLine((isRight ? "right  " : "WRONG  ") + what + (came != null ? ": " + came : ""));
        if (!isRight)
            wrong++;
    }

    // Asks once in each "frame" of 2 ms, for 8 seconds at most.
    static long Until(Func<long> ask, long not = -1)
    {
        long r = not;
        for (int i = 0; i < 4000 && (r = ask()) == not; i++)
            Thread.Sleep(2);
        return r;
    }

    static int Put(int at, byte[] bytes)
    {
        door.Memory.Write(at, bytes);
        return bytes.Length;
    }

    static byte[] Four(int port)
    {
        return new byte[] { (byte)(port >> 8), (byte)port, 127, 0, 0, 1 };
    }

    static byte[] Six(int port)
    {
        var r = new byte[22];
        r[0] = (byte)(port >> 8);
        r[1] = (byte)port;
        r[17] = 1;
        return r;
    }

    static long Connect(byte[] to)
    {
        long s = Call("s.open", 1, to.Length == 6 ? 4 : 6);
        if (s < 0)
            return s;
        long first = Call("s.connect", s, 0, Put(0, to));
        long then = first == -1 ? Until(() => Call("s.ready", s, 2), 0) : first;
        return then < 0 ? then : s;
    }

    static void Sockets(int tcp, int udp)
    {
        long q = Call("s.lookup", 0, Put(0, Encoding.ASCII.GetBytes("localhost")));
        long n = Until(() => Call("s.addresses", q, In, 1000));
        Check("names: localhost", n > 0 && (door.Memory[In] == 6 || door.Memory[In] == 22), n);
        q = Call("s.lookup", 0, Put(0, Encoding.ASCII.GetBytes("nobody.invalid")));
        n = Until(() => Call("s.addresses", q, In, 1000));
        Check("names: one that is not there", n < -1, n);

        foreach (byte[] to in new[] { Four(tcp), Six(tcp) })
        {
            long s = Connect(to);
            if (to.Length == 22 && s == -10047)
            {
                Console.WriteLine("NOT TRIED: IPv6, which this machine does not have");
                continue;
            }
            Check("connect " + to.Length, s > 0, s);
            Call("s.set", s, 6, 16384);
            // A megabyte to a server that reads nothing for a second: the buffer gets full.
            var all = new byte[1 << 20];
            new Random(1).NextBytes(all);
            all[0] = (byte)'S';
            Put(Out, all);
            int sent = 0,
                came = 0,
                full = 0;
            bool isSame = true,
                isShut = false;
            long end = -1;
            for (int i = 0; i < 5000 && end != 0; i++)
            {
                for (
                    long r;
                    sent < all.Length && (r = Call("s.send", s, Out + sent, all.Length - sent)) != 0;
                    sent += (int)r
                )
                    if (r < 0)
                    {
                        full++;
                        break;
                    }
                if (sent == all.Length && !isShut)
                    isShut = Call("s.shutdown", s, 1) == 0;
                while ((end = Call("s.receive", s, In, 65536)) > 0)
                {
                    isSame &= door.Memory.Read(In, (int)end).SequenceEqual(new ReadOnlySpan<byte>(all, came, (int)end));
                    came += (int)end;
                }
                if (end < -1)
                    break;
                Thread.Sleep(2);
            }
            Check(
                "a megabyte there and back, half closed",
                sent == all.Length && came == all.Length && isSame && end == 0 && full > 0,
                came + " end " + end + ", full in " + full + " frames"
            );
            Check("close", Call("s.close", s) == 0);
        }

        long none = Connect(Four(1));
        Check("nobody listens there", none == -10061, none);
        long gone = Connect(Four(tcp));
        Call("s.send", gone, In, Put(In, new[] { (byte)'R' }));
        long left = Until(() => Call("s.receive", gone, In, 100));
        Check("a server that goes away", left == -10054, left);

        long u = Call("s.open", 2, 4);
        long packet = Call("s.sendTo", u, In, Put(In, new byte[1200]), 0, Put(0, Four(udp)));
        n = Until(() => Call("s.receiveFrom", u, In, 2000, 0));
        Check("UDP there and back", packet == 1200 && n == 1200 && door.Memory[1] == (byte)udp, n);

        long l = Call("s.open", 1, 4);
        Check("bind and listen", Call("s.bind", l, 0, Put(0, Four(0))) == 0 && Call("s.listen", l, 4) == 0);
        Check("nobody came yet", Call("s.accept", l) == -1);
        Check("its own address", Call("s.address", l, 0, 0) == 6);
        long guest = Connect(door.Memory.Read(0, 6).ToArray()),
            host = Until(() => Call("s.accept", l));
        Call("s.send", guest, In, Put(In, new byte[] { 7 }));
        Check("accept, and a byte from it", Until(() => Call("s.receive", host, 0, 10)) == 1 && door.Memory[0] == 7);
        Check(
            "options: a buffer of 64 KB",
            Call("s.set", guest, 7, 65536) == 0 && Call("s.get", guest, 7) >= 65536,
            Call("s.get", guest, 7)
        );
        Check(
            "options: the number of hops",
            Call("s.set", guest, 5, 33) == 0 && Call("s.get", guest, 5) == 33,
            Call("s.get", guest, 5)
        );
        foreach (int one in new[] { 1, 2, 3, 4 })
            Console.WriteLine(
                "       keep-alive option "
                    + one
                    + ": "
                    + Call("s.set", guest, one, 5)
                    + ", then "
                    + Call("s.get", guest, one)
            );
    }

    static string Text(int length)
    {
        return door.Memory.Text(In, length);
    }

    static long Open(string url)
    {
        int at = 0,
            a = Put(at, Encoding.UTF8.GetBytes(url)),
            b = Put(at + a, Encoding.UTF8.GetBytes("game.2,game.1")),
            c = Put(at + a + b, Encoding.UTF8.GetBytes("X-Player\nAda\n"));
        return Call("w.open", at, a, at + a, b, at + a + b, c);
    }

    static int Next(long w, out int kind)
    {
        long r = Until(() => Call("w.next", w, In, 900000), 0);
        kind = (int)(r >> 32);
        return (int)r;
    }

    static void WebSockets(string url, bool isLong)
    {
        long w = Open(url);
        int n = Next(w, out int kind);
        Check(url + " opens, with the protocol", kind == 1 && Text(n) == "game.2", kind + " " + Text(Math.Min(n, 200)));
        if (kind != 1)
            return;
        n = Next(w, out kind);
        Check("a header, and the first text", kind == 2 && Text(n) == "hello, Ada", Text(n));
        Call("w.send", w, 2, In, Put(In, Encoding.UTF8.GetBytes("günaydın")));
        n = Next(w, out kind);
        Check("text", kind == 2 && Text(n) == "günaydın", n);
        foreach (int size in new[] { 0, 125, 126, 65535, 65536, 800000 })
        {
            var all = new byte[size];
            new Random(size).NextBytes(all);
            Call("w.send", w, 3, Out, Put(Out, all));
            n = Next(w, out kind);
            Check("bytes: " + size, kind == 3 && n == size && door.Memory.Read(In, n).SequenceEqual(all));
        }
        if (!isLong)
            return;
        foreach (string way in new[] { "die", "reset" })
        {
            Call("w.send", w, 2, In, Put(In, Encoding.UTF8.GetBytes(way)));
            n = Next(w, out kind);
            Check("lost, " + way, kind == 5, kind + " " + Text(Math.Min(n, 200)));
            n = Next(w, out kind);
            int first = kind;
            n = Next(w, out kind);
            Check("and back again by itself", first == 1 && kind == 2 && Text(n) == "hello, Ada", first + " " + kind);
        }
        Call("w.send", w, 2, In, Put(In, Encoding.UTF8.GetBytes("close")));
        n = Next(w, out kind);
        Check(
            "the server closes it",
            kind == 4
                && n > 2
                && door.Memory[In] * 256 + door.Memory[In + 1] == 4001
                && door.Memory.Text(In + 2, n - 2) == "no more",
            kind + " " + n
        );
        Thread.Sleep(1500);
        Check("and it stays closed", Call("w.next", w, In, 100) == 0);
    }

    static int Main(string[] a)
    {
        var imports = new Connections.WebSockets().AddTo(new Connections.Sockets().AddTo(new Imports()));
        door = new Instance(new Module(File.ReadAllBytes(a[0])), imports);
        Sockets(int.Parse(a[1]), int.Parse(a[2]));
        Console.WriteLine("       " + calls + " calls, the longest " + longest.ToString("0.0") + " ms");
        calls = 0;
        longest = 0;
        WebSockets("ws://127.0.0.1:" + a[3] + "/game?x=1", true);
        Console.WriteLine("       " + calls + " calls, the longest " + longest.ToString("0.0") + " ms");
        long none = Open("ws://127.0.0.1:1/");
        int n = Next(none, out int kind);
        Check("a WebSocket where nobody listens", kind == 5, Text(n));
        if (a[4] != "0")
            WebSockets("wss://localhost:" + a[4] + "/game", false);
        Console.WriteLine(wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
