#:project ../../../src/PocketWasm/PocketWasm.csproj
// dotnet run -c Release cost.cs -- MODULE.wasm: what one module costs a server, and an instance with a store of its own, with fewer and fewer registers.
// A module with make(length) and run(place, length), such as shout.wasm of docs/net.md, is also called, by four threads.
using System.Diagnostics;
using System.Text;
using PocketWasm;

const int N = 200;
byte[] file = File.ReadAllBytes(args[0]);
new Module(file);
var kept = new object[N];
Each("reading, " + file.Length / 1024 + " KB", () => new Module(file));
var module = new Module(file);
foreach (int registers in new[] { 1 << 17, 1 << 14, 1 << 13 })
{
    Console.WriteLine("Limits.Registers = " + registers);
    Instance New() =>
        new(
            module,
            Given(),
            new Store(
                new Limits
                {
                    Fuel = 5_000_000,
                    Bytes = 16 << 20,
                    Registers = registers,
                }
            )
        );
    Each("  an instance", New);
    if (!module.ExportNames.Contains("make"))
        continue;
    Each("  after a call", () =>
    {
        Instance i = New();
        Call(i);
        return i;
    });
    foreach (int threads in new[] { 1, 4 })
    {
        const int calls = 20000;
        var t = Stopwatch.StartNew();
        Parallel.For(0, calls, new ParallelOptions { MaxDegreeOfParallelism = threads }, i => Call(New()));
        Console.WriteLine(
            $"  {threads} threads: {calls / t.Elapsed.TotalSeconds:F0} calls in a second, each with a store of its own"
        );
    }
}

void Each(string what, Func<object> make)
{
    for (int i = 0; i < N; i++)
        make();
    long before = GC.GetTotalMemory(true);
    var t = Stopwatch.StartNew();
    for (int i = 0; i < N; i++)
        kept[i] = make();
    double ms = t.Elapsed.TotalMilliseconds / N;
    Console.WriteLine($"{what}: {ms:F2} ms, holds {(GC.GetTotalMemory(true) - before) / 1024 / N} KB");
    Array.Clear(kept);
}

Imports Given()
{
    var imports = new Imports { MissingFunctionsTrap = true }.Add("host", "log", null, c => 0);
    return new Wasi().AddTo(imports, module);
}

static void Call(Instance i)
{
    byte[] b = Encoding.UTF8.GetBytes("hello");
    int at = (int)i.Call("make", b.Length);
    i.Memory.Write(at, b);
    long r = i.Call("run", at, b.Length);
    if (i.Memory.Text((int)(r >> 32), (int)r) != "HELLO")
        throw new Exception("another answer");
}
