// Programs that ask over wasi:http, with the plugins of plugins/components and src/PocketWasm/WasiHttp.cs.
//   wasihttp run real|fake|before PROGRAM.wasm WANT.txt PLUGIN.wasm...   real: over HttpClient to a server on this machine; fake: the server's answers without a network, some frames later; before: the same in an app that has no answers in pieces. Ends with 1 when it says something else than WANT.txt.
//   wasihttp serve      only the server, to compare with other hosts
//   wasihttp rules      what the rules stop, and calls with any number
//   wasihttp damage COUNT SEED PROGRAM.wasm PLUGIN.wasm...   the same with changed bytes
// Also a program for il2cpp, without real, so C# 9 and .NET Standard 2.1 only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using PocketWasm;
#if WASM_CONVERTED
using PocketWasm.Converted;
#endif

static partial class Program
{
    static Module system;

    // plugins/files/files.wasm, or the file that FILES_WASM names.
    public static Module FileSystem([System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        return system = system
            ?? new Module(
                File.ReadAllBytes(
                    System.Environment.GetEnvironmentVariable("FILES_WASM")
                        ?? Path.Combine(Path.GetDirectoryName(here), "../../plugins/files/files.wasm")
                )
            );
    }

    // files: the program, then the plugins. WASM_CONVERTED: the converter, the file CONVERTER, makes one module of them.
    static ComponentInstance Start(
        WasiHttp http,
        Services services,
        List<byte[]> files,
        bool lets,
        Limits limits,
        bool isBefore = false
    )
    {
        var imports = new ComponentImports { MissingFunctionsTrap = lets };
        Imports all = http.AddTo(services.AddTo(new Imports()));
        // What an app answers for a function that it has not.
        if (isBefore)
            all.Add("http", "stream", "il:i", c => -52).Add("http", "more", "il:", c => 0);
#if WASM_CONVERTED
        tool = tool ?? File.ReadAllBytes(Environment.GetEnvironmentVariable("CONVERTER"));
        var converter = new ComponentConverter(tool, files.ToArray());
        while (!converter.Run(1000)) { }
        return new ComponentInstance(new ComponentModule(converter.Result), imports, all, new Store(limits));
    }

    static byte[] tool;
#else
        var plugins = new ComponentFile[files.Count - 1];
        for (int i = 0; i < plugins.Length; i++)
            plugins[i] = new ComponentFile(files[i + 1]);
        if (!isBefore)
            return http.Start(services, new ComponentFile(files[0]), plugins, imports, limits);
        // As http.Start does it.
        var store = new Store(limits);
        var given = new ComponentImports();
        foreach (string one in new[] { "raw app", "async-raw app", "http http", "async-http http" })
            given.Add("app:services/" + one.Split(' ')[0], all, one.Split(' ')[1]);
        foreach (ComponentFile one in plugins)
            imports.Add(new ComponentInstance(one, given, store));
        return new ComponentInstance(new ComponentFile(files[0]), imports, store);
    }
#endif

    static int Main(string[] a)
    {
        if (a[0] == "rules")
            return Rules();
        if (a[0] == "damage")
            return Damage(a);
#if NET
        if (a[0] == "addresses")
            return Addresses(a);
        if (a[0] == "serve")
        {
            Console.WriteLine(Serve(out _));
            System.Threading.Thread.Sleep(System.Threading.Timeout.Infinite);
        }
#endif
        string want = File.ReadAllText(a[3]);
        var said = new StringBuilder();
        var log = new List<string>();
        var files = new List<byte[]> { File.ReadAllBytes(a[2]) };
        for (int i = 4; i < a.Length; i++)
            files.Add(File.ReadAllBytes(a[i]));
        string home = "http://127.0.0.1:8080";
        Action<WasiRequest, Action<WasiResponse>> send = Fake;
#if NET
        if (a[1] == "real")
            home = Serve(out send);
#endif
        var http = new WasiHttp(
            new HttpRules
            {
                // The second server is up as well, and not on the list.
                Hosts = new[] { home },
                BytesSent = 16000,
                BytesReceived = 1000000,
            },
            send
        )
        {
            Refused = log.Add,
        };
        var services = new Services
        {
            Files = FileSystem(),
            Arguments = new[] { "asks", home, home.Replace("127.0.0.1", "localhost") },
            Write = (stream, bytes) => said.Append(Encoding.UTF8.GetString(bytes)),
        };
        long wakes = 0;
        Pending sleeps = null;
        services.Sleep = (call, time) =>
        {
            wakes = Stopwatch.GetTimestamp() + (long)(time / 1e9 * Stopwatch.Frequency);
            sleeps = call.Later();
        };
        var watch = Stopwatch.StartNew();
        string end = "";
        long slowest = 0;
        try
        {
            // Who waits takes no steps. A program of pieces that looks again and again in place of it runs out of them.
            long steps = Path.GetFileName(a[2]).StartsWith("pieces", StringComparison.Ordinal) ? 150000000 : 2000000000;
            ComponentInstance one = Start(http, services, files, false, new Limits { Fuel = steps }, a[1] == "before");
            // A command, or a component with a function check that gives a text.
            ComponentCall run = one.Has("check")
                ? one.Begin("check", home, services.Arguments[2])
                : one.Begin(one.RunName);
            for (int frame = 0; ; frame++)
            {
                long began = Stopwatch.GetTimestamp();
                Fakes();
                http.Update();
                if (sleeps != null && wakes <= began)
                {
                    Pending s = sleeps;
                    sleeps = null;
                    s.Done();
                }
                bool done = run.Run(200000);
                slowest = Math.Max(slowest, Stopwatch.GetTimestamp() - began);
                if (done)
                    break;
                if (run.IsWaiting)
                    System.Threading.Thread.Sleep(1);
                if (watch.Elapsed.TotalSeconds > 20)
                    throw new Exception("it does not end");
            }
            if (run.Result is string text0)
                said.Append(text0);
            if (run.Result is Case r && r.Index != 0)
                end = "it ends with an error\n";
        }
        catch (WasmTrap e)
        {
            end = e.Kind + " " + e.Message + "\n";
        }
        services.Close();
        foreach (string one in log)
            said.Append("refused: ").Append(one).Append('\n');
        string text = said.ToString().Replace(home.Substring(7), "HOST").Replace(home.Substring(16), "") + end;
        bool good = text == want;
        if (!good)
            Console.WriteLine("WRONG " + Path.GetFileName(a[2]) + " says\n" + text);
        Console.WriteLine(
            Path.GetFileName(a[2])
                + " "
                + a[1]
                + ": "
                + (good ? "ok" : "FAILED")
                + ", "
                + watch.ElapsedMilliseconds
                + " ms, the longest frame "
                + (slowest * 1000.0 / Stopwatch.Frequency).ToString("F1")
        );
        return good ? 0 : 1;
    }

    // ---- the server

    static WasiResponse Server(string method, string path, string[] headers, byte[] body, out int milliseconds)
    {
        milliseconds = 0;
        var r = new WasiResponse { Status = 200 };
        string text = "";
        if (path == "/scores" || path == "/scores?level=3")
        {
            text = method == "GET" ? "340 Grace" : "?";
            r.Headers = new[] { "X-Level", path.EndsWith("3", StringComparison.Ordinal) ? "3" : "all" };
        }
        else if (path == "/echo")
        {
            var its = new List<string>();
            for (int i = 0; i < headers.Length; i += 2)
                if (headers[i].ToLowerInvariant() == "x-key" || headers[i].ToLowerInvariant() == "content-type")
                {
                    // A character is a byte there.
                    var bytes = new byte[headers[i + 1].Length];
                    for (int k = 0; k < bytes.Length; k++)
                        bytes[k] = (byte)headers[i + 1][k];
                    its.Add(headers[i].ToLowerInvariant() + "=" + Encoding.UTF8.GetString(bytes));
                }
            its.Sort(StringComparer.Ordinal);
            text = method + " " + string.Join(" ", its) + " " + Encoding.UTF8.GetString(body ?? new byte[0]);
        }
        else if (path.StartsWith("/large/", StringComparison.Ordinal))
        {
            r.Body = new byte[int.Parse(path.Substring(7))];
            for (int i = 0; i < r.Body.Length; i++)
                r.Body[i] = (byte)(i % 251);
            return r;
        }
        else if (path.StartsWith("/slow/", StringComparison.Ordinal))
        {
            milliseconds = int.Parse(path.Substring(6));
            text = "at last";
        }
        else if (path == "/go")
            go.Release();
        else if (path == "/ended")
            text = System.Threading.Volatile.Read(ref ended) + "";
        else if (path == "/moved")
        {
            r.Status = 302;
            r.Headers = new[] { "Location", "/scores", "X-To", "/scores" };
        }
        else
            r.Status = 404;
        r.Body = Encoding.UTF8.GetBytes(text);
        return r;
    }

    sealed class Later
    {
        public long At;
        public Action Do;
    }

    static readonly List<Later> later = new List<Later>();

    static void Fakes()
    {
        for (int i = later.Count - 1; i >= 0; i--)
            if (later[i].At <= Stopwatch.GetTimestamp())
            {
                later[i].Do();
                later.RemoveAt(i);
            }
    }

    static void Fake(WasiRequest q, Action<WasiResponse> answer)
    {
        string path = q.Url.Substring(q.Url.IndexOf('/', 8));
        if (q.Part != null && FakePieces(path, q, answer))
            return;
        WasiResponse r = Server(q.Method, path, q.Headers, q.Body, out int milliseconds);
        later.Add(
            new Later
            {
                At = Stopwatch.GetTimestamp() + milliseconds * Stopwatch.Frequency / 1000,
                Do = () => answer(r),
            }
        );
    }
}
