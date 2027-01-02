// TCP and UDP for plugins, over System.Net.Sockets of .NET. The plugin sockets3.wasm makes wasi:sockets of it. Never in WebGL, for a browser has no sockets.
#if !WASM_NO_SERVICES && WASM_SOCKETS && !UNITY_WEBGL
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace PocketWasm
{
    /// <summary>
    /// The connections of one program: the functions of the module "sockets", which docs/doors.md explains. Make one, give it to the program with <see cref="AddTo"/>, call <see cref="Update"/> in each frame, and <see cref="Clear"/> when the program is over.
    /// Nothing here waits. All of it belongs to the thread that runs the program.
    /// </summary>
    public sealed class Sockets
    {
        /// <summary>Whom the program may talk to. "*", at first: everybody. Or a name or an address in each line, such as "game.example.com", "127.0.0.1" or "[::1]", with any port, or with one behind it: "game.example.com:7777". A name stands for the addresses that a lookup of the program gave. What is on no line is refused, in both directions.</summary>
        public string[] Hosts = { "*" };

        /// <summary>Open at once, together with the names that are looked up.</summary>
        public int MaxSockets = 32;

        /// <summary>How many bytes a program may have the system keep for a socket, for each direction. Without a word of the program the system chooses.</summary>
        public int MaxBuffer = 1 << 20;

        /// <summary>Gets a sentence for whatever <see cref="Hosts"/> or <see cref="MaxSockets"/> stops, for the log. It may come some thousand times in a frame.</summary>
        public Action<string> Refused;

        // A socket, or a question for the addresses of a name.
        sealed class One
        {
            // Not as a field of its type: Unity keeps all of a class of .NET that a component has in a field, or in a field of that, and this one has 19 KB that nobody here uses.
            public Socket Socket
            {
                get { return (Socket)socket; }
                set { socket = value; }
            }
            object socket;

            // IsStream: a connection of TCP, and not UDP or what listens. IsDeaf: the program reads no more. IsMute: it sends no more.
            public bool IsStream,
                IsConnecting,
                IsDeaf,
                IsMute;

            // Why a connection is over. The system says it once.
            public int Error;

            public string Name;
            public IAsyncResult Lookup;
            public byte[] Found;
            public bool IsClosed;
        }

        const int NotNow = -1;
        readonly List<One> open = new List<One>();

        // More lines for Hosts: the addresses of its names.
        readonly List<string> known = new List<string>();
        byte[] piece;

        // By their numbers in Answer.
        const string Functions =
            "open ii:i connect iii:i ready iil:i send iiiii:i receive iiiii:i shutdown ii:i close i:i lookup ii:i addresses iii:i bind iii:i listen ii:i accept i:i address iiii:i setting iii:i";

        /// <summary>Gives a module the functions.</summary>
        public Imports AddTo(Imports imports)
        {
            string[] all = Functions.Split(' ');
            for (int i = 0; i < all.Length; i += 2)
            {
                int what = i / 2;
                imports.Add("sockets", all[i], all[i + 1], c =>
                {
                    try
                    {
                        return Answer(c, what);
                    }
                    catch (Exception e) when (!(e is WasmTrap))
                    {
                        return Said(e);
                    }
                });
            }
            return imports;
        }

        // An error is the number that .NET has for it on each system, below 0. What is no error of the network is a wrong argument.
        static int Said(Exception e)
        {
            return Number(e is SocketException s ? s.SocketErrorCode : SocketError.InvalidArgument);
        }

        static int Number(SocketError e)
        {
            return e == SocketError.WouldBlock || e == SocketError.InProgress || e == SocketError.AlreadyInProgress
                    ? NotNow
                : e == SocketError.SocketError ? -(int)SocketError.NotConnected
                : -(int)e;
        }

        int Refuse(string why, SocketError e)
        {
            Refused?.Invoke(why);
            return -(int)e;
        }

        int Answer(Call c, int what)
        {
            c.Spend(1000);
            if (what == 0)
                return Open(c.Int(0), c.Int(1));
            if (what == 7)
                return Lookup(c.Text(0));
            int number = c.Int(0);
            One one = number > 0 && number <= open.Count ? open[number - 1] : null;
            if (one == null || one.IsClosed)
                throw new WasmTrap(TrapKind.Trap, "no socket has this number");
            Socket s = one.Socket;
            // Of a question one can only wait for the answer, read it and close it.
            if (what != 2 && what != 6 && s == null != (what == 8))
                return -(int)SocketError.NotSocket;
            switch (what)
            {
                case 1:
                    IPEndPoint to = At(c, 1);
                    if (!Allows(to))
                        return Refuse("the server " + to, SocketError.AccessDenied);
                    one.Error = 0;
                    one.IsConnecting = one.IsStream;
                    // Unity's library knows neither address of a connection that began without a place of its own and was not there at once.
                    if (one.IsStream && s.LocalEndPoint == null)
                        s.Bind(Any(s));
                    s.Connect(to);
                    one.IsConnecting = false;
                    return 0;
                case 2:
                    int state = Ready(one, c.Int(1));
#if !WASM_NO_PAUSE
                    if (state == 0 && c.Long(2) > 0)
                        waits.Add(
                            new Wait
                            {
                                For = one,
                                What = c.Int(1),
                                Until =
                                    Stopwatch.GetTimestamp()
                                    + (long)(Math.Min(c.Long(2) / 1e9, 1e6) * Stopwatch.Frequency),
                                Call = c.Later(),
                            }
                        );
#endif
                    return state;
                case 3:
                    return Send(one, c);
                case 4:
                    return Receive(one, c);
                case 5:
                    if ((uint)c.Int(1) > 2)
                        return -(int)SocketError.InvalidArgument;
                    s.Shutdown((SocketShutdown)c.Int(1));
                    // Systems do not agree what one reads then. Unity's library calls it an error.
                    one.IsDeaf |= c.Int(1) != 1;
                    one.IsMute |= c.Int(1) != 0;
                    return 0;
                case 6:
                    s?.Close();
                    one.IsClosed = true;
                    if (IsFree(one))
                        open[number - 1] = null;
                    return 0;
                case 8:
                    return Addresses(one, c);
                case 9:
                    s.Bind(At(c, 1));
                    return 0;
                case 10:
                    s.Listen(c.Int(1));
                    one.IsStream = false;
                    return 0;
                case 11:
                    // Without this look .NET says it with an exception, in each frame.
                    if (!s.Poll(0, SelectMode.SelectRead))
                        return NotNow;
                    if (!HasRoom())
                        return Full();
                    Socket came = s.Accept();
                    var from = (IPEndPoint)came.RemoteEndPoint;
                    if (Allows(from))
                        return Put(new One { Socket = Ours(came, true), IsStream = true });
                    came.Close();
                    Refuse("the player or server " + from, SocketError.AccessDenied);
                    return NotNow;
                case 12:
                    var at = (IPEndPoint)(c.Int(1) == 0 ? s.LocalEndPoint : s.RemoteEndPoint);
                    if (at == null)
                        return -(int)SocketError.NotConnected;
                    byte[] bytes = Bytes(at.Address, at.Port);
                    return Write(c, 2, bytes);
                default:
                    return Setting(s, c.Int(1), c.Int(2));
            }
        }

        // ---- the list of open ones

        // One that is closed keeps its place until .NET has the answer: nobody can take a question back.
        static bool IsFree(One one)
        {
            return one == null || one.IsClosed && (one.Lookup == null || one.Lookup.IsCompleted);
        }

        bool HasRoom()
        {
            int count = 0;
            foreach (One one in open)
                if (!IsFree(one))
                    count++;
            return count < MaxSockets;
        }

        int Full()
        {
            return Refuse("more than " + MaxSockets + " sockets at once", SocketError.TooManyOpenSockets);
        }

        int Put(One one)
        {
            for (int i = 0; i < open.Count; i++)
                if (IsFree(open[i]))
                {
                    open[i] = one;
                    return i + 1;
                }
            open.Add(one);
            return open.Count;
        }

        int Open(int kind, int family)
        {
            if (!HasRoom())
                return Full();
            if (kind != 1 && kind != 2 || family != 4 && family != 6)
                return -(int)SocketError.InvalidArgument;
            bool isTcp = kind == 1;
            var s = new Socket(
                family == 6 ? AddressFamily.InterNetworkV6 : AddressFamily.InterNetwork,
                isTcp ? SocketType.Stream : SocketType.Dgram,
                isTcp ? ProtocolType.Tcp : ProtocolType.Udp
            );
            if (family == 6)
                s.DualMode = false;
            // The largest packet of UDP fits into it.
            piece = piece ?? new byte[65536];
            return Put(new One { Socket = Ours(s, isTcp), IsStream = isTcp });
        }

        // Never waits. A game sends small messages, and TCP would keep them back to fill a packet.
        static Socket Ours(Socket s, bool isTcp)
        {
            s.Blocking = false;
#if UNITY_7000_0_OR_NEWER && (UNITY_IOS || UNITY_TVOS || UNITY_VISIONOS) && !UNITY_EDITOR
            // SO_NOSIGPIPE. Unity 7.0.0b2 does not set it, and then sending to somebody who went away ends the app in place of giving an error: docs/research/2027-01-02-the-beta-of-unity-7.md
            s.SetRawSocketOption(0xFFFF, 0x1022, BitConverter.GetBytes(1));
#endif
            if (isTcp)
                s.NoDelay = true;
            // Apple's systems send no packet larger than 9 KB before one asks for more room.
            else if (s.SendBufferSize < 65536)
                s.SendBufferSize = 65536;
            return s;
        }

        /// <summary>Closes all sockets, for the next program or for none.</summary>
        public void Clear()
        {
            foreach (One one in open)
                one?.Socket?.Close();
            open.Clear();
            known.Clear();
#if !WASM_NO_PAUSE
            waits.Clear();
#endif
        }

        // ---- waiting

#if !WASM_NO_PAUSE
        sealed class Wait
        {
            public One For;
            public int What;
            public long Until;
            public Pending Call;
        }

        readonly List<Wait> waits = new List<Wait>();
#endif

        /// <summary>Wakes what waits for a socket or a name. Call it in each frame, from the thread that runs the program.</summary>
        public void Update()
        {
#if !WASM_NO_PAUSE
            for (int i = waits.Count - 1; i >= 0; i--)
            {
                Wait w = waits[i];
                int state;
                try
                {
                    state = w.For.IsClosed ? -(int)SocketError.Interrupted : Ready(w.For, w.What);
                }
                catch (Exception e)
                {
                    state = Said(e);
                }
                if (state == 0 && w.Until > Stopwatch.GetTimestamp())
                    continue;
                waits.RemoveAt(i);
                w.Call.Done(state);
            }
#endif
        }

        // 1 for yes, 0 for not yet, or why the connection is over.
        int Ready(One one, int what)
        {
            if (one.Socket == null)
                return one.Lookup.IsCompleted ? 1 : 0;
            int error = Failed(one, false);
            if (error != 0)
                return error;
            if (one.Socket.Poll(0, what == 2 ? SelectMode.SelectWrite : SelectMode.SelectRead))
            {
                // It may have failed since then, and in Unity's library Poll takes the error of the system and says nothing.
                error = Failed(one, true);
                if (error == 0)
                    one.IsConnecting = false;
                return error != 0 ? error : 1;
            }
            // Windows says only here that nobody let a connection in.
            if (one.IsConnecting && one.Socket.Poll(0, SelectMode.SelectError))
                error = (int)one.Socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error);
            return error == 0 ? 0 : Lost(one, (SocketError)error);
        }

        // Why a connection of TCP is over, or 0. A look at what came says it: the option "Error" gives the number of the system in Unity's library.
        int Failed(One one, bool isThrough)
        {
            if (!one.IsStream || one.IsDeaf || one.Error != 0)
                return one.Error;
            one.Socket.Receive(piece, 0, 1, SocketFlags.Peek, out SocketError e);
            return e == SocketError.Success || e == SocketError.Shutdown || e == SocketError.NotConnected && !isThrough
                ? 0
                : Lost(one, e);
        }

        static int Lost(One one, SocketError e)
        {
            int r = Number(e);
            if (r == NotNow)
                return 0;
            if (e != SocketError.Shutdown && e != SocketError.NotConnected)
                one.Error = r;
            return r;
        }

        // ---- bytes

        static int Came(One one, int count, SocketError e)
        {
            return e == SocketError.Success ? count
                : Number(e) == NotNow ? NotNow
                : Lost(one, e);
        }

        int Send(One one, Call c)
        {
            int length = c.Int(2),
                count = Math.Min(length, piece.Length);
            c.Memory.Check(c.Int(1), length);
            IPEndPoint to = c.Int(4) != 0 && !one.IsStream ? At(c, 3) : null;
            if (one.Error != 0)
                return one.Error;
            // The most that one packet of UDP holds, behind its own head and behind that of IPv4. Apple's systems take a larger one and lose it.
            if (!one.IsStream && length > (one.Socket.AddressFamily == AddressFamily.InterNetworkV6 ? 65527 : 65507))
                return -(int)SocketError.MessageSize;
            c.Spend(count >> 2);
            c.Memory.Read(c.Int(1), count).CopyTo(piece);
            if (to != null)
                return Allows(to)
                    ? one.Socket.SendTo(piece, 0, count, SocketFlags.None, to)
                    : Refuse("the server " + to, SocketError.AccessDenied);
            // A list, for with an array or a span Unity's library tries again until all has gone, and the game stands still.
            int sent = one.Socket.Send(
                new[] { new ArraySegment<byte>(piece, 0, count) },
                SocketFlags.None,
                out SocketError e
            );
            // After a reset Apple's systems say to a send that it is shut down, as if the program had done that.
            if (e == SocketError.Shutdown && !one.IsMute)
                e = SocketError.ConnectionReset;
            return Came(one, sent, e);
        }

        int Receive(One one, Call c)
        {
            int into = c.Int(1),
                room = c.Int(2),
                count;
            c.Memory.Check(into, room);
            if (c.Int(4) != 0)
                c.Memory.Check(c.Int(3), c.Int(4));
            if (one.IsStream)
            {
                if (one.Error != 0 || one.IsDeaf)
                    return one.Error;
                count = one.Socket.Receive(piece, 0, Math.Min(room, piece.Length), SocketFlags.None, out SocketError e);
                if (e != SocketError.Success)
                    return Came(one, 0, e);
            }
            else
            {
                if (!one.Socket.Poll(0, SelectMode.SelectRead))
                    return NotNow;
                EndPoint from = Any(one.Socket);
                count = Math.Min(room, one.Socket.ReceiveFrom(piece, 0, piece.Length, SocketFlags.None, ref from));
                var its = (IPEndPoint)from;
                if (!Allows(its))
                {
                    Refuse("the player or server " + its, SocketError.AccessDenied);
                    return NotNow;
                }
                if (c.Int(4) != 0)
                    Write(c, 3, Bytes(its.Address, its.Port));
            }
            c.Spend(count >> 2);
            c.Memory.Write(into, new ReadOnlySpan<byte>(piece, 0, count));
            return count;
        }

        // ---- names and addresses

        int Lookup(string name)
        {
            if (!HasRoom())
                return Full();
            string small = name.ToLowerInvariant();
            bool isListed = false;
            for (int i = 0; Hosts != null && i < Hosts.Length && !isListed; i++)
                isListed = Hosts[i] == "*" || Port(Hosts[i], small) != null;
            return isListed
                ? Put(new One { Name = small, Lookup = Dns.BeginGetHostAddresses(name, null, null) })
                : Refuse("the server " + name, SocketError.AccessDenied);
        }

        int Addresses(One one, Call c)
        {
            if (!one.Lookup.IsCompleted)
                return NotNow;
            if (one.Found == null)
            {
                IPAddress[] all = Dns.EndGetHostAddresses(one.Lookup);
                // Android gives each phone the name localhost, and Unity's library then says the addresses of its network.
                if (one.Name == "localhost" && !Array.Exists(all, IPAddress.IsLoopback))
                    all = new[] { IPAddress.Loopback };
                // Not as a List of bytes, which would bring 15 KB of .NET into the app.
                var found = new byte[all.Length * 23];
                int end = 0;
                foreach (IPAddress a in all)
                {
                    byte[] bytes = Bytes(a, 0);
                    found[end] = (byte)bytes.Length;
                    bytes.CopyTo(found, end + 1);
                    end += bytes.Length + 1;
                    string its = new IPEndPoint(a, 0).ToString();
                    its = its.Substring(0, its.Length - 2);
                    for (int i = 0; Hosts != null && i < Hosts.Length; i++)
                    {
                        string port = Port(Hosts[i], one.Name);
                        if (port != null && !Knows(its + port))
                            known.Add(its + port);
                    }
                }
                Array.Resize(ref found, end);
                one.Found = found;
            }
            int room = c.Int(2),
                count = 0;
            c.Memory.Check(c.Int(1), room);
            while (count < one.Found.Length && count + one.Found[count] < room)
                count += one.Found[count] + 1;
            c.Memory.Write(c.Int(1), new ReadOnlySpan<byte>(one.Found, 0, count));
            return count;
        }

        bool Knows(string line)
        {
            foreach (string one in known)
                if (one == line)
                    return true;
            return false;
        }

        // What stands behind the name in a line of Hosts: nothing, or its port with a colon. Null: the line is about another one.
        static string Port(string line, string name)
        {
            line = (line ?? "").ToLowerInvariant();
            return
                name.Length > 0
                && line.StartsWith(name, StringComparison.Ordinal)
                && (line.Length == name.Length || line[name.Length] == ':')
                ? line.Substring(name.Length)
                : null;
        }

        bool Allows(IPEndPoint one)
        {
            string all = one.ToString();
            int end = all.LastIndexOf(':');
            string name = all.Substring(0, end),
                port = all.Substring(end);
            int lines = Hosts != null ? Hosts.Length : 0;
            for (int i = 0; i < lines + known.Count; i++)
            {
                string line = i < lines ? Hosts[i] : known[i - lines],
                    its = Port(line, name);
                if (line == "*" || its != null && (its.Length == 0 || its == port))
                    return true;
            }
            return false;
        }

        // An address is its port in two bytes, the high one first, and the 4 or 16 bytes of the address, with the number of the network it is good for in 4 more behind one of 16.
        static IPEndPoint At(Call c, int i)
        {
            if (c.Int(i + 1) != 6 && c.Int(i + 1) != 22)
                throw new WasmTrap(TrapKind.Trap, "an address has 6 or 22 bytes");
            byte[] a = c.Bytes(i).ToArray(),
                its = new byte[a.Length == 6 ? 4 : 16];
            Array.Copy(a, 2, its, 0, its.Length);
            return new IPEndPoint(
                a.Length == 6
                    ? new IPAddress(its)
                    : new IPAddress(its, (uint)(a[18] << 24 | a[19] << 16 | a[20] << 8 | a[21])),
                a[0] << 8 | a[1]
            );
        }

        static IPEndPoint Any(Socket s)
        {
            return new IPEndPoint(s.AddressFamily == AddressFamily.InterNetwork ? IPAddress.Any : IPAddress.IPv6Any, 0);
        }

        static byte[] Bytes(IPAddress a, int port)
        {
            byte[] its = a.GetAddressBytes(),
                r = new byte[its.Length == 4 ? 6 : 22];
            r[0] = (byte)(port >> 8);
            r[1] = (byte)port;
            its.CopyTo(r, 2);
            for (int i = 18; i < r.Length; i++)
                r[i] = (byte)(a.ScopeId >> 8 * (21 - i));
            return r;
        }

        static int Write(Call c, int i, byte[] address)
        {
            if (c.Int(i + 1) < address.Length)
                throw new WasmTrap(TrapKind.Trap, "no room for an address of " + address.Length + " bytes");
            c.Memory.Write(c.Int(i), address);
            return address.Length;
        }

        // ---- settings

        // Each has a number in .NET. Those of 2, 3 and 4 came with .NET Core 3, and Unity's library does not have them, nor 5 for version 6: an error.
        static readonly ushort[] Names = { 8, 3, 17, 16, 4, 0x1001, 0x1002, 32 };

        int Setting(Socket s, int which, int value)
        {
            if (which < 1 || which > Names.Length)
                return -(int)SocketError.ProtocolOption;
#if ENABLE_MONO
            // Mono writes a line into the log for each of these.
            if (which > 1 && which < 5)
                return -(int)SocketError.ProtocolOption;
#endif
            bool isSix = s.AddressFamily == AddressFamily.InterNetworkV6;
            SocketOptionLevel level =
                which == 5 ? (isSix ? SocketOptionLevel.IPv6 : SocketOptionLevel.IP)
                : which > 1 && which < 5 ? SocketOptionLevel.Tcp
                : SocketOptionLevel.Socket;
            SocketOptionName name =
                which == 5 && isSix ? SocketOptionName.HopLimit : (SocketOptionName)Names[which - 1];
            if (value >= 0)
                s.SetSocketOption(level, name, which == 6 || which == 7 ? Math.Min(value, MaxBuffer) : value);
            int now = (int)s.GetSocketOption(level, name);
            return which == 1 || which == 8 ? (now != 0 ? 1 : 0) : now;
        }
    }
}
#endif
