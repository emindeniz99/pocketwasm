#if WASM_TRIAL
// Faults of Unity, Android and iOS that we found and cannot repair. Each has a small check here and a line in known.txt, which says where it has to be there. The part is wrong when one is gone where known.txt has it, and when one is there where known.txt has none: both are news.
// Nothing of PocketWasm is in these checks, so what they say is about the others. A check that is added needs its line, and a line its check.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

namespace WasmTrial
{
    public sealed partial class Trial
    {
        // What a check found, and the numbers behind it.
        sealed class Look
        {
            public bool IsThere;
            public string Saw = "";

            public void Found(bool isThere, string saw)
            {
                IsThere = isThere;
                Saw = saw;
            }
        }

        Dictionary<string, Func<Look, IEnumerator>> Checks(Odd plain, Func<Odd> secure)
        {
            // Those that wait for nothing run on a thread, for one of them holds it up for a second.
            Func<Look, IEnumerator> Now(Action<Look> check)
            {
                return look => OnThread(() => check(look));
            }
            return new Dictionary<string, Func<Look, IEnumerator>>
            {
                { "zeros", Now(Zeros) },
                { "catch-filter", Now(CatchFilter) },
                { "checked-number", Now(CheckedNumber) },
                { "byte-choice", Now(ByteChoice) },
                { "half-letter", Now(HalfLetter) },
                { "round", Now(Round) },
                { "minus-zero", Now(MinusZero) },
                { "truncate-nan", Now(TruncateNan) },
                { "send-waits", Now(SendWaits) },
                { "poll-eats-error", Now(PollEatsError) },
                { "error-number", Now(ErrorNumber) },
                { "no-address", Now(NoAddress) },
                { "keep-alive", Now(KeepAlive) },
                { "localhost", Now(LocalHost) },
                { "reset-is-shutdown", Now(ResetIsShutdown) },
                { "packet-9-kb", Now(PacketNineKb) },
                { "packet-lost", Now(PacketLost) },
                { "head-waits", look => HeadWaits(plain, look) },
                { "pieces-held", look => PiecesHeld(plain, look) },
                { "cut-is-whole", look => CutIsWhole(plain, look) },
                { "answer-letters", look => AnswerLetters(plain, look) },
                { "header-letters", look => Header(plain, look, "\u00fc") },
                { "header-parenthesis", look => Header(plain, look, "a (b") },
                { "header-empty", look => Header(plain, look, "") },
                { "pair-waits", look => Two(secure(), look) },
                { "beside-open", look => BesideOpen(plain, look) },
            };
        }

        IEnumerator KnownFaults()
        {
            bool isStandIn = Application.unityVersion == "stand-in";
            string place = isStandIn
                ?
#if ENABLE_IL2CPP
                    "il2cpp"
#else
                System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(
                    System.Runtime.InteropServices.OSPlatform.OSX
                )
                    ? "macOS"
                    : ".NET"
#endif
                : Application.platform == RuntimePlatform.IPhonePlayer
                    ? "iOS"
                    : Application.platform == RuntimePlatform.Android
                        ? "Android"
                        : Application.platform == RuntimePlatform.LinuxPlayer
                            ? "Linux"
                            : Application.platform.ToString();
            var known = new Dictionary<string, string>();
            var byHand = new List<string>();
            foreach (string line in File.ReadAllLines(In("faults/known.txt")))
            {
                // Indented lines are for people.
                if (line.Length == 0 || line[0] == '#' || line[0] == ' ')
                    continue;
                int bar = line.IndexOf(" | ", StringComparison.Ordinal);
                string name = line.Substring(0, bar),
                    where = line.Substring(bar + 3);
                if (where.StartsWith("by hand", StringComparison.Ordinal))
                    byHand.Add(name);
                else
                    known.Add(name, where);
            }

            var plain = new Odd(null);
            Odd tls = null;
            int there = 0,
                gone = 0,
                news = 0;
            foreach (KeyValuePair<string, Func<Look, IEnumerator>> check in Checks(plain, () => tls = tls ?? Secure()))
            {
                string name = check.Key;
                if (!known.TryGetValue(name, out string where))
                {
                    Wrong("fault " + name + ": known.txt has no line for it");
                    continue;
                }
                known.Remove(name);
                var look = new Look();
                string error = null;
                IEnumerator steps = check.Value(look);
                for (; ; )
                {
                    try
                    {
                        if (!steps.MoveNext())
                            break;
                    }
                    catch (Exception e)
                    {
                        error = e.Message;
                        break;
                    }
                    yield return steps.Current;
                }
                if (error != null)
                {
                    // il2cpp alone has no TLS: that half lies in Unity's player.
                    if (isStandIn)
                        Say("fault " + name + ": not tried here: " + error.Split('\n')[0]);
                    else
                        Wrong("fault " + name + ": not tried, the check itself ends with " + error);
                    continue;
                }
                bool isExpected = Has(where, place, Application.unityVersion, SystemInfo.operatingSystem);
                string line = "fault " + name + ": " + (look.IsThere ? "there" : "gone");
                if (look.IsThere)
                    there++;
                else
                    gone++;
                if (look.IsThere == isExpected)
                    Say(line + ", as known. " + look.Saw);
                else
                {
                    news++;
                    Wrong(
                        line
                            + ", NEWS: known.txt expects it "
                            + (isExpected ? "here" : "elsewhere alone")
                            + ", \""
                            + where
                            + "\". "
                            + look.Saw
                    );
                }
            }
            foreach (string name in known.Keys)
                Wrong("fault " + name + ": Faults.cs has no check for it. Without one its line says \"by hand\"");
            Say("by hand: " + string.Join(", ", byHand));
            Say("known faults: " + there + " there, " + gone + " gone, " + news + " news");
            plain.Close();
            tls?.Close();
        }

        // ---- the lines of known.txt

        // "Android, iOS from 6000.3 to 6000.4": a place alone is each version there. Both ends belong to it, and 6000.4 is the whole line of 6000.4. A number below 1000 is a version of the system and not of Unity.
        static bool Has(string where, string place, string unity, string system)
        {
            bool r = false;
            foreach (string one in where.Split(','))
            {
                string[] words = one.Trim().Split(' ');
                bool isIn = words[0] == place;
                for (int i = 1; i < words.Length; i += 2)
                {
                    List<int> end = Numbers(words[i + 1]),
                        its = Numbers(end[0] < 1000 ? system : unity);
                    int c = 0;
                    for (int k = 0; k < end.Count && c == 0; k++)
                        c = (k < its.Count ? its[k] : 0).CompareTo(end[k]);
                    isIn &=
                        words[i] == "from" ? c >= 0
                        : words[i] == "to" ? c <= 0
                        : throw new FormatException("known.txt: \"" + one + "\" has neither from nor to");
                }
                r |= isIn;
            }
            return r;
        }

        // 6000.7.1f1 is 6000, 7, 1, 2, 1: a, b, f and p count from 0. Of "iPadOS 27.2.1" the first number and what hangs on it.
        static List<int> Numbers(string version)
        {
            var r = new List<int>();
            int at = 0;
            while (at < version.Length && !char.IsDigit(version[at]))
                at++;
            for (; at < version.Length && char.IsDigit(version[at]); at++)
            {
                int n = 0;
                for (; at < version.Length && char.IsDigit(version[at]); at++)
                    n = n * 10 + version[at] - '0';
                r.Add(n);
                if (at == version.Length)
                    break;
                int kind = "abfp".IndexOf(version[at]);
                if (kind >= 0)
                    r.Add(kind);
                else if (version[at] != '.')
                    break;
            }
            if (r.Count == 0)
                r.Add(0);
            return r;
        }

        // ---- C# and its class library

        static void Zeros(Look look)
        {
            int wrong = 0,
                all = 0;
            foreach (int length in new[] { 200, 2000, 20000 })
            {
                for (int i = 0; i < 1000; i++)
                    new string('x', length).ToUpperInvariant();
                GC.Collect();
                foreach (char c in new string('\0', length))
                {
                    all++;
                    wrong += c != '\0' ? 1 : 0;
                }
            }
            look.Found(wrong > 0, wrong + " of " + all + " letters are not zero");
        }

        static int filtered;

        static bool Filter()
        {
            filtered++;
            return true;
        }

        // What the first catch throws on, the second one never sees.
        static void CatchFilter(Look look)
        {
            filtered = 0;
            string got = "";
            try
            {
                try
                {
                    throw new FormatException();
                }
                catch (FormatException)
                {
                    throw;
                }
                catch (Exception) when (Filter())
                {
                    got = "the filter took it";
                }
            }
            catch (FormatException)
            {
                got = "it came through";
            }
            look.Found(filtered > 0, got);
        }

        static long small = -5000000000;

        static void CheckedNumber(Look look)
        {
            try
            {
                int n = checked((int)small);
                look.Found(true, "checked((int)" + small + ") gives " + n);
            }
            catch (OverflowException)
            {
                look.Found(false, "an OverflowException");
            }
        }

        static bool isHigh = true;
        static byte letter = 0x4E;

        static void ByteChoice(Look look)
        {
            int n = isHigh ? letter << 8 : letter;
            look.Found(n != 0x4E00, "a byte or the byte << 8 gives " + n.ToString("X") + " and not 4E00");
        }

        static void HalfLetter(Look look)
        {
            string text = "\ud83d";
            string got = "";
            foreach (char c in text)
                got += ((int)c).ToString("X") + " ";
            look.Found(got != "D83D ", "half a letter in quotes is " + got.Trim());
        }

        static double half = 0.49999999999999994,
            minus = -0.0;

        static void Round(Look look)
        {
            double a = Math.Round(half),
                b = Math.Round(minus);
            bool isMinus = BitConverter.DoubleToInt64Bits(b) < 0;
            look.Found(a != 0 || !isMinus, "the number below 0.5 gives " + a + ", -0 gives " + (isMinus ? "-0" : "0"));
        }

        static void MinusZero(Look look)
        {
            string text = minus.ToString("R");
            bool isRead = BitConverter.DoubleToInt64Bits(double.Parse("-0")) < 0;
            look.Found(
                text != "-0" || !isRead,
                "-0 is written " + text + ", and \"-0\" is read " + (isRead ? "-0" : "0")
            );
        }

        static long signalling = 0x7FF4000000000000;

        static void TruncateNan(Look look)
        {
            long r = BitConverter.DoubleToInt64Bits(Math.Truncate(BitConverter.Int64BitsToDouble(signalling)));
            look.Found(r == signalling, signalling.ToString("X") + " gives " + r.ToString("X"));
        }

        // ---- the classes for sockets, and the system below them

        static Socket Tcp()
        {
            return new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        }

        // Begins a connection without waiting for it, and gives it 200 ms.
        static Socket Begins(int port)
        {
            Socket s = Tcp();
            s.Blocking = false;
            try
            {
                s.Connect(new IPEndPoint(IPAddress.Loopback, port));
            }
            catch (SocketException) { }
            Thread.Sleep(200);
            return s;
        }

        static TcpListener Listens(out int port)
        {
            var r = new TcpListener(IPAddress.Loopback, 0);
            r.Start();
            port = ((IPEndPoint)r.LocalEndpoint).Port;
            return r;
        }

        static int Nobody()
        {
            Listens(out int port).Stop();
            return port;
        }

        static void SendWaits(Look look)
        {
            TcpListener server = Listens(out int port);
            using (Socket s = Begins(port))
            using (Socket other = server.AcceptSocket())
            {
                // It reads nothing for a second.
                var reader = new Thread(() =>
                {
                    Thread.Sleep(1000);
                    var b = new byte[1 << 16];
                    try
                    {
                        while (other.Receive(b) > 0) { }
                    }
                    catch (SocketException) { }
                    catch (ObjectDisposedException) { }
                })
                {
                    IsBackground = true,
                };
                reader.Start();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                int sent = s.Send(new byte[32 << 20], 0, 32 << 20, SocketFlags.None, out SocketError e);
                long took = watch.ElapsedMilliseconds;
                look.Found(
                    took > 500,
                    "a send of 32 MB that must not wait took " + took + " ms, sent " + sent + ", " + e
                );
            }
            server.Stop();
        }

        static void PollEatsError(Look look)
        {
            using (Socket s = Begins(Nobody()))
            {
                s.Poll(0, SelectMode.SelectWrite);
                s.Receive(new byte[1], 0, 1, SocketFlags.Peek, out SocketError e);
                look.Found(e != SocketError.ConnectionRefused, "after Poll a connection that nobody took says " + e);
            }
        }

        static void ErrorNumber(Look look)
        {
            using (Socket s = Begins(Nobody()))
            {
                int n = Convert.ToInt32(s.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error));
                look.Found(
                    n != (int)SocketError.ConnectionRefused,
                    "a connection that nobody took says " + n + " and not 10061"
                );
            }
        }

        static void NoAddress(Look look)
        {
            TcpListener server = Listens(out int port);
            using (Socket s = Begins(port))
            {
                s.Poll(1000000, SelectMode.SelectWrite);
                EndPoint here = s.LocalEndPoint;
                look.Found(
                    here == null,
                    "a connection that was not there at once says it is at " + (here?.ToString() ?? "null")
                );
            }
            server.Stop();
        }

        static void KeepAlive(Look look)
        {
            using (Socket s = Tcp())
                try
                {
                    // TcpKeepAliveTime, which .NET Standard 2.1 has no name for.
                    s.SetSocketOption(SocketOptionLevel.Tcp, (SocketOptionName)3, 60);
                    look.Found(false, "60 seconds are set");
                }
                catch (SocketException e)
                {
                    look.Found(true, e.SocketErrorCode + "");
                }
        }

        static void LocalHost(Look look)
        {
            IPAddress[] all = Dns.GetHostAddresses("localhost");
            look.Found(
                !Array.Exists(all, IPAddress.IsLoopback),
                all.Length
                    + " addresses, "
                    + (
                        Array.Exists(all, IPAddress.IsLoopback)
                            ? "the phone itself is among them"
                            : "none is the phone itself"
                    )
            );
        }

        static void ResetIsShutdown(Look look)
        {
            TcpListener server = Listens(out int port);
            using (Socket s = Tcp())
            {
#if UNITY_7000_0_OR_NEWER && UNITY_IOS && !UNITY_EDITOR
                // SO_NOSIGPIPE: without it the fault write-ends-app ends the trial here.
                s.SetRawSocketOption(0xFFFF, 0x1022, BitConverter.GetBytes(1));
#endif
                s.Connect(new IPEndPoint(IPAddress.Loopback, port));
                Socket other = server.AcceptSocket();
                other.LingerState = new LingerOption(true, 0);
#if !NET
                // Unity's library says good-bye when it closes one, and not here. In .NET it is the other way round.
                other.Disconnect(false);
#endif
                other.Close();
                Thread.Sleep(200);
                s.Send(new byte[1], 0, 1, SocketFlags.None, out SocketError e);
                look.Found(e == SocketError.Shutdown, "a send after a reset says " + e);
            }
            server.Stop();
        }

        static SocketError Packet(int bytes, int room, AddressFamily family = AddressFamily.InterNetwork)
        {
            using (var to = new Socket(family, SocketType.Dgram, ProtocolType.Udp))
            using (var s = new Socket(family, SocketType.Dgram, ProtocolType.Udp))
            {
                to.Bind(
                    new IPEndPoint(
                        family == AddressFamily.InterNetwork ? IPAddress.Loopback : IPAddress.IPv6Loopback,
                        0
                    )
                );
                if (room > 0)
                    s.SendBufferSize = room;
                try
                {
                    s.SendTo(new byte[bytes], to.LocalEndPoint);
                    return SocketError.Success;
                }
                catch (SocketException e)
                {
                    return e.SocketErrorCode;
                }
            }
        }

        static void PacketNineKb(Look look)
        {
            SocketError e = Packet(20000, 0);
            look.Found(e != SocketError.Success, "a packet of 20000 bytes: " + e);
        }

        static void PacketLost(Look look)
        {
            // One more than there can be, and the 65536 of the official test of WASI, with which it was seen.
            bool isLost = false;
            var said = new List<string>();
            foreach (AddressFamily family in new[] { AddressFamily.InterNetwork, AddressFamily.InterNetworkV6 })
            foreach (int bytes in new[] { family == AddressFamily.InterNetwork ? 65508 : 65528, 65536 })
            {
                SocketError e;
                try
                {
                    e = Packet(bytes, 100000, family);
                }
                // A phone without IPv6.
                catch (SocketException none)
                {
                    e = none.SocketErrorCode;
                }
                isLost |= e == SocketError.Success;
                said.Add((family == AddressFamily.InterNetwork ? "IPv4 " : "IPv6 ") + bytes + " " + e);
            }
            look.Found(isLost, "packets of more bytes than there can be: " + string.Join(", ", said));
        }

        // ---- requests of Unity. A server in this app says when each came

        static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

        sealed class Odd
        {
            readonly TcpListener listener;
            readonly X509Certificate2 certificate;
            public readonly string Home;

            // When a request for /slow came, and when the last answer gave its head and its first byte.
            public readonly List<long> Came = new List<long>();
            public long Head,
                Body;
            public volatile bool IsOver;
            public volatile string Why = "";

            public Odd(X509Certificate2 certificate)
            {
                this.certificate = certificate;
                listener = Listens(out int port);
                Home = (certificate != null ? "https" : "http") + "://127.0.0.1:" + port;
                Aside(() =>
                {
                    for (; ; )
                    {
                        TcpClient one = listener.AcceptTcpClient();
                        Aside(() => Talk(one));
                    }
                });
            }

            public void Close()
            {
                IsOver = true;
                listener.Stop();
            }

            void Aside(Action work)
            {
                new Thread(() =>
                {
                    try
                    {
                        work();
                    }
                    // It was stopped, or the app gave the request up. Or there is no TLS here.
                    catch (Exception e)
                    {
                        Why = e.Message;
                    }
                })
                {
                    IsBackground = true,
                }.Start();
            }

            void Talk(TcpClient client)
            {
                using (client)
                {
                    Stream s = client.GetStream();
                    if (certificate != null)
                    {
                        var tls = new SslStream(s);
                        tls.AuthenticateAsServer(certificate);
                        s = tls;
                    }
                    // A letter for each byte.
                    var head = new StringBuilder();
                    while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
                    {
                        int b = s.ReadByte();
                        if (b < 0)
                            return;
                        head.Append((char)b);
                    }
                    void Write(string text)
                    {
                        var b = new byte[text.Length];
                        for (int i = 0; i < b.Length; i++)
                            b[i] = (byte)text[i];
                        s.Write(b, 0, b.Length);
                        s.Flush();
                    }
                    const string Start = "HTTP/1.1 200 OK\r\nConnection: close\r\n",
                        Two = Start + "Content-Length: 2\r\n";
                    switch (head.ToString().Split(' ')[1])
                    {
                        // The head, and a second later the body.
                        case "/late":
                            Head = clock.ElapsedMilliseconds;
                            Write(Two + "\r\n");
                            Thread.Sleep(1000);
                            Body = clock.ElapsedMilliseconds;
                            Write("ok");
                            break;
                        // Five lines in a second, and no word about their type.
                        case "/pieces":
                            Write(Start + "Content-Length: 50\r\n\r\n");
                            Body = clock.ElapsedMilliseconds;
                            for (int i = 0; i < 5; i++)
                            {
                                Write("123456789\n");
                                Thread.Sleep(200);
                            }
                            break;
                        // One piece, and no end.
                        case "/cut":
                            Write(Start + "Transfer-Encoding: chunked\r\n\r\n5\r\nhello\r\n");
                            Thread.Sleep(100);
                            break;
                        case "/letters":
                            Write(Two + "X-Note: \u00c3\u00bc\r\n\r\nok");
                            break;
                        // What came, as the app's own clock and the log cannot see it.
                        case "/seen":
                            Write(Start + "Content-Length: " + head.Length + "\r\n\r\n" + head);
                            break;
                        // Stays open until this server ends.
                        case "/open":
                            Write(
                                Start
                                    + "Content-Type: text/event-stream\r\nTransfer-Encoding: chunked\r\n\r\n9\r\n: hello\n\n\r\n"
                            );
                            while (!IsOver)
                                Thread.Sleep(50);
                            break;
                        case "/slow":
                            lock (Came)
                                Came.Add(clock.ElapsedMilliseconds);
                            Thread.Sleep(300);
                            Write(Two + "\r\nok");
                            break;
                    }
                }
            }
        }

        sealed class Any : CertificateHandler
        {
            protected override bool ValidateCertificate(byte[] data)
            {
                return true;
            }
        }

        // The time of the first byte.
        sealed class FirstByte : DownloadHandlerScript
        {
            public long At;

            protected override bool ReceiveData(byte[] data, int length)
            {
                if (At == 0 && length > 0)
                    At = clock.ElapsedMilliseconds;
                return true;
            }
        }

        // With TLS, by a certificate that make.sh made for this app. Versions of Unity read different forms of such a file.
        static Odd Secure()
        {
            string why = "";
            foreach (string form in new[] { "aes", "3des" })
                try
                {
                    return new Odd(new X509Certificate2(File.ReadAllBytes(In("faults/" + form + ".pfx")), "trial"));
                }
                catch (Exception e)
                {
                    why += form + ": " + e.Message + ". ";
                }
            throw new Exception("no certificate: " + why);
        }

        static UnityWebRequest Get(string url, DownloadHandler to = null)
        {
            return new UnityWebRequest(url, "GET")
            {
                downloadHandler = to ?? new DownloadHandlerBuffer(),
                certificateHandler = new Any(),
                timeout = 15,
            };
        }

        static IEnumerator HeadWaits(Odd server, Look look)
        {
            using (UnityWebRequest q = Get(server.Home + "/late"))
            {
                bool isDone = false;
                long seen = 0;
                q.SendWebRequest().completed += x => isDone = true;
                while (!isDone)
                {
                    if (seen == 0 && q.responseCode > 0)
                        seen = clock.ElapsedMilliseconds;
                    yield return null;
                }
                seen = seen == 0 ? clock.ElapsedMilliseconds : seen;
                if (q.result != UnityWebRequest.Result.Success)
                    throw new Exception(q.error);
                look.Found(
                    seen > server.Head + 700,
                    "the status was there "
                        + (seen - server.Head)
                        + " ms after the head, and the body went out after "
                        + (server.Body - server.Head)
                );
            }
        }

        static IEnumerator PiecesHeld(Odd server, Look look)
        {
            var first = new FirstByte();
            using (UnityWebRequest q = Get(server.Home + "/pieces", first))
            {
                yield return q.SendWebRequest();
                if (q.result != UnityWebRequest.Result.Success)
                    throw new Exception(q.error);
                look.Found(
                    first.At > server.Body + 700,
                    "the first of five lines in a second came after " + (first.At - server.Body) + " ms"
                );
            }
        }

        static IEnumerator CutIsWhole(Odd server, Look look)
        {
            using (UnityWebRequest q = Get(server.Home + "/cut"))
            {
                yield return q.SendWebRequest();
                look.Found(
                    q.result == UnityWebRequest.Result.Success,
                    "an answer in chunks without its end is " + q.result + " " + q.error
                );
            }
        }

        static IEnumerator AnswerLetters(Odd server, Look look)
        {
            using (UnityWebRequest q = Get(server.Home + "/letters"))
            {
                yield return q.SendWebRequest();
                look.Found(
                    q.result != UnityWebRequest.Result.Success,
                    q.result == UnityWebRequest.Result.Success
                        ? "it came with " + (q.GetResponseHeader("X-Note") ?? "no such header")
                        : q.result + " " + q.error
                );
            }
        }

        // A header of a request that does not arrive as it was written.
        static IEnumerator Header(Odd server, Look look, string value)
        {
            using (UnityWebRequest q = Get(server.Home + "/seen"))
            {
                string refused = null;
                try
                {
                    q.SetRequestHeader("X-Note", value);
                }
                catch (Exception e)
                {
                    refused = e.Message;
                }
                if (refused != null)
                {
                    look.Found(true, "Unity refuses it: " + refused);
                    yield break;
                }
                yield return q.SendWebRequest();
                if (q.result != UnityWebRequest.Result.Success)
                {
                    look.Found(true, q.result + " " + q.error);
                    yield break;
                }
                // A letter for each byte, as the server read them.
                var got = new StringBuilder();
                foreach (byte b in q.downloadHandler.data)
                    got.Append((char)b);
                string came = null;
                foreach (string line in got.ToString().Split('\n'))
                    if (line.StartsWith("X-Note:", StringComparison.OrdinalIgnoreCase))
                        came = line.Substring(7).Trim();
                look.Found(came != value, came == null ? "it does not arrive" : "it arrives as \"" + came + "\"");
            }
        }

        // Two in one frame to a server that answers after 300 ms: does the second one wait for the first?
        static IEnumerator Two(Odd server, Look look)
        {
            int waited = 0;
            string all = "";
            const int Rounds = 7;
            for (int i = 0; i < Rounds; i++)
            {
                lock (server.Came)
                    server.Came.Clear();
                using (UnityWebRequest a = Get(server.Home + "/slow"))
                using (UnityWebRequest b = Get(server.Home + "/slow"))
                {
                    UnityWebRequestAsyncOperation one = a.SendWebRequest(),
                        two = b.SendWebRequest();
                    yield return one;
                    yield return two;
                    if (a.result != UnityWebRequest.Result.Success || b.result != UnityWebRequest.Result.Success)
                        throw new Exception(a.error + " " + b.error + " " + server.Why);
                }
                long apart;
                lock (server.Came)
                    apart = server.Came[1] - server.Came[0];
                waited += apart > 250 ? 1 : 0;
                all += " " + apart;
            }
            look.Found(
                waited * 2 > Rounds,
                "the second of two waited " + waited + " of " + Rounds + " times, ms between them:" + all
            );
        }

        static IEnumerator BesideOpen(Odd server, Look look)
        {
            var first = new FirstByte();
            using (UnityWebRequest open = Get(server.Home + "/open", first))
            {
                open.timeout = 0;
                open.SendWebRequest();
                for (float stop = Time.realtimeSinceStartup + 5; first.At == 0; )
                {
                    if (Time.realtimeSinceStartup > stop)
                        throw new Exception("the answer that stays open does not begin");
                    yield return null;
                }
                IEnumerator two = Two(server, look);
                while (two.MoveNext())
                    yield return two.Current;
                open.Abort();
            }
        }
    }
}
#endif
