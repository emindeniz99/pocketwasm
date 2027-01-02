// live OUT PUBLISH.mjs: a game with one plugin, shop, and what can go wrong with it. OUT has the modules of run.sh. Each start is a new scene; what stays is the folder of the app and PlayerPrefs, as on a phone.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using LiveGame;
using PocketWasm;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

static class Tests
{
    const string Address = "https://example.com/1/",
        Home = "https://example.com/plugins/failed";
    static int good,
        bad,
        number;
    static string top,
        tool,
        folder;
    static ShopPrices shop; // the class of docs/live-game.md
    static LivePlugins live;
    static readonly List<string> sent = new List<string>();

    static void Is(string what, object got, object wanted)
    {
        if (Equals(got + "", wanted + ""))
        {
            good++;
            return;
        }
        bad++;
        Console.WriteLine("WRONG " + what + "\n  got    " + got + "\n  wanted " + wanted);
    }

    static string Lines()
    {
        string all = string.Join(" | ", Debug.Lines).Replace(Address, "");
        Debug.Lines.Clear();
        return all;
    }

    // What the team does, and then the upload. A + is a blank inside of an argument.
    static string Publish(string words)
    {
        var start = new ProcessStartInfo("node") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string one in (tool + " " + folder + " " + words).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            start.ArgumentList.Add(one.Replace('+', ' '));
        using Process p = Process.Start(start);
        string said = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit();
        Upload();
        return said.Trim().Replace("\n", ", ");
    }

    static string New(int version, string module, string more = "--percent 100")
    {
        return Publish("shop " + version + " " + top + "/modules/" + module + ".wasm " + more);
    }

    // A plan from before the kit wrote what a file needs.
    static void Silent()
    {
        string file = Path.Combine(folder, "live.json");
        File.WriteAllText(
            file,
            System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(file), ",\\s*\"needs\": \\[[^\\]]*\\]", "")
        );
        Upload();
    }

    // Another list for the newest version.
    static void Wants(string list)
    {
        string text = File.ReadAllText(Path.Combine(folder, "live.json"));
        int at = text.IndexOf("\"needs\": [", StringComparison.Ordinal);
        Answer(text.Substring(0, at) + "\"needs\": [" + list + text.Substring(text.IndexOf(']', at)));
    }

    static void Upload()
    {
        UnityWebRequest.Server.Clear();
        UnityWebRequest.Server[Home] = new byte[0];
        if (Directory.Exists(folder))
            foreach (string f in Directory.GetFiles(folder))
                UnityWebRequest.Server[Address + Path.GetFileName(f)] = File.ReadAllBytes(f);
    }

    static void Answer(string text)
    {
        UnityWebRequest.Server[Address + "live.json"] = Encoding.UTF8.GetBytes(text);
    }

    // Another phone and an empty server.
    static void Fresh()
    {
        PlayerPrefs.All.Clear();
        foreach (string f in Directory.GetFiles("persistent"))
            File.Delete(f);
        foreach (string f in Directory.GetDirectories("persistent"))
            Directory.Delete(f, true);
        folder = Path.Combine(top, "live" + ++number);
        UnityWebRequest.IsDown = UnityWebRequest.Slow = PlayerPrefs.IsFull = false;
        Upload();
        Scene.Clear();
        Lines();
    }

    // The app starts. The one before is gone without a word, as when the system ends it.
    static void Begin(int frames = 8, string key = "", string comesWith = null)
    {
        Scene.Clear();
        Lines();
        typeof(WasmBehaviour).GetField("marks", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, "");
        live = new GameObject().AddComponent<LivePlugins>();
        live.Address = Address;
        live.Words = words;
        live.Reports = Home;
        live.PublicKey = key;
        live.ComesWith = comesWith == null ? null : new TextAsset { text = comesWith };
        shop = new GameObject().AddComponent<ShopPrices>();
        shop.Live = live;
        for (int i = 0; i < frames; i++)
            Scene.Frame();
        Take();
    }

    static void Take()
    {
        sent.AddRange(UnityWebRequest.Sent);
        UnityWebRequest.Sent.Clear();
    }

    static string Now()
    {
        return shop.Price(1) + "";
    }

    static string Start(int frames = 8)
    {
        Begin(frames);
        return Now();
    }

    // The first start hears of what is new, and the second one has it.
    static string Second()
    {
        Start();
        return Start();
    }

    static int Main(string[] a)
    {
        if (a[0] == "beginning")
        {
            File.WriteAllBytes(a[1], new ScriptHost().Add(new ScriptedGame()).Beginning());
            File.WriteAllBytes(a[2], new ScriptHost().Add(new Shop()).Beginning());
            return 0;
        }
        top = a[0];
        tool = a[1];
        Days();
        Server();
        Plugins();
        Parts();
        Phone();
        Reports();
        Keys();
        Tool();
        Needs();
        Happens();
        Words();
        Limits();
        Calls();
        ScriptCalls(File.ReadAllBytes(a[2]));
        AllScripts(a[2]);
        Texts();
        Scripts(a[2], a[3]);
        File.WriteAllLines(Path.Combine(top, "failed.txt"), sent);
        Console.WriteLine("live game: " + good + " right, " + bad + " wrong");
        return bad == 0 ? 0 : 1;
    }

    static string words = "";

    // One app breaks and the others do not, and a report says which.
    static void Words()
    {
        Fresh();
        int had = sent.Count;
        New(5, "better");
        Start();
        Is("version 5 is for all", Start(), "200");
        Is(
            "a version for one app",
            New(6, "good", "--only app-2.1 --percent 100"),
            "shop 6: 100 percent, only for phones with app-2.1. The others have version 5, shop 5: 100 percent"
        );
        Is("this app has it", Second(), "100");
        Application.version = "2.2";
        Is("and no more when the player updates the app", Start(), "200");
        Application.version = "2.1 beta";
        Is("a version is one word", Start(), "200");
        Application.version = "2.1";
        Is("it is no failure", PlayerPrefs.All.ContainsKey("live.failed") + " " + (sent.Count - had), "False 0");
        foreach (
            var (asked, own, price) in new[]
            {
                ("ios", "", "200"),
                ("other", "", "100"),
                ("app-2.1+other", "", "100"),
                ("app-2.1+ios", "", "200"),
                ("slow", "", "200"),
                ("slow", "tester slow", "100"),
                ("slow", "slower", "200"),
                ("tester+app-2.1", " slow  tester ", "100"),
            }
        )
        {
            Fresh();
            words = own;
            New(1, "better");
            New(2, "good", "--percent 100 --only " + asked);
            Start();
            Is("a version for " + asked + ", and the phone is " + own, Start(), price);
        }
        // A blank too many in the words of the game is none.
        Wants("\"\"");
        Start();
        Is("no word", Start(), "200");
        words = "";

        Fresh();
        New(1, "good", "--percent 10");
        New(2, "better", "--only slow+ios --percent 100");
        Is(
            "the other line gets its players",
            Publish("shop 1 --percent 50"),
            "shop 2: 100 percent, only for phones with slow and ios. The others have version 1, shop 1: 50 percent"
        );
        Is("no such line", Publish("shop 3 --percent 50").Contains("no version 3 of shop"), true);
        Is("a number alone", Publish("shop 1").Contains("--percent N"), true);
        Is("words for a version that is there", Publish("shop --only slow").Contains("a new version"), true);
        Is(
            "the next one is for all again",
            New(3, "best"),
            "shop 3: 100 percent, shop 2: 100 percent, only for phones with slow and ios. The others have version 1, shop 1: 50 percent"
        );
        Is("and then those lines go", New(4, "best"), "shop 4: 100 percent, shop 3: 100 percent");
        Fresh();
        Is(
            "nobody else has one",
            New(1, "good", "--only slow"),
            "shop 1: 1 percent, only for phones with slow. The others have no shop"
        );
    }

    // The app says 4 MB, and 5 million steps for a call. A start has 500 million. The plan of a later day may say something else.
    static void Limits()
    {
        foreach (
            var (module, more, price) in new[]
            {
                ("large", "", "100"),
                ("large", "--megabytes 5", "100"),
                ("large", "--megabytes 8", "6"),
                ("large", "--megabytes 8 --million-steps 0.001", "6"),
                ("busy", "", "9"),
                ("busy", "--million-steps-for-long-work 20", "9"),
                ("busy", "--million-steps-for-long-work 5.5", "100"),
                ("busy", "--million-steps-for-long-work no-limit", "9"),
                ("busy", "--million-steps 0.001", "9"),
                // 10: the price of the game, for the call was stopped.
                ("thinks", "", "10"),
                ("thinks", "--megabytes 64", "10"),
                ("thinks", "--million-steps 20", "11"),
                ("thinks", "--million-steps 5.5", "10"),
                ("thinks", "--million-steps no-limit", "11"),
                ("thinks", "--million-steps-for-long-work no-limit", "10"),
                ("light", "", "7"),
                ("light", "--megabytes 0 --million-steps 0 --million-steps-for-long-work 0", "7"),
                ("light", "--megabytes 1", "100"),
                ("light", "--million-steps-for-long-work 0.5", "100"),
                ("light", "--download-megabytes 0.00001", "100"),
                ("light", "--download-megabytes 1", "7"),
            }
        )
        {
            Fresh();
            New(1, "good");
            New(2, module, "--percent 100 " + more);
            Start();
            Is(module + " with " + more, Start(), price);
        }
        Fresh();
        Is(
            "publish says the limits",
            New(1, "good", "--megabytes 8 --million-steps 2.5 --only slow"),
            "shop 1: 1 percent, with 8 MB and 2.5 million steps, only for phones with slow. The others have no shop"
        );
        Is(
            "another limit",
            Publish("shop --megabytes 6"),
            "shop 1: 1 percent, with 6 MB and 2.5 million steps, only for phones with slow. The others have no shop"
        );
        New(2, "good", "--megabytes 3");
        Is(
            "all four",
            Publish("shop --million-steps 2 --download-megabytes 100.5 --timeout-seconds 900"),
            "shop 2: 1 percent, with 3 MB and 2 million steps and 100.5 MB to download and 900 seconds for the download, shop 1: 1 percent, with 6 MB and 2.5 million steps, only for phones with slow. The others have no shop"
        );
        Publish("shop --million-steps 0 --download-megabytes 0 --timeout-seconds 0");
        Is(
            "no limit",
            Publish("shop --million-steps no-limit --million-steps-for-long-work 900"),
            "shop 2: 1 percent, with 3 MB and no limit of steps and 900 million steps for long work, shop 1: 1 percent, with 6 MB and 2.5 million steps, only for phones with slow. The others have no shop"
        );
        Publish("shop --million-steps 0 --million-steps-for-long-work 0");
        Is(
            "that of a version",
            Publish("shop 1 --million-steps 9"),
            "shop 2: 1 percent, with 3 MB, shop 1: 1 percent, with 6 MB and 9 million steps, only for phones with slow. The others have no shop"
        );
        Is(
            "and those of the app again",
            Publish("shop --megabytes 0"),
            "shop 2: 1 percent, shop 1: 1 percent, with 6 MB and 9 million steps, only for phones with slow. The others have no shop"
        );
        Is(
            "no more than it says",
            File.ReadAllText(Path.Combine(folder, "live.json")).Split("MemoryMegabytes").Length,
            2
        );
        foreach (
            string no in new[]
            {
                "--megabytes 1.5",
                "--megabytes eight",
                "--megabytes=-1",
                "--million-steps=-1",
                "--million-steps many",
                "--folder-megabytes half",
                "--depth 0.5",
                "--requests-in-minute some",
                "--million-steps-for-long-work=-1",
                "--download-megabytes=-1",
                "--timeout-seconds 1.5",
            }
        )
            Is(no, Publish("shop " + no).Contains(" is a "), true);
        // Each number that an app has: what the team says arrives, and no limit is none. 0 takes it out again.
        const int none = int.MaxValue;
        foreach (
            var (option, what, said, usual, unlimited) in new (
                string,
                Func<WasmBehaviour, object>,
                string,
                object,
                object
            )[]
            {
                ("megabytes", x => x.MemoryMegabytes, "9 MB", 4, none),
                ("million-steps", x => x.MillionSteps, "9 million steps", 5, -1),
                (
                    "million-steps-for-long-work",
                    x => x.MillionStepsForLongWork,
                    "9 million steps for long work",
                    500,
                    -1
                ),
                ("download-megabytes", x => x.MaxDownloadMegabytes, "9 MB to download", 64, 1e12f),
                ("timeout-seconds", x => x.TimeoutSeconds, "9 seconds for the download", 300, 0),
                ("folder-megabytes", x => x.FolderMegabytes, "9 MB of files", 64, none),
                ("milliseconds-per-frame", x => x.MillisecondsPerFrame, "9 ms of a frame", 2, 1e12f),
                (
                    "start-milliseconds-per-frame",
                    x => x.StartMillisecondsPerFrame,
                    "9 ms of a frame for the start",
                    0,
                    0
                ),
                ("depth", x => x.Depth, "9 calls in each other", 8192, none),
                ("registers", x => x.Registers, "9 registers", 131072, none),
                ("lines-per-frame", x => x.LinesPerFrame, "9 lines in a frame", 100, none),
                ("requests-at-once", x => x.HttpRules.RequestsAtOnce, "9 requests at once", none, none),
                ("requests-in-minute", x => x.HttpRules.RequestsInMinute, "9 requests in a minute", none, none),
                ("request-seconds", x => x.HttpRules.Seconds, "9 seconds for a request", 30, (double)1e12f),
                ("bytes-sent", x => x.HttpRules.BytesSent, "9 bytes in a request", none, none),
                ("bytes-received", x => x.HttpRules.BytesReceived, "9 bytes in an answer", none, none),
                ("bytes-held", x => x.HttpRules.BytesHeld, "9 bytes that wait", 32000000, none),
                ("letters-in-url", x => x.HttpRules.LettersInUrl, "9 letters in an address", 2000, none),
                ("bytes-of-headers", x => x.HttpRules.BytesOfHeaders, "9 bytes of headers", 8000, none),
                ("sockets", x => x.Sockets.MaxSockets, "9 sockets", 32, none),
                ("socket-buffer", x => x.Sockets.MaxBuffer, "9 bytes in the buffer of a socket", 1 << 20, none),
            }
        )
        {
            Fresh();
            New(1, "good");
            string got = "";
            foreach (string number in new[] { "9", "no-limit", "0" })
            {
                string now = Publish("shop --" + option + " " + number);
                if (number == "9")
                    Is("publish says --" + option, now, "shop 1: 100 percent, with " + said);
                // The first start hears of it, and may not live with it: nine bytes are few.
                Begin();
                PlayerPrefs.All.Remove("live.failed");
                Begin(1);
                got += what(Scene.All.OfType<WasmBehaviour>().Last()) + " ";
            }
            Is("the phone has --" + option, got, "9 " + unlimited + " " + usual + " ");
        }
        Fresh();
        New(1, "good", "--percent 100 --folder-megabytes none --milliseconds-per-frame 0.5");
        Start();
        WasmBehaviour last = Scene.All.OfType<WasmBehaviour>().Last();
        Is("no folder at all", last.FolderMegabytes + " " + last.MillisecondsPerFrame, "0 0.5");
        // A plan of a later day, one that somebody wrote by hand, and one without limits.
        string plan = File.ReadAllText(Path.Combine(folder, "live.json"));
        foreach (
            string limits in new[] { "\"Tomorrow 5\"", "\"FolderMegabytes\"", "\"FolderMegabytes many\"", "\"\"", "" }
        )
        {
            Answer(
                System.Text.RegularExpressions.Regex.Replace(
                    plan,
                    "\"limits\": \\[[^\\]]*\\]",
                    "\"limits\": [" + limits + "]"
                )
            );
            Start();
            string price = Start();
            Is(
                "a limit that no app knows: " + limits,
                price + " " + Scene.All.OfType<WasmBehaviour>().Last().FolderMegabytes + Lines(),
                "100 64" + (limits.Contains("Tomorrow") ? "this app does not know the limit Tomorrow 5" : "")
            );
        }
        // How often the game asks.
        Fresh();
        New(1, "good");
        Is(
            "how often it asks",
            Publish("--look-again-seconds 20"),
            "the game asks again every 20 seconds, shop 1: 100 percent"
        );
        Start();
        Publish("shop --off");
        Scene.Clock += 15;
        for (int i = 0; i < 4; i++)
            Scene.Frame();
        Is("not before", Now(), "100");
        Scene.Clock += 6;
        for (int i = 0; i < 4; i++)
            Scene.Frame();
        Is("after 20 seconds", Now(), "10");
        Is("for all plugins", Publish("shop --look-again-seconds 20").Contains("leave out the name"), true);
        Is("no number", Publish("--look-again-seconds often").Contains("is a whole number"), true);
        Is("five minutes again", Publish("--look-again-seconds 0"), "shop 1: OFF");
        // The app says nothing about servers, so a plugin asks any. A list in the plan counts in place of that.
        foreach (
            var (more, hosts, said) in new[]
            {
                ("", "*", ""),
                ("--servers api.example.com", "api.example.com", ", with api.example.com to ask"),
                (
                    "--megabytes 3 --servers a.example:8443,http://b.example",
                    "a.example:8443 http://b.example",
                    ", with 3 MB and a.example:8443, http://b.example to ask"
                ),
                ("--servers none", "", ", with no server to ask"),
                ("--servers *", "*", ", with any server to ask"),
                ("--servers 0", "*", ""),
            }
        )
        {
            Fresh();
            Is("publish says " + more, New(1, "good", "--percent 100 " + more), "shop 1: 100 percent" + said);
            Start();
            WasmBehaviour plugin = Scene.All.OfType<WasmBehaviour>().Last();
            Is(
                "who may be asked with " + more,
                plugin.HttpRules.Hosts.Length + " " + string.Join(" ", plugin.HttpRules.Hosts),
                hosts.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length + " " + hosts
            );
        }
        Fresh();
        New(1, "good", "--percent 100 --million-steps-for-long-work no-limit");
        Start();
        Is("no limit for a start", Scene.All.OfType<WasmBehaviour>().Last().MillionStepsForLongWork, -1);
        foreach (string no in new[] { "api.example.com/a", "*.example.com", "ftp://a.example", "," })
            Is(no, Publish("shop --servers " + no).Contains("has names with blanks"), true);
        // Of the last download: that of the plan has 10.
        foreach (string more in new[] { "", "--timeout-seconds 900" })
        {
            Fresh();
            New(1, "good", "--percent 100 " + more);
            Start(2);
            Is("seconds for a download " + more, UnityWebRequest.LastTimeout, more == "" ? 300 : 900);
        }
    }

    // What the component tells a plugin by itself: docs/doors.md.
    static void Happens()
    {
        Fresh();
        New(1, "good");
        Start();
        New(2, "restless");
        Start();
        for (int i = 0; i < 2; i++)
        {
            Is("one that breaks when the app goes to the background", Start(), "12");
            Scene.Return(true);
            Scene.Return();
            for (int k = 0; k < 6; k++)
                Scene.Frame();
            Is("the version before takes its place", Now(), "100");
        }
        Is("and twice is enough", Start(), "100");
        Fresh();
        New(1, "polite");
        Is("a plugin with a last word", Start() + Lines(), "13");
        Publish("shop --off");
        Scene.Return();
        for (int k = 0; k < 6; k++)
            Scene.Frame();
        Is("it hears that it is switched off", Lines(), "shop.1.wasm: bye");
    }

    // Versions, and the switch.
    static void Days()
    {
        Fresh();
        New(1, "good");
        Is("version 1", Start() + Lines(), "100");
        New(2, "better");
        Is("version 2 waits for the next start", Start(), "100");
        Is("version 2", Start(), "200");
        Is("two lines are the way back", Publish(""), "shop 2: 100 percent, shop 1: 100 percent");
        UnityWebRequest.IsDown = true;
        Is(
            "without a server the same goes on",
            Start() + Lines(),
            "200Warning: live.json did not come, and what this phone knows goes on: Cannot connect to destination host"
        );
        UnityWebRequest.IsDown = false;
        Is("back", Publish("shop --back"), "shop 1: 100 percent");
        live.Look();
        for (int i = 0; i < 9; i++)
            Scene.Frame();
        Is("who plays has version 1", Now(), "100");
        Is("and who starts", Start(), "100");
        New(3, "best");
        Is("and then version 3", Second(), "300");

        // Off, for who plays now.
        Is("off", Publish("--off"), "ALL PLUGINS AND TEXTS ARE OFF, shop 3: 100 percent, shop 1: 100 percent");
        Is("who plays has it until the game looks", Now(), "300");
        live.Look();
        Scene.Frame();
        Is("and then not", Now(), "10");
        UnityWebRequest.IsDown = true;
        Is("off stays off without a server", Start(), "10");
        UnityWebRequest.IsDown = false;
        Publish("--on");
        // This start still knows the old word, and hears the new one. The next one has it.
        Start();
        Is("on again", Start(), "300");

        // One plugin, and by hand.
        Publish("shop --off");
        Start();
        Is("one plugin is off", Start(), "10");
        Publish("shop --on");
        Start();
        Answer("{\"off\":true}");
        Begin();
        Is("off by hand", Now(), "10");
        Is("and it stays", Start(), "10");
        // By itself, every five minutes and when the player comes back.
        Upload();
        Start();
        Start();
        Answer("{\"off\":true}");
        for (int i = 0; i < 40; i++)
            Scene.Frame();
        Is("not at once", Now(), "300");
        Scene.Clock += 301;
        Scene.Frame();
        Scene.Frame();
        Is("after five minutes", Now(), "10");
        Upload();
        Start();
        Start();
        Answer("{\"off\":true}");
        Scene.Return();
        Scene.Frame();
        Is("when the player comes back", Now(), "10");
    }

    // A server that is gone, slow, or answers with something else.
    static void Server()
    {
        Fresh();
        UnityWebRequest.IsDown = true;
        Is(
            "the first start of all without a network",
            Start() + Lines(),
            "10Warning: live.json did not come, and what this phone knows goes on: Cannot connect to destination host"
        );
        UnityWebRequest.IsDown = false;
        New(1, "good");
        Is("the next one with it", Start(), "100");
        foreach (
            string text in new[]
            {
                "<!DOCTYPE html><html>Sign in to this network</html>",
                "{\"error\":\"not found\"}",
                "",
                "{\"live\":1,\"plug",
                "null",
                "[]",
            }
        )
        {
            Answer(text);
            Is(
                "another answer: " + text,
                Start() + Lines(),
                "100Warning: live.json is no plan, and what this phone knows goes on"
            );
        }
        UnityWebRequest.Server[Address + "live.json"] = new byte[50000000];
        UnityWebRequest.Slow = true;
        Is(
            "an answer without an end",
            Start() + Lines(),
            "100Warning: live.json did not come, and what this phone knows goes on: the handler took no more"
        );
        UnityWebRequest.Slow = false;
        Is("a time for an answer", UnityWebRequest.LastTimeout + " " + UnityWebRequest.LastRedirects, "10 0");

        // The plan comes, and the file of the new version does not.
        New(2, "better");
        UnityWebRequest.Server.Remove(Address + "shop.2.wasm");
        Is(
            "the new file is not there yet",
            Start() + Lines(),
            "100" // the plan of before; this start hears of version 2
        );
        Is(
            "the one before goes on",
            Start() + Lines(),
            "100Error: WebAssembly: shop.2.wasm: could not load it: HTTP/1.1 404 Not Found: shop.2.wasm"
        );
        Upload();
        Is("and when it is there", Start(), "200");
        New(3, "best");
        byte[] whole = UnityWebRequest.Server[Address + "shop.3.wasm"];
        UnityWebRequest.Server[Address + "shop.3.wasm"] = whole.Take(60).ToArray();
        Start();
        Is(
            "half of a file",
            Start()
                + (
                    Lines().StartsWith("Error: WebAssembly: shop.3.wasm: could not load it from shop.3.wasm: ")
                        ? ""
                        : " another error"
                ),
            "200"
        );
        UnityWebRequest.Server[Address + "shop.3.wasm"] = Encoding.UTF8.GetBytes("<html>");
        Is(
            "a web page in its place",
            Start() + Lines(),
            "200Error: WebAssembly: shop.3.wasm: could not load it from shop.3.wasm: Lowest Version is 3, and the file does not say its version: node tools/sign.mjs about NAME VERSION IN.wasm OUT.wasm"
        );
        Upload();
        Is("none of that counts against version 3", Start(), "300");

        // What the app came with.
        Fresh();
        New(1, "good");
        string first = File.ReadAllText(Path.Combine(folder, "live.json"));
        UnityWebRequest.Server.Remove(Address + "live.json");
        Begin(comesWith: first);
        Is("a plan in the app, for the first start", Now(), "100");
    }

    // A plugin that ends, never ends, or takes all memory.
    static void Plugins()
    {
        foreach (
            (string module, string says) in new[]
            {
                ("traps", "could not call start: Trap: unreachable"),
                ("later", "could not call frame, which is not called any more: Trap: unreachable"),
                (
                    "forever",
                    "could not call start: Limit: out of fuel: more steps than Limits.Fuel, or than one of the two fields Million Steps of the component. Look for an endless loop, and raise the number if there is none."
                ),
                ("memory", "could not call start: Trap: unreachable, after Limits.Bytes allowed no more memory"),
                ("wants", "could not start it: Unlinkable: unknown import: game.gift."),
            }
        )
        {
            Fresh();
            New(1, "good");
            Start();
            New(2, module);
            Silent();
            Start();
            string one =
                Start() + (Lines().Contains("Error: WebAssembly: shop.2.wasm: " + says) ? " and says it" : " ?");
            string two =
                Start() + (Lines().Contains("Error: WebAssembly: shop.2.wasm: " + says) ? " and says it" : " ?");
            string three = Start() + Lines();
            Is(
                module + ", twice, and then no more",
                one + ", " + two + ", " + three,
                "100 and says it, 100 and says it, 100"
            );
            New(3, "best");
            Start();
            Is(module + ", repaired", Start(), "300");
        }
        // A player who has no version before gets it from the server, in the same start.
        Fresh();
        New(1, "good");
        New(2, "traps");
        Is("a new player, with a bad version 2", Start(), "100");
        // Nothing is left.
        Fresh();
        New(1, "traps");
        Is("no version before", Start() + " " + Start() + " " + Start(), "10 10 10");
        Is("and the third time it is not tried", Lines(), "");
        // A call of the game.
        Fresh();
        New(1, "good");
        New(2, "better");
        Start();
        Is("item 0 ends version 2", shop.Price(0) + " " + shop.Price(1), "10 10");
        Scene.Frame();
        Scene.Frame();
        Is("and version 1 takes its place in the same start", shop.Price(1), "100");
        // The app dies in the start of version 2, such as without memory on an old phone.
        Fresh();
        New(1, "good");
        Start();
        New(2, "better");
        Start();
        string mark =
            "persistent/trial-2" + Path.GetFileNameWithoutExtension(Directory.GetFiles("persistent", "wasm-shop-*")[0]);
        File.Create(mark).Dispose();
        Is("the app died: the version before", Start(), "100");
        Is(
            "and it is said",
            Lines()
                .Contains(
                    "Error: WebAssembly: shop.2.wasm: could not start it: version 2 ended the last time. The next start tries it again"
                ),
            true
        );
        File.Create(mark).Dispose();
        Start();
        Is("the second time", Start() + Lines(), "100");
    }

    // 1, 10 and 100 percent.
    static void Parts()
    {
        int one = 0,
            ten = 0;
        for (int i = 0; i < 100000; i++)
        {
            int part = LivePlan.PartOf("player" + i, "shop");
            one += part < 1 ? 1 : 0;
            ten += part < 10 ? 1 : 0;
        }
        Is("1 percent of 100,000 players", one > 900 && one < 1100, true);
        Is("10 percent", ten > 9700 && ten < 10300, true);
        Is(
            "another plugin has other players",
            Enumerable
                .Range(0, 100000)
                .Count(i => LivePlan.PartOf("player" + i, "shop") < 10 && LivePlan.PartOf("player" + i, "map") < 10)
                < 1300,
            true
        );
        // Fifty phones, and each keeps its part while it grows.
        Fresh();
        New(1, "good");
        New(2, "better", "--percent 10");
        var has = new List<bool>[3];
        var phones = Enumerable
            .Range(0, 50)
            .Select(i => new Dictionary<string, string> { ["live.player"] = "phone " + i })
            .ToArray();
        int step = 0;
        foreach (string percent in new[] { "10", "50", "100" })
        {
            Publish("shop --percent " + percent);
            has[step] = phones
                .Select(kept =>
                {
                    PlayerPrefs.All.Clear();
                    foreach (var x in kept)
                        PlayerPrefs.All[x.Key] = x.Value;
                    return Start() == "200";
                })
                .ToList();
            step++;
        }
        Is("who had it at 10 has it at 50", has[0].Zip(has[1], (x, y) => !x || y).All(x => x), true);
        Is(
            "some, more, all",
            has[0].Count(x => x) is > 0 and < 15 && has[1].Count(x => x) is > 15 and < 35 && has[2].All(x => x),
            true
        );
        // Without a name for the player a phone keeps its own.
        Fresh();
        New(1, "good");
        Start();
        string mine = PlayerPrefs.All["live.player"];
        Start();
        Is("a phone keeps its number", mine.Length == 32 && PlayerPrefs.All["live.player"] == mine, true);
    }

    // A full disk, and nonsense in what was kept.
    static void Phone()
    {
        Fresh();
        New(1, "good");
        Start();
        string kept = Path.GetFileNameWithoutExtension(Directory.GetFiles("persistent", "wasm-shop-*")[0]);
        Fresh();
        New(1, "good");
        foreach (string place in new[] { ".0", ".1" })
            Directory.CreateDirectory("persistent/" + kept + place);
        PlayerPrefs.IsFull = true;
        for (int i = 0; i < 2; i++)
        {
            string got = Start(),
                said = Lines();
            Is(
                "no room: it runs, and the next start loads it again",
                got
                    + said.Contains("Warning: live.plan: Could not store preference value")
                    + said.Contains(
                        "Warning: WebAssembly: shop.1.wasm: could not keep it on the device, so the next start loads it again: "
                    ),
                "100TrueTrue"
            );
        }
        Fresh();
        New(1, "good");
        Start();
        PlayerPrefs.All["live.plan"] = "nonsense";
        PlayerPrefs.All["live.failed"] = "nonsense  / //";
        PlayerPrefs.All["live.reports"] = "?";
        Start();
        Is("a player who changed what was kept", Start(), "100");
    }

    // What goes home.
    static void Reports()
    {
        Fresh();
        sent.Clear();
        New(1, "good");
        Start();
        New(2, "traps");
        Start();
        for (int i = 0; i < 4; i++)
            Start();
        Is("one for a version and a day", sent.Count, 1);
        Is(
            "what is in it",
            sent[0].Replace("\\u0022", "'"),
            "{\"name\":\"shop\",\"report\":\"error: Trap\\nline: shop.2.wasm:wasm-function[0]:0x3e\\n    at shop.2.wasm:wasm-function[0]:0x3e\",\"last\":\"\",\"app\":\"2.1\",\"phone\":\"motorola moto g play, Android OS 14\",\"version\":2}"
        );
        for (int v = 3; v < 8; v++)
        {
            New(v, "traps");
            Start();
            Start();
        }
        Is("three in a day", sent.Count, 3);
        PlayerPrefs.All["live.reports"] = "20200101 shop/2 shop/3 shop/4";
        New(8, "forever");
        Start();
        Start();
        Is(
            "and more the next day",
            sent.Count + (sent.Last().Contains("error: Limit, out of fuel") ? " with its words" : ""),
            "5 with its words"
        );
        // What the engine and the server said helps, and stays in.
        Is(
            "a file that is not there",
            LivePlan.Report(
                "WebAssembly: shop.2.wasm: could not load it: HTTP/1.1 404 Not Found: https://example.com/1/shop.2.wasm"
            ),
            "error: Load, HTTP/1.1 404 Not Found: https://example.com/1/shop.2.wasm"
        );
        Is(
            "an old app",
            LivePlan.Report(
                "WebAssembly: shop.2.wasm: could not start it: Unlinkable: unknown import: game.gift. Imports.Add has to give it as \":\""
            ),
            "error: Unlinkable, unknown import: game.gift. Imports.Add has to give it as \":\""
        );
        Is(
            "the app died",
            LivePlan.Report(
                "WebAssembly: shop.2.wasm: could not start it: version 2 ended the last time. The next start tries it again"
            ),
            "error: the app ended in this version"
        );
        // The names of players.
        Is(
            "a script that throws a name",
            LivePlan.Report(
                "WebAssembly: shop: could not end what the game does in Started: shop.js:2:8: TypeError: Ada\n    at open (shop.js:2:8)"
            ),
            "error: TypeError\nline: open (shop.js:2:8)\n    at open (shop.js:2:8)"
        );
        Is(
            "an exception of the game",
            LivePlan.Report(
                "WebAssembly: shop: could not call frame: System.ArgumentException: Ada\n  at Shop.Pay(String who)"
            ),
            "error: an error of the game"
        );
        Is(
            "a trap with words",
            LivePlan.Report("WebAssembly: shop: could not call frame: Trap: Ada has no gold"),
            "error: Trap"
        );
        Fresh();
        New(1, "good");
        Start();
        UnityWebRequest.IsDown = true;
        Is("a report without a network", shop.Price(0) + " " + shop.Price(1), "10 10");
        Scene.Frame();
        Is("nothing breaks", Now(), "10");
    }

    // Only what the key of the team signed.
    static void Keys()
    {
        string key = File.ReadAllText(Path.Combine(top, "key.txt"));
        Fresh();
        New(1, "good", "--percent 100 --key " + top + "/key.pem");
        Begin(key: key);
        Is("signed", Now(), "100");
        New(2, "better");
        Begin(key: key);
        Begin(key: key);
        Is(
            "not signed",
            Now() + Lines(),
            "100Error: WebAssembly: shop.2.wasm: could not load it from shop.2.wasm: Malformed: the module is not signed"
        );
    }

    // publish.mjs says no.
    static void Tool()
    {
        Fresh();
        Is("begins with 1 percent", New(1, "good", ""), "shop 1: 1 percent");
        New(1, "good", "");
        Is("a number once", New(1, "better").Contains("take the next number"), true);
        Is("no way back", Publish("shop --back").Contains("there is no version before"), true);
        Is("no such plugin", Publish("shpo --off"), "nothing is called shpo");
        Is("a percent", Publish("shop --percent 1000"), "--percent is a whole number from 0 to 100");
        Publish("shop --percent 100");
        New(2, "better", "--percent 10");
        Is(
            "a third one on top",
            New(3, "best", "--percent 1"),
            "shop 3: 1 percent, shop 2: 10 percent, shop 1: 100 percent"
        );
        // What it refuses leaves nothing behind, so the next try has the same number.
        string plan = Path.Combine(folder, "live.json"),
            before = File.ReadAllText(plan);
        File.WriteAllText(
            plan,
            before.Replace("\"plugins\": [", "\"note\": \"" + new string('x', 100000) + "\", \"plugins\": [")
        );
        Is("a plan that is too long", New(4, "best").Contains("a phone takes 100,000"), true);
        Is("leaves no file", File.Exists(Path.Combine(folder, "shop.4.wasm")), false);
        File.WriteAllText(plan, before);
        Publish("shop --back");
        Publish("shop --percent 100");
        Is("older ones go", New(4, "best", "--percent 1"), "shop 4: 1 percent, shop 2: 100 percent");
        File.WriteAllText(Path.Combine(folder, "live.json"), "{\"off\":true}");
        Is("not over what somebody wrote at night", Publish("shop --on").Contains("is not from here"), true);
    }

    // What a newer app gives.
    static Action<Imports> gives;
    static readonly List<WasmBehaviour> made = new List<WasmBehaviour>();
    static bool hasMake;

    sealed class Newer : MonoBehaviour
    {
        public WasmBehaviour Plugin;

        void Start()
        {
            live.Use(
                "shop",
                shop =>
                {
                    made.Add(shop);
                    Plugin = null;
                    shop.StartFunction = "start";
                    gives(shop.Imports);
                    if (hasMake)
                        shop.Make = (module, imports, store) =>
                            new Instance(module, imports.Add("game", "gift", ":", c => 0), store);
                    shop.Started += x => Plugin = x;
                },
                () => Plugin = null
            );
        }
    }

    // One start of an app with other functions: the price, how often it asked the server, and what it said.
    static string With(Action<Imports> functions)
    {
        gives = functions;
        made.Clear();
        Scene.Clear();
        UnityWebRequest.Asked = 0;
        live = new GameObject().AddComponent<LivePlugins>();
        live.Address = Address;
        live.Words = words;
        live.Reports = Home;
        live.Hidden = hides;
        Newer game = new GameObject().AddComponent<Newer>();
        for (int i = 0; i < 8; i++)
            Scene.Frame();
        Take();
        return (game.Plugin == null ? "none" : game.Plugin.Call("price", 1) + "")
            + ", asked "
            + UnityWebRequest.Asked
            + " "
            + Lines();
    }

    // A file that wants more than an app has is no failure there.
    static void Needs()
    {
        const string says =
            "shop.2.wasm wants \"game gift :\", which this app does not have: the version before runs, or none";
        Action<Imports> none = x => { },
            gift = x => x.Add("game", "gift", ":", c => 0),
            other = x => x.Add("game", "gift", "i:", c => 0);
        Fresh();
        int had = sent.Count;
        New(1, "good");
        Start();
        Is(
            "publish says who keeps what",
            New(2, "wants"),
            "shop 2: 100 percent. An app without game gift : has version 1, shop 1: 100 percent"
        );
        Start();
        for (int i = 0; i < 3; i++)
            Is("an app without the function, start " + i, With(none), "100, asked 1 " + says);
        Is(
            "it does not count as failed",
            PlayerPrefs.All.ContainsKey("live.failed") + " " + (sent.Count - had),
            "False 0"
        );
        // Unity destroys it at the end of the frame, and would call its Start before.
        Is("its component does not start", string.Join(" ", made.Select(x => x.enabled)), "False True");
        Is("the same with other types", With(other), "100, asked 1 " + says);
        Is("the player updates the app, and has it in the first start", With(gift), "5, asked 2 ");
        Is("with any types", With(x => x.Add("game", "gift", null, c => 0)), "5, asked 1 ");
        Is(
            "a game that says missing functions are no error gets the file",
            With(x => x.MissingFunctionsTrap = true).StartsWith("100, asked 2 Error: WebAssembly: shop.2.wasm: "),
            true
        );
        // Functions that come only when the module starts: nobody can say before that they are not there.
        PlayerPrefs.All.Remove("live.failed");
        hasMake = true;
        Is("a Make of the game", With(none), "5, asked 1 ");
        hasMake = false;

        // One file for both apps, for it asks before it calls.
        Fresh();
        had = sent.Count;
        New(1, "good");
        Is(
            "publish says what a file asks for, and every app can have it",
            New(2, "asks"),
            "shop 2 asks before it uses game gift, game [method]hero.fly: an app without can have it too, shop 2: 100 percent, shop 1: 100 percent"
        );
        With(none);
        Is("the old app, with the file that asks", With(none), "40, asked 1 ");
        Is("the new app, with the same file", With(gift), "50, asked 1 ");
        Is("one with a method more", With(x => x.Add("game", "[method]hero.fly", "i:", c => 0)), "51, asked 1 ");
        Is("no app reports it", sent.Count - had, 0);
        // It asks and does not look at the answer.
        New(3, "hasty");
        With(gift);
        Is("a file that calls all the same, in the new app", With(gift), "50, asked 2 ");
        string old = With(none);
        Is(
            "and in the old one, which goes back",
            old.Split(". A plugin")[0],
            "40, asked 2 Error: WebAssembly: shop.3.wasm: could not call start: Trap: nothing gives the function game.gift"
        );
        Is(
            "the team reads which function it was",
            System.Text.Json.JsonDocument.Parse(sent.Last()).RootElement.GetProperty("report").GetString().Split('\n')[
                0
            ],
            "error: Trap, nothing gives the function game.gift. A plugin can ask for it first"
        );
        // To ask for what gives a boss is enough, until an app has a boss that lacks something.
        Fresh();
        New(1, "good");
        Is(
            "a class that is new",
            New(2, "boss"),
            "shop 2 asks before it uses game boss: an app without can have it too, shop 2: 100 percent. An app that has the class without game [method]boss.hit i: has version 1, shop 1: 100 percent"
        );
        Action<Imports> boss = x =>
            x.Add("game", "boss", ":i", c => 7).Add("game", "[resource-drop]boss", "i:", c => 0);
        With(none);
        Is("an app without the class", With(none), "41, asked 1 ");
        Is(
            "an app whose boss cannot do it",
            With(boss),
            "100, asked 2 " + says.Replace("game gift :", "game [method]boss.hit i:")
        );
        Is(
            "an app that has all",
            With(x =>
            {
                boss(x);
                x.Add("game", "[method]boss.hit", "i:", c => 0);
            }),
            "60, asked 2 "
        );
        had = sent.Count;

        // Parts of the engine, and what a plan of later says.
        Fresh();
        New(1, "good");
        Is(
            "a file for threads",
            New(2, "threads"),
            "shop 2: 100 percent, only for phones with atomics. The others have version 1, shop 1: 100 percent"
        );
        With(none);
        Is("a part that the app does not have", With(none), "100, asked 1 " + says.Replace("game gift :", "atomics"));
        foreach (string word in new[] { "quantum", "game gift : often", "" })
        {
            Wants("\"" + word + "\"");
            With(none);
            Is("a word of later: " + word, With(gift), "100, asked 1 " + says.Replace("game gift :", word));
        }
        Answer(
            "{\"live\":1,\"later\":{\"a\":[1]},\"plugins\":[{\"name\":\"shop\",\"version\":1,\"file\":\"shop.1.wasm\",\"percent\":100,\"needs\":null,\"colour\":\"red\"}]}"
        );
        With(none);
        Is("fields of later, and no list", With(none), "100, asked 1 ");

        // Nothing below that an old app has.
        Fresh();
        New(1, "wants");
        Is("a new game in an old app", With(none), "none, asked 1 " + says.Replace("shop.2", "shop.1"));
        Is("and nothing counts", PlayerPrefs.All.ContainsKey("live.failed") + " " + (sent.Count - had), "False 0");
        New(2, "good", "--percent 0");
        New(3, "good");
        Is(
            "until a version comes for it",
            With(none) + "; " + With(none),
            "none, asked 1 " + says.Replace("shop.2", "shop.1") + "; 100, asked 2 "
        );

        // What stays in the plan.
        Fresh();
        foreach (
            (int number, string module, string all) in new[]
            {
                (1, "good", "shop 1: 100 percent"),
                (2, "wants", "shop 2: 100 percent. An app without game gift : has version 1, shop 1: 100 percent"),
                // 2 is for all who can have it, but not for the old app: 1 stays.
                (
                    3,
                    "wants",
                    "shop 3: 100 percent, shop 2: 100 percent. An app without game gift : has version 1, shop 1: 100 percent"
                ),
                (
                    4,
                    "wants",
                    "shop 4: 100 percent, shop 3: 100 percent. An app without game gift : has version 1, shop 1: 100 percent"
                ),
                (
                    5,
                    "good",
                    "shop 5: 100 percent, shop 4: 100 percent. An app without game gift : has version 1, shop 1: 100 percent"
                ),
                // 5 is for everybody.
                (6, "wants", "shop 6: 100 percent. An app without game gift : has version 5, shop 5: 100 percent"),
            }
        )
            Is("published: " + number, New(number, module), all);
        Is(
            "a damaged file does not get out",
            New(7, "damaged").Contains("magic header not detected")
                + " "
                + File.Exists(Path.Combine(folder, "shop.7.wasm")),
            "True False"
        );
        string file = Path.Combine(folder, "live.json"),
            text = File.ReadAllText(file);
        File.WriteAllText(
            file,
            text.Replace("\"live\": 1", "\"live\": 1, \"note\": \"" + new string('x', 100000) + "\"")
        );
        Is("a plan that no phone would read", Publish("shop --percent 50").Contains("a phone takes 100,000"), true);
    }

    static string Last(string report)
    {
        return System.Text.Json.JsonDocument.Parse(report).RootElement.GetProperty("last").GetString();
    }

    // What a plugin called before it broke, and nothing in it that says who plays.
    static void Calls()
    {
        Action<Imports> give = x =>
            x.Add("game", "pay", "il:i", c => c.Int(0) + 1)
                .Add("game", "place", "df:", c => 0)
                .Add("game", "log-in", "ii:i", c => 1)
                .Add("game", "refuses", "i:", c =>
                {
                    throw new ArgumentException("Ada");
                });
        Fresh();
        New(1, "pays");
        With(give);
        // Version 2 breaks, and the component goes back to version 1 by itself, whose calls are no part of it.
        New(2, "calls");
        With(give);
        With(give);
        string all = Last(sent.Last());
        Is(
            "the last ones",
            string.Join(" | ", all.Trim().Split('\n').Skip(18)),
            "game.pay 38 5 = 39 | game.pay 39 5 = 40 | game.pay -30 # = -29 | game.place 41 0.5 = done | game.log-in # 11 = 1 | game.refuses 7"
        );
        Is("so many", all.Trim().Split('\n').Length, 24);
        Is("no name", sent.Last().Contains("Ada"), false);
        hides = new[] { "game.logIn", "game.pay" };
        Fresh();
        New(1, "calls");
        With(give);
        Is(
            "what the team hides",
            string.Join(" | ", Last(sent.Last()).Trim().Split('\n').Skip(20)),
            "game.pay ? ? = ? | game.place 41 0.5 = done | game.log-in ? ? = ? | game.refuses 7"
        );
        hides = new string[0];
        // A file that did not come has called nothing.
        Fresh();
        New(1, "good");
        With(give);
        New(2, "calls");
        UnityWebRequest.Server.Remove(Address + "shop.2.wasm");
        With(give);
        With(give);
        Is("no calls of the version before", Last(sent.Last()), "");
        // No garbage while all goes well.
        var calls = new LastCalls();
        Imports imports = new Imports { MissingFunctionsTrap = true }
            .Add("game", "pay", "il:i", c => 1)
            .Add("game", "place", null, c => 0);
        imports.Each(calls.Each);
        var one = new Instance(
            new PocketWasm.Module(File.ReadAllBytes(Path.Combine(top, "modules/calls.wasm"))),
            imports
        );
        Function many = one.Function("many");
        many.Call();
        long before = GC.GetAllocatedBytesForCurrentThread();
        many.Call();
        Is("40 calls make no garbage", GC.GetAllocatedBytesForCurrentThread() - before < 40, true);
        try
        {
            one.Call("start");
        }
        catch (WasmTrap) { }
        Is("a function of any type", calls.ToString().Trim().Split('\n').Last(), "game.place = ...");
        Is("a long text ends", calls.ToString().Length < 1600, true);
        // A game that runs for weeks: behind 2,147,483,647 calls it goes on.
        System.Reflection.FieldInfo count = typeof(LastCalls).GetField(
            "count",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        );
        count.SetValue(calls, Convert.ChangeType(int.MaxValue - 5, count.FieldType));
        many.Call();
        string last = calls.ToString();
        many.Call();
        Is("the calls behind two billion", calls.ToString(), last);
    }

    // The scripts of a game as one plugin: the class of the page, and files that tools/started made.
    static void AllScripts(string quickjs)
    {
        GameScripts game = null;
        double price()
        {
            Begin(0);
            game = new GameObject().AddComponent<GameScripts>();
            game.Live = live;
            for (int i = 0; i < 12; i++)
                Scene.Frame();
            Take();
            return game.Price(10);
        }
        string word = File.ReadLines(Path.Combine(top, "started.txt")).First(x => x.StartsWith("for apps with "))[14..];
        string add(int version, string file, string more = "") =>
            Publish("scripts " + version + " " + file + " --percent 100 " + more);
        string made(string name) => Path.Combine(top, "modules", name + ".wasm");
        Fresh();
        Is("scripts, none yet", price(), 10.0);
        Is(
            "scripts for these members alone",
            add(1, made("double"), "--only " + word),
            "scripts 1: 100 percent, only for phones with " + word + ". The others have no scripts"
        );
        price();
        Is("scripts from a file that has started", price(), 20.0);
        add(2, made("triple"), "--only " + word);
        price();
        Is("the next version of the scripts", price(), 30.0);
        Is("what a script gave", game.Game.Gold, 105);
        // For a newer app. This one does not even download it.
        int reports = sent.Count;
        add(3, made("stranger"), "--only members-00000000");
        price();
        Is("scripts for another app", price(), 30.0);
        Is("they are no failure", sent.Count, reports);
        // Somebody forgot the word.
        add(4, made("stranger"));
        price();
        Is("scripts for other members, without the word", price(), 30.0);
        Is("a report of them", sent.Last().Contains("started for another version of the game"), true);
        // Below a version for all the tool keeps none, so a bad one is taken back before the next one.
        Publish("scripts --back");
        // A script that never ends, when the game calls it.
        add(5, made("endless"));
        price();
        Is("an endless script: the price of the game", price(), 10.0);
        for (int i = 0; i < 12; i++)
            Scene.Frame();
        Is("the version before takes over", game.Price(10), 30.0);
        Publish("scripts --back");
        Is(
            "an engine that has not started, and has no such script",
            add(6, quickjs).StartsWith("scripts 6: 100"),
            true
        );
        price();
        Is("the price of the game then", price(), 10.0);
        for (int i = 0; i < 12; i++)
            Scene.Frame();
        Is("and the version before again", game.Price(10), 30.0);
        Publish("scripts --off");
        price();
        Is("scripts, off", price(), 10.0);
    }

    // A game with a place for one text, and what it got.
    sealed class Reader : MonoBehaviour
    {
        public static readonly List<string> Got = new List<string>();
        public static Dictionary<string, string> Died;

        void Start()
        {
            live.UseText("prices", Use, () => Got.Add("none"));
        }

        static void Use(string text)
        {
            Got.Add(text);
            // Where a phone ends the app, no line of C# runs any more: what it has kept until now is all.
            if (text == "dies")
                Died = new Dictionary<string, string>(PlayerPrefs.OnDisk);
            if (text == "says")
                live.Failed("prices", new ArgumentException("Ada"));
            if (text == "throws")
                throw new ArgumentException("Ada");
        }
    }

    static void Frames(int count)
    {
        for (int i = 0; i < count; i++)
            Scene.Frame();
        Take();
    }

    // What the game got since somebody asked.
    static string Got()
    {
        string all = string.Join(",", Reader.Got);
        Reader.Got.Clear();
        return all;
    }

    // One start of the app.
    static string Read(int frames = 8, string key = "")
    {
        Begin(0, key);
        Reader.Got.Clear();
        new GameObject().AddComponent<Reader>();
        Frames(frames);
        return Got();
    }

    static string Text(int version, string text, string more = "--percent 100", string name = "prices.json")
    {
        string file = Path.Combine(top, name);
        File.WriteAllText(file, text);
        return Publish("prices " + version + " " + file + " " + more);
    }

    static string Failures()
    {
        return PlayerPrefs.All.TryGetValue("live.failed", out string all) ? all.Trim() : "";
    }

    // A text has all that a plugin has.
    static void Texts()
    {
        Fresh();
        Is("no text yet", Read(), "none");
        Is("the first text", Text(1, "one"), "prices 1: 100 percent");
        Is("the first start of all waits for the server", Read(), "one");
        UnityWebRequest.IsDown = true;
        Is("without a network", Read(), "one");
        UnityWebRequest.IsDown = false;
        Text(2, "two");
        Read(0);
        Frames(8);
        Is("version 2 waits for the next start", Got(), "one");
        Is("and is there", Read(), "two");
        Publish("prices --back");
        live.Look();
        Frames(4);
        Is("back, for who plays", Got(), "one");
        Publish("prices --off");
        live.Look();
        Frames(4);
        Is("off, for who plays", Got(), "none");
        live.Look();
        Frames(4);
        Is("it is said once", Got(), "");
        UnityWebRequest.IsDown = true;
        Is("off stays off", Read(), "none");
        UnityWebRequest.IsDown = false;
        Publish("prices --on");
        Read();
        Is("on again", Read(), "one");
        Answer("{\"off\":true}");
        live.Look();
        Frames(4);
        Is("all off by hand", Got(), "none");
        // What the plan does not name any more goes from the phone.
        Upload();
        Text(3, "three");
        Read();
        Read();
        Text(4, "four");
        Read();
        Read();
        Is(
            "what the phone keeps",
            string.Join(" ", Directory.GetFiles("persistent").Select(Path.GetFileName).OrderBy(x => x)),
            "live-prices.3 live-prices.4"
        );

        // Ten percent: a player who is among them and one who is not.
        Text(5, "five", "--percent 10");
        string[] players = Enumerable.Range(0, 2000).Select(i => "player " + i).ToArray();
        string few = players.First(x => LivePlan.PartOf(x, "prices") == 9),
            others = players.First(x => LivePlan.PartOf(x, "prices") == 10);
        foreach (var (player, wanted) in new[] { (few, "five"), (others, "four") })
        {
            PlayerPrefs.All["live.player"] = player;
            Read();
            Is("some percent: " + player, Read(), wanted);
        }

        // A version that throws, one that says it failed while it starts, and one in which the app ends.
        foreach (string bad in new[] { "throws", "says" })
        {
            Fresh();
            sent.Clear();
            Text(1, "one");
            Read();
            Read();
            Text(2, bad);
            Read();
            Is(bad + ", the first time", Read(), bad + ",one");
            Is(
                "the Console says it, and where",
                Lines().StartsWith("Error: prices.2.json: System.ArgumentException: Ada\n   at Tests.Reader.Use")
                    || bad == "says",
                true
            );
            Is("it is not kept", File.Exists("persistent/live-prices.2"), false);
            Is(bad + ", the second time", Read(), bad + ",one");
            Is("and no more", Read(), "one");
            UnityWebRequest.IsDown = true;
            Is("without a network too", Read(), "one");
            UnityWebRequest.IsDown = false;
            Is(
                "one report, without a name",
                sent.Count
                    + " "
                    + sent[0].Contains("\"report\":\"error: an error of the game\"")
                    + sent[0].Contains("Ada"),
                "1 TrueFalse"
            );
            Text(3, "three");
            Read();
            Is(bad + ", repaired", Read(), "three");
        }
        Fresh();
        Text(1, "one");
        Read();
        Read();
        Text(2, "dies");
        Read();
        for (int i = 0; i < 2; i++)
        {
            Read();
            PlayerPrefs.All.Clear();
            foreach (var x in Reader.Died)
                PlayerPrefs.All[x.Key] = x.Value;
            File.Delete("persistent/live-prices.2");
            Is("the app ended in version 2", Read(), "one");
            Is(
                "the Console says that",
                Lines(),
                "Error: prices.2.json: version 2 ended the last time. The next start tries it again"
            );
        }
        Is("the app ended twice", Read() + " " + Failures(), "one prices/2 prices/2");
        Is("a report of it", sent.Last().Contains("the app ended in this version"), true);

        // Half a file has no error on iPhones with Unity up to 6000.4, and can be a whole script.
        Fresh();
        Text(1, "one");
        Read();
        Read();
        const string script = "let a = 1\na = 2\n";
        Text(2, script, name: "prices.js.txt");
        Is(
            "another kind of file under this name does not get out",
            File.Exists(Path.Combine(folder, "prices.2.js")),
            false
        );
        Fresh();
        Text(1, "let a = 0", name: "prices.js");
        Read();
        Read();
        Text(2, script, name: "prices.js.txt");
        string at = Address + "prices.2.js";
        byte[] whole = UnityWebRequest.Server[at];
        Read();
        for (int length = 0; length < whole.Length; length++)
        {
            UnityWebRequest.Server[at] = whole.Take(length).ToArray();
            Is("cut off at " + length, Read(), "let a = 0");
        }
        Is(
            "it says so",
            Lines(),
            "Error: prices.2.js: could not load it: its 15 bytes are not the 16 that live.json names"
        );
        Is(
            "the team hears of it",
            sent.Last().Contains("error: Load, its 0 bytes are not the 16 that live.json names"),
            true
        );
        UnityWebRequest.Server[at] = Encoding.UTF8.GetBytes(script.Replace('2', '3'));
        Is("another file with the same name and length", Read(), "let a = 0");
        UnityWebRequest.Server[at] = Encoding.UTF8.GetBytes(script + "\n");
        Is(
            "a longer one",
            Read() + Lines(),
            "let a = 0Error: prices.2.js: could not load it: the handler took no more"
        );
        UnityWebRequest.Server.Remove(at);
        Is("none", Read(), "let a = 0");
        Is("nothing of that counts against version 2", Failures(), "");
        Upload();
        Is("the right one", Read(), script);
        UnityWebRequest.Server[at] = Encoding.UTF8.GetBytes(script.Replace('2', '3'));
        Is("who has it does not ask again", Read(), script);
        File.WriteAllText("persistent/live-prices.2", "let a = 9");
        Is("somebody changed it on the phone", Read(), "let a = 0");
        Upload();
        Is("it comes again", Read(), script);
        // Somebody takes the file away by hand and publishes the same number once more.
        Publish("prices --back");
        File.Delete(Path.Combine(folder, "prices.2.js"));
        Text(2, "let a = 5", name: "prices.js");
        Read();
        Is("the same number with another text", Read(), "let a = 5");

        // The file is on its way while the game looks at the plan again.
        Fresh();
        Text(1, "one");
        Read();
        Text(2, "two");
        Read();
        UnityWebRequest.Asked = 0;
        UnityWebRequest.IsSilent = true;
        Is("on its way", Read(), "");
        UnityWebRequest.IsSilent = false;
        Frames(4);
        Is("it comes once", Got() + " " + UnityWebRequest.Asked, "two 2");
        File.Delete("persistent/live-prices.2");
        Publish("prices --off");
        UnityWebRequest.IsSilent = true;
        Read();
        UnityWebRequest.IsSilent = false;
        Frames(4);
        Is("the plan says off, and then the file is there", Got(), "none");

        // Unity asks no server over http. Nobody waits for an answer then.
        Fresh();
        Text(1, "\uFEFFone");
        Read();
        Is("without the mark at the front of a file", Read(), "one");
        File.Delete("persistent/live-prices.1");
        Begin(0);
        live.Address = Address.Replace("https", "http");
        // As from an Awake, in front of the kit's own Start.
        live.UseText("prices", Reader.Got.Add, () => Reader.Got.Add("none"));
        Reader.Got.Clear();
        Frames(4);
        Is(
            "an address with http",
            Got() + Lines(),
            "noneWarning: live.json did not come, and what this phone knows goes on: Insecure connection not allowed | Error: prices.1.json: could not load it: Insecure connection not allowed"
        );

        // A phone without room.
        Fresh();
        Text(1, "one");
        Directory.CreateDirectory("persistent/live-prices.1");
        Read();
        string got = Read();
        Is(
            "no room for the text",
            got + Lines().StartsWith("Warning: prices.1.json: could not keep it, so the next start loads it again: "),
            "oneTrue"
        );

        // Apps and plans of other ages. An app that does not ask for the text has its plugin as before.
        Fresh();
        New(1, "good");
        Text(1, "one");
        Start();
        UnityWebRequest.Asked = 0;
        Is("an app that knows nothing of the text", Start() + " " + UnityWebRequest.Asked + Lines(), "100 1");
        foreach (
            string line in new[]
            {
                "{\"name\":\"shop\",\"version\":1,\"file\":\"shop.1.wasm\",\"percent\":100}",
                "{\"name\":\"prices\",\"version\":1,\"file\":\"prices.1.json\",\"percent\":100}",
                "{\"name\":\"prices\",\"version\":1,\"file\":\"prices.1.json\",\"percent\":100,\"bytes\":3,\"sha256\":null,\"signature\":null,\"needs\":null}",
            }
        )
        {
            PlayerPrefs.All.Clear();
            Answer("{\"live\":1,\"plugins\":[" + line + "]}");
            Read();
            Is("a plan that says nothing of this text: " + line, Read(), "none");
        }
        foreach (
            var (app, asks, wanted) in new[]
            {
                ("2.1", "from-2.1", "two"),
                ("2.1", "from-2", "two"),
                ("2.1", "from-2.1.0", "two"),
                ("2.1", "from-2.1.1", "one"),
                ("2.1", "from-2.2", "one"),
                ("2.1", "from-3", "one"),
                ("2.10", "from-2.9", "two"),
                ("2.9", "from-2.10", "one"),
                ("2.1 beta", "from-2.1", "two"),
                ("2.1.7.4", "from-2.1.7.5", "one"),
                ("three", "from-1", "one"),
                ("2.1", "app-2.1+other", "two"),
                ("2.1", "slow", "one"),
            }
        )
        {
            Fresh();
            Application.version = app;
            Text(1, "one");
            Text(2, "two", "--percent 100 --only " + asks);
            Read();
            Is(
                "app " + app + ", and the text wants " + asks,
                Read() + Failures() + (Lines().Contains(" wants ") ? " passed over" : ""),
                wanted + (wanted == "one" ? " passed over" : "")
            );
        }
        Application.version = "2.1";
        Is(
            "publish says who has it",
            Publish("").Replace("slow", "from-2.1"),
            "prices 2: 100 percent, only for phones with from-2.1. The others have version 1, prices 1: 100 percent"
        );

        // With a key in the app. A signature is for one name, one version and one text.
        string key = File.ReadAllText(Path.Combine(top, "key.txt")),
            signs = "--percent 100 --key " + top + "/key.pem";
        Fresh();
        Text(1, "one", signs);
        Read(key: key);
        Is("signed", Read(key: key), "one");
        Text(2, "two");
        Read(key: key);
        Is("not signed", Read(key: key), "one");
        Is(
            "the Console says why",
            Lines(),
            "Error: prices.2.json: could not load it: the key of this app did not sign it, or the app lacks the tick Signed modules"
        );
        Publish("prices --back");
        Text(3, "three", signs);
        string plan = File.ReadAllText(Path.Combine(folder, "live.json"));
        foreach (
            var (what, changed) in new[]
            {
                ("another version", plan.Replace("\"version\": 3", "\"version\": 4")),
                (
                    "the signature of another text",
                    plan.Replace("prices.1.json", "prices.3.json").Replace("\"version\": 3", "\"version\": 1")
                ),
                (
                    "no Base64",
                    System.Text.RegularExpressions.Regex.Replace(plan, "\"signature\": \"..", "\"signature\": \"??")
                ),
            }
        )
        {
            Is(what + " is another plan", changed == plan, false);
            Answer(changed);
            Read(key: key);
            Is("with " + what, Read(key: key).Contains("three"), false);
        }
        Answer(plan);
        Read(key: key);
        Is("as it was signed", Read(key: key), "three");

        // publish.mjs says no.
        Fresh();
        Is("an empty text", Text(1, " \n").EndsWith("is empty"), true);
        File.WriteAllBytes(Path.Combine(top, "latin.json"), new byte[] { 0x22, 0xe4, 0x22 });
        Is("another alphabet", Publish("prices 1 " + top + "/latin.json").EndsWith("is no text in UTF-8"), true);
        Is("a limit", Text(1, "one", "--megabytes 8").StartsWith("a text has no limits"), true);
        Is("a name", Publish("Prices 1 " + top + "/prices.json"), "a name has small letters, digits and -");
        Is("a word that nobody has", Text(1, "one", "--only from-next").Contains("from-2.1"), true);
        Is("nothing is left of it", Directory.Exists(folder), false);
        Text(1, "one");
        Is("a limit later", Publish("prices --megabytes 8").StartsWith("a text has no limits"), true);
        Is("the same number", Text(1, "two").Contains("take the next number"), true);
        Is(
            "a plugin under this name",
            Publish("prices 2 " + top + "/modules/good.wasm").Contains("take another name"),
            true
        );
        New(1, "good");
        Is(
            "a text under that of a plugin",
            Publish("shop 2 " + top + "/prices.json").Contains("take another name"),
            true
        );
        File.WriteAllText(Path.Combine(top, "wrong.ts"), "enum Kind { sword }");
        Is("more than a type", Publish("other 1 " + top + "/wrong.ts").Contains("wrong.ts:1:1: "), true);
    }

    // A script from the page, as its team writes it, in an app that knows the name "prices" and nothing else of it: the class of the page, and the engine of the package.
    static void Scripts(string quickjs, string lua)
    {
        PriceScript game = null;
        double price(string engine = null)
        {
            Begin(0);
            game = new GameObject().AddComponent<PriceScript>();
            game.Live = live;
            game.Engine = ScriptableObject.CreateInstance<WasmFile>();
            typeof(WasmFile)
                .GetField("bytes", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(game.Engine, File.ReadAllBytes(engine ?? quickjs));
            Frames(8);
            return game.Price("sword", 100);
        }
        string page = Path.Combine(top, "page");
        Fresh();
        Is("no script yet", price(), 100.0);
        Is("a script in TypeScript", Publish("prices 1 " + page + "/prices.ts --percent 100"), "prices 1: 100 percent");
        Is("it is JavaScript on the server", File.ReadAllText(folder + "/prices.1.js").Contains(": string"), false);
        price();
        Is("the script", price() + " " + game.Price("shield", 100), "50 100");
        game.Player.Level = 5;
        Is("it asks the game", game.Price("sword", 100), 100.0);
        // Its first line throws, and the name of a player is in it.
        sent.Clear();
        PlayerPrefs.All.Remove("live.reports");
        Text(2, "const a: number = 1\nthrow new TypeError('Limit: Ada')", name: "prices.ts");
        price();
        Is("a script that throws at its start", price(), 50.0);
        Is(
            "what the team reads",
            sent.Last().Split("\"last\"")[0],
            "{\"name\":\"prices\",\"report\":\"error: TypeError\\nline: <eval> (prices:2:11)\\n    at <eval> (prices:2:11)\","
        );
        Is(
            "the Console has all of it",
            Lines().StartsWith("Error: prices.2.js: prices:2:11: TypeError: Limit: Ada"),
            true
        );
        price();
        price();
        Is("twice is enough", Failures() + Lines(), "prices/2 prices/2");
        // The tenth call.
        Publish("prices --back");
        Text(
            3,
            "let calls = 0\nfunction price() { if (++calls == 10) throw new Error('Ada'); return 3 }",
            name: "prices.js"
        );
        price();
        Is("a script that throws in its tenth call", price(), 3.0);
        string nine = "";
        for (int i = 0; i < 9; i++)
            nine += game.Price("sword", 100) + " ";
        Is("the price of the game for a moment", nine, "3 3 3 3 3 3 3 3 100 ");
        Scene.Frame();
        Is("the version before", game.Price("sword", 100), 50.0);
        Is("one failure", Failures(), "prices/2 prices/2 prices/3");
        // An endless one, and one that fails behind an await.
        Publish("prices --back");
        PlayerPrefs.All.Remove("live.reports");
        Text(4, "function price() { for (;;); }", name: "prices.js");
        price();
        Is("an endless script", price(), 100.0);
        Frames(1);
        Is("the version before it", game.Price("sword", 100), 50.0);
        Is("the report says what it was", sent.Last().Contains("\"report\":\"error: Limit, out of fuel"), true);
        Publish("prices --back");
        Text(5, "async function later() { await null; throw new RangeError('Ada') }\nlater()", name: "prices.js");
        price();
        Is("a mistake behind an await", price(), 50.0);
        Is(
            "its report",
            sent.Last().Contains("error: RangeError") + " " + sent.Any(x => x.Contains("Ada")),
            "True False"
        );
        Publish("prices --back");
        // A mistake that the engine finds before it runs a line.
        Text(6, "function price( { return 1 }", name: "prices.js");
        price();
        Is("no script at all", price(), 50.0);
        Is("the report has the place", sent.Last().Contains("error: SyntaxError\\nline: prices:1:28\\n"), true);

        Fresh();
        Publish("prices 1 " + page + "/prices.lua --percent 100");
        price(lua);
        Is("the same in Lua", price(lua) + " " + game.Price("shield", 100), "50 100");
        Text(2, "function price(item, usual)\n  error('Limit: Ada')\nend", name: "prices.lua");
        price(lua);
        PlayerPrefs.All.Remove("live.reports");
        Is("a mistake in Lua", price(lua), 100.0);
        Frames(1);
        Is("the version before in Lua", game.Price("sword", 100), 50.0);
        Is(
            "the report of Lua",
            sent.Last()
                .Contains(
                    "\"error: Error\\nline: prices:2: in function 'price'\\n    at prices:2: in function 'price'\""
                ),
            true
        );
    }

    static string[] hides = new string[0];

    // The same for scripts, whose calls all go through one function of the engine.
    static void ScriptCalls(byte[] quickjs)
    {
        var calls = new LastCalls("shop.login");
        var scripts = new ScriptHost().Add(new Shop());
        Imports imports = scripts.AddTo(new Imports());
        imports.Each(calls.Each);
        var engine = new Instance(new PocketWasm.Module(quickjs), imports);
        engine.Call("_initialize");
        scripts.Start(engine);
        try
        {
            scripts.Run(
                "const a = shop.find('Ada Lovelace'); a.heal(5); a.hp; shop.login('Ada', 7); shop.best([1, 2], 3); shop.sure(true, null, 0.51239, 2n ** 60n); shop.pay(-1); ",
                "s"
            );
        }
        catch (ScriptError) { }
        Is(
            "a script",
            calls.ToString().Trim().Replace("\n", " | "),
            "shop.find text:12 = ... | Hero.heal 5 = 15 | Hero.hp = 15 | shop.login ? ? = ? | shop.best ... = 2 | shop.sure 1 null 0.512 # = 1 | shop.pay -1 = error"
        );
        scripts.Run("for (let i = 0; i < 100; i++) shop.sure(false, null, 0, 0)", "s");
        Is("only the last of many", calls.ToString().Trim().Split('\n').Length, 24);
    }
}

[Guest]
public sealed partial class Hero
{
    public int Hp { get; private set; } = 10;

    public int Heal(int points) => Hp += points;
}

[Guest("shop")]
public sealed partial class Shop
{
    public Hero Find(string name) => new Hero();

    public bool Login(string name, int code) => true;

    public int Best(int[] prices, int more) => prices.Length;

    public bool Sure(bool a, int? b, double c, long d) => true;

    public void Pay(int price) => throw new ArgumentException("Ada has no gold");
}
