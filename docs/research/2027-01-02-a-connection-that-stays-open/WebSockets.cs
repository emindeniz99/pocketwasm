// A trial, no part of PocketWasm: the door for WebSockets. One of CLIENT (ClientWebSocket of .NET), OWN (the same protocol written here, over TcpClient; with TLS also over SslStream) and BROWSER (WebSockets.jslib).
#if CLIENT || OWN || BROWSER
namespace Connections
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Text;
    using PocketWasm;
#if CLIENT
    using System.Net.WebSockets;
    using System.Threading;
    using System.Threading.Tasks;
#elif OWN
    using System.IO;
    using System.Net.Sockets;
    using System.Threading;
#else
    using System.Runtime.InteropServices;
#endif

    /// <summary>What "next" says.</summary>
    public enum What
    {
        Nothing,
        Open, // the sub-protocol that the server chose
        Text,
        Bytes,
        Closed, // two bytes for the code, the high one first, and the reason. It stays closed
        Lost, // why. It connects again by itself, and "Open" comes once more
    }

    public sealed class News
    {
        public What What;
        public byte[] Bytes;
    }

    /// <summary>One connection: what came, what waits to go, and when to try again.</summary>
    public abstract class Line
    {
        readonly Queue<News> came = new Queue<News>();
        public string Url,
            Protocols,
            Headers;
        long again;
        int tries;
        protected bool IsOver;

        public abstract void Begin();
        public abstract void Look();
        public abstract void Send(News one);
        public abstract void Close(int code, string reason);
        public abstract int Waiting { get; }

        // From any thread.
        protected void Say(What what, byte[] bytes)
        {
            lock (came)
                came.Enqueue(new News { What = what, Bytes = bytes });
            if (what == What.Open)
                tries = 0;
            if (what == What.Closed)
                IsOver = true;
            // After 1, 2, 4, 8, 16 and then 30 seconds.
            if (what == What.Lost)
                again = Stopwatch.GetTimestamp() + Math.Min(1L << tries++, 30) * Stopwatch.Frequency;
        }

        protected static byte[] Reason(int code, string why)
        {
            return Encoding.UTF8.GetBytes("  " + why).With(code);
        }

        public News Next(int room)
        {
            if (again != 0 && !IsOver && Stopwatch.GetTimestamp() >= again)
            {
                again = 0;
                Begin();
            }
            Look();
            lock (came)
                return came.Count == 0 ? null
                    : came.Peek().Bytes.Length > room ? came.Peek()
                    : came.Dequeue();
        }
    }

    static class More
    {
        public static byte[] With(this byte[] bytes, int code)
        {
            bytes[0] = (byte)(code >> 8);
            bytes[1] = (byte)code;
            return bytes;
        }
    }

#if CLIENT
    sealed class Connection : Line
    {
        ClientWebSocket socket;
        Task connecting,
            sending;
        Task<WebSocketReceiveResult> receiving;
        byte[] buffer = new byte[4096];
        int length,
            waiting;
        readonly Queue<News> toGo = new Queue<News>();

        public override int Waiting
        {
            get { return waiting; }
        }

        public override void Begin()
        {
            socket = new ClientWebSocket();
            foreach (string one in Protocols.Split(','))
                if (one.Length > 0)
                    socket.Options.AddSubProtocol(one);
            string[] lines = Headers.Split('\n');
            for (int i = 0; i + 1 < lines.Length; i += 2)
                socket.Options.SetRequestHeader(lines[i], lines[i + 1]);
            connecting = socket.ConnectAsync(new Uri(Url), CancellationToken.None);
        }

        void Fail(Exception e)
        {
            while (e.InnerException != null)
                e = e.InnerException;
            socket.Dispose();
            socket = null;
            connecting = sending = null;
            receiving = null;
            length = waiting = 0;
            toGo.Clear();
            Say(What.Lost, Encoding.UTF8.GetBytes(e.GetType().Name + ": " + e.Message));
        }

        void Receive()
        {
            if (length == buffer.Length)
                Array.Resize(ref buffer, 2 * length);
            receiving = socket.ReceiveAsync(
                new ArraySegment<byte>(buffer, length, buffer.Length - length),
                CancellationToken.None
            );
        }

        public override void Look()
        {
            if (socket == null)
                return;
            if (connecting != null)
            {
                if (!connecting.IsCompleted)
                    return;
                if (connecting.Exception != null)
                {
                    Fail(connecting.Exception);
                    return;
                }
                connecting = null;
                Say(What.Open, Encoding.UTF8.GetBytes(socket.SubProtocol ?? ""));
                Receive();
            }
            if (sending != null && sending.Exception != null)
            {
                Fail(sending.Exception);
                return;
            }
            if (sending == null || sending.IsCompleted)
            {
                sending = null;
                if (toGo.Count > 0)
                {
                    News one = toGo.Dequeue();
                    waiting -= one.Bytes.Length;
                    sending = socket.SendAsync(
                        new ArraySegment<byte>(one.Bytes),
                        one.What == What.Text ? WebSocketMessageType.Text : WebSocketMessageType.Binary,
                        true,
                        CancellationToken.None
                    );
                }
            }
            while (receiving != null && receiving.IsCompleted)
            {
                if (receiving.Exception != null)
                {
                    Fail(receiving.Exception);
                    return;
                }
                WebSocketReceiveResult r = receiving.Result;
                receiving = null;
                if (r.MessageType == WebSocketMessageType.Close)
                {
                    Say(
                        What.Closed,
                        Reason((int)(r.CloseStatus ?? WebSocketCloseStatus.Empty), r.CloseStatusDescription)
                    );
                    if (socket.State == WebSocketState.CloseReceived)
                        socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None);
                    return;
                }
                length += r.Count;
                if (r.EndOfMessage)
                {
                    Say(
                        r.MessageType == WebSocketMessageType.Text ? What.Text : What.Bytes,
                        new ReadOnlySpan<byte>(buffer, 0, length).ToArray()
                    );
                    length = 0;
                }
                Receive();
            }
        }

        public override void Send(News one)
        {
            toGo.Enqueue(one);
            waiting += one.Bytes.Length;
            Look();
        }

        public override void Close(int code, string reason)
        {
            if (socket != null && socket.State == WebSocketState.Open)
                socket.CloseOutputAsync((WebSocketCloseStatus)code, reason, CancellationToken.None);
            IsOver = true;
        }
    }
#elif OWN
    sealed class Connection : Line
    {
        readonly Queue<News> toGo = new Queue<News>();
        TcpClient tcp;
        Stream stream;
        byte[] buffer = new byte[4096];
        int at,
            end,
            waiting;

        public override int Waiting
        {
            get { return waiting; }
        }

        public override void Look() { }

        public override void Begin()
        {
            at = end = waiting = 0;
            toGo.Clear();
            var t = new Thread(Run);
            t.IsBackground = true;
            t.Start();
        }

        // The thread that connects and reads. Another one writes, because a write can wait for the network.
        void Run()
        {
            string why;
            try
            {
                Connect();
                Say(What.Open, Encoding.UTF8.GetBytes(protocol));
                var t = new Thread(Write);
                t.IsBackground = true;
                t.Start();
                if (Read())
                    return;
                why = "the server went away";
            }
            catch (Exception e)
            {
                while (e.InnerException != null)
                    e = e.InnerException;
                why = e.GetType().Name + ": " + e.Message;
            }
            tcp?.Close();
            lock (toGo)
            {
                stream = null;
                Monitor.Pulse(toGo);
            }
            if (!IsOver)
                Say(What.Lost, Encoding.UTF8.GetBytes(why));
        }

        string protocol = "";

        void Connect()
        {
            bool isSafe = Url.StartsWith("wss://", StringComparison.Ordinal);
            string rest = Url.Substring(isSafe ? 6 : 5);
            int slash = rest.IndexOf('/');
            string path = slash < 0 ? "/" : rest.Substring(slash),
                server = slash < 0 ? rest : rest.Substring(0, slash),
                host = server;
            int colon = server.LastIndexOf(':'),
                port = isSafe ? 443 : 80;
            if (colon > server.LastIndexOf(']'))
            {
                port = int.Parse(server.Substring(colon + 1));
                host = server.Substring(0, colon);
            }
            tcp = new TcpClient(host, port) { NoDelay = true };
            stream = tcp.GetStream();
            if (isSafe)
            {
#if TLS
                var tls = new System.Net.Security.SslStream(stream);
                tls.AuthenticateAsClient(host);
                stream = tls;
#else
                throw new NotSupportedException("no TLS in this build");
#endif
            }
            string key = Convert.ToBase64String(Guid.NewGuid().ToByteArray());
            var head = new StringBuilder("GET ")
                .Append(path)
                .Append(" HTTP/1.1\r\nHost: ")
                .Append(server)
                .Append(
                    "\r\nConnection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: "
                )
                .Append(key)
                .Append("\r\n");
            if (Protocols.Length > 0)
                head.Append("Sec-WebSocket-Protocol: ").Append(Protocols).Append("\r\n");
            string[] lines = Headers.Split('\n');
            for (int i = 0; i + 1 < lines.Length; i += 2)
                head.Append(lines[i]).Append(": ").Append(lines[i + 1]).Append("\r\n");
            byte[] bytes = Encoding.ASCII.GetBytes(head.Append("\r\n").ToString());
            stream.Write(bytes, 0, bytes.Length);

            string first = One(),
                answer = Convert.ToBase64String(
                    new System.Security.Cryptography.SHA1Managed().ComputeHash(
                        Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")
                    )
                );
            bool isRight = false;
            for (string line = One(); line.Length > 0; line = One())
            {
                int i = line.IndexOf(':');
                string name = line.Substring(0, Math.Max(i, 0)).ToLowerInvariant(),
                    value = line.Substring(i + 1).Trim();
                isRight |= name == "sec-websocket-accept" && value == answer;
                if (name == "sec-websocket-protocol")
                    protocol = value;
            }
            if (!first.StartsWith("HTTP/1.1 101", StringComparison.Ordinal) || !isRight)
                throw new IOException("no WebSocket there: " + first);
        }

        // One line of the head.
        string One()
        {
            var line = new StringBuilder();
            for (int c = Byte(); c != '\n'; c = Byte())
                if (c != '\r')
                    line.Append((char)c);
            return line.ToString();
        }

        int Byte()
        {
            if (at == end)
            {
                at = 0;
                end = stream.Read(buffer, 0, buffer.Length);
                if (end <= 0)
                    throw new EndOfStreamException();
            }
            return buffer[at++];
        }

        // True when the server closed it, as the protocol says.
        bool Read()
        {
            var message = new byte[0];
            What what = What.Nothing;
            for (; ; )
            {
                int head = Byte();
                long length = Byte();
                for (
                    int more = length == 126 ? 2
                        : length == 127 ? 8
                        : 0,
                        i = more;
                    i > 0;
                    i--
                )
                    length = (i == more ? 0 : length << 8) | (uint)Byte();
                if (length < 0 || length > 1 << 26)
                    throw new IOException("a message of " + length + " bytes");
                int kind = head & 15,
                    from = kind < 8 ? message.Length : 0;
                var bytes = new byte[from + length];
                if (from > 0)
                    message.CopyTo(bytes, 0);
                for (int i = from; i < bytes.Length; )
                {
                    if (at == end)
                    {
                        bytes[i++] = (byte)Byte();
                        continue;
                    }
                    int count = Math.Min(end - at, bytes.Length - i);
                    Array.Copy(buffer, at, bytes, i, count);
                    at += count;
                    i += count;
                }
                if (kind == 8)
                {
                    Put(8, new byte[2].With(1000));
                    Say(What.Closed, bytes.Length >= 2 ? bytes : new byte[2].With(1005));
                    return true;
                }
                if (kind == 9)
                    Put(10, bytes);
                if (kind >= 8)
                    continue;
                if (kind != 0)
                    what = kind == 1 ? What.Text : What.Bytes;
                message = bytes;
                if (head < 128)
                    continue;
                Say(what, message);
                message = new byte[0];
            }
        }

        void Put(int kind, byte[] bytes)
        {
            lock (toGo)
            {
                toGo.Enqueue(new News { What = (What)kind, Bytes = bytes });
                waiting += bytes.Length;
                Monitor.Pulse(toGo);
            }
        }

        void Write()
        {
            try
            {
                for (; ; )
                {
                    News one;
                    Stream to;
                    lock (toGo)
                    {
                        while (toGo.Count == 0 && stream != null)
                            Monitor.Wait(toGo);
                        if (stream == null)
                            return;
                        to = stream;
                        one = toGo.Dequeue();
                        waiting -= one.Bytes.Length;
                    }
                    int length = one.Bytes.Length,
                        more = length < 126 ? 0
                        : length < 65536 ? 2
                        : 8,
                        at = 2 + more;
                    var all = new byte[at + 4 + length];
                    all[0] = (byte)(128 | (int)one.What);
                    all[1] = (byte)(
                        128
                        | (
                            more == 0 ? length
                            : more == 2 ? 126
                            : 127
                        )
                    );
                    for (int i = 0; i < Math.Min(more, 4); i++)
                        all[at - 1 - i] = (byte)(length >> 8 * i);
                    byte[] mask = Guid.NewGuid().ToByteArray();
                    for (int i = 0; i < 4; i++)
                        all[at + i] = mask[i];
                    for (int i = 0; i < length; i++)
                        all[at + 4 + i] = (byte)(one.Bytes[i] ^ mask[i & 3]);
                    to.Write(all, 0, all.Length);
                }
            }
            catch (Exception)
            {
                // The thread that reads hears of it too.
            }
        }

        public override void Send(News one)
        {
            Put(one.What == What.Text ? 1 : 2, one.Bytes);
        }

        public override void Close(int code, string reason)
        {
            IsOver = true;
            Put(8, Reason(code, reason));
        }
    }
#else
    sealed class Connection : Line
    {
        [DllImport("__Internal")]
        static extern int ConnectionOpen(string url, string protocols);

        // "ref byte" and no array: il2cpp would hand an array over without its check, and bench/unchecked.py stops a build for that.
        [DllImport("__Internal")]
        static extern int ConnectionNext(int number, ref byte into, int room);

        [DllImport("__Internal")]
        static extern int ConnectionSend(int number, int what, ref byte bytes, int length);

        [DllImport("__Internal")]
        static extern int ConnectionClose(int number, int code, string reason);

        int number;
        byte[] buffer = new byte[4096];

        public override int Waiting
        {
            get { return ConnectionSend(number, 0, ref buffer[0], 0); }
        }

        public override void Begin()
        {
            number = ConnectionOpen(Url, Protocols);
        }

        // The number has the kind in its upper bits, and the length below them.
        public override void Look()
        {
            for (int r; number != 0 && (r = ConnectionNext(number, ref buffer[0], buffer.Length)) != 0; )
            {
                int length = r & 0xffffff;
                if (length > buffer.Length)
                {
                    buffer = new byte[length];
                    continue;
                }
                var what = (What)(r >> 24);
                if (what == What.Lost)
                    number = 0;
                Say(what, new ReadOnlySpan<byte>(buffer, 0, length).ToArray());
            }
        }

        public override void Send(News one)
        {
            byte[] bytes = one.Bytes.Length > 0 ? one.Bytes : buffer;
            ConnectionSend(number, (int)one.What, ref bytes[0], one.Bytes.Length);
        }

        public override void Close(int code, string reason)
        {
            IsOver = true;
            ConnectionClose(number, code, reason);
        }
    }
#endif

    /// <summary>The functions for modules.</summary>
    public sealed class WebSockets
    {
        readonly List<Line> open = new List<Line>();

        Line Find(int number)
        {
            Line r = number > 0 && number <= open.Count ? open[number - 1] : null;
            return r ?? throw new WasmTrap(TrapKind.Trap, "no connection has this number");
        }

        public Imports AddTo(Imports to)
        {
            // open(url, protocols, headers): a number. Protocols have commas between them, names and values of headers a line end.
            to.Add("websocket", "open", "iiiiii:i", c =>
            {
                Line one = new Connection
                {
                    Url = c.Text(0),
                    Protocols = c.Text(2),
                    Headers = c.Text(4),
                };
                open.Add(one);
                one.Begin();
                return open.Count;
            });
            // next(connection, into, room): what came, times 2^32, and its length. When that is more than the room, it is still there.
            to.Add("websocket", "next", "iii:l", c =>
            {
                News one = Find(c.Int(0)).Next(c.Int(2));
                if (one == null)
                    return 0;
                if (one.Bytes.Length <= c.Int(2))
                    c.Memory.Write(c.Int(1), one.Bytes);
                return (long)one.What << 32 | (uint)one.Bytes.Length;
            });
            // send(connection, what, bytes): how many bytes wait to go, this one among them.
            to.Add("websocket", "send", "iiii:i", c =>
            {
                Line one = Find(c.Int(0));
                if (c.Int(1) != 0)
                    one.Send(new News { What = (What)c.Int(1), Bytes = c.Bytes(2).ToArray() });
                return one.Waiting;
            });
            // close(connection, code, reason)
            to.Add("websocket", "close", "iiii:", c =>
            {
                Find(c.Int(0)).Close(c.Int(1), c.Text(2));
                return 0;
            });
            return to;
        }
    }
}
#endif
