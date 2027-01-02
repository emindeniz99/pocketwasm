#if WASM_TRIAL
// What docs/components.md promises about an answer that comes in pieces, without a plugin: UnityWebRequest and a server in this app. What Unity and the systems do wrong there stands in known.txt, with the checks in Faults.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace WasmTrial
{
    public sealed partial class Trial
    {
        const int Pause = 500;

        // One answer, with the times of both sides in milliseconds. The server is a thread of this app, so there is one clock.
        sealed class Halves
        {
            static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

            // The lines of the head, without the first one.
            public string Head = "";

            // The head says how long the body is, in place of chunks, and the connection ends after the first half.
            public bool BreaksOff;
            public volatile int SentFirst = -1,
                SentLast = -1;
            public int SeenFirst = -1;
            public int Bytes;
            public UnityWebRequest Ask;

            public static int Now
            {
                get { return (int)clock.ElapsedMilliseconds; }
            }
        }

        sealed class Halfway : DownloadHandlerScript
        {
            public Halves Of;

            protected override bool ReceiveData(byte[] data, int length)
            {
                if (Of.SeenFirst < 0)
                    Of.SeenFirst = Halves.Now;
                Of.Bytes += length;
                return true;
            }
        }

        // One connection, one answer. /N is the answer N of the list.
        static void Half(TcpClient client, List<Halves> all)
        {
            try
            {
                using (client)
                using (NetworkStream s = client.GetStream())
                {
                    client.NoDelay = true;
                    var head = new StringBuilder();
                    while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
                    {
                        int b = s.ReadByte();
                        if (b < 0)
                            return;
                        head.Append((char)b);
                    }
                    void Send(string text)
                    {
                        byte[] bytes = Encoding.ASCII.GetBytes(text);
                        s.Write(bytes, 0, bytes.Length);
                    }
                    Halves one;
                    lock (all)
                        one = all[int.Parse(head.ToString().Split(' ')[1].Substring(1))];
                    Send(
                        "HTTP/1.1 200 X\r\nConnection: close\r\n"
                            + one.Head
                            + (
                                one.BreaksOff
                                    ? "Content-Length: 8\r\n\r\none\n"
                                    : "Transfer-Encoding: chunked\r\n\r\n4\r\none\n\r\n"
                            )
                    );
                    one.SentFirst = Halves.Now;
                    System.Threading.Thread.Sleep(Pause);
                    one.SentLast = Halves.Now;
                    if (!one.BreaksOff)
                        Send("4\r\ntwo\n\r\n0\r\n\r\n");
                }
            }
            // The app gave the request up.
            catch (IOException) { }
            catch (SocketException) { }
        }

        static string Ending(Halves one)
        {
            return one.Ask.result + (string.IsNullOrEmpty(one.Ask.error) ? "" : " (" + one.Ask.error + ")");
        }

        IEnumerator Streams()
        {
            var all = new List<Halves>();
            TcpListener server = Serve(client => Half(client, all));
            string home = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/";
            IEnumerator Look(Halves one)
            {
                lock (all)
                    all.Add(one);
                one.Ask = new UnityWebRequest(home + (all.Count - 1), "GET")
                {
                    downloadHandler = new Halfway { Of = one },
                    timeout = 20,
                };
                yield return one.Ask.SendWebRequest();
            }

            // The first half has to be in the app before the server sent the second one.
            foreach (
                string type in new[]
                {
                    "text/event-stream",
                    "application/json",
                    "application/x-ndjson",
                    "application/octet-stream",
                    "text/plain\r\nX-Content-Type-Options: nosniff",
                }
            )
            {
                var one = new Halves { Head = "Content-Type: " + type + "\r\n" };
                yield return Look(one);
                string what =
                    type.Replace("\r\n", ", ") + ": the first bytes after " + (one.SeenFirst - one.SentFirst) + " ms";
                if (one.SeenFirst >= 0 && one.SeenFirst < one.SentLast && one.Bytes == 8)
                    Say(what);
                else
                    Wrong(
                        what
                            + ", the last ones left "
                            + (one.SentLast - one.SentFirst)
                            + " ms after them, "
                            + one.Bytes
                            + " bytes came, "
                            + Ending(one)
                    );
                one.Ask.Dispose();
            }

            // Half of an answer that says its length must never look like a whole one. In chunks it does: cut-is-whole in known.txt.
            var broken = new Halves { Head = "Content-Type: text/event-stream\r\n", BreaksOff = true };
            yield return Look(broken);
            string ends = "an answer with a length that breaks off: " + Ending(broken) + ", " + broken.Bytes + " bytes";
            if (broken.Ask.result == UnityWebRequest.Result.Success)
                Wrong(ends);
            else
                Say(ends);
            broken.Ask.Dispose();
            server.Stop();
        }
    }
}
#endif
