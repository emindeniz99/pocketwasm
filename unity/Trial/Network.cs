#if WASM_TRIAL
// UnityHttp.cs against a small server that is in this app too, at 127.0.0.1: so no other program, no dialog of a firewall and no permission for the network at home is in the way.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using PocketWasm;
using PocketWasm.Components;
using Converted = PocketWasm.Converted;

namespace WasmTrial
{
    public sealed partial class Trial
    {
        // As much of HTTP/1.1 as this needs: one request for each connection, and a thread for each.
        static TcpListener Serve(Action<TcpClient> talk)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            new System.Threading.Thread(() =>
            {
                try
                {
                    for (; ; )
                    {
                        TcpClient one = listener.AcceptTcpClient();
                        new System.Threading.Thread(() => talk(one)) { IsBackground = true }.Start();
                    }
                }
                // It was stopped.
                catch (SocketException) { }
                catch (ObjectDisposedException) { }
            })
            {
                IsBackground = true,
            }.Start();
            return listener;
        }

        static void Talk(TcpClient client)
        {
            try
            {
                using (client)
                using (NetworkStream s = client.GetStream())
                {
                    var head = new StringBuilder();
                    while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
                    {
                        int b = s.ReadByte();
                        if (b < 0)
                            return;
                        head.Append((char)b);
                    }
                    string[] lines = head.ToString().Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries),
                        first = lines[0].Split(' ');
                    var headers = new List<string>();
                    int length = 0;
                    for (int i = 1; i < lines.Length; i++)
                    {
                        int colon = lines[i].IndexOf(':');
                        string name = lines[i].Substring(0, colon),
                            value = lines[i].Substring(colon + 1).Trim();
                        headers.Add(name);
                        headers.Add(value);
                        if (name.ToLowerInvariant() == "content-length")
                            length = int.Parse(value);
                    }
                    var body = new byte[length];
                    for (int at = 0, n; at < length; at += n)
                        if ((n = s.Read(body, at, length - at)) <= 0)
                            return;
                    if (HttpTests.Program.Pieces(first[1], client))
                        return;
                    int milliseconds = 0;
                    WasiResponse r;
                    // What came, line by line, so that the app sees what Unity made of a request.
                    if (first[1] == "/seen")
                        r = new WasiResponse
                        {
                            Status = 200,
                            Headers = new[] { "Set-Cookie", "from=server; Path=/" },
                            Body = Encoding.UTF8.GetBytes(
                                string.Join("\n", lines) + "\n\n" + Encoding.UTF8.GetString(body)
                            ),
                        };
                    else if (first[1] == "/component")
                        r = new WasiResponse { Status = 200, Body = File.ReadAllBytes(In("http/late.wasm")) };
                    else if (first[1] == "/never")
                        r = new WasiResponse { Status = milliseconds = 60000 };
                    else
                        r = HttpTests.Program.Answer(first[0], first[1], headers.ToArray(), body, out milliseconds);
                    System.Threading.Thread.Sleep(milliseconds);
                    var said = new StringBuilder(
                        "HTTP/1.1 " + r.Status + " X\r\nConnection: close\r\nContent-Length: " + r.Body.Length
                    );
                    for (int i = 0; i < r.Headers.Length; i += 2)
                        said.Append("\r\n").Append(r.Headers[i]).Append(": ").Append(r.Headers[i + 1]);
                    byte[] start = Encoding.UTF8.GetBytes(said.Append("\r\n\r\n").ToString());
                    s.Write(start, 0, start.Length);
                    s.Write(r.Body, 0, r.Body.Length);
                }
            }
            // The app gave the request up.
            catch (IOException) { }
            catch (SocketException) { }
        }

        IEnumerator Network()
        {
            TcpListener server = Serve(Talk);
            string home = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port;
            // What nobody has written down: how Unity ends a request on this platform when it may not follow a redirect.
            using (var ask = new UnityWebRequest(home + "/moved", "GET"))
            {
                ask.downloadHandler = new DownloadHandlerBuffer();
                ask.redirectLimit = 0;
                yield return ask.SendWebRequest();
                Say(
                    "a redirect with redirectLimit 0: result "
                        + ask.result
                        + ", responseCode "
                        + ask.responseCode
                        + ", error \""
                        + ask.error
                        + "\", Location "
                        + (ask.GetResponseHeader("Location") ?? "none")
                );
            }

            var o = new GameObject("Network");
            UnityHttp net = UnityHttp.Make(o, new HttpRules { Hosts = new[] { home } });
            // An answer that says nothing for more than a minute, beside all else. Under another name, for in Unity 6 two requests to one server wait for each other while an answer of it is open.
            var minute = new List<string>();
            float began = Time.realtimeSinceStartup,
                line = 0;
            net.Send(
                new WasiRequest
                {
                    Method = "GET",
                    Url = home.Replace("127.0.0.1", "localhost") + "/minute",
                    Headers = new string[0],
                    MaxBytes = 1000,
                    Part = x =>
                    {
                        if (x.Body.Length > 0)
                            line = Time.realtimeSinceStartup;
                        minute.Add(x.Status > 0 ? x.Status + "" : Encoding.UTF8.GetString(x.Body).Trim());
                        return true;
                    },
                },
                x => minute.Add(x.Error + "")
            );
            string got = null;
            WasiResponse a = null;
            IEnumerator Ask(
                string method,
                string path,
                string[] headers = null,
                byte[] body = null,
                double seconds = 10
            )
            {
                a = null;
                yield return Send(
                    net,
                    new WasiRequest
                    {
                        Method = method,
                        Url = home + path,
                        Headers = headers ?? new string[0],
                        Body = body,
                        MaxBytes = 1000000,
                        Seconds = seconds,
                    },
                    x => a = x
                );
                got =
                    a == null ? "no answer"
                    : a.Error != HttpError.None ? a.Error.ToString()
                    : a.Status
                        + " "
                        + (a.Body.Length > 1000 ? a.Body.Length + " bytes" : Encoding.UTF8.GetString(a.Body));
            }
            yield return Ask("GET", "/scores?level=3");
            Same("GET", got, "200 340 Grace");
            yield return Ask(
                "POST",
                "/echo",
                new[] { "x-key", "abc", "content-type", "text/plain" },
                Encoding.UTF8.GetBytes("Grüße")
            );
            Same("POST", got, "200 POST content-type=text/plain x-key=abc Grüße");
            yield return Ask("GET", "/moved");
            Same("a redirect", got, "302 ");
            Same("where to", a == null ? null : Value(a.Headers, "location"), "/scores");
            yield return Ask("GET", "/nothing");
            Same("not there", got, "404 ");
            yield return Ask("GET", "/large/1000000");
            Same("the longest answer", got, "200 1000000 bytes");
            yield return Ask("GET", "/large/3000000");
            Same("a longer one", got, "AnswerTooLong");
            Say("the first line of an answer that stays open came after " + (line - began).ToString("F2") + " s");
            began = Time.realtimeSinceStartup;
            yield return Ask("GET", "/never", null, null, 2);
            Same("one that never comes", got, "Unavailable");
            Say("it took " + (Time.realtimeSinceStartup - began).ToString("F1") + " s of 2");
            // Each answer is right here, but one there has to be.
            yield return Ask("GET", "/seen", new[] { "x-empty", "" });
            Same("a header without a value", First(got, "x-empty"), "not sent");
            yield return Ask("GET", "/seen", new[] { "x-note", "a (b" });
            Say("a parenthesis that does not close: " + First(got, "x-note"));
            if (a == null)
                Wrong("no answer");
            // The server gives one with each answer. Neither the next request of a program nor one of the game may have it.
            yield return Ask("GET", "/seen");
            Same("the cookie of an answer before, in a request of a program", First(got, "cookie"), "not sent");
            using (var ask = new UnityWebRequest(home + "/seen", "GET"))
            {
                ask.downloadHandler = new DownloadHandlerBuffer();
                yield return ask.SendWebRequest();
                Same(
                    "in one of the game",
                    First("200 " + Encoding.UTF8.GetString(ask.downloadHandler.data ?? new byte[0]), "cookie"),
                    "not sent"
                );
            }
            // Now the game has a cookie of its own for this server.
            yield return Ask("GET", "/seen");
            Same("the cookie of the game, in a request of a program", First(got, "cookie"), "not sent");
            net.KeepsCookies = true;
            yield return Ask("GET", "/seen");
            yield return Ask("GET", "/seen");
            Same("with KeepsCookies", First(got, "cookie"), "sent, \"Cookie: from=server\"");
            net.KeepsCookies = false;
            Say("what Unity sends of its own: " + got.Replace("\n", " | "));

            // The same programs as in the part before, now over Unity.
            yield return Asks(home, "0.2", "asks", "asks2.wasm", "wasi2http.wasm");
            yield return Asks(home, "0.3", "asks", "asks3.wasm", "wasi2.wasm", "wasi3.wasm", "http3.wasm");
            // Answers in pieces: each line before the next one is sent, one that breaks off, and two that the program drops, which has to end them on the server.
            yield return Asks(home, "pieces, 0.2", "pieces", "pieces2.wasm", "wasi2http.wasm");
            yield return Asks(home, "pieces, 0.3", "pieces", "pieces3.wasm", "wasi2.wasm", "wasi3.wasm", "http3.wasm");
            yield return FromServer(home, net);
            for (float stop = Time.realtimeSinceStartup + 90; minute.Count < 4 && Time.realtimeSinceStartup < stop; )
                yield return null;
            Same("an answer that says nothing for 70 seconds", string.Join(" ", minute), "200 one two None");
            Destroy(o);
            server.Stop();
        }

        // A component with an async function that comes from the server becomes a module here, is kept, and asks for two things at the same time, which come over the network some frames later.
        static IEnumerator Send(UnityHttp net, WasiRequest q, Action<WasiResponse> answer)
        {
            WasiResponse came = null;
            net.Send(q, x => came = x);
            while (came == null)
                yield return null;
            answer(came);
        }

        IEnumerator FromServer(string home, UnityHttp net)
        {
            WasiRequest Get(string path)
            {
                return new WasiRequest
                {
                    Method = "GET",
                    Url = home + path,
                    Headers = new string[0],
                    MaxBytes = 1000000,
                    Seconds = 10,
                };
            }
            WasiResponse came = null;
            yield return Send(net, Get("/component"), x => came = x);
            byte[] tool = File.ReadAllBytes(In("plugins/join.wasm")),
                file = came?.Body ?? new byte[0];
            string folder = New("from-server");
            int slices = 1;
            var converter = new Converted.ComponentConverter(tool, file);
            for (; !converter.Run(2); slices++)
                yield return null;
            converter.Keep(folder, "late");
            // As at the next start.
            Converted.ComponentModule kept = Converted.ComponentConverter.Find(folder, "late", tool, file);
            // Questions without an answer. IsWaiting says less: the time of a frame can end between the question and the wait.
            int open = 0;
            var one = new Converted.ComponentInstance(
                kept,
                new Converted.ComponentImports().Add("app:shop/host@1.0.0", "ask", c =>
                {
                    Converted.HostCall later = c.Later();
                    open++;
                    net.Send(Get((string)c[0]), x =>
                    {
                        open--;
                        later.Done(x.Status + " " + Encoding.UTF8.GetString(x.Body));
                    });
                    return null;
                })
            );
            Converted.ComponentCall call = one.Begin("both", "/scores?level=3", "/nothing");
            int waits = 0;
            for (float stop = Time.realtimeSinceStartup + 20; !call.RunFor(1) && Time.realtimeSinceStartup < stop; )
            {
                waits += open > 0 ? 1 : 0;
                yield return null;
            }
            Same(
                "a component from the server that waits for two answers",
                (string)call.Result,
                "200 340 Grace and 404 "
            );
            Same("it waited for them in frames", (waits > 0).ToString(), "True");
            Say("a module after " + slices + " slices of 2 ms, " + waits + " frames until both answers were there");
        }

        static string Value(string[] headers, string name)
        {
            for (int i = 0; i < headers.Length; i += 2)
                if (headers[i].ToLowerInvariant() == name)
                    return headers[i + 1];
            return null;
        }

        // The line of a header in what the server saw, or what came instead.
        static string First(string got, string name)
        {
            foreach (string line in got.Split('\n'))
                if (line.StartsWith(name, StringComparison.OrdinalIgnoreCase))
                    return "sent, \"" + line + "\"";
            return got.StartsWith("200", StringComparison.Ordinal) ? "not sent" : got;
        }

        // As test/WasiHttp/Program.cs does it, in frames.
        IEnumerator Asks(string home, string what, string says, string program, params string[] plugins)
        {
            var o = new GameObject("Program");
            UnityHttp net = UnityHttp.Make(o, new HttpRules { Hosts = new[] { home }, BytesSent = 16000 });
            var log = new List<string>();
            net.Http.Refused = log.Add;
            var said = new StringBuilder();
            float wakes = 0;
            Pending sleeps = null;
            var services = new Services
            {
                Files = FileSystem(),
                Arguments = new[] { "asks", home, home.Replace("127.0.0.1", "localhost") },
                Write = (stream, bytes) => said.Append(Encoding.UTF8.GetString(bytes)),
                Sleep = (call, time) =>
                {
                    wakes = Time.realtimeSinceStartup + time / 1e9f;
                    sleeps = call.Later();
                },
            };
            ComponentInstance one = net.Http.Start(
                services,
                new ComponentFile(File.ReadAllBytes(In("http/" + program))),
                Array.ConvertAll(plugins, x => new ComponentFile(File.ReadAllBytes(In("plugins/" + x)))),
                null,
                new Limits { Fuel = 2000000000 }
            );
            ComponentCall run = one.Begin(one.RunName);
            string end = "";
            for (float stop = Time.realtimeSinceStartup + 30; ; )
            {
                if (sleeps != null && wakes <= Time.realtimeSinceStartup)
                {
                    Pending s = sleeps;
                    sleeps = null;
                    s.Done();
                }
                if (run.Run(200000))
                    break;
                if (Time.realtimeSinceStartup > stop)
                {
                    end = "it does not end\n";
                    break;
                }
                yield return null;
            }
            services.Close();
            Destroy(o);
            foreach (string line in log)
                said.Append("refused: ").Append(line).Append('\n');
            string[] got = (
                    said.ToString().Replace(home.Substring(7), "HOST").Replace(home.Substring(16), "") + end
                ).Split('\n'),
                want = File.ReadAllLines(In("http/" + says + ".txt"));
            int same = 0;
            for (int i = 0; i < want.Length; i++)
                if (i < got.Length && got[i] == want[i])
                    same++;
                else
                    Wrong(what + " says \"" + (i < got.Length ? got[i] : "") + "\" and not \"" + want[i] + "\"");
            Say(what + ": " + same + " of " + want.Length + " lines of the program are right");
        }
    }
}

namespace HttpTests
{
    static partial class Program
    {
        internal static bool Pieces(string path, TcpClient client)
        {
            return PiecesOver(path, client);
        }

        internal static WasiResponse Answer(
            string method,
            string path,
            string[] headers,
            byte[] body,
            out int milliseconds
        )
        {
            return Server(method, path, headers, body, out milliseconds);
        }
    }
}
#endif
