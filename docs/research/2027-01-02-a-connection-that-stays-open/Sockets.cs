// A trial, no part of PocketWasm: the door for raw sockets. ALL: with UDP, listening, addresses and options; without it only TCP to a server. TLS: with "secure".
// The usings stand inside because game.py puts these files behind unity/Size/Program.cs.
#if SOCKETS
namespace Connections
{
    using System;
    using System.Collections.Generic;
    using System.Net;
    using System.Net.Sockets;
    using PocketWasm;

    /// <summary>Nothing here waits. A number below 0 is an error: -1 "not now, ask again in a later frame", else the SocketError of .NET, the same on each system, such as -10061 for a server that says no.</summary>
    public sealed class Sockets
    {
        const int NotNow = -1;
        readonly List<Socket> open = new List<Socket>();
#if !NO_NAMES
        readonly List<IAsyncResult> names = new List<IAsyncResult>();
#endif
        readonly byte[] piece = new byte[16384];

        static int Put<T>(List<T> list, T one)
            where T : class
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == null)
                {
                    list[i] = one;
                    return i + 1;
                }
            list.Add(one);
            return list.Count;
        }

        static T Find<T>(List<T> list, int number)
            where T : class
        {
            T r = number > 0 && number <= list.Count ? list[number - 1] : null;
            return r ?? throw new WasmTrap(TrapKind.Trap, "no connection has this number");
        }

        static int Wrong(SocketError e)
        {
            return e == SocketError.WouldBlock || e == SocketError.InProgress || e == SocketError.AlreadyInProgress
                ? NotNow
                : -(int)e;
        }

        int Failed(Socket s)
        {
            s.Receive(piece, 0, 1, SocketFlags.Peek, out SocketError e);
            return e == SocketError.Success || Wrong(e) == NotNow ? 0 : -(int)e;
        }

        // An address is its port in two bytes, the high one first, and the 4 or 16 bytes of the address, with the scope in 4 more for one of 16.
        static EndPoint At(ReadOnlySpan<byte> a)
        {
            if (a.Length != 6 && a.Length != 22)
                throw new WasmTrap(TrapKind.Trap, "an address has 6 or 22 bytes");
            int port = a[0] << 8 | a[1];
            return new IPEndPoint(
                a.Length == 6
                    ? new IPAddress(a.Slice(2))
                    : new IPAddress(a.Slice(2, 16), (uint)(a[18] << 24 | a[19] << 16 | a[20] << 8 | a[21])),
                port
            );
        }

        static byte[] Bytes(IPAddress a, int port)
        {
            byte[] it = a.GetAddressBytes(),
                r = new byte[it.Length == 4 ? 6 : 22];
            r[0] = (byte)(port >> 8);
            r[1] = (byte)port;
            it.CopyTo(r, 2);
            if (it.Length == 16)
                for (int i = 0; i < 4; i++)
                    r[18 + i] = (byte)(a.ScopeId >> 24 - 8 * i);
            return r;
        }

        delegate int Work(Socket s, Call c);

        // A function for an open socket. What .NET says by an exception is a number here.
        void Add(Imports to, string name, string signature, Work work)
        {
            to.Add("sockets", name, signature, c =>
            {
                try
                {
                    return work(Find(open, c.Int(0)), c);
                }
                catch (SocketException e)
                {
                    return Wrong(e.SocketErrorCode);
                }
            });
        }

        public Imports AddTo(Imports to)
        {
            // open(kind, family): kind 1 TCP, 2 UDP; family 4 or 6.
            to.Add("sockets", "open", "ii:i", c =>
            {
                try
                {
                    bool isTcp = c.Int(0) == 1;
#if !ALL
                    if (!isTcp)
                        return -(int)SocketError.SocketNotSupported;
#endif
                    var s = new Socket(
                        c.Int(1) == 6 ? AddressFamily.InterNetworkV6 : AddressFamily.InterNetwork,
                        isTcp ? SocketType.Stream : SocketType.Dgram,
                        isTcp ? ProtocolType.Tcp : ProtocolType.Udp
                    );
                    s.Blocking = false;
                    if (isTcp)
                        s.NoDelay = true;
                    return Put(open, s);
                }
                catch (SocketException e)
                {
                    return Wrong(e.SocketErrorCode);
                }
            });
            // connect(socket, address): -1 while it goes on; then "ready" says more.
            Add(to, "connect", "iii:i", (s, c) =>
            {
                s.Connect(At(c.Bytes(1)));
                return 0;
            });
            // ready(socket, what): 1 when it can be read (what 1) or written (what 2), 0 not yet, or the error.
            // The error of a connection that failed comes from a look at what came. The option "Error" gives the number of the system under il2cpp (-111 on Linux), and Poll takes the error away when nobody looked before.
            Add(to, "ready", "ii:i", (s, c) =>
            {
                int error = Failed(s);
                return error != 0 ? error
                    : s.Poll(0, c.Int(1) == 1 ? SelectMode.SelectRead : SelectMode.SelectWrite)
                    && (error = Failed(s)) == 0
                        ? 1
                    : error;
            });
            // send(socket, bytes): how many went, which can be fewer.
            Add(to, "send", "iii:i", (s, c) =>
            {
                int count = Math.Min(c.Int(2), piece.Length);
                c.Memory.Read(c.Int(1), count).CopyTo(piece);
                // With a list: Send with an array or a span tries again until all has gone in Unity's class library, and the game stands still.
                int sent = s.Send(
                    new[] { new ArraySegment<byte>(piece, 0, count) },
                    SocketFlags.None,
                    out SocketError e
                );
                return e != SocketError.Success ? Wrong(e) : sent;
            });
            // receive(socket, into): how many came. 0: the other side sends no more.
            Add(to, "receive", "iii:i", (s, c) =>
            {
                int count = s.Receive(piece, 0, Math.Min(c.Int(2), piece.Length), SocketFlags.None, out SocketError e);
                if (e != SocketError.Success)
                    return Wrong(e);
                c.Memory.Write(c.Int(1), new ReadOnlySpan<byte>(piece, 0, count));
                return count;
            });
            // shutdown(socket, how): 0 reads no more, 1 sends no more, 2 both.
            Add(to, "shutdown", "ii:i", (s, c) =>
            {
                s.Shutdown((SocketShutdown)c.Int(1));
                return 0;
            });
            Add(to, "close", "i:i", (s, c) =>
            {
                s.Close();
                open[c.Int(0) - 1] = null;
                return 0;
            });
#if !NO_NAMES
            // lookup(name): a number for the question.
            to.Add("sockets", "lookup", "ii:i", c => Put(names, Dns.BeginGetHostAddresses(c.Text(0), null, null)));
            // addresses(question, into): how many bytes of addresses, each of 6 or 22, with the port 0 and one more in front that says which; -1 while nobody knows.
            to.Add("sockets", "addresses", "iii:i", c =>
            {
                IAsyncResult one = Find(names, c.Int(0));
                if (!one.IsCompleted)
                    return NotNow;
                names[c.Int(0) - 1] = null;
                try
                {
                    int at = 0;
                    foreach (IPAddress a in Dns.EndGetHostAddresses(one))
                    {
                        byte[] it = Bytes(a, 0);
                        if (at + it.Length + 1 > c.Int(2))
                            break;
                        c.Memory.Write(c.Int(1) + at, new[] { (byte)it.Length });
                        c.Memory.Write(c.Int(1) + at + 1, it);
                        at += it.Length + 1;
                    }
                    return at;
                }
                catch (SocketException e)
                {
                    return Wrong(e.SocketErrorCode);
                }
            });
#endif
#if ALL
            Add(to, "bind", "iii:i", (s, c) =>
            {
                s.Bind(At(c.Bytes(1)));
                return 0;
            });
            Add(to, "listen", "ii:i", (s, c) =>
            {
                s.Listen(c.Int(1));
                return 0;
            });
            // accept(socket): a number for who came.
            Add(to, "accept", "i:i", (s, c) =>
            {
                Socket one = s.Accept();
                one.Blocking = false;
                one.NoDelay = true;
                return Put(open, one);
            });
            // address(socket, which, into): 0 its own, 1 that of the other side. 6 or 22.
            Add(to, "address", "iii:i", (s, c) =>
            {
                var at = (IPEndPoint)(c.Int(1) == 0 ? s.LocalEndPoint : s.RemoteEndPoint);
                byte[] it = Bytes(at.Address, at.Port);
                c.Memory.Write(c.Int(2), it);
                return it.Length;
            });
            // get(socket, option) and set(socket, option, value): 1 keep-alive, 2 its idle time in seconds, 3 interval, 4 count, 5 hops, 6 and 7 the buffers for what goes and comes.
            Add(to, "get", "ii:i", (s, c) => (int)s.GetSocketOption(Level(s, c.Int(1)), Name(s, c.Int(1))));
            Add(to, "set", "iii:i", (s, c) =>
            {
                s.SetSocketOption(Level(s, c.Int(1)), Name(s, c.Int(1)), c.Int(2));
                return 0;
            });
            // sendTo(socket, bytes, address) and receiveFrom(socket, into, address): one packet.
            Add(to, "sendTo", "iiiii:i", (s, c) =>
            {
                if (c.Int(2) > piece.Length)
                    return -(int)SocketError.MessageSize;
                c.Bytes(1).CopyTo(piece);
                return s.SendTo(piece, 0, c.Int(2), SocketFlags.None, At(c.Bytes(3)));
            });
            Add(to, "receiveFrom", "iiii:i", (s, c) =>
            {
                EndPoint from = new IPEndPoint(
                    s.AddressFamily == AddressFamily.InterNetwork ? IPAddress.Any : IPAddress.IPv6Any,
                    0
                );
                int count = s.ReceiveFrom(piece, 0, Math.Min(c.Int(2), piece.Length), SocketFlags.None, ref from);
                c.Memory.Write(c.Int(1), new ReadOnlySpan<byte>(piece, 0, count));
                c.Memory.Write(c.Int(3), Bytes(((IPEndPoint)from).Address, ((IPEndPoint)from).Port));
                return count;
            });
#endif
            return to;
        }

#if ALL
        static SocketOptionLevel Level(Socket s, int which)
        {
            return which == 5
                    ? (s.AddressFamily == AddressFamily.InterNetworkV6 ? SocketOptionLevel.IPv6 : SocketOptionLevel.IP)
                : which > 1 && which < 5 ? SocketOptionLevel.Tcp
                : SocketOptionLevel.Socket;
        }

        // The names of 3, 17 and 16 came with .NET Core 3, and this library of .NET does not have them.
        static SocketOptionName Name(Socket s, int which)
        {
            return which == 1 ? SocketOptionName.KeepAlive
                : which == 2 ? (SocketOptionName)3
                : which == 3 ? (SocketOptionName)17
                : which == 4 ? (SocketOptionName)16
                : which == 5
                    ? (
                        s.AddressFamily == AddressFamily.InterNetworkV6
                            ? SocketOptionName.HopLimit
                            : SocketOptionName.IpTimeToLive
                    )
                : which == 6 ? SocketOptionName.SendBuffer
                : SocketOptionName.ReceiveBuffer;
        }
#endif
    }
}
#endif
