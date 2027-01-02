#if WASM_TRIAL
// What Unity itself does with an answer that comes in two halves, without a plugin: UnityWebRequest and a server in this app. What docs/components.md promises for a plugin stands on it.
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

        // What Unity and the system do, as it was measured on 2027-01-02 with 6000.3.31f1, 6000.7.1f1 and 7000.0.0b2 on an iPad with iPadOS 27.2 and a Moto with Android 14. A line holds from its version on, until the next one for the same thing. Unity 6000.5 went from Apple's NSURLSession to curl on iOS.
        // Red in both directions: a fault that is gone is as much worth to know as a new one. Then a line for the new version comes here, and the guide gets another sentence. For a version before the first line, and for other systems, the report only says what it saw.
        static readonly (string What, RuntimePlatform On, int Major, int Minor, string Does)[] known =
        {
            ("the first half, no type", RuntimePlatform.Android, 6000, 3, "comes at once"),
            ("the first half, no type", RuntimePlatform.IPhonePlayer, 6000, 3, "is held back"),
            ("the first half, no type", RuntimePlatform.IPhonePlayer, 6000, 5, "comes at once"),
            ("the first half, text/plain", RuntimePlatform.Android, 6000, 3, "comes at once"),
            ("the first half, text/plain", RuntimePlatform.IPhonePlayer, 6000, 3, "is held back"),
            ("the first half, text/plain", RuntimePlatform.IPhonePlayer, 6000, 5, "comes at once"),
            ("the first half, text/plain and nosniff", RuntimePlatform.Android, 6000, 3, "comes at once"),
            ("the first half, text/plain and nosniff", RuntimePlatform.IPhonePlayer, 6000, 3, "comes at once"),
            ("headers without a body yet", RuntimePlatform.Android, 6000, 3, "come with the first byte"),
            ("headers without a body yet", RuntimePlatform.IPhonePlayer, 6000, 3, "come with the first byte"),
            ("an answer in chunks that breaks off", RuntimePlatform.Android, 6000, 3, "ends with ConnectionError"),
            ("an answer in chunks that breaks off", RuntimePlatform.IPhonePlayer, 6000, 3, "ends with Success"),
            ("an answer in chunks that breaks off", RuntimePlatform.IPhonePlayer, 6000, 5, "ends with ConnectionError"),
            ("an answer with a length that breaks off", RuntimePlatform.Android, 6000, 3, "ends with ConnectionError"),
            (
                "an answer with a length that breaks off",
                RuntimePlatform.IPhonePlayer,
                6000,
                3,
                "ends with ConnectionError"
            ),
            ("the second of two requests", RuntimePlatform.Android, 6000, 3, "goes at once"),
            ("the second of two requests", RuntimePlatform.IPhonePlayer, 6000, 3, "goes at once"),
            ("the second of two beside an open answer", RuntimePlatform.Android, 6000, 3, "waits"),
            ("the second of two beside an open answer", RuntimePlatform.IPhonePlayer, 6000, 3, "goes at once"),
            ("the second of two beside an open answer", RuntimePlatform.IPhonePlayer, 6000, 5, "waits"),
        };

        void Known(string what, string does, string more = "")
        {
            string[] version = Application.unityVersion.Split('.');
            string expected = null;
            if (
                version.Length > 1
                && int.TryParse(version[0], out int major)
                && int.TryParse(version[1], out int minor)
            )
                foreach (var one in known)
                    if (
                        one.What == what
                        && one.On == Application.platform
                        && (one.Major, one.Minor).CompareTo((major, minor)) <= 0
                    )
                        expected = one.Does;
            string said = what + " " + does + more;
            if (expected == null)
                Say("seen: " + said);
            else if (expected == does)
                Say("as known: " + said);
            else
                Wrong(
                    said + ". Known is for this version and system: " + expected + ". Look at the table in Streams.cs"
                );
        }

        // One answer, with the times of both sides in milliseconds. The server is a thread of this app, so there is one clock.
        sealed class Halves
        {
            static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

            // The lines of the head, without the first one.
            public string Head = "";

            // Whether the head goes alone, and the first half after a pause too. Whether the head says how long the body is, in place of chunks.
            public bool HeadAlone,
                HasLength;

            // After the first half: the second one, nothing for ever, or the end of the connection in the middle.
            public bool StaysOpen,
                BreaksOff;
            public volatile int SentFirst = -1,
                SentLast = -1;
            public int SeenHead = -1,
                SeenFirst = -1;
            public int Bytes;
            public UnityWebRequest Ask;
            public bool IsOver;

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

        // One connection, one answer. /N is the answer N of the list, and /slow waits a little and says when it was asked.
        static void Half(TcpClient client, List<Halves> all, List<int> asked)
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
                    const string start = "HTTP/1.1 200 X\r\nConnection: close\r\n";
                    string path = head.ToString().Split(' ')[1].Substring(1);
                    if (path == "slow")
                    {
                        lock (asked)
                            asked.Add(Halves.Now);
                        System.Threading.Thread.Sleep(200);
                        Send(start + "Content-Length: 2\r\n\r\nok");
                        return;
                    }
                    Halves one;
                    lock (all)
                        one = all[int.Parse(path)];
                    string first = one.HasLength ? "one\n" : "4\r\none\n\r\n";
                    Send(
                        start
                            + one.Head
                            + (one.HasLength ? "Content-Length: 8" : "Transfer-Encoding: chunked")
                            + "\r\n\r\n"
                            + (one.HeadAlone ? "" : first)
                    );
                    if (one.HeadAlone)
                    {
                        System.Threading.Thread.Sleep(Pause);
                        one.SentFirst = Halves.Now;
                        Send(first);
                    }
                    else
                        one.SentFirst = Halves.Now;
                    // Until the app goes away.
                    if (one.StaysOpen)
                        s.ReadByte();
                    System.Threading.Thread.Sleep(Pause);
                    one.SentLast = Halves.Now;
                    if (!one.BreaksOff)
                        Send(one.HasLength ? "two\n" : "4\r\ntwo\n\r\n0\r\n\r\n");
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
            var asked = new List<int>();
            TcpListener server = Serve(client => Half(client, all, asked));
            string home = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/";
            Halves Begin(Halves one)
            {
                int n;
                lock (all)
                {
                    n = all.Count;
                    all.Add(one);
                }
                one.Ask = new UnityWebRequest(home + n, "GET")
                {
                    downloadHandler = new Halfway { Of = one },
                    timeout = 20,
                };
                one.Ask.SendWebRequest().completed += done => one.IsOver = true;
                return one;
            }
            IEnumerator Look(Halves one)
            {
                for (Begin(one); !one.IsOver; )
                {
                    if (one.SeenHead < 0 && one.Ask.responseCode > 0)
                        one.SeenHead = Halves.Now;
                    yield return null;
                }
            }

            // What the guide promises. The first half has to be in the app before the server sent the second one.
            foreach (
                string type in new[]
                {
                    "text/event-stream",
                    "application/json",
                    "application/x-ndjson",
                    "application/octet-stream",
                }
            )
            {
                var one = new Halves { Head = "Content-Type: " + type + "\r\n" };
                yield return Look(one);
                string what = type + ": the first bytes after " + (one.SeenFirst - one.SentFirst) + " ms";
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

            // From here on it is Unity's or the system's.
            foreach (
                string[] kind in new[]
                {
                    new[] { "no type", "" },
                    new[] { "text/plain", "Content-Type: text/plain\r\n" },
                    new[]
                    {
                        "text/plain and nosniff",
                        "Content-Type: text/plain\r\nX-Content-Type-Options: nosniff\r\n",
                    },
                }
            )
            {
                var one = new Halves { Head = kind[1] };
                yield return Look(one);
                Known("the first half, " + kind[0], one.SeenFirst < one.SentLast ? "comes at once" : "is held back");
                one.Ask.Dispose();
            }
            var alone = new Halves { Head = "Content-Type: text/event-stream\r\n", HeadAlone = true };
            yield return Look(alone);
            Known(
                "headers without a body yet",
                alone.SeenHead >= 0 && alone.SeenHead < alone.SentFirst ? "come at once" : "come with the first byte"
            );
            alone.Ask.Dispose();
            foreach (bool hasLength in new[] { false, true })
            {
                var broken = new Halves
                {
                    Head = "Content-Type: text/event-stream\r\n",
                    BreaksOff = true,
                    HasLength = hasLength,
                };
                yield return Look(broken);
                Known(
                    "an answer " + (hasLength ? "with a length" : "in chunks") + " that breaks off",
                    "ends with " + broken.Ask.result,
                    ", "
                        + (string.IsNullOrEmpty(broken.Ask.error) ? "no error" : broken.Ask.error)
                        + ", "
                        + broken.Bytes
                        + " bytes"
                );
                broken.Ask.Dispose();
            }

            foreach (bool isBeside in new[] { false, true })
            {
                Halves open = null;
                if (isBeside)
                {
                    open = Begin(new Halves { Head = "Content-Type: text/event-stream\r\n", StaysOpen = true });
                    for (
                        float stop = Time.realtimeSinceStartup + 5;
                        open.Bytes == 0 && Time.realtimeSinceStartup < stop;

                    )
                        yield return null;
                }
                int waited = 0;
                const int pairs = 5;
                for (int i = 0; i < pairs; i++)
                {
                    lock (asked)
                        asked.Clear();
                    int left = 2;
                    for (int k = 0; k < 2; k++)
                    {
                        var ask = new UnityWebRequest(home + "slow", "GET")
                        {
                            downloadHandler = new DownloadHandlerBuffer(),
                            timeout = 20,
                        };
                        ask.SendWebRequest().completed += done =>
                        {
                            left--;
                            ask.Dispose();
                        };
                    }
                    while (left > 0)
                        yield return null;
                    lock (asked)
                        waited += asked.Count == 2 && asked[1] - asked[0] > 100 ? 1 : 0;
                }
                // Now and then one waits with nothing open too, or one does not wait.
                Known(
                    isBeside ? "the second of two beside an open answer" : "the second of two requests",
                    waited * 2 > pairs ? "waits" : "goes at once",
                    ", " + waited + " of " + pairs + " waited"
                );
                open?.Ask.Abort();
                while (open != null && !open.IsOver)
                    yield return null;
                open?.Ask.Dispose();
            }
            server.Stop();
        }
    }
}
#endif
