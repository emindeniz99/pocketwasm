// A network in this program, whose clock a test moves, for the functions that the plugin sockets3.wasm asks for: TCP with version 4 and nothing else. What is late and how much comes at once the seed says, and nothing else does, so each seed plays the same way again. The system tells of a connection when it likes, and only on a phone in an order that no run on a computer had.
#if !UNITY_WEBGL
using System;
using System.Collections.Generic;
using PocketWasm;

sealed class Net
{
    // What is on its way to somebody, and when it is there. No bytes: the other side sends no more. Who: one who wants in.
    sealed class Post
    {
        public double At;
        public byte[] Bytes;
        public One Who;
    }

    sealed class One
    {
        public int Port,
            Read;
        public bool Listens,
            IsConnecting,
            IsMute;
        public double Until;

        // What a connection will end with, or a send after the other one went away.
        public int Error;
        public One Other;
        public readonly List<Post> Posts = new List<Post>();
    }

    sealed class Wait
    {
        public One For;
        public int What;
        public double Until;
        public Pending Call;
    }

    const int NotNow = -1,
        Refused = -10061,
        Reset = -10054,
        TooMany = -10024,
        Interrupted = -10004;
    readonly Random random;
    readonly List<One> open = new List<One>();
    readonly List<Wait> waits = new List<Wait>();
    readonly double latest,
        busy;
    int port = 50000;

    // In milliseconds.
    public double Now;

    public Net(Random random)
    {
        this.random = random;
        // At once, or up to so many milliseconds later. And how often it says "not now" though something is there.
        latest = random.Next(3) * random.NextDouble() * 60;
        busy = random.Next(2) * random.NextDouble() * 0.9;
    }

    public int Count
    {
        get
        {
            int n = 0;
            foreach (One one in open)
                n += one != null ? 1 : 0;
            return n;
        }
    }

    public Imports AddTo(Imports imports)
    {
        string[] all =
            "open ii:i connect iii:i ready iil:i send iiiii:i receive iiiii:i shutdown ii:i close i:i lookup ii:i addresses iii:i bind iii:i listen ii:i accept i:i address iiii:i setting iii:i".Split(
                ' '
            );
        for (int i = 0; i < all.Length; i += 2)
        {
            string name = all[i];
            imports.Add("sockets", name, all[i + 1], c => Answer(c, name));
        }
        return imports;
    }

    // In a frame.
    public void Update()
    {
        for (int i = waits.Count - 1; i >= 0; i--)
        {
            Wait one = waits[i];
            int state = open.Contains(one.For) ? State(one.For, one.What) : Interrupted;
            if (state == 0 && one.Until > Now)
                continue;
            waits.RemoveAt(i);
            one.Call.Done(state);
        }
    }

    static bool IsThere(One one)
    {
        return one.Posts.Count > 0;
    }

    bool HasPost(One one)
    {
        return IsThere(one) && one.Posts[0].At <= Now;
    }

    int State(One one, int what)
    {
        if (one.IsConnecting)
        {
            if (one.Until > Now)
                return 0;
            one.IsConnecting = false;
        }
        if (one.Error != 0)
            return one.Error;
        return what == 2 ? (one.Listens ? 0 : 1)
            : HasPost(one) ? 1
            : 0;
    }

    int Put(One one)
    {
        if (Count == 32)
            return TooMany;
        int i = open.IndexOf(null);
        if (i < 0)
        {
            open.Add(one);
            return open.Count;
        }
        open[i] = one;
        return i + 1;
    }

    // Nothing overtakes what was sent before.
    void Post_(One to, byte[] bytes, One who = null)
    {
        double at = Now + random.NextDouble() * latest;
        if (IsThere(to))
            at = Math.Max(at, to.Posts[to.Posts.Count - 1].At);
        to.Posts.Add(
            new Post
            {
                At = at,
                Bytes = bytes,
                Who = who,
            }
        );
    }

    void Mute(One one)
    {
        if (one.IsMute || one.Other == null)
            return;
        one.IsMute = true;
        Post_(one.Other, new byte[0]);
    }

    // Mono cannot look into a span.
    static int PortOf(Call c)
    {
        byte[] to = c.Bytes(1).ToArray();
        return to[0] << 8 | to[1];
    }

    int Answer(Call c, string name)
    {
        if (name == "open")
            return Put(new One());
        One one = open[c.Int(0) - 1];
        if (one == null)
            throw new WasmTrap(TrapKind.Trap, "no socket has this number");
        bool isBusy = random.NextDouble() < busy;
        switch (name)
        {
            case "bind":
                one.Port = PortOf(c);
                if (one.Port == 0)
                    one.Port = port++;
                return 0;
            case "listen":
                one.Listens = true;
                return 0;
            case "address":
                int its = c.Int(1) == 0 ? one.Port : one.Other.Port;
                c.Memory.Write(c.Int(2), new byte[] { (byte)(its >> 8), (byte)its, 127, 0, 0, 1 });
                return 6;
            case "connect":
                int to = PortOf(c);
                one.Port = port++;
                One host = open.Find(x => x != null && x.Listens && x.Port == to);
                one.IsConnecting = true;
                one.Until = Now + random.NextDouble() * latest;
                one.Error = host == null ? Refused : 0;
                if (host != null)
                {
                    one.Other = new One { Port = to, Other = one };
                    Post_(host, null, one.Other);
                }
                return NotNow;
            case "ready":
                int state = State(one, c.Int(1));
                if (state == 0 && c.Long(2) > 0)
                    waits.Add(
                        new Wait
                        {
                            For = one,
                            What = c.Int(1),
                            Until = Now + c.Long(2) / 1e6,
                            Call = c.Later(),
                        }
                    );
                return state;
            case "accept":
                if (isBusy || !HasPost(one))
                    return NotNow;
                int number = Put(one.Posts[0].Who);
                if (number > 0)
                    one.Posts.RemoveAt(0);
                return number;
            case "send":
                if (isBusy || one.Error != 0)
                    return one.Error != 0 ? one.Error : NotNow;
                if (!open.Contains(one.Other) && one.Other.IsMute)
                    return one.Error = Reset;
                // A part of it goes.
                int count = c.Int(2) > 1 ? 1 + random.Next(c.Int(2)) : c.Int(2);
                Post_(one.Other, c.Bytes(1).Slice(0, count).ToArray());
                return count;
            case "receive":
                if (one.Error != 0)
                    return one.Error;
                if (isBusy || !HasPost(one))
                    return NotNow;
                byte[] bytes = one.Posts[0].Bytes;
                int some = Math.Min(bytes.Length - one.Read, c.Int(2));
                c.Memory.Write(c.Int(1), new ReadOnlySpan<byte>(bytes, one.Read, some));
                one.Read += some;
                if (some > 0 && one.Read == bytes.Length)
                {
                    one.Read = 0;
                    one.Posts.RemoveAt(0);
                }
                return some;
            case "shutdown":
                if (c.Int(1) != 0)
                    Mute(one);
                return 0;
            case "close":
                Mute(one);
                // Whoever stands before the door is sent away.
                if (one.Listens)
                    foreach (Post post in one.Posts)
                        Mute(post.Who);
                open[c.Int(0) - 1] = null;
                return 0;
            default:
                return c.Int(2) >= 0 ? c.Int(2) : 0;
        }
    }
}
#endif
