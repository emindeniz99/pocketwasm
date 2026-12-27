// Five published components that a class with [GuestExports] calls, and one that asks a server: such a call cannot wait. docs/ready-components.md says so.
using System;
using System.IO;
using System.Text;
using WasmCore;
using WasmCore.Components;

[Guest]
public partial struct Entity
{
    public string Name;
    public string EntityType;
    public string[] Observations;
}

[GuestExports("microsoft:memory-js/knowledge-graph-ops")]
public sealed partial class Knowledge
{
    [GuestCanFail]
    public partial Entity[] CreateEntities(Entity[] entities);
}

[GuestExports("microsoft:time-server-js/time")]
public sealed partial class Clock
{
    public partial string GetCurrentTime();
}

[GuestExports("local:time-server/time")]
public sealed partial class OtherClock
{
    public partial string GetCurrentTime();
}

// The next three have their functions in the world itself.
[GuestExports("")]
public sealed partial class Files
{
    [GuestCanFail]
    public partial string WriteFile(string path, string content);
}

[GuestExports("")]
public sealed partial class Python
{
    [GuestCanFail]
    public partial string Eval(string text);
}

[GuestExports("")]
public sealed partial class Web
{
    [GuestCanFail]
    public partial string Fetch(string url);
}

static class Program
{
    static int wrong;

    static void Is(string name, string begins, Func<string> call)
    {
        string got;
        try
        {
            got = call();
        }
        catch (WasmTrap e)
        {
            got = e.Message;
        }
        bool isRight = got.StartsWith(begins, StringComparison.Ordinal);
        wrong += isRight ? 0 : 1;
        Console.WriteLine((isRight ? "ok    " : "WRONG ") + name + ": " + got);
    }

    static int Main(string[] a)
    {
        Instance Get(string name, bool isLate = false)
        {
            var http = new WasiHttp(new HttpRules { Hosts = new[] { "example.com" } }, (q, answer) =>
            {
                if (!isLate)
                    answer(new HttpAnswer { Status = 200, Body = Encoding.UTF8.GetBytes("<p>hello</p>") });
            });
            Imports imports = http.AddTo(
                new Services
                {
                    Files = new Module(File.ReadAllBytes(Environment.GetEnvironmentVariable("FILES_WASM"))),
                    Folder = a[1],
                }.AddTo(new Imports())
            );
            imports.MissingFunctionsTrap = true;
            return new Instance(new Module(File.ReadAllBytes(Path.Combine(a[0], name + ".wasm"))), imports);
        }
        Is("filesystem-rs", "Successfully wrote", () => new Files(Get("filesystem-rs")).WriteFile("/a.txt", "hi"));
        Is("eval-py", "1267650600228229401496703205376", () => new Python(Get("eval-py")).Eval("2**100"));
        Is("time-server-js", "20", () => new Clock(Get("time-server-js")).GetCurrentTime());
        Is("time", "20", () => new OtherClock(Get("time")).GetCurrentTime());
        var ann = new Entity
        {
            Name = "Ann",
            EntityType = "person",
            Observations = new[] { "likes tea" },
        };
        Is("memory-js", "likes tea", () =>
            new Knowledge(Get("memory-js")).CreateEntities(new[] { ann })[0].Observations[0]
        );
        Is("fetch-rs, answered at once", "<p>hello", () => new Web(Get("fetch-rs")).Fetch("https://example.com/a"));
        Is("fetch-rs, answered later", "a C# function can only wait in a call that Begin made", () =>
            new Web(Get("fetch-rs", true)).Fetch("https://example.com/a")
        );
        return wrong;
    }
}
