// verifier MODULE.wasm CALLS.jsonl ANSWERS.jsonl: asks a module that verifies purchases of Apple's stores. Its functions stand in the layout of WIT (the canonical ABI), and nothing here is made by a tool.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using WasmCore;

sealed class Verifier
{
    const string Interface = "aprv:verifier/verify@0.2.0#";
    readonly Instance wasm;
    readonly Memory memory;

    public Verifier(Module module)
    {
        byte next = 0;
        var imports = new Imports().Add("aprv:verifier/host@0.2.0", "random-get", "ii:", c =>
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
        });
        wasm = new Instance(module, imports);
        memory = (Memory)wasm.Export("memory");
    }

    /// <summary>Numbers first, then a list of bytes; a text comes back.</summary>
    public string Ask(string function, byte[] list, params long[] numbers)
    {
        // The module says where it has room. It frees this place itself.
        int place = (int)wasm.Call("cabi_realloc", 0, 0, 1, list.Length);
        memory.Write(place, list);
        var arguments = new long[numbers.Length + 2];
        numbers.CopyTo(arguments, 0);
        arguments[numbers.Length] = place;
        arguments[numbers.Length + 1] = list.Length;
        int answer = (int)wasm.Call(Interface + function, arguments);
        string text = memory.Text(memory.ReadInt(answer), memory.ReadInt(answer + 4));
        wasm.Call("cabi_post_" + Interface + function, answer); // the text is copied, and its place is free
        return text;
    }
}

static class Program
{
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
                        verifier = new Verifier(module);
                        string first = verifier.Ask("init", Encoding.UTF8.GetBytes(config));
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
                        said = call.TryGetProperty("env", out JsonElement place)
                            ? verifier.Ask(call.GetProperty("fn").GetString(), input, place.GetInt64(), now)
                            : verifier.Ask(call.GetProperty("fn").GetString(), input, now);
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
