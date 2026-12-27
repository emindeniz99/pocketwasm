// The server of the studio: which files lie there at which time. It follows from the acts.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>What the tools made of a script, once.</summary>
sealed class Made
{
    public byte[] Wasm;
    public string[] Functions,
        Optional;
    public string Start;
}

sealed class Server
{
    /// <summary>An order as it lies there, and what the team wanted with it.</summary>
    public sealed class Order
    {
        public Act Act;
        public string Text,
            Sum;
        public double Begins = double.MinValue,
            Ends = double.MaxValue;

        /// <summary>A phone may follow it.</summary>
        public bool IsGood;
    }

    public sealed class State
    {
        public double At;
        public byte[] All;
        public bool IsStopped,
            IsHalf;
        public List<Order> Orders;
    }

    public static readonly byte[] Key = Encoding.ASCII.GetBytes("the key of this world, 32 bytes!");
    public static readonly Dictionary<string, Made> Events = new Dictionary<string, Made>();
    readonly List<State> states = new List<State>();
    readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>();

    /// <summary>Each order by its Act.No, which the titles of the windows have.</summary>
    public readonly Dictionary<int, Order> Orders = new Dictionary<int, Order>();

    public static void Load(string folder)
    {
        using (JsonDocument all = JsonDocument.Parse(System.IO.File.ReadAllText(Path.Combine(folder, "events.json"))))
            foreach (JsonProperty one in all.RootElement.EnumerateObject())
                Events[one.Name] = new Made
                {
                    Wasm = System.IO.File.ReadAllBytes(Path.Combine(folder, one.Name + ".wasm")),
                    Functions = one.Value.GetProperty("functions").Deserialize<string[]>(),
                    Optional = one.Value.GetProperty("optional").Deserialize<string[]>(),
                    Start = one.Value.GetProperty("start").GetRawText(),
                };
    }

    static readonly double epoch = (Plan.First - System.DateTime.UnixEpoch).TotalMilliseconds;

    /// <summary>Milliseconds since 1970 at a time of the world.</summary>
    public static double Unix(double at)
    {
        return epoch + at;
    }

    public Server(List<Act> acts)
    {
        var now = new List<Order>();
        bool stops = false,
            half = false;
        states.Add(
            new State
            {
                At = double.MinValue,
                All = Encoding.UTF8.GetBytes("{\"list\":[]}"),
                Orders = new List<Order>(),
            }
        );
        foreach (Act act in acts)
        {
            if (act.Kind == "stop")
                stops = true;
            else if (act.Kind == "half")
                half = true;
            else if (act.Kind == "whole")
                stops = half = false;
            else
            {
                now.RemoveAll(one => one.Act.Name == act.Name);
                Order made = Orders[act.No] = Make(act);
                now.Add(made);
            }
            byte[] all = stops
                ? Encoding.UTF8.GetBytes("{\"stop\":true}")
                : JsonSerializer.SerializeToUtf8Bytes(
                    new
                    {
                        list = now.Select(one => new
                        {
                            name = one.Act.Wrong == "name" ? "other" : one.Act.Name,
                            order = one.Text,
                        }),
                    }
                );
            if (half && !stops)
                Array.Resize(ref all, all.Length / 2);
            states.Add(
                new State
                {
                    At = act.At,
                    All = all,
                    IsStopped = stops,
                    IsHalf = half && !stops,
                    Orders = new List<Order>(now),
                }
            );
        }
    }

    public State When(double at)
    {
        int i = states.Count - 1;
        while (states[i].At > at)
            i--;
        return states[i];
    }

    /// <summary>A file of the CDN, or null.</summary>
    public byte[] File(string name)
    {
        return files.TryGetValue(name, out byte[] file) ? file : null;
    }

    static double Time(string text, double without)
    {
        return text == null
            ? without
            : (System.DateTime.Parse(text).ToUniversalTime() - System.DateTime.UnixEpoch).TotalMilliseconds;
    }

    // As tools/scripts/order.mjs writes it.
    Order Make(Act act)
    {
        Made of = Events[act.Module];
        string file =
                act.Name + "." + act.Version + "." + act.Module + (act.Wrong == "missing" ? act.No + "" : "") + ".wasm",
            title = act.Name + "|" + act.Version + "|" + act.Serial + "|" + act.No;
        if (!files.TryGetValue(file, out byte[] wasm))
        {
            // Another version has other bytes: a section that means nothing.
            byte[] about = Encoding.ASCII.GetBytes("v" + act.Version);
            wasm = of
                .Wasm.Concat(new byte[] { 0, (byte)(about.Length + 1), (byte)about.Length })
                .Concat(about)
                .ToArray();
            if (act.Wrong != "missing")
                files[file] = wasm;
        }
        JsonNode start = JsonNode.Parse(of.Start);
        start["title"] = title;
        if (start["id"] != null)
            start["id"] = act.Id;
        JsonArray items = new JsonArray(
            new JsonObject { ["kind"] = "gold", ["count"] = act.Gold },
            new JsonObject { ["kind"] = "gem", ["count"] = 1 + act.Gold % 7 }
        );
        if (start["items"] != null)
            start["items"] = items;
        if (start["minimumLevel"] != null)
            start["minimumLevel"] = 0;
        if (act.Gold % 2 == 0 && start["picture"] != null)
            start["picture"] = "";
        if (act.Module == "offer")
        {
            start["minutes"] = 1 + act.Gold % 9;
            start["price"] = 100 + act.Gold;
            start["laterPrice"] = 90 + act.Gold;
        }
        if (act.Module == "race")
        {
            start["second"] = title;
            start["badge"] = title;
            start["levels"] = 2;
            start["until"] = act.Ends;
        }
        string sum = Convert.ToHexString(SHA256.HashData(wasm)).ToLowerInvariant();
        if (act.Wrong == "sum")
            sum = sum.Substring(1) + "0";
        var functions = new List<string>(of.Functions);
        // An order of a later form, which this app does not know.
        if (act.Wrong == "later")
            functions.Add("order-2");
        string text = JsonSerializer.Serialize(
            new Dictionary<string, object>
            {
                ["name"] = act.Name,
                ["game"] = act.Wrong == "game" ? "another" : "world",
                ["channel"] = act.Wrong == "channel" ? "test" : "store",
                ["serial"] = act.Serial,
                ["version"] = act.Version,
                ["begins"] = act.Begins,
                ["ends"] = act.Wrong == "date" ? "tomorrow" : act.Ends,
                ["module"] = new
                {
                    file,
                    bytes = wasm.Length,
                    sha256 = sum,
                },
                ["functions"] = functions,
                ["optional"] = of.Optional,
                ["start"] = start.ToJsonString(),
                ["startIs"] = "json",
            },
            new JsonSerializerOptions { WriteIndented = true }
        );
        if (act.Wrong == "json")
            text = text.Substring(0, text.Length / 2) + "\n}";
        byte[] bytes = Encoding.UTF8.GetBytes(text.Substring(0, text.Length - 2));
        byte[] by = act.Wrong == "unsigned" ? new byte[32] : Key;
        text =
            text.Substring(0, text.Length - 2)
            + ",\n  \"signature\": \""
            + Convert.ToBase64String(Ed25519.Sign(by, bytes, bytes.Length))
            + "\"\n}\n";
        return new Order
        {
            Act = act,
            Text = text,
            Sum = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(text))),
            Begins = Time(act.Begins, double.MinValue),
            Ends = Time(act.Ends, double.MaxValue),
            IsGood = act.Wrong == "",
        };
    }
}
