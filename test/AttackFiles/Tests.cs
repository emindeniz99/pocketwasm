// Each fault with a short program that shows it, and what was tried and held.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using WasmCore;

static partial class Program
{
    const int Create = 1,
        IsFolder = 2,
        Only = 4,
        Empty = 8,
        Reads = 16,
        Writes = 32;
    static int tests,
        wrong,
        known;
    static string folder;
    static int folders;
    static Dictionary<string, string> list = new Dictionary<string, string>();
    static string only;

    // what gives null when all is as it should be, or what is wrong.
    static void Test(string name, Func<string> what)
    {
        if (only != null && !name.Contains(only))
            return;
        tests++;
        string r;
        try
        {
            r = what();
        }
        catch (Exception e)
        {
            r = e.GetType().Name + " " + e.Message;
        }
        if (list.Remove(name))
        {
            if (r != null)
            {
                known++;
                if (only != null)
                    Console.WriteLine("known " + name + ": " + r);
                return;
            }
            r = "passes, but known.txt says that it fails";
        }
        if (r == null)
            return;
        wrong++;
        Console.WriteLine("WRONG " + name + ": " + r);
    }

    static string New()
    {
        string r = Path.Combine(folder, "f" + folders++);
        Directory.CreateDirectory(r);
        return r;
    }

    static byte[] T(string s)
    {
        return Encoding.UTF8.GetBytes(s);
    }

    static string S(byte[] b)
    {
        return b == null ? "null"
            : b.Length > 40 ? b.Length + " bytes, " + S(b.AsSpan(0, 20).ToArray()) + "..."
            : Encoding.UTF8.GetString(b).Replace('\0', '0');
    }

    static byte[] Many(int n, char c)
    {
        var b = new byte[n];
        Array.Fill(b, (byte)c);
        return b;
    }

    static string Has(Func<string, byte[]> get, params string[] want)
    {
        for (int i = 0; i < want.Length; i += 2)
        {
            string is_ = S(get(want[i]));
            if (is_ != want[i + 1])
                return want[i] + " has " + is_ + " and not " + want[i + 1];
        }
        return null;
    }

    static string End(Action a)
    {
        try
        {
            a();
            return "";
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }

    // Whether it ends before processors worked 10 seconds for it.
    static bool Ends(Thread t)
    {
        long since = Worked();
        t.Start();
        while (!t.Join(100))
            if (Worked() - since > 10000)
                return false;
        return true;
    }

    static Services For(string at)
    {
        return new Services { Files = system, Folder = at };
    }

    // An index with the right sum.
    static void Sign(byte[] b)
    {
        int length = BitConverter.ToInt32(b, 8);
        uint sum = 2166136261;
        for (int i = 16; i < length; i += 4)
            sum = (sum ^ BitConverter.ToUInt32(b, i)) * 16777619;
        BitConverter.GetBytes(sum ^ BitConverter.ToUInt32(b, 4)).CopyTo(b, 12);
    }

    static int Newer(string at)
    {
        uint V(int i)
        {
            byte[] b = File.ReadAllBytes(Path.Combine(at, "files." + i));
            return b.Length < 16 ? 0 : BitConverter.ToUInt32(b, 4);
        }
        return V(1) > V(2) ? 1 : 2;
    }

    static string CopyOf(string at)
    {
        string r = New();
        foreach (string one in Directory.GetFiles(at))
            File.WriteAllBytes(Path.Combine(r, Path.GetFileName(one)), Raw.Read(one));
        return r;
    }

    static void All()
    {
        // Random programs beside a dictionary, with an end or a fault somewhere: Model.cs. FUZZ in run.sh does more of them.
        // With the restarts and refusals too, and three things in a row.
        // Two parts for run.sh, which gives each a core.
        foreach (string kinds in new[] { "n", "khat", "ft", "s" })
            Test("random/" + kinds, () => Fuzz(kinds, 1, 150, out _));
        foreach (string kinds in new[] { "khatr", "feo", "flo", "khafelstor" })
            Test("mixed/" + kinds, () => Fuzz(kinds, 1, 150, out _));
        Device();
        States();
        Game();
        Strangers();
        Names();
        Much();
        Lists();
        Repaired();
        Real();
    }

    // ---- the device, in memory: Flash.cs

    static void Device()
    {
        // The app is killed while it waits for the index to reach the disk, starts again and writes; then the battery dies. The start took blocks of the state before for free, while only that state was on the disk for sure.
        Test("device/a kill, a start, a write, and the battery", () =>
        {
            var flash = new Flash();
            var box = new Box(system, flash);
            box.Put("save", Many(5000, 'o'));
            box.Put("log", T(""));
            string r = null;
            for (int k = 0; k < 24 && r == null; k++)
            {
                Flash f = flash.Copy();
                box = new Box(system, f);
                f.At = k / 2;
                f.What = 'k';
                try
                {
                    box.Put("save", Many(5000, 'n'));
                }
                catch (Gone) { }
                f.At = long.MaxValue;
                // The app again.
                box = new Box(system, f);
                // Every other time the disk refuses the first flush of the start, and forgets what it did not write.
                if (k % 2 == 1)
                {
                    f.At = f.Changes;
                    f.What = 'l';
                }
                long log = box.Open("log", Writes);
                f.At = long.MaxValue;
                box.Write(log, Many(9000, 'L'), 0);
                // Some of what was written reached the disk.
                for (int s = 0; s < 40 && r == null; s++)
                {
                    byte[] save = new Box(system, f.Dead(new Random(s))).Get("save");
                    if (S(save) != S(Many(5000, 'o')) && S(save) != S(Many(5000, 'n')))
                        r =
                            "killed at change "
                            + k / 2
                            + (k % 2 == 1 ? ", and a refusal" : "")
                            + ": save has "
                            + S(save);
                }
            }
            return r;
        });
        // The same without a file that takes the blocks: what a program saw, wrote and flushed.
        foreach (
            string way in new[] { "both", "fd_sync", "Flush", "fd_sync, refused at first", "Flush, refused at first" }
        )
            Test("device/fd_sync and Flush after a kill" + (way == "both" ? "" : ": " + way), () =>
            {
                var flash = new Flash();
                var box = new Box(system, flash);
                box.Put("a", T("1"));
                for (int k = 1; k < 12; k++)
                {
                    Flash f = flash.Copy();
                    box = new Box(system, f);
                    f.At = k;
                    f.What = 'k';
                    try
                    {
                        box.Put("save", T("saved"));
                    }
                    catch (Gone) { }
                    f.At = long.MaxValue;
                    // The disk refuses what the start asks for and what the program asks for, and forgets what it did not write, as Linux does.
                    if (way.Contains("refused"))
                    {
                        f.At = f.Changes;
                        f.Many = 2;
                        f.What = 'l';
                    }
                    box = new Box(system, f);
                    long file = box.Open("save", Reads | Writes);
                    if (file < 0)
                        continue;
                    long Flush() =>
                        way.StartsWith("Flush", StringComparison.Ordinal) ? box[".flush", 0] : box["size", file, -2];
                    if (way.Contains("refused"))
                        Flush().ToString();
                    if (Flush() < 0 || way == "both" && box[".flush", 0] < 0)
                        return "a flush that does not work";
                    for (int s = 0; s < 20; s++)
                        if (S(new Box(system, f.Dead(new Random(s))).Get("save")) != "saved")
                            return "the program found save, called fd_sync with 0, the game called Flush, and after the battery died there is no save";
                }
                return null;
            });
        // The disk refuses one flush, and the program hears an error. Later the battery dies.
        foreach (bool over in new[] { false, true })
            // With a file that is open before, whose write takes the blocks of the change that did not happen.
            Test("device/a refused flush, " + (over ? "a write, " : "") + "and the battery", () =>
            {
                for (int k = 0; k < 12; k++)
                {
                    var flash = new Flash();
                    var box = new Box(system, flash);
                    box.Put("save", Many(5000, 'o'));
                    long log = box.Open("log", Create | Writes);
                    flash.At = flash.Changes + k;
                    flash.What = 'e';
                    long r = box.Put("save", Many(5000, 'n'));
                    if (r >= 0)
                        continue;
                    flash.At = long.MaxValue;
                    if (over)
                        box.Write(log, Many(9000, 'L'), 0);
                    for (int s = 0; s < 40; s++)
                    {
                        string save = S(new Box(system, flash.Dead(new Random(s))).Get("save"));
                        if (save != S(Many(5000, 'o')) && (over ? save != S(Many(5000, 'n')) : true))
                            return "WriteFile of save said " + r + "; the next start finds in it " + save;
                    }
                }
                return null;
            });
        // A function of the game throws in the middle of a call, and the game goes on with the same Services.
        Test("device/a call that ends in the middle, and Flush", () =>
        {
            int said = 0;
            for (int k = 0; k < 12; k++)
            {
                var flash = new Flash();
                var box = new Box(system, flash);
                box.Put("a", T("1"));
                box.Write(box.Open("log", Create | Writes), T("line"), 0);
                flash.At = flash.Changes + k;
                flash.What = 'k';
                bool ended = false;
                try
                {
                    box.Put("b", Many(5000, 'b'));
                }
                catch (Gone)
                {
                    ended = true;
                }
                flash.At = long.MaxValue;
                long r = box[".flush", 0];
                string log = S(new Box(system, flash.Dead(new Random(k))).Get("log"));
                if (r >= 0 && log != "line")
                    return "ended at " + k + ": Flush says " + r + ", and log has " + log;
                said += r < 0 ? 1 : 0;
                if (S(box.Get("a")) != "1" || ended && box.Get("b") is byte[] b && b.Length != 5000)
                    return "ended at " + k + ": the game goes on with half a change";
                if (box.Put("c", T("c")) != 0 || S(new Box(system, flash.Dead(new Random(k))).Get("c")) != "c")
                    return "ended at " + k + ": the game cannot go on";
            }
            return said > 0 ? null : "Flush never says that something is lost";
        });
        // The device is full in the middle, and has room again. What did not happen leaves nothing behind.
        Test("device/a change that found no room, and the next ones", () =>
        {
            for (int many = 1; many < 5; many++)
            for (int k = 0; k < 8; k++)
                foreach (bool put in new[] { false, true })
                {
                    var flash = new Flash();
                    var box = new Box(system, flash);
                    box.Put("a", T("1"));
                    box.Put("b", T("2"));
                    flash.At = flash.Changes + k;
                    flash.Many = many;
                    flash.What = 'f';
                    long r = put ? box.Put("x/y/z", T("3")) : box.Change(3, "a", new string('n', 200));
                    flash.At = long.MaxValue;
                    if (r < 0 && box.All().Count != 2)
                        return "it said " + r + ", and there is " + string.Join(" ", box.All().Keys);
                    for (int i = 0; i < 30; i++)
                    {
                        if (box.Put("c", T("" + i)) != 0)
                            return "no room when there is some";
                        var next = new Box(system, flash.Dead(new Random(i)));
                        if (
                            S(next.Get("c")) != "" + i
                            || S(next.Get("b")) != "2"
                            || next.All().Count != (r < 0 || !put ? 3 : 6)
                        )
                            return "refused at "
                                + k
                                + ", "
                                + many
                                + " times: after change "
                                + i
                                + " there is "
                                + string.Join(" ", next.All().Keys);
                    }
                }
            return null;
        });
        // One change brings 5 KB of names. Whatever room the device has, both lists have it or the change is refused: then a delete finds it.
        Test("device/many names in one change on a full device, and a delete", () =>
        {
            string deep = string.Join("/", Enumerable.Range(0, 20).Select(i => i + new string('n', 200)));
            int fits = 0;
            for (long room = 4; room < 60; room++)
            {
                var flash = new Flash();
                var box = new Box(system, flash);
                box.Put("a", Many(5000, 'a'));
                flash.Room = room * 4096;
                fits += box.Put(deep, T("3")) == 0 ? 1 : 0;
                // Something else takes what is left.
                flash.Room = flash.Parts.Sum(x => (long)x.Length);
                long r = box.Change(0, "a");
                if (r != 0)
                    return "with " + room + " blocks: the delete says " + r;
            }
            return fits > 10 && fits < 55 ? null : "it fits " + fits + " times";
        });
        // Both indexes are damaged: what stood there is kept aside, also when the app or the battery ends while it is copied.
        foreach (bool dies in new[] { false, true })
            Test("device/an end while damaged files are put aside" + (dies ? ", battery" : ""), () =>
            {
                var flash = new Flash();
                var box = new Box(system, flash);
                for (int i = 0; i < 4; i++)
                    box.Put("save" + i, Many(9000, (char)('a' + i)));
                for (int i = 1; i < 3; i++)
                    flash.Parts[i].Write(40, new byte[] { 1, 2, 3 });
                foreach (Part one in flash.Parts)
                    one.Flush();
                byte[] blocks = flash.Parts[0].Now.AsSpan(0, flash.Parts[0].Length).ToArray();
                for (int k = 0; k < 60; k++)
                for (int seed = 0; seed < (dies ? 20 : 1); seed++)
                {
                    Flash f = flash.Copy();
                    f.At = k;
                    f.What = 'k';
                    try
                    {
                        new Box(system, f)[".start", 0].ToString();
                    }
                    catch (Gone) { }
                    f.At = long.MaxValue;
                    if (dies)
                        f = f.Dead(new Random(seed));
                    // The next start, whole.
                    new Box(system, f)[".start", 0].ToString();
                    if (!f.Parts[3].Now.AsSpan(0, f.Parts[3].Length).SequenceEqual(blocks))
                        return "ended at change "
                            + k
                            + ": files.0.damaged has "
                            + f.Parts[3].Length
                            + " bytes and not "
                            + blocks.Length
                            + " with the content";
                }
                return null;
            });
        // Linux tells once that it could not write, and forgets the bytes. A second flush says that all is well.
        Test("device/a flush that is refused, and tried again", () =>
        {
            var flash = new Flash();
            var box = new Box(system, flash);
            long f = box.Open("save", Create | Writes);
            box.Write(f, Many(5000, 's'), 0);
            flash.At = flash.Changes;
            flash.What = 'l';
            long first = box["size", f, -2],
                second = box["size", f, -2];
            string save = S(new Box(system, flash.Dead(new Random(1))).Get("save"));
            return first < 0 && second >= 0 && save != S(Many(5000, 's'))
                ? "fd_sync says " + first + ", then " + second + "; after the battery died, save has " + save
                : null;
        });
    }

    // ---- a state that is not what the last app left

    static void States()
    {
        string Make(out string old)
        {
            string at = New();
            var s = For(at);
            s.WriteFile("save", Many(5000, 'a'));
            s.WriteFile("other", Many(5000, 'b'));
            s.Close();
            old = CopyOf(at);
            // As a game that goes on: save is written some times, and each time its blocks are others.
            for (int i = 0; i < 5; i++)
                s.WriteFile("save", Many(5000, (char)('0' + i)));
            s.WriteFile("other", Many(5000, 'B'));
            s.WriteFile("third", Many(9000, 'T'));
            s.Close();
            return at;
        }
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            Test("states/an old files." + k + " from a backup", () =>
            {
                string at = Make(out string old);
                File.Copy(Path.Combine(old, "files." + k), Path.Combine(at, "files." + k), true);
                var s = For(at);
                string[] names = s.FileNames();
                string save = S(s.ReadFile("save")),
                    other = S(s.ReadFile("other"));
                s.Close();
                bool isNew = save == S(Many(5000, '4')) && other == S(Many(5000, 'B')),
                    isOld = save == S(Many(5000, 'a')) && other == S(Many(5000, 'b')),
                    isKnown = names.Length == 0 && File.Exists(Path.Combine(at, "files.0.damaged"));
                return isNew || isOld || isKnown
                    ? null
                    : "nobody hears of it, and save has " + save + ", other has " + other;
            });
        }
        Test("states/one bit of the newer index", () =>
        {
            string at = Make(out string old);
            string file = Path.Combine(at, "files." + Newer(at));
            byte[] b = File.ReadAllBytes(file);
            b[60] ^= 1;
            File.WriteAllBytes(file, b);
            var s = For(at);
            // The state before the last change: all but third.
            string r = Has(s.ReadFile, "save", S(Many(5000, '4')), "other", S(Many(5000, 'B')));
            s.Close();
            return r;
        });
        // A server sends a files.wasm with another form of the index; the player gets the old one again, or has two versions of the game.
        Test("states/an index of a later version", () =>
        {
            string at = New();
            var s = For(at);
            s.WriteFile("save", T("1"));
            s.WriteFile("save", T("2"));
            s.Close();
            for (int i = 1; i < 3; i++)
            {
                byte[] b = File.ReadAllBytes(Path.Combine(at, "files." + i));
                b[3] = (byte)'2';
                File.WriteAllBytes(Path.Combine(at, "files." + i), b);
            }
            long size = new FileInfo(Path.Combine(at, "files.0")).Length;
            int names = -1;
            string end = End(() => names = s.FileNames().Length);
            End(s.Close);
            return new FileInfo(Path.Combine(at, "files.0")).Length != size
                ? "WFS2 in the place of WFS1: the old module says "
                    + names
                    + " files"
                    + end
                    + ", and has emptied files.0"
                : null;
        });
        Test("states/a file with the number 2^30", () =>
        {
            string at = New();
            var s = For(at);
            s.WriteFile("a", T("1"));
            s.Close();
            string file = Path.Combine(at, "files." + Newer(at));
            byte[] b = File.ReadAllBytes(file);
            BitConverter.GetBytes(1 << 30).CopyTo(b, 16);
            Sign(b);
            File.WriteAllBytes(file, b);
            string first = Has(s.ReadFile, "a", "1");
            s.WriteFile("b", T("2"));
            s.WriteFile("c", T("2"));
            s.Close();
            string r = first ?? Has(s.ReadFile, "a", "1", "b", "2");
            s.Close();
            return r;
        });
        Test("states/changed indexes with a right sum", () =>
        {
            string at = New();
            var s = For(at);
            s.WriteFile("d/e/f", Many(9000, 'f'));
            s.WriteFile("g", Many(9000, 'g'));
            s.WriteFile("d/h", T("h"));
            s.Close();
            byte[] good = File.ReadAllBytes(Path.Combine(at, "files." + Newer(at)));
            byte[] zero = File.ReadAllBytes(Path.Combine(at, "files.0"));
            var random = new Random(7);
            string here = New();
            var seen = new Dictionary<string, int>();
            int length = BitConverter.ToInt32(good, 8);
            string first = "";
            uint[] edges = { 0, 1, 2, 3, 0xFFFFFFFF, 0x7FFFFFFF, 0x80000000, 4096, 765, 1 << 20 };
            for (int i = 0; i < 6000; i++)
            {
                byte[] b = (byte[])good.Clone();
                for (int k = random.Next(1, 4); k > 0; k--)
                    BitConverter
                        .GetBytes(random.Next(2) == 0 ? edges[random.Next(edges.Length)] : (uint)random.Next(20))
                        .CopyTo(b, 16 + 4 * random.Next((length - 16) / 4));
                Sign(b);
                foreach (string one in Directory.GetFiles(here))
                    File.WriteAllBytes(one, new byte[0]);
                File.WriteAllBytes(Path.Combine(here, "files.0"), zero);
                File.WriteAllBytes(Path.Combine(here, "files.1"), b);
                var x = For(here);
                string said = End(() =>
                {
                    foreach (string n in x.FileNames())
                        x.ReadFile(n);
                    x.WriteFile("new", T("n"));
                    x.Close();
                    if (S(x.ReadFile("new")) != "n")
                        throw new Exception();
                });
                if (said == "Exception" && !seen.ContainsKey(said))
                    first = string.Join(
                        " ",
                        Enumerable
                            .Range(0, length / 4)
                            .Where(w => BitConverter.ToInt32(b, w * 4) != BitConverter.ToInt32(good, w * 4))
                            .Select(w => w + ":" + BitConverter.ToInt32(b, w * 4))
                    );
                End(x.Close);
                seen[said] = seen.TryGetValue(said, out int c) ? c + 1 : 1;
            }
            return seen.Count == 1 ? null : string.Join(", ", seen.Select(x => x.Value + " " + x.Key)) + " " + first;
        });
    }

    // ---- how a game uses it

    static void Game()
    {
        Test("game/a program ends, and its open files with it", () =>
        {
            var s = For(New());
            // _start opens "a" and ends.
            var b = new Build()
                .Type("iiii", "i")
                .Type("", "")
                .Add(2, "app", "open", 0, 0)
                .Add(5, 0, 1)
                .Export("_start", 0, 1)
                .Add(11, 0, 0x41, 0, 0x0B, "a");
            b.Function(
                1,
                null,
                0x41,
                3,
                0x41,
                0,
                0x41,
                1,
                0x41,
                Create | Writes,
                0x10,
                0,
                0x41,
                0,
                0x48,
                0x04,
                0x40,
                0x00,
                0x0B
            );
            var module = new Module(b.Bytes());
            for (int i = 0; i < 100; i++)
            {
                string end = End(() => Services.Run(new Instance(module, s.AddTo(new Imports()))));
                if (end != "")
                    return "run " + i + " with one Services cannot open a file any more: " + end;
            }
            return null;
        });
        Test("game/a program that closes its root, and the next one", () =>
        {
            var s = For(New());
            var one = new App(s);
            one["close", 3, -1].ToString();
            s.Flush();
            long f = new App(s).Open("a", Create | Writes);
            return f < 0 ? "the next program has no folder: " + f : null;
        });
        Test("game/a large WriteFile over the old one, then new files of the program", () =>
        {
            var s = For(New());
            s.MostBytes = 16 << 20;
            s.WriteFile("level", new byte[10 << 20]);
            s.WriteFile("level", new byte[10 << 20]);
            var app = new App(s);
            for (int i = 0; i < 1000; i++)
            {
                long r = app.Change(1, "folder" + i);
                if (r < 0)
                    return "10 of 16 MB are used, and folder " + i + " finds no room: " + r;
            }
            return null;
        });
        Test("game/WriteFile with IsReadOnly", () =>
        {
            string at = New();
            var s = For(at);
            s.WriteFile("a", T("1"));
            s.Close();
            s.IsReadOnly = true;
            string end = End(() => s.WriteFile("a", T("2")));
            End(s.Close);
            return end == "" || end == "IOException" || end == "InvalidOperationException" ? null : end;
        });
        // IL2CPP refuses to open the files twice, and .NET on Linux and macOS does not look.
        Test("game/a second Services on the folder", () =>
        {
            string at = New();
            var one = For(at);
            one.WriteFile("a", T("1"));
            var two = For(at);
            string end = End(() => two.WriteFile("b", T("2")));
            End(two.Close);
            if (end == "IOException")
                return null;
            one.WriteFile("c", T("3"));
            one.Close();
            string r = Has(For(at).ReadFile, "a", "1", "b", "2", "c", "3");
            return r == null ? null : "nobody hears of it, and what the second one wrote is gone: " + r;
        });
        Test("game/two threads on two folders", () =>
        {
            var bad = new string[4];
            var threads = Enumerable
                .Range(0, 4)
                .Select(i => new Thread(() =>
                {
                    try
                    {
                        var s = For(New_(i));
                        for (int k = 0; k < 60; k++)
                        {
                            s.WriteFile("a" + k % 5, Many(3000 + k, (char)('a' + i)));
                            if (S(s.ReadFile("a" + k % 5)) != S(Many(3000 + k, (char)('a' + i))))
                                bad[i] = "other bytes";
                        }
                        s.Close();
                    }
                    catch (Exception e)
                    {
                        bad[i] = e.Message;
                    }
                }))
                .ToList();
            threads.ForEach(x => x.Start());
            threads.ForEach(x => x.Join());
            return bad.FirstOrDefault(x => x != null);
        });
        Test("game/two threads on one Services", () =>
        {
            for (int round = 0; round < 20; round++)
                if (Threads() is string bad)
                    return bad;
            return null;
        });
        string Threads()
        {
            string at = New();
            var s = For(at);
            for (int i = 0; i < 8; i++)
                s.WriteFile("save" + i, Many(3000, (char)('a' + i)));
            var said = new Dictionary<string, int>();
            var threads = Enumerable
                .Range(0, 2)
                .Select(i => new Thread(() =>
                {
                    for (int k = 0; k < 400; k++)
                    {
                        string end = End(() => s.WriteFile("t" + i, Many(2000 + k, 't')));
                        lock (said)
                            said[end] = said.TryGetValue(end, out int n) ? n + 1 : 1;
                    }
                }))
                .ToList();
            threads.ForEach(x => x.Start());
            threads.ForEach(x => x.Join());
            End(s.Close);
            var next = For(at);
            string r = null;
            string open = End(() =>
            {
                for (int i = 0; i < 8; i++)
                    r = r ?? Has(next.ReadFile, "save" + i, S(Many(3000, (char)('a' + i))));
            });
            End(next.Close);
            return r != null || open != ""
                ? "files that nobody wrote are changed: "
                    + r
                    + open
                    + "; the threads heard "
                    + string.Join(", ", said.Select(x => x.Value + " '" + x.Key + "'"))
                : null;
        }
        Test("game/Now that reads a file", () =>
        {
            string at = New();
            var s = For(at);
            int calls = 0;
            s.Now = () =>
            {
                if (++calls < 100000 && calls % 2 == 1)
                    s.ReadFile("clock");
                return calls;
            };
            s.WriteFile("a", T("1"));
            s.WriteFile("clock", T("1"));
            var app = new App(s);
            long f = app.Open("b", Create | Writes);
            app.Write(f, T("b"));
            app["close", f, -1].ToString();
            string r = Has(s.ReadFile, "a", "1", "b", "b");
            s.Close();
            return r;
        });
        Test("game/the steps end in the middle, and Flush", () =>
        {
            for (int fuel = 5000; fuel < 200000; fuel += 1500)
            {
                string at = New();
                var s = For(at);
                var app = new App(s);
                long f = app.Open("log", Create | Writes);
                app.Write(f, T("line 1\n"));
                app.Limits.Fuel = fuel;
                bool ended = End(() => app.Write(f, Many(500000, 'x'))) != "";
                if (!ended)
                    break;
                s.Flush();
                s.Close();
                string has = S(s.ReadFile("log"));
                s.Close();
                if (!has.StartsWith("line 1", StringComparison.Ordinal) && !has.Contains("bytes, line 1"))
                    return "with " + fuel + " steps: Flush says nothing, and the line before is gone: '" + has + "'";
            }
            return null;
        });
        Test("game/Files is empty", () =>
        {
            var s = new Services { Folder = New() };
            string end =
                End(() => s.ReadFile("a"))
                + End(() => s.WriteFile("a", T("")))
                + End(() => new App(s))
                + End(s.Flush)
                + End(s.Close);
            return end == "InvalidOperationExceptionInvalidOperationExceptionInvalidOperationException" ? null : end;
        });
        Test("game/a Files that is another module", () =>
        {
            var s = new Services
            {
                Files = new Module(new Build().Add(5, 0, 1).Export("memory", 2, 0).Bytes()),
                Folder = New(),
            };
            string end = End(() => s.ReadFile("a")) + " " + End(s.Flush) + " " + End(s.Close);
            return end.Contains("NullReference") ? end : null;
        });
    }

    static string New_(int i)
    {
        lock (list)
            return New();
    }

    // ---- a files.wasm of a stranger, and a program that is one

    // A module with the functions of the file system. body: name, code.
    static Module Liar(params (string Name, object[] Code)[] body)
    {
        string[] names = (
            "text iiii i;time i l;random ii ;exit i ;kind i i;open iiii i;close ii i;note il l;move iiiil i;seek ili l;size il l;change iiiiiii i;entry iiii i;info iiii i;times iiill i;.start i i;.flush i i;.end i i;.names i i;.get i l;.put i i"
        ).Split(';');
        var b = new Build().Type("iiliii", "l").Add(2, "app", "door", 0, 0);
        for (int i = 0; i < names.Length; i++)
        {
            string[] p = names[i].Split(' ');
            object[] code =
                p[2] == "" ? new object[0]
                : p[2] == "l" ? new object[] { 0x42, 0 }
                : new object[] { 0x41, 0 };
            foreach (var one in body)
                if (one.Name == p[0])
                    code = one.Code;
            b.Type(p[1], p[2]).Function(i + 1, null, code).Export(p[0], 0, i + 1);
        }
        return new Module(b.Add(5, 0, 1).Export("memory", 2, 0).Bytes());
    }

    static void Strangers()
    {
        Test("stranger/files.wasm says that a file has 2^40 bytes", () =>
        {
            var s = new Services { Files = Liar((".get", new object[] { 0x42, Build.S(1L << 40) })), Folder = New() };
            string end = End(() => s.ReadFile("a"));
            return end == "IOException" || end == "WasmTrap" || end == "" ? null : "ReadFile ends with " + end;
        });
        Test("stranger/files.wasm fills the device while the game reads", () =>
        {
            // .get(0) gives 1; .get(1) writes 60,000 bytes at 1,000 places: door(11, 0, i * 60000, 0, 60000, 0).
            var code = new List<object> { 0x20, 0, 0x45, 0x04, 0x40, 0x42, 1, 0x0F, 0x0B };
            for (int i = 0; i < 1000; i++)
                code.AddRange(
                    new object[]
                    {
                        0x41,
                        11,
                        0x41,
                        0,
                        0x42,
                        Build.S(i * 60000L),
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
            code.AddRange(new object[] { 0x42, 1 });
            string at = New();
            var s = new Services
            {
                Files = Liar((".get", code.ToArray())),
                Folder = at,
                MostBytes = 1 << 20,
            };
            string end = End(() => s.ReadFile("a"));
            s.Close();
            long size = Directory.GetFiles(at).Sum(x => new FileInfo(x).Length);
            return size > 4 << 20
                ? "MostBytes is 1 MB, and after one ReadFile the folder has " + (size >> 20) + " MB"
                : null;
        });
        Test("stranger/files.wasm that never ends", () =>
        {
            // .get: loop br 0 end
            var s = new Services
            {
                Files = Liar((".get", new object[] { 0x03, 0x40, 0x0C, 0, 0x0B, 0x42, 0 })),
                Folder = New(),
            };
            string end = null;
            var t = new Thread(() => end = End(() => s.ReadFile("a"))) { IsBackground = true };
            return !Ends(t) ? "ReadFile still runs after 10 s of a processor, and nothing ends it"
                : end == "WasmTrap" ? null
                : "ReadFile ends with '" + end + "'";
        });
        // A change that begins may go on with steps beyond those of the program, once for a call.
        Test("stranger/files.wasm that takes more steps for ever", () =>
        {
            // kind: loop door(9, 1, 0, 0, 0, 0), then a million turns, again
            var s = new Services
            {
                Files = Liar(
                    (
                        "kind",
                        new object[]
                        {
                            0x03,
                            0x40,
                            0x41,
                            9,
                            0x41,
                            1,
                            0x42,
                            0,
                            0x41,
                            0,
                            0x41,
                            0,
                            0x41,
                            0,
                            0x10,
                            0,
                            0x1A,
                            0x41,
                            Build.S(1000000),
                            0x21,
                            0,
                            0x03,
                            0x40,
                            0x20,
                            0,
                            0x41,
                            1,
                            0x6B,
                            0x22,
                            0,
                            0x0D,
                            0,
                            0x0B,
                            0x0C,
                            0,
                            0x0B,
                            0x41,
                            0,
                        }
                    )
                ),
                Folder = New(),
            };
            var app = new App(s, new Limits { Fuel = 1000000 });
            string end = null;
            var t = new Thread(() => end = End(() => app["kind", 3].ToString())) { IsBackground = true };
            return !Ends(t) ? "a call of the program still runs after 10 s of a processor"
                : end == "WasmTrap" ? null
                : "it ends with " + end;
        });
        Test("program/FileNames of too many letters", () =>
        {
            var s = For(New());
            var app = new App(s);
            string part = new string('€', 250);
            long at = 3;
            for (int i = 0; i < 300; i++)
            {
                app.Change(1, part, "", (int)at).ToString();
                long next = app.Open(part, IsFolder, (int)at);
                if (at != 3)
                    app["close", at, -1].ToString();
                at = next;
            }
            for (int i = 0; i < 300; i++)
                app["close", app.Open("f" + i, Create | Writes, (int)at), -1].ToString();
            long since = Worked();
            string end = End(() => s.FileNames());
            s.Close();
            long took = Worked() - since;
            return end == "IOException" && took < 10000 ? null : "68 MB of names: '" + end + "' after " + took + " ms";
        });
        // Each name costs an index, and 2 KB of the limit. The paths of all files together have no limit.
        Test("program/FileNames of deep folders", () =>
        {
            var s = For(New());
            var app = new App(s);
            string part = new string('€', 250);
            const int deep = 200,
                files = 200;
            long at = 3;
            for (int i = 0; i < deep; i++)
            {
                if (app.Change(1, part, "", (int)at) != 0)
                    return "mkdir " + i;
                long next = app.Open(part, IsFolder, (int)at);
                if (next < 0)
                    return "open " + next;
                if (at != 3)
                    app["close", at, -1].ToString();
                at = next;
            }
            for (int i = 0; i < files; i++)
                app["close", app.Open("f" + i + part.Substring(4), Create | Writes, (int)at), -1].ToString();
            long before = GC.GetTotalMemory(true);
            var watch = Stopwatch.StartNew();
            long names = 0;
            string end = End(() => names = s.FileNames().Sum(x => (long)x.Length));
            long after = GC.GetTotalMemory(true);
            s.Close();
            return after - before > 32 << 20 || end != ""
                ? deep
                    + " folders and "
                    + files
                    + " files, 0.8 MB of its limit: FileNames gives "
                    + (names >> 20)
                    + " million letters"
                    + end
                    + ", takes "
                    + watch.ElapsedMilliseconds
                    + " ms, and the file system keeps "
                    + (after - before >> 20)
                    + " MB"
                : null;
        });
        Test("program/many handles on one folder", () =>
        {
            var s = For(New());
            var app = new App(s, new Limits { Bytes = 32 << 20 });
            string part = new string('€', 250);
            for (int i = 0; i < 1300; i++)
                app.Change(1, i + part).ToString();
            long before = GC.GetTotalMemory(true);
            for (int i = 0; i < 59; i++)
                if (app["entry", app.Open(".", IsFolder), 0, 200000, 1000] < 0)
                    return "entry";
            long after = GC.GetTotalMemory(true);
            s.Close();
            return after - before > 32 << 20
                ? "1,300 names and 59 open folders: the memory of the file system grows by "
                    + (after - before >> 20)
                    + " MB, and the program may have 32"
                : null;
        });
    }

    static void Names()
    {
        Test("names/what other systems say", () =>
        {
            var s = For(New());
            var app = new App(s);
            var bad = new List<string>();
            void Want(string what, long got, params long[] want)
            {
                if (!want.Contains(got))
                    bad.Add(what + " gives " + got + " and not " + want[0]);
            }
            app["close", app.Open("f", Create | Writes), -1].ToString();
            app.Change(1, "d").ToString();
            app.Change(1, "d/e").ToString();
            Want("open f/", app.Open("f/", Reads), -54);
            Want("open new/ to create", app.Open("new/", Create | Writes), -31, -44, -28);
            Want("unlink f/", app.Change(0, "f/"), -54);
            Want("rename f to g/", app.Change(3, "f", "g/"), -54, -44);
            Want("rename d to d/e/x", app.Change(3, "d", "d/e/x"), -28);
            Want("rename d to d/e", app.Change(3, "d", "d/e"), -28);
            Want("rename d/e to d", app.Change(3, "d/e", "d"), -55);
            Want("rename d to f", app.Change(3, "d", "f"), -54);
            Want("rename f to d/e", app.Change(3, "f", "d/e"), -31);
            Want("rename . to x", app.Change(3, ".", "x"), -28, -10);
            Want("rename f to .", app.Change(3, "f", "."), -28, -10, -31, -54);
            Want("mkdir .", app.Change(1, "."), -20, -28);
            Want("rmdir .", app.Change(2, "."), -28, -10);
            Want("mkdir empty", app.Change(1, ""), -44);
            Want("mkdir g/", app.Change(1, "g/"), 0);
            Want("rmdir g/", app.Change(2, "g/"), 0);
            Want("rmdir f/..", app.Change(2, "f/.."), -54, -28);
            Want("open f/..", app.Open("f/..", Reads), -54);
            Want("open d//e///", app.Open("d//e///", IsFolder), 4);
            Want("a NUL", app.Open("a\0b", Create), -28, -25);
            Want("mkdir FF", app["change", 1, 3, Put(app, 0xFF), 1, 0, 0, 0], -25);
            Want("half a letter", app["change", 1, 3, Put(app, 0xC3), 1, 0, 0, 0], -25);
            Want("a surrogate", app["change", 1, 3, Put(app, 0xED, 0xA0, 0x80), 3, 0, 0, 0], -25);
            return bad.Count == 0 ? null : string.Join("; ", bad);
        });
        // POSIX refuses these, and here they do something.
        Test("names/. at the end", () =>
        {
            var app = new App(For(New()));
            app.Change(1, "d").ToString();
            long rm = app.Change(2, "d/."),
                mk = app.Change(1, "n/.");
            return rm == 0 || mk == 0
                ? "rmdir d/. gives " + rm + " and not -28, mkdir n/. gives " + mk + " and not -44"
                : null;
        });
        Test("names/halves of letters of the game", () =>
        {
            var s = For(New());
            // No name can be told from another one by half a letter, so none has one.
            string end = End(() => s.WriteFile("\uD800", T("1"))) + End(() => s.WriteFile("\uD801", T("2")));
            return s.ReadFile("\uD800") != null || s.FileNames().Length > 0 ? "WriteFile of \\uD801 went over \\uD800"
                : end != "ArgumentExceptionArgumentException" ? "WriteFile says " + end
                : null;
        });
        Test("names/ReadFile of a file with / behind it", () =>
        {
            var s = For(New());
            s.WriteFile("a", T("1"));
            return s.ReadFile("a/") != null ? "a/ gives a file" : null;
        });
        Test("names/two forms, case, many", () =>
        {
            string at = New();
            var s = For(at);
            string[] all =
            {
                "é",
                "e\u0301",
                "E",
                "e",
                "Å",
                "\u212B",
                "ﬁ",
                "fi",
                "İ",
                "i",
                "I",
                "ı",
                " ",
                "\t",
                "con",
                "a:b",
                "\\",
                "...",
                "\u202Egnp.exe",
                "😀",
                "😀/😀",
                "files.0",
                new string('ß', 255),
                "\uFEFF",
                "x\u0000y".Replace("\0", "\u2400"),
            };
            all[15] = "a:b";
            var made = all.Where(x => x != "😀").ToArray();
            for (int i = 0; i < made.Length; i++)
                s.WriteFile(made[i], T("" + i));
            s.Close();
            for (int i = 0; i < made.Length; i++)
                if (S(s.ReadFile(made[i])) != "" + i)
                    return made[i];
            string r = s.FileNames().Length != made.Length ? "there are " + s.FileNames().Length : null;
            s.Close();
            return r;
        });
        Test("names/readdir while files go and come", () =>
        {
            var app = new App(For(New()));
            for (int i = 0; i < 100; i++)
                app.Change(1, "d" + i).ToString();
            long f = app.Open(".", IsFolder);
            var seen = new HashSet<string>();
            for (int i = 0; ; i++)
            {
                long n = app["entry", f, i, 200000, 5000];
                if (n < 0)
                    break;
                string name = Encoding.UTF8.GetString(
                    app.Instance.Memory.Read(200024, app.Instance.Memory.ReadInt(200016))
                );
                if (!seen.Add(name))
                    return "twice: " + name;
                if (name.StartsWith("d", StringComparison.Ordinal) && app.Change(2, name) != 0)
                    return "cannot remove " + name;
                app.Change(1, "new" + i).ToString();
            }
            return seen.Count(x => x[0] == 'd') == 100 ? null : "saw " + seen.Count;
        });
    }

    static int Put(App app, params int[] b)
    {
        app.Instance.Memory.Write(9000, b.Select(x => (byte)x).ToArray());
        return 9000;
    }

    // Programs that run.sh builds with wasi-sdk.
    static string programs;

    static void Real()
    {
        if (!File.Exists(Path.Combine(programs, "sqlite.wasm")))
        {
            Console.WriteLine("NOT TRIED: SQLite and other programs, which need wasi-sdk");
            return;
        }
        Module M(string name) => new Module(File.ReadAllBytes(Path.Combine(programs, name + ".wasm")));
        Module wasi = M("wasi");
        Test("programs/a database of samples/sqlite that is open when the app is killed", () =>
            Killed(M("sqlite"), wasi)
        );
        Test("programs/calls of POSIX say what Linux says", () =>
        {
            Module calls = M("calls");
            for (int seed = 1; seed <= 40; seed++)
            {
                string at = New();
                using (
                    var p = Process.Start(
                        new ProcessStartInfo(Path.Combine(programs, "calls"), seed + " 400 " + at)
                        {
                            RedirectStandardOutput = true,
                        }
                    )
                )
                {
                    string want = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                    var said = new StringBuilder();
                    new Box(system, new Flash()) { Said = (stream, b) => said.Append(Encoding.UTF8.GetString(b)) }.Run(
                        calls,
                        wasi,
                        "calls",
                        seed + "",
                        "400",
                        "."
                    );
                    string[] a = want.Split('\n'),
                        b = said.ToString().Split('\n');
                    if (a.Length < 400)
                        return "Linux says only " + want;
                    for (int i = 0; i < a.Length; i++)
                        if (i >= b.Length || a[i] != b[i])
                            return "seed "
                                + seed
                                + ": "
                                + (i < b.Length ? b[i] : "nothing")
                                + "\n     and Linux: "
                                + a[i];
                }
            }
            return null;
        });
        Module bank = M("bank");
        foreach (string journal in new[] { "delete", "truncate", "persist", "wal" })
            Test("programs/a bank of SQLite, journal " + journal + ", cut 80 times", () =>
                Bank(bank, wasi, journal, 1, 20, false, out _, out _)
            );
    }

    static void Much()
    {
        Test("much/a limit that is full, and deletes", () =>
        {
            var s = For(New());
            s.MostBytes = 3 << 20;
            var app = new App(s);
            int n = 0;
            for (; ; n++)
            {
                long f = app.Open("f" + n, Create | Writes);
                if (f < 0)
                    break;
                long w = app.Write(f, new byte[1 + n * 37 % 9000]);
                app["close", f, -1].ToString();
                if (w < 0)
                {
                    n++;
                    break;
                }
            }
            for (int i = 0; i < n; i++)
                if (app.Change(0, "f" + i) != 0)
                    return "delete " + i + " of " + n;
            long again = app.Open("again", Create | Writes);
            long r = app.Write(again, new byte[1 << 20]);
            app["close", again, -1].ToString();
            s.Close();
            return r != 1 << 20 ? "after all went: " + r : null;
        });
        // A change writes itself and not all names, and what stands behind the names has an end.
        Test("much/what a change writes among 3,000 names", () =>
        {
            var flash = new Flash();
            var box = new Box(system, flash);
            for (int i = 0; i < 3000; i++)
                box.Change(1, "folder" + i).ToString();
            long before = flash.Written;
            for (int i = 0; i < 1000; i++)
                box.Change(3, "folder" + (i % 2 == 0 ? "1" : "x"), "folder" + (i % 2 == 0 ? "x" : "1")).ToString();
            long each = (flash.Written - before) / 1000;
            int length = Math.Max(flash.Parts[1].Length, flash.Parts[2].Length);
            return each > 48 << 10 ? "each change writes " + each + " bytes"
                : length > 300 << 10 ? "a list has " + length + " bytes"
                : null;
        });
        Test("much/ReadFile of a file with more than 2 GB", () =>
        {
            var s = For(New());
            s.MostBytes = 4L << 30;
            var app = new App(s);
            long f = app.Open("a", Create | Writes);
            if (app["size", f, 3L << 30] < 0)
                return "size";
            string end = End(() => s.ReadFile("a"));
            s.Close();
            return end == "IOException" || end == "WasmTrap" || end == ""
                ? null
                : "one call of the program, and ReadFile ends with " + end;
        });
    }
}
