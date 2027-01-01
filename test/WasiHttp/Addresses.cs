// Lists and modules that write servers and paths in any way: what goes out has the server of the list for .NET and for the C# of UnityWebRequest. addresses.sh asks curl, a browser's parser and Java too.
#if NET
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using PocketWasm;
using Module = PocketWasm.Module;

static partial class Program
{
    const string Odd = "/\\@:%?#[]{}|^`\"<>.~-_=&+;,!$'()* \t\r09azAZ\u00e9\u00ff\u0080\u007f";

    static readonly string[] hosts =
    {
        "api.example.com",
        "API.Example.com:443",
        "http://plain.example.com:8080",
        "http://127.0.0.1:80",
        "[::1]:99",
        "[2001:db8::1]",
        "xn--bcher-kva.example",
        "xn--a.example",
        "-a-.example",
        "a--b.example:1",
        "3com",
        "1.2.3",
        "010.0.0.1",
        "0x7f.0.0.1",
        "1.2.3.256",
        "1.2.3.4",
        "",
        "http://",
        "https://",
        "[:::]",
        "[1:2:3]",
        "[1.2.3.4::]",
    };

    // UnityWebRequest makes another text of an address before its C++ gets it. This is that function, out of Unity's own DLL.
    static Func<string, string> OfUnity(string folder)
    {
        string dll = Path.Combine(folder, "Managed/UnityEngine/UnityEngine.UnityWebRequestModule.dll");
        if (folder.Length == 0 || !File.Exists(dll))
            return null;
        MethodInfo f = Assembly
            .LoadFrom(dll)
            .GetType("UnityEngineInternal.WebRequestUtils", true)
            .GetMethod("MakeInitialUrl", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        return url => (string)f.Invoke(null, new object[] { url, "http://localhost/" });
    }

    // A line that is a server, as the URL has it.
    static string Written(string line)
    {
        line = line.ToLowerInvariant();
        if (!line.StartsWith("http", StringComparison.Ordinal) || !line.Contains("://"))
            line = "https://" + line;
        string usual = line[4] == 's' ? ":443" : ":80";
        return line.EndsWith(usual, StringComparison.Ordinal) ? line.Substring(0, line.Length - usual.Length) : line;
    }

    // FILE COUNT UNITY: the addresses that went out, each with its server behind a blank.
    static int Addresses(string[] a)
    {
        var module = new Module(Through());
        var random = new Random(4);
        Func<string, string> unity = OfUnity(a[3]);
        string Mess(string s, int times)
        {
            for (; times > 0; times--)
            {
                int at = random.Next(s.Length + 1);
                s =
                    random.Next(3) == 0 && at < s.Length
                        ? s.Remove(at, 1)
                        : s.Insert(at, Odd[random.Next(Odd.Length)] + "");
            }
            return s;
        }
        var lines = new HashSet<string>();
        int refused = 0;
        void Read(string url, string server, string who)
        {
            tests++;
            Uri got;
            try
            {
                got = new Uri(url);
            }
            // Then nothing goes out.
            catch (UriFormatException)
            {
                refused++;
                return;
            }
            string want = new Uri(server).IdnHost;
            if (
                got.IdnHost != want
                || got.UserInfo != ""
                || !(url + "/").StartsWith(server + "/", StringComparison.Ordinal)
            )
            {
                wrong++;
                if (wrong < 20)
                    Console.WriteLine("WRONG " + who + " reads " + url + " as " + got.Host + ", want " + want);
            }
        }
        int count = int.Parse(a[2]);
        while (lines.Count < count)
        {
            string host = hosts[random.Next(hosts.Length)],
                line = Mess(host, random.Next(3) == 0 ? random.Next(3) : 0);
            // Or any server, and then the module alone chooses what goes out.
            bool isAny = random.Next(3) == 0;
            string list =
                !isAny ? line
                : line.StartsWith("http://", StringComparison.Ordinal) ? "http://*"
                : "*";
            var raw = new Raw(module, new HttpRules { Hosts = new[] { list }, RequestsInMinute = 1000 });
            string server = HttpRules.IsServer(line) ? Written(line) : null;
            for (int i = 0; i < 20; i++)
            {
                bool isPlain = line.StartsWith("http://", StringComparison.Ordinal);
                string named = Mess(isPlain ? line.Substring(7) : line, random.Next(4) == 0 ? random.Next(3) : 0),
                    path = Mess(random.Next(2) == 0 ? "/" : "/evil.com/a?b=http://evil.com", random.Next(12));
                byte[] head = Encoding.Latin1.GetBytes(
                    "GET\n" + (isPlain ? "http" : "https") + "\n" + named + "\n" + path + "\n"
                );
                raw.I.Memory.Write(0, head);
                long id = raw.I.Call("open");
                raw.I.Call("send", id, 0, head.Length, long.MaxValue, 0);
                raw.I.Call("close", id);
                if (raw.Sent.Count == 0)
                    continue;
                string url = raw.Sent[0].Url;
                foreach (Action<WasiResponse> answer in raw.Answers)
                    answer(null);
                raw.Sent.Clear();
                raw.Answers.Clear();
                raw.Http.Update();
                tests++;
                if (isAny)
                    server = HttpRules.IsServer(named) ? Written((isPlain ? "http://" : "") + named) : null;
                if (server == null)
                {
                    wrong++;
                    Console.WriteLine("WRONG the list has only " + list + ", and this goes out: " + url);
                    continue;
                }
                Read(url, server, ".NET");
                if (unity != null)
                {
                    string made = null;
                    try
                    {
                        made = unity(url);
                    }
                    catch (TargetInvocationException e) when (e.InnerException is FormatException)
                    {
                        refused++;
                    }
                    if (made != null)
                    {
                        Read(made, server, "UnityWebRequest");
                        lines.Add(made + " " + server);
                    }
                }
                lines.Add(url + " " + server);
            }
        }
        File.WriteAllLines(a[1], lines);
        Console.WriteLine(
            "addresses for .NET"
                + (unity != null ? " and UnityWebRequest" : "")
                + ": "
                + tests
                + " tests, "
                + refused
                + " refused, "
                + wrong
                + " wrong"
        );
        return wrong == 0 ? 0 : 1;
    }
}
#endif
