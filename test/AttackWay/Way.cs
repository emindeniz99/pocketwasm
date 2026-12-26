// The way of an event from the server to the phone, with the classes of the sample and the script of tools/scripts/docs/programmer.md as they stand there: way FOLDER KNOWN. Works in the current folder.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using EventSample;
using UnityEngine;
using UnityEngine.Networking;
using WasmCore;
using Module = WasmCore.Module;

static class Way
{
    /// <summary>LiveEvent asks its object for the game.</summary>
    public static DemoGame Demo;
    public static byte[] Key;
    static string folder;
    static readonly Dictionary<string, byte[]> server = new Dictionary<string, byte[]>();
    const string address = "https://example.com/events/";

    static byte[] File_(string name)
    {
        return File.ReadAllBytes(Path.Combine(folder, name));
    }

    static object Private(object of, string method)
    {
        return of.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(of, null);
    }

    static T Field<T>(object of, string name)
    {
        return (T)of.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(of);
    }

    /// <summary>A phone that starts the game: what the player gets when they touch the first button, or why there was no event.</summary>
    static string Phone(bool signed, string eventName = "gift")
    {
        Demo = new DemoGame();
        Private(Demo, "Start");
        string[] had = Field<Owned>(Demo, "owned").bag;
        IEnumerator live = signed
            ? (IEnumerator)Private(new SignedEvent { eventName = eventName }, "Start")
            : (IEnumerator)Private(new LiveEvent { eventName = eventName }, "Start");
        try
        {
            while (live.MoveNext()) { }
        }
        catch (Exception e)
        {
            return e.GetType().Name + " comes out of the script";
        }
        if (Field<EventHost>(Demo, "host") == null)
            return "no event: " + Field<string>(Demo, "wrong");
        var window = Field<Action<int>>(Demo, "answer");
        if (window == null)
            return "no window";
        window(0);
        Private(Demo, "Update");
        Private(Demo, "OnDestroy");
        return string.Join(", ", Field<Owned>(Demo, "owned").bag.Skip(had.Length));
    }

    // A phone that has nothing of ours yet.
    static int phones;

    static void NewPhone()
    {
        string at = Path.GetFullPath("phone" + phones++);
        Directory.CreateDirectory(at);
        Application.persistentDataPath = at;
        // The sample keeps its folder and its texts in static fields, as one run of the app does.
        typeof(UnityGame).GetField("files", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, null);
        (
            (Dictionary<string, string>)
                typeof(UnityGame).GetField("texts", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null)
        ).Clear();
    }

    static string Try(Func<object> f)
    {
        try
        {
            return f() + "";
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message;
        }
    }

    static string Who(Module m)
    {
        return m == null ? "none" : new Instance(m).Call("who") + "";
    }

    static int Main(string[] a)
    {
        folder = Path.GetFullPath(a[0]);
        var t = new Tests(a[1], "way");
        Key = Convert.FromBase64String(File.ReadAllText(Path.Combine(folder, "key.txt")));
        UnityWebRequest.Server = url => server.TryGetValue(url, out byte[] file) ? file : null;
        foreach (string[] one in File.ReadAllLines(Path.Combine(folder, "node.txt")).Select(l => l.Split('\t')))
            t.Check(one[0], one[1] == "good", one[2]);
        Event(t);
        Kept(t);
        Device(t);
        Signed(t);
        return t.Done();
    }

    static string Json(string name)
    {
        return File.ReadAllText(Path.Combine(folder, name));
    }

    static byte[] Bytes(string text)
    {
        return System.Text.Encoding.UTF8.GetBytes(text);
    }

    static void Put(string json, string file, byte[] module)
    {
        server[address + "gift.json"] = Bytes(json);
        server[address + file] = module;
    }

    static void Event(Tests t)
    {
        // As the page has it: the SHA-256 of NAME.json.
        string json = Json("gift.json");
        Put(json, "gift.1.wasm", File_("gift.wasm"));
        NewPhone();
        t.Same("an event with its SHA-256", Phone(false), "5 gem");
        t.Same("the same phone again", Phone(false), "no window");
        NewPhone();
        byte[] other = File_("gift.wasm");
        other[other.Length - 1] ^= 1;
        Put(json, "gift.1.wasm", other);
        t.Same("a module that was changed on its way", Phone(false), "no event: ");

        // With a key, as "A key prevents that: signed modules" says of who can change NAME.json.
        string right = Json("gift.1.signed.json");
        Put(right, "gift.1.wasm", File_("gift.1.signed.wasm"));
        NewPhone();
        t.Same("a signed event", Phone(true), "5 gem");
        Put(right.Replace("\\\"count\\\":5", "\\\"count\\\":100"), "gift.1.wasm", File_("gift.1.signed.wasm"));
        NewPhone();
        string got = Phone(true);
        t.Check(
            "a key keeps what an event gives",
            got != "100 gem",
            "somebody changed NAME.json and not the signed module, and the player got " + got
        );

        // Last year's event, which was signed well then.
        string old = right
            .Replace("\"begins\": null", "\"begins\": \"2025-12-20T00:00:00Z\"")
            .Replace("\"ends\": null", "\"ends\": \"2025-12-27T00:00:00Z\"");
        Put(old, "gift.1.wasm", File_("gift.1.signed.wasm"));
        NewPhone();
        t.Same("an event that is over", Phone(true), "no event: not now");
        Put(old.Replace("2025-12-27", "2099-12-27"), "gift.1.wasm", File_("gift.1.signed.wasm"));
        NewPhone();
        got = Phone(true);
        t.Check(
            "a key keeps the time of an event",
            got != "5 gem",
            "with another end in NAME.json last year's event gives " + got + " again"
        );

        // The team takes a version back.
        NewPhone();
        Put(Json("gift.2.signed.json"), "gift.2.wasm", File_("gift.2.signed.wasm"));
        Phone(true);
        var loader = new Loader(Application.persistentDataPath, Signature.Of(Key));
        t.Same("version 2 is kept", Try(() => loader.Find("gift", 2).Name), "gift 2");
        t.Check("NAME.json goes back to version 1, with a key", loader.Find("gift", 1, 1) == null);
        byte[] first = File_("gift.1.signed.wasm");
        t.Same("version 1 is downloaded again", Try(() => loader.Keep("gift", 1, first, 1).Name), "gift 1");
        t.Same("and kept in the place of 2", Try(() => loader.Find("gift").Name), "gift 1");

        // No room on the device: a folder stands where the lock would, so nothing can be written.
        NewPhone();
        Put(json, "gift.1.wasm", File_("gift.wasm"));
        Directory.CreateDirectory(Path.Combine(Application.persistentDataPath, "gift.lock"));
        t.Same("an event on a phone that cannot keep the module", Phone(false), "5 gem");

        // What the page's script asks for.
        string live = File.ReadAllText(Path.Combine(folder, "LiveEvent.txt"));
        t.Check(
            "the script of the page has an end for a server that does not answer",
            live.Contains("timeout"),
            "UnityWebRequest waits for ever without a timeout; UnityGame has one"
        );
        t.Check(
            "the script of the page goes to no other server",
            live.Contains("redirectLimit"),
            "Unity follows 32 redirects, and UnityGame says 0 because another server is none that you chose"
        );
        t.Check(
            "the script of the page has a limit for the size",
            live.Contains("Length") || live.Contains("downloadedBytes") || live.Contains("DownloadHandlerScript"),
            "NAME.json and module come whole into the memory, whatever their size; UnityGame stops at a limit"
        );

        // NAME.json that is no event.
        foreach (
            string bad in new[]
            {
                "",
                "null",
                "[]",
                "{}",
                "{\"name\":\"../x\",\"version\":1}",
                "{\"name\":\"con\"}",
                json.Replace("\"startIs\": \"json\"", "\"startIs\": \"number\""),
                json.Replace("\"begins\": null", "\"begins\": \"soon\""),
            }
        )
        {
            NewPhone();
            Put(bad, "gift.1.wasm", File_("gift.wasm"));
            string end = Try(() => Phone(false));
            t.Check(
                "a NAME.json that is none: "
                    + (
                        bad.Length > 40
                            ? bad.Contains("soon")
                                ? "a date"
                                : "a number"
                            : bad
                    ),
                !end.Contains(" gem"),
                end
            );
        }
    }

    static void Kept(Tests t)
    {
        NewPhone();
        string at = Application.persistentDataPath;
        var signed = new Loader(at, Signature.Of(Key));
        signed.Keep("plugin", 2, File_("two.2.signed.wasm"));
        // A slow download of the older version ends after the newer one, or somebody plays the old file to the phone.
        signed.Keep("plugin", 1, File_("one.1.signed.wasm"));
        t.Same("an older file that comes later leaves the newer one", Who(signed.Find("plugin")), "2");
        signed.Keep("plugin", 2, File_("one.2.signed.wasm"));
        t.Same("another file of the same version takes its place", Who(signed.Find("plugin")), "1");
        // One that the game does not take, whatever number it has, is no newer one.
        KeptFile.Write(Directory.GetFiles(at)[0], 9, 2, File_("evil.wasm"));
        signed.Keep("plugin", 1, File_("one.1.signed.wasm"));
        t.Same("a file of somebody else with a higher number goes", Try(() => signed.Find("plugin").Name), "plugin 1");

        // Two files with one name and version, which one key signed: the second one is the repair.
        NewPhone();
        signed = new Loader(Application.persistentDataPath, Signature.Of(Key));
        signed.Keep("plugin", 1, File_("one.1.signed.wasm"));
        t.Same(
            "the check takes another file of the same version",
            Try(() => Signature.Of(Key)("plugin", 1, File_("two.1.signed.wasm"))),
            "True"
        );

        // Files of others.
        foreach (
            (string what, Func<object> f) in new (string, Func<object>)[]
            {
                ("another name", () => signed.Read("other", 1, File_("one.1.signed.wasm"))),
                ("another version", () => signed.Read("plugin", 2, File_("one.1.signed.wasm"))),
                ("no signature", () => signed.Read("plugin", 1, File_("one.wasm"))),
                ("more behind the signature", () =>
                    signed.Read("plugin", 1, File_("one.1.signed.wasm").Concat(new byte[] { 0, 1, 0 }).ToArray())
                ),
                ("a section before", () =>
                {
                    byte[] b = File_("one.1.signed.wasm");
                    return signed.Read(
                        "plugin",
                        1,
                        b.Take(8).Concat(new byte[] { 0, 1, 0 }).Concat(b.Skip(8)).ToArray()
                    );
                }),
            }
        )
            t.Check("refused: " + what, Try(f).StartsWith("WasmTrap"), Try(f));
        byte[] whole = File_("one.1.signed.wasm");
        int taken = 0;
        for (int i = 0; i < whole.Length * 8; i++)
        {
            byte[] b = (byte[])whole.Clone();
            b[i >> 3] ^= (byte)(1 << (i & 7));
            if (!Try(() => signed.Read("plugin", 1, b)).StartsWith("WasmTrap"))
                taken++;
        }
        t.Same("one bit of a signed file changed", taken, 0);
    }

    static void Device(Tests t)
    {
        // A player changes what is on their own phone, with the right sum and the mark of a file that was checked.
        NewPhone();
        string at = Application.persistentDataPath;
        void Swap(string name, byte[] file, int version)
        {
            for (int i = 0; i < 2; i++)
                File.Delete(at + "/" + name + "." + i);
            KeptFile.Write(at + "/" + name + ".0", version, 2, file);
        }
        var signed = new Loader(at, Signature.Of(Key));
        signed.Keep("plugin", 1, File_("one.1.signed.wasm"));
        Swap("plugin", File_("evil.wasm"), 1);
        t.Same("a kept module that the player changed, with a key", Who(signed.Find("plugin")), "none");
        Swap("plugin", File_("two.1.signed.wasm"), 9);
        t.Same("a kept module that says that it is newer", Who(signed.Find("plugin", 5)), "none");
        byte[] broken = File_("one.wasm");
        broken[broken.Length - 2] ^= 0x7F;
        var open = new Loader(at, null);
        Swap("plugin", broken, 1);
        string end = Try(() => Who(open.Find("plugin")));
        t.Check(
            "a wrong module with the mark of a good one does no harm",
            end.StartsWith("WasmTrap") || int.TryParse(end, out _),
            end
        );

        // A saved start of a signed module.
        var module = signed.Read("plugin", 1, File_("one.1.signed.wasm"));
        string state = at + "/start";
        new SavedStart(state, 1).Start(module, new Imports(), () => new Store(), i => { });
        Instance first = new Instance(module);
        first.Memory.WriteInt(16, 41);
        byte[] saved = first.Save();
        for (int i = 0; i < 2; i++)
            File.Delete(state + "." + i);
        KeptFile.Write(state + ".0", 1, 0, saved);
        long who = new SavedStart(state, 1).Start(module, new Imports(), () => new Store(), i => { }).Call("who");
        t.Note(
            "a signed module on a state that the player changed says "
                + who
                + " and not 1; SavedStart says so in its remarks"
        );
    }

    static void Signed(Tests t)
    {
        // What sign.mjs signed of strange modules: C# reads the name and the version that the team gave, or nothing.
        byte[] all = File_("tricky.bin");
        int right = 0,
            refused = 0;
        string wrong = "";
        FileCheck check = Signature.Of(Key);
        for (int at = 0; at < all.Length; )
        {
            int length = BitConverter.ToInt32(all, at);
            byte[] one = new byte[length];
            Array.Copy(all, at + 4, one, 0, length);
            at += 4 + length;
            string mine = Try(() => check("mine", 5, one));
            if (mine == "True")
                right++;
            else
                refused++;
            // Refused is good too. Signed for the team's name and version, it must not pass as anything else.
            int says = Signature.VersionOf(one);
            if (
                mine == "True" && says != 5
                || mine != "True" && says >= 0 && Try(() => check("evil", says, one)) == "True"
            )
                wrong = Convert.ToBase64String(one);
        }
        t.Check(
            "a stranger's module says no other name than the team's",
            wrong == "" && right > 500,
            right + " taken, " + refused + " refused, " + wrong
        );

        // What each start costs.
        byte[] large = File_("one.1.signed.wasm");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 20; i++)
            check("plugin", 1, large);
        t.Note("the check of a small file: " + clock.ElapsedMilliseconds / 20.0 + " ms");
    }
}
