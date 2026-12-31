// Components that others published or that their tools make, through the loader or, with WASM_CONVERTED, through the converter.
//   published LIST FOLDER WASI2HTTP WASI3 HTTP3 [NAME...]   LIST: see list.txt. CONVERTER: the file of the converter.
// Prints a line for each: what it says, how long the first start took and how long the call. Ends with 1 when one says something else than the list. One whose file is missing is not tried. Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using PocketWasm;
using PocketWasm.Components;
#if WASM_CONVERTED
using PocketWasm.Converted;
#endif

static class Program
{
    static byte[] tool;

    static ComponentInstance Start(Services services, WasiHttp http, List<byte[]> files, out double convert)
    {
        var imports = new ComponentImports { MissingFunctionsTrap = true };
        WasiConfig.AddTo(imports, new Dictionary<string, string> { ["OPENWEATHER_API_KEY"] = "key" });
        WasiKeyValue.AddTo(
            imports,
            new Dictionary<string, WasiValues> { [""] = new WasiValues(), ["default"] = new WasiValues() }
        );
        new WasiLogging((level, context, line) => { }).AddTo(imports);
        imports.Add("test:tools/host@1.0.0", "price", c =>
            (string)c[0] == "tea" ? 4u
            : (string)c[0] == "sword" ? (object)340u
            : null
        );
        var limits = new Limits { Bytes = 512 << 20 };
#if WASM_CONVERTED
        tool = tool ?? File.ReadAllBytes(System.Environment.GetEnvironmentVariable("CONVERTER"));
        var watch = Stopwatch.StartNew();
        var converter = new ComponentConverter(tool, files.ToArray());
        while (!converter.Run(1000)) { }
        convert = watch.Elapsed.TotalMilliseconds;
        return new ComponentInstance(
            new ComponentModule(converter.Result),
            imports,
            http.AddTo(services.AddTo(new Imports())),
            new Store(limits)
        );
#else
        convert = 0;
        return http.Start(
            services,
            new ComponentFile(files[0]),
            files.Skip(1).Select(x => new ComponentFile(x)).ToArray(),
            imports,
            limits
        );
#endif
    }

    // kv-store lays a store with types over wasi:keyvalue 0.2.0-draft: all that this draft has goes through it.
    static string Keeps(ComponentInstance one)
    {
        const string its = "wasmcp:keyvalue/store@0.1.0#";
        object bucket = ((Case)one.Call(its + "open", "")).Value;
        Func<string, object, string> call = (name, x) => Show(one.Call(its + "[method]bucket." + name, bucket, x));
        Func<string, object, object, string> set = (name, x, y) =>
            Show(one.Call(its + "[method]bucket." + name, bucket, x, y));
        return string.Join(
            " ",
            set("set-string", "a", "tea"),
            call("get-string", "a"),
            call("get-string", "b"),
            set("increment", "n", 5L),
            set("increment", "n", 7L),
            // More than fits with a sign.
            set("increment", "large", long.MaxValue),
            set("increment", "large", long.MaxValue),
            set("increment", "large", 1L),
            call("get-many", new object[] { "a", "b" }),
            call("list-keys", null),
            call("exists", "a"),
            call("delete-many", new object[] { "a", "n", "large" }),
            call("exists", "a")
        );
    }

    // "a text", 5 (u32), true, none, :case, [ a list or a record ]
    static object Value(Queue<string> all)
    {
        string s = all.Dequeue();
        if (s == "[")
        {
            var items = new List<object>();
            while (all.Peek() != "]")
                items.Add(Value(all));
            all.Dequeue();
            return items.ToArray();
        }
        return s == "none" ? null
            : s == "true" || s == "false" ? s == "true"
            : s[0] == '"' ? (object)s.Substring(1, s.Length - 2)
            : s[0] == ':' ? new Case(s.Substring(1))
            : uint.Parse(s);
    }

    static string Show(object v)
    {
        return v == null ? "none"
            : v is string s ? s
            : v is Case c
                ? (c.Name ?? (c.Index == 0 ? "ok" : "error")) + (c.Value == null ? "" : "(" + Show(c.Value) + ")")
            : v is byte[] b ? b.Length + " bytes"
            : v is Array all ? "[" + string.Join(", ", all.Cast<object>().Select(Show)) + "]"
            : v.ToString();
    }

    // What the servers of the weather give, as far as the tools read it.
    static string Answer(string url)
    {
        return url.Contains("/geo/")
            ? "[{\"lat\":1,\"lon\":2}]"
            : "{\"answer\":\"of the test\",\"results\":[{\"latitude\":1,\"longitude\":2}],\"current\":{\"temperature_2m\":21.5},\"main\":{\"temp\":21.5}}";
    }

    static int Main(string[] a)
    {
        var system = new Module(File.ReadAllBytes(System.Environment.GetEnvironmentVariable("FILES_WASM")));
        int tried = 0,
            wrong = 0;
        foreach (string line in File.ReadAllLines(a[0]))
        {
            // As the head of list.txt says.
            string[] p = line.Split(new[] { '|' }, 6).Select(x => x.Trim()).ToArray();
            if (line.Length == 0 || line[0] == '#' || a.Length > 5 && !a.Skip(5).Contains(p[0]))
                continue;
            if (!File.Exists(Path.Combine(a[1], p[0] + ".wasm")))
            {
                Console.WriteLine("NOT TRIED " + p[0]);
                continue;
            }
            string says,
                asked = "";
            var said = new StringBuilder();
            double convert = 0,
                start = 0,
                call = 0;
            string folder = Path.Combine(Path.GetTempPath(), "published-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            Pending sleeps = null;
            var services = new Services
            {
                Files = system,
                Folder = folder,
                Arguments = new[] { p[0] },
                Environment = new[] { "PWD=/" },
                Write = (stream, bytes) => said.Append(Encoding.UTF8.GetString(bytes)),
                Sleep = (c, time) => sleeps = c.Later(),
            };
            var http = new WasiHttp(
                new HttpRules
                {
                    Hosts =
                        "example.com api.openweathermap.org geocoding-api.open-meteo.com api.open-meteo.com http://export.arxiv.org export.arxiv.org arxiv.org api.github.com api.search.brave.com proxy.golang.org".Split(
                            ' '
                        ),
                },
                (q, answer) =>
                {
                    asked += q.Method + " " + q.Url + " ";
                    answer(
                        new WasiResponse
                        {
                            Status = 200,
                            Headers = new[] { "content-type", "application/json" },
                            Body = Encoding.UTF8.GetBytes(Answer(q.Url)),
                        }
                    );
                }
            );
            try
            {
                var files = new List<byte[]> { File.ReadAllBytes(Path.Combine(a[1], p[0] + ".wasm")) };
                files.Add(File.ReadAllBytes(a[2]));
                if (Encoding.ASCII.GetString(files[0]).Contains("@0.3."))
                    files.AddRange(new[] { File.ReadAllBytes(a[3]), File.ReadAllBytes(a[4]) });
                var watch = Stopwatch.StartNew();
                ComponentInstance one = Start(services, http, files, out convert);
                start = watch.Elapsed.TotalMilliseconds - convert;
                if (p[0] == "kv-store")
                    says = Keeps(one);
                else if (p[3] == "")
                    says = "starts";
                else
                {
                    watch.Restart();
                    var words = new Queue<string>(
                        Regex.Matches("[ " + p[4] + " ]", "\"[^\"]*\"|[^ ]+").Cast<Match>().Select(m => m.Value)
                    );
                    var arguments = (object[])Value(words);
                    ComponentCall run = p[3] == "run" ? one.Begin(one.RunName) : one.Begin(p[3], arguments);
                    while (!run.Run(1000000) && watch.Elapsed.TotalSeconds < 60)
                    {
                        Pending s = sleeps;
                        sleeps = null;
                        s?.Done();
                        http.Update();
                    }
                    call = watch.Elapsed.TotalMilliseconds;
                    says = run.IsDone ? Show(run.Result) : "no end";
                }
            }
            catch (WasmTrap e)
            {
                says = e.Kind + ": " + e.Message + (e.Kind == TrapKind.Exit ? " " + e.Code : "");
            }
            catch (Exception e)
            {
                says = e.GetType().Name + ": " + e.Message;
            }
            services.Close();
            Directory.Delete(folder, true);
            says = (
                says + (asked == "" ? "" : ", asked " + asked) + (said.Length == 0 ? "" : ", said " + said)
            ).Replace("\n", " ");
            bool good = Regex.IsMatch(says, p[5]);
            tried++;
            wrong += good ? 0 : 1;
            Console.WriteLine(
                (good ? "ok    " : "WRONG ")
                    + p[0]
                    + ": convert "
                    + convert.ToString("F0")
                    + ", start "
                    + start.ToString("F1")
                    + ", call "
                    + call.ToString("F1")
                    + " ms: "
                    + (says.Length > 220 ? says.Substring(0, 220) : says)
            );
        }
        Console.WriteLine(tried + " components, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
