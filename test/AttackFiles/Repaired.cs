// What the repairs of 2026-12-27 promise, looked at from beside.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;

static partial class Program
{
    // The same module with another digit in its sign: a files.wasm of later.
    static void ToLater(string file, int from)
    {
        byte[] b = File.ReadAllBytes(file);
        if (BitConverter.ToInt32(b, from) != 0x31534657)
            throw new Exception("no list at " + from);
        b[from + 3] = (byte)'2';
        File.WriteAllBytes(file, b);
    }

    static string Print(string at)
    {
        return string.Join(
            " ",
            Directory
                .GetFiles(at)
                .OrderBy(x => x, StringComparer.Ordinal)
                .Select(x =>
                    Path.GetFileName(x)
                    + ":"
                    + Convert
                        .ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(x)))
                        .Substring(0, 12)
                )
        );
    }

    static void Repaired()
    {
        // Two versions of the game by turns: whatever the old one is asked for, it changes nothing.
        foreach (
            string how in new[]
            {
                "both lists",
                "the first list only",
                "the second list only",
                "a change behind a list",
                "all, and files.0 of a later cover",
            }
        )
            Test("repaired/a later form in " + how, () =>
            {
                string at = New();
                var s = For(at);
                for (int i = 0; i < 3; i++)
                    s.WriteFile("save" + i, Many(5000, 'a'));
                s.Close();
                string one = Path.Combine(at, "files.1"),
                    two = Path.Combine(at, "files.2");
                if (how != "the second list only" && how != "a change behind a list")
                    ToLater(one, 0);
                if (how != "the first list only" && how != "a change behind a list")
                    ToLater(two, 0);
                if (how.StartsWith("a change", StringComparison.Ordinal))
                    ToLater(
                        File.ReadAllBytes(one).Length > 8192
                        && BitConverter.ToInt32(File.ReadAllBytes(one), 4096) == 0x31534657
                            ? one
                            : two,
                        4096
                    );
                if (how.StartsWith("all", StringComparison.Ordinal))
                    ToLater(Path.Combine(at, "files.0"), 0);
                string before = Print(at);
                string said = "";
                for (int start = 0; start < 2; start++)
                {
                    var app = new App(s);
                    said +=
                        End(() => s.FileNames())
                        + " "
                        + End(() => s.ReadFile("save0"))
                        + " "
                        + End(() => s.WriteFile("save0", T("x")))
                        + " "
                        + app.Open("new", Create | Writes)
                        + " "
                        + app.Change(0, "save0")
                        + " "
                        + app["size", 4, -2]
                        + " "
                        + End(s.Flush)
                        + " "
                        + End(() => Services.End(app.Instance.Store))
                        + " "
                        + End(s.Close)
                        + "; ";
                }
                return Print(at) != before ? "the files changed: " + said + Print(at) + " before " + before
                    : said.StartsWith("IOException IOException IOException -", StringComparison.Ordinal) ? null
                    : said;
            });
        // The names of all three stay, and only the digit in the middle of an upgrade counts.
        Test("repaired/files put aside, the battery, and a folder", () =>
        {
            var flash = new Flash();
            var box = new Box(system, flash);
            for (int i = 0; i < 12; i++)
                box.Put("s" + i, Many(5000, 'a'));
            box[".flush", 0].ToString();
            foreach (int i in new[] { 1, 2 })
                flash.Parts[i].Write(20, new byte[] { 9, 9, 9, 9 });
            foreach (Part one in flash.Parts)
                one.Flush();
            new Box(system, flash)[".start", 0].ToString();
            // The emptied lists are on the disk, files.0 is not yet.
            var dead = new Flash();
            for (int i = 0; i < 6; i++)
                dead.Parts[i] = flash.Parts[i].Dead(new Random(1), i == 0 ? 0 : 1);
            box = new Box(system, dead);
            if (box.Change(1, "folder") != 0 || box.Put("empty", T("")) != 0)
                return "a change is refused";
            for (int s = 0; s < 30; s++)
                if (!new Box(system, dead.Dead(new Random(s))).All().ContainsKey("folder"))
                    return "the battery dies once more, and the folder is gone";
            box[".end", 0].ToString();
            string names = string.Join(" ", new Box(system, dead).All().Keys);
            return names == "empty folder"
                ? null
                : "a folder and an empty file were made and the app closed; the next start finds '" + names + "'";
        });
        // The start without a list empties files.0. It ends, or is refused, at each change, and the one after it too: what was confirmed is there.
        foreach (bool damaged in new[] { true, false })
        foreach (char what in "khafel")
            Test("repaired/a start " + (damaged ? "with damaged lists" : "without lists") + ", accident " + what, () =>
            {
                var first = new Flash();
                var box = new Box(system, first);
                for (int i = 0; i < 12; i++)
                    box.Put("s" + i, Many(5000, 'a'));
                foreach (int i in new[] { 1, 2 })
                    if (damaged)
                        first.Parts[i].Write(20, new byte[] { 9, 9, 9, 9 });
                    else
                        first.Parts[i].Shorten(0);
                foreach (Part one in first.Parts)
                    one.Flush();
                int looks = 0,
                    hits = 0;
                for (int seed = 0; seed < 600; seed++)
                {
                    var random = new Random(seed);
                    Flash flash = first.Copy();
                    var sure = new List<string>();
                    for (int life = 0; life < 3; life++)
                    {
                        flash.What = what;
                        flash.Hit = false;
                        flash.At = life == 2 ? long.MaxValue : flash.Changes + random.Next(life == 0 ? 40 : 15);
                        bool gone = false;
                        try
                        {
                            box = new Box(system, flash);
                            if (box.Change(1, "folder" + life) == 0)
                                sure.Add("folder" + life);
                            if (box.Put("empty" + life, T("")) == 0)
                                sure.Add("empty" + life);
                            if (box.Put("full" + life, Many(5000, 'f')) == 0)
                                sure.Add("full" + life);
                        }
                        catch (Gone)
                        {
                            gone = true;
                        }
                        hits += flash.Hit ? 1 : 0;
                        flash.At = long.MaxValue;
                        if (life == 2 && sure.Count(x => x.EndsWith("2", StringComparison.Ordinal)) != 3)
                            return "seed " + seed + ": after the accidents a change is refused";
                        // Killed, or without a battery.
                        flash = random.Next(3) == 0 ? flash.Copy() : flash.Dead(random);
                        looks++;
                        var all = new Box(system, flash.Copy()).All();
                        foreach (string one in sure)
                            if (
                                !all.TryGetValue(one, out byte[] b)
                                || (one[0] == 'f' && one[1] == 'u' && !b.AsSpan().SequenceEqual(Many(5000, 'f')))
                            )
                                return "seed "
                                    + seed
                                    + ", life "
                                    + life
                                    + (gone ? ", cut" : "")
                                    + ": "
                                    + one
                                    + " was confirmed and is not there";
                    }
                }
                Say(looks + " starts, " + hits + " accidents");
                return hits > 700 ? null : "only " + hits + " accidents";
            });
        // A disk that forgets the bytes also in the memory of the system, as btrfs does after an error.
        Test("repaired/a refused flush of a disk that goes back", () =>
        {
            var flash = new Flash();
            var box = new Box(system, flash);
            box.Put("save", Many(5000, 'o'));
            long f = box.Open("save", Writes);
            box.Write(f, Many(5000, 'n'), 0);
            flash.What = 'd';
            flash.At = flash.Changes;
            long first = box["size", f, -2],
                second = box["size", f, -2];
            string save = S(new Box(system, flash.Dead(new Random(1))).Get("save"));
            return second < 0 || save == S(Many(5000, 'n'))
                ? null
                : "fd_sync says " + first + ", then " + second + ", and save has " + save;
        });
        // A liar that fills what it may, start after start.
        Test("repaired/files.wasm of a stranger, over ten starts", () =>
        {
            // .start writes 60,000 bytes at 200 places behind the end of files.0: door(12, 0, -1) gives where.
            var code = new System.Collections.Generic.List<object>();
            for (int i = 0; i < 40; i++)
                code.AddRange(
                    new object[]
                    {
                        0x41,
                        11,
                        0x41,
                        0,
                        0x41,
                        12,
                        0x41,
                        0,
                        0x42,
                        0x7F,
                        0x41,
                        0,
                        0x41,
                        0,
                        0x41,
                        0,
                        0x10,
                        0,
                        0x41,
                        0,
                        0x41,
                        Build.S(60000),
                        0x41,
                        0,
                        0x10,
                        0,
                        0x1A,
                    }
                );
            code.AddRange(new object[] { 0x41, 0 });
            Module liar = Liar((".start", code.ToArray()), (".names", code.ToArray()));
            string at = New();
            string sizes = "";
            long size = 0;
            for (int i = 0; i < 10; i++)
            {
                var s = new Services
                {
                    Files = liar,
                    Folder = at,
                    MaxBytes = 1 << 20,
                };
                End(() => s.FileNames());
                End(s.Close);
                size = Directory.GetFiles(at).Sum(x => new FileInfo(x).Length);
                sizes += (size >> 10) + " ";
            }
            return size > 3 << 20
                ? "MaxBytes is 1 MB, and after each start the folder has this many KB: " + sizes
                : null;
        });
        // The program before is dead by its own fault, and what others have open lives.
        Test("repaired/two programs, and one ends in a trap", () =>
        {
            string at = New();
            var s = For(at);
            App one = new App(s),
                two = new App(s, new Limits { Fuel = 400000 });
            long f = one.Open("log", Create | Writes);
            one.Write(f, T("line 1\n"));
            for (int i = 0; i < 50; i++)
                if (End(() => two.Write(two.Open("x" + i, Create | Writes), Many(400000, 'x'))) == "" && i == 49)
                    return "no trap";
            if (one.Write(f, T("line 2\n")) != 7)
                return "the other program lost its file";
            s.Flush();
            string has = S(s.ReadFile("log"));
            s.Close();
            return has == "line 1\nline 2\n" ? null : has;
        });
        Test("repaired/the game closes in the middle of a print", () =>
        {
            string at = New();
            var s = For(at);
            App app = null;
            s.Write = (stream, b) =>
            {
                s.WriteFile("printed", b);
                s.Close();
            };
            app = new App(s);
            long f = app.Open("a", Create | Writes);
            app.Write(f, T("1"));
            long said = app.Write(1, T("hello"));
            long after = app.Write(f, T("2")),
                again = app.Open("b", Create | Writes);
            s.Close();
            string r = Has(s.ReadFile, "printed", "hello", "a", "1", "b", "");
            s.Close();
            return r ?? (said == 5 && after == -8 && again == 4 ? null : said + " " + after + " " + again);
        });
    }
}
