// verifier MODULE.wasm CALLS.jsonl ANSWERS.jsonl: asks a module that verifies purchases of Apple's stores, which was made from a .wit file for other hosts.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using PocketWasm;

// What the module offers. The generator of src/PocketWasm.Guests writes the calls, laid out as the canonical ABI says.
[GuestExports("aprv:verifier/verify@0.2.0")]
sealed partial class Verifier
{
    public partial string Init(byte[] config);

    public partial string VerifyReceipt(long now, byte[] receipt);

    public partial string VerifyReceiptEndpoint(int environment, long now, byte[] receipt);

    public partial string VerifySignedData(long now, byte[] data);
}

static class Program
{
    static Verifier Start(Module module)
    {
        byte next = 0;
        return new Verifier(new Instance(module, new Imports().Add("aprv:verifier/host@0.2.0", "random-get", "ii:", c =>
                {
                    // For a test. A program that verifies takes these bytes from the system.
                    var bytes = new byte[c.Int(0)];
                    for (int i = 0; i < bytes.Length; i++)
                        bytes[i] = next++;
                    int place = (int)c.Caller.Call("cabi_realloc", 0, 0, 1, bytes.Length);
                    c.Memory.Write(place, bytes);
                    c.Memory.WriteInt(c.Int(1), place);
                    c.Memory.WriteInt(c.Int(1) + 4, bytes.Length);
                    return 0;
                })));
    }

    static void Main(string[] a)
    {
        var watch = Stopwatch.StartNew();
        var module = new Module(File.ReadAllBytes(a[0]));
        double read = watch.Elapsed.TotalMilliseconds;
        // One for each list of trusted certificates, as in the program that this is compared with.
        var ready = new Dictionary<string, Verifier>();
        var times = new List<double>();
        int verified = 0,
            traps = 0;
        using (var answers = new StreamWriter(a[2]))
            foreach (string line in File.ReadLines(a[1]))
            {
                JsonElement call = JsonDocument.Parse(line).RootElement;
                string config = call.GetProperty("config").GetString(),
                    kind = "out",
                    said;
                try
                {
                    said = null;
                    if (!ready.TryGetValue(config, out Verifier verifier))
                    {
                        verifier = Start(module);
                        string first = verifier.Init(Encoding.UTF8.GetBytes(config));
                        if (first.StartsWith("{\"ok\":true"))
                            ready.Add(config, verifier);
                        else
                            said = first; // it refuses these certificates
                    }
                    if (said == null)
                    {
                        byte[] input = call.GetProperty("b64").GetBytesFromBase64();
                        long now = call.GetProperty("now").GetInt64();
                        watch.Restart();
                        string function = call.GetProperty("fn").GetString();
                        said =
                            function == "verify-receipt" ? verifier.VerifyReceipt(now, input)
                            : function == "verify-signed-data" ? verifier.VerifySignedData(now, input)
                            : function == "verify-receipt-endpoint"
                                ? verifier.VerifyReceiptEndpoint(call.GetProperty("env").GetInt32(), now, input)
                            : throw new Exception("another function: " + function);
                        times.Add(watch.Elapsed.TotalMilliseconds);
                        if (said.StartsWith("{\"verified\":true"))
                            verified++;
                    }
                }
                catch (WasmTrap e)
                {
                    ready.Remove(config);
                    kind = "trap";
                    said = e.Message;
                    traps++;
                }
                answers.WriteLine(
                    JsonSerializer.Serialize(
                        new Dictionary<string, string> { ["id"] = call.GetProperty("id").GetString(), [kind] = said }
                    )
                );
            }
        times.Sort();
        Console.WriteLine(
            times.Count
                + " calls, "
                + verified
                + " purchases verified, "
                + traps
                + " traps; the module read in "
                + read.ToString("F0")
                + " ms, a call takes "
                + times[times.Count / 2].ToString("F1")
                + " ms, the longest "
                + times[times.Count - 1].ToString("F0")
        );
    }
}
