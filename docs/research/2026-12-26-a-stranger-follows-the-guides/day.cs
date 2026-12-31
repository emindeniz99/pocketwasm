#:project ../../../src/PocketWasm/PocketWasm.csproj
// dotnet run -c Release day.cs -- YOUR.wasm [MORE.wasm]: what a file costs before any limit, then 40 seconds of changed bytes in your modules.
// Each has to end in a result or a WasmTrap. Anything else is printed with !!! and is a hole: see SECURITY.md.
// Functions that your modules import are not there and trap, but for those of WASI.
using System.Diagnostics;
using PocketWasm;

static void Leb(List<byte> o, uint v)
{
    do
    {
        byte b = (byte)(v & 127);
        v >>= 7;
        o.Add((byte)(v != 0 ? b | 128 : b));
    } while (v != 0);
}
static byte[] File_(params (byte id, byte[] body)[] sections)
{
    var o = new List<byte> { 0, 97, 115, 109, 1, 0, 0, 0 };
    foreach (var (id, body) in sections)
    {
        o.Add(id);
        Leb(o, (uint)body.Length);
        o.AddRange(body);
    }
    return o.ToArray();
}
static byte[] Many(int n, params byte[] one)
{
    var o = new List<byte>();
    Leb(o, (uint)n);
    for (int i = 0; i < n; i++)
        o.AddRange(one);
    return o.ToArray();
}
void Cost(string what, byte[] file)
{
    long before = GC.GetTotalMemory(true);
    var t = Stopwatch.StartNew();
    string end = "read";
    Module? m = null;
    try
    {
        m = new Module(file);
    }
    catch (WasmTrap e)
    {
        end = e.Message;
    }
    catch (Exception e)
    {
        end = "!!! " + e.GetType();
    }
    double ms = t.Elapsed.TotalMilliseconds;
    long held = GC.GetTotalMemory(true) - before;
    GC.KeepAlive(m);
    Console.WriteLine(
        $"{what}: file {file.Length / 1024} KB, {ms:F0} ms, holds {held / 1024} KB, {(double)held / file.Length:F0} for 1; {end}"
    );
}
const int N = 300000;
Cost("types", File_((1, Many(N, 0x60, 0, 0))));
Cost("types with 1 parameter each", File_((1, Many(N, 0x60, 1, 0x7f, 0))));
Cost("functions", File_((1, Many(1, 0x60, 0, 0)), (3, Many(N, 0)), (10, Many(N, 2, 0, 0x0b))));
Cost("imports", File_((1, Many(1, 0x60, 0, 0)), (2, Many(N, 1, 97, 1, 98, 0, 0))));
Cost("globals", File_((6, Many(N, 0x7f, 0, 0x41, 0, 0x0b))));
Cost("tables", File_((4, Many(N, 0x70, 0, 0))));
Cost("memories", File_((5, Many(N, 0, 0))));
Cost("elements", File_((9, Many(N, 1, 0, 0))));
Cost("data", File_((11, Many(N, 1, 0))));
int seed = 1;
var r = new Random(seed);
var good = args.Select(File.ReadAllBytes).ToArray();
int runs = 0,
    refused = 0,
    trapped = 0,
    ended = 0,
    bad = 0;
double longest = 0;
var all = Stopwatch.StartNew();
while (all.Elapsed.TotalSeconds < 40)
{
    byte[] b = (byte[])good[r.Next(good.Length)].Clone();
    int n = 1 + r.Next(4);
    for (int i = 0; i < n; i++)
        b[8 + r.Next(b.Length - 8)] =
            r.Next(3) == 0 ? (byte)r.Next(256) : new byte[] { 0, 1, 127, 128, 255, 11, 65 }[r.Next(7)];
    runs++;
    var t = Stopwatch.StartNew();
    Module m;
    string at = "reading";
    try
    {
        m = new Module(b);
    }
    catch (WasmTrap)
    {
        refused++;
        continue;
    }
    catch (Exception e)
    {
        bad++;
        Console.WriteLine($"!!! {at}: {e.GetType()} {e.Message}");
        continue;
    }
    try
    {
        var i = new Instance(
            m,
            new Wasi().AddTo(new Imports { MissingFunctionsTrap = true }, m),
            new Store(
                new Limits
                {
                    Fuel = 2_000_000,
                    Bytes = 8 << 20,
                    Registers = 1 << 13,
                }
            )
        );
        foreach (string name in m.ExportNames.Take(12))
        {
            at = name;
            int k = r.Next(4);
            try
            {
                i.Call(name, Enumerable.Range(0, k).Select(_ => (long)r.Next(-5, 70000)).ToArray());
                ended++;
            }
            catch (WasmTrap)
            {
                trapped++;
            }
            catch (ArgumentException) { }
        }
    }
    catch (WasmTrap)
    {
        trapped++;
    }
    catch (Exception e)
    {
        bad++;
        if (bad < 8)
            Console.WriteLine($"!!! {at}: {e.GetType()} {e.Message} {e.StackTrace?.Split('\n')[0]}");
    }
    longest = Math.Max(longest, t.Elapsed.TotalMilliseconds);
}
Console.WriteLine(
    $"{runs} changed files, {refused} refused, {ended} calls ended, {trapped} trapped, {bad} other exceptions, the longest file took {longest:F0} ms"
);
