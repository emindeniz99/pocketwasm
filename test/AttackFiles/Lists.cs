// The form of the lists since the repairs of 2026-12-27: each change goes behind both, and one is flushed in turns. Its turns, its numbers at their ends, and lists that are as long as they may be.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;

static partial class Program
{
    // One file or folder of a list, as files.c has it.
    sealed class Entry
    {
        public int Number,
            Up;
        public string Name;
        public bool IsFolder;
    }

    // A whole list with a right sum: names without content.
    static byte[] ListOf(List<Entry> all, uint version, uint content)
    {
        var s = new MemoryStream();
        void I(uint x) => s.Write(BitConverter.GetBytes(x), 0, 4);
        I(0x31534657);
        I(version);
        I(0);
        I(0);
        foreach (Entry e in all)
        {
            byte[] name = Encoding.UTF8.GetBytes(e.Name);
            I((uint)e.Number);
            I((uint)e.Up);
            for (int i = 0; i < 6; i++)
                I(0);
            I(e.IsFolder ? 1u : 0);
            I((uint)name.Length);
            I(0);
            I(0);
            s.Write(name, 0, name.Length);
            s.Write(new byte[3], 0, -name.Length & 3);
        }
        I(content);
        byte[] b = s.ToArray();
        BitConverter.GetBytes(b.Length).CopyTo(b, 8);
        Sign(b);
        return b;
    }

    static string With(List<Entry> all)
    {
        string at = New();
        File.WriteAllBytes(Path.Combine(at, "files.0"), new byte[0]);
        File.WriteAllBytes(Path.Combine(at, "files.1"), ListOf(all, 7, 0));
        File.WriteAllBytes(Path.Combine(at, "files.2"), ListOf(all, 6, 0));
        return at;
    }

    static List<Entry> Names_(int count, Func<int, string> name)
    {
        return Enumerable.Range(1, count).Select(i => new Entry { Number = i, Name = name(i) }).ToList();
    }

    // The milliseconds that processors worked for this program. Others that run beside it do not make it more, as they do with the clock.
    static long Worked()
    {
        return (long)Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;
    }

    // Start, a change, the names, a delete and a start again, with the time of each.
    static string Uses(string at, int names, Action<string> say = null)
    {
        var s = For(at);
        s.MaxBytes = 1L << 32;
        string last = "";
        long since = Worked();
        string slow = null;
        void Did(string what)
        {
            long took = Worked() - since;
            say?.Invoke(what + " " + took + " ms");
            if (took > 10000)
                slow = slow ?? what + " takes " + took + " ms";
            since = Worked();
        }
        try
        {
            last = "the start";
            s.ReadFile("none");
            Did(last);
            last = "WriteFile";
            s.WriteFile("new", T("x"));
            Did(last);
            last = "WriteFile again";
            s.WriteFile("new", T("y"));
            Did(last);
            last = "FileNames";
            int n = s.FileNames().Length;
            Did(last);
            if (n != names + 1)
                return "FileNames gives " + n + " and not " + (names + 1);
            last = "a delete of a program";
            if (new App(s).Change(0, "new") != 0)
                return "a program cannot delete";
            Did(last);
            last = "Close";
            s.Close();
            Did(last);
            last = "the next start";
            if (s.ReadFile("new") != null)
                return "what was deleted is there";
            Did(last);
        }
        catch (Exception e)
        {
            return last + " ends with " + e.GetType().Name + ": " + e.Message;
        }
        finally
        {
            End(s.Close);
        }
        return slow;
    }

    static void Lists()
    {
        // 45 changes, and the battery dies at each write and flush of them, with each choice of the files that have their last writes.
        Test("lists/the turn of the two, at every change", () =>
        {
            foreach (int kept in new[] { 3, 400 })
            {
                var flash = new Flash();
                var box = new Box(system, flash);
                for (int i = 0; i < kept; i++)
                    box.Put("k" + i, i < 3 ? Many(5000, (char)('a' + i)) : T(""));
                int steps = 0;
                string now = "";
                var have = new SortedDictionary<string, string>(StringComparer.Ordinal);
                for (int k = 0; k < 45; k++)
                {
                    string before = string.Join(" ", have);
                    void Do(Box b)
                    {
                        long r =
                            k % 3 == 0 ? b.Put("x" + k % 5, Many(4000 + k, (char)('A' + k % 26)))
                            : k % 3 == 1 ? b.Change(1, "f" + k)
                            : b.Change(3, "f" + (k - 1), "g" + k);
                        if (r != 0)
                            throw new Exception("change " + k + " gives " + r);
                    }
                    Flash was = flash.Copy();
                    long from = flash.Changes;
                    Do(box);
                    long changes = flash.Changes - from;
                    if (k % 3 == 0)
                        have["x" + k % 5] = S(Many(4000 + k, (char)('A' + k % 26)));
                    else
                    {
                        have.Remove("f" + (k - 1));
                        have[(k % 3 == 1 ? "f" : "g") + k] = "";
                    }
                    now = string.Join(" ", have);
                    // The same change once more on a copy that goes on in the middle of a life: a start does more, so it is cut too.
                    for (int c = 0; c < changes + 12; c++)
                    {
                        Flash f = was.Copy();
                        f.At = f.Changes + c;
                        f.What = "kha"[c % 3];
                        var b = new Box(system, f);
                        try
                        {
                            Do(b);
                        }
                        catch (Gone) { }
                        for (int which = 0; which < 8; which++)
                        {
                            var dead = new Flash();
                            for (int i = 0; i < 3; i++)
                                dead.Parts[i] = f.Parts[i].Dead(new Random(k * 100 + c), which >> i & 1);
                            var found = new Box(system, dead).All();
                            steps++;
                            string has = string.Join(
                                " ",
                                found
                                    .Where(x => x.Key[0] != 'k')
                                    .Select(x => "[" + x.Key + ", " + (x.Value == null ? "" : S(x.Value)) + "]")
                            );
                            if (
                                (has != before && has != now)
                                || found.Count(x => x.Key[0] == 'k') != kept
                                || dead.Parts[3].Length > 0
                            )
                                return "change "
                                    + k
                                    + " cut at "
                                    + c
                                    + ", files "
                                    + which
                                    + ": "
                                    + has
                                    + " and not "
                                    + before
                                    + " or "
                                    + now;
                        }
                    }
                }
                if (steps < 1000)
                    return "only " + steps;
            }
            return null;
        });
        // A list is written anew after a quarter of it, so among many names that is another moment than after eight changes.
        Test("lists/300 changes among 3,000 names, cut", () =>
        {
            var flash = new Flash();
            var all = Names_(3000, i => "n" + i);
            flash.Parts[1].Write(0, ListOf(all, 7, 0));
            flash.Parts[1].Flush();
            var box = new Box(system, flash);
            var random = new Random(3);
            // How long all names are together says which are there, without a look at each.
            long Length(Flash of) => new Box(system, of)[".names", 0];
            long Make(Box b, int k)
            {
                long f = b.Open("f" + k, Create | Writes);
                return f < 0 ? f : b["close", f, -1];
            }
            long before = Length(flash.Copy());
            for (int k = 0; k < 300; k++)
            {
                Flash was = flash.Copy();
                long from = flash.Changes;
                if (Make(box, k) != 0)
                    return "change " + k;
                long changes = flash.Changes - from,
                    after = before + 1 + ("f" + k).Length;
                Flash f = was.Copy();
                var other = new Box(system, f);
                f.At = f.Changes + random.Next((int)changes + 10);
                f.What = "kha"[k % 3];
                try
                {
                    Make(other, k).ToString();
                }
                catch (Gone) { }
                foreach (Flash dead in new[] { f.Dead(random), f.Dead(random), f.Dead(random) })
                    if (Length(dead) is long n && n != before && n != after)
                        return "change "
                            + k
                            + ", cut: the names have "
                            + n
                            + " letters and not "
                            + before
                            + " or "
                            + after;
                if (Length(flash.Dead(random)) != after)
                    return "change " + k + " is lost";
                before = after;
                // The app starts anew now and then.
                if (random.Next(40) == 0)
                    box = new Box(system, flash = flash.Dead(random));
            }
            return null;
        });
        // Any byte of one list is another one: the other list has the last change or the one before.
        Test("lists/each byte of one of the two", () =>
        {
            var flash = new Flash();
            var box = new Box(system, flash);
            for (int i = 0; i < 14; i++)
                box.Put("s" + i, Many(100 + i, 'x'));
            box[".flush", 0].ToString();
            for (int list = 1; list < 3; list++)
            for (int at = 0; at < flash.Parts[list].Length; at += at % 4096 < 700 ? 7 : 341)
            {
                Flash f = flash.Dead(new Random(at));
                f.Parts[list].Now[at] ^= (byte)(1 << at % 8);
                var names = new Box(system, f).All();
                if ((names.Count != 14 && names.Count != 13) || f.Parts[3].Length > 0)
                    return "byte " + at + " of list " + list + ": " + names.Count + " files";
            }
            return null;
        });
        foreach (uint from in new[] { 0xFFFFFFF0u, 0x7FFFFFF0u })
            Test("lists/numbers of changes from " + from + " on", () =>
            {
                var flash = new Flash();
                var all = Names_(1, i => "old");
                flash.Parts[1].Write(0, ListOf(all, from, from));
                flash.Parts[2].Write(0, ListOf(all, from - 1, from));
                var cover = new byte[4096];
                BitConverter.GetBytes(0x31534657).CopyTo(cover, 0);
                BitConverter.GetBytes(from).CopyTo(cover, 4);
                BitConverter.GetBytes(~from).CopyTo(cover, 8);
                flash.Parts[0].Write(0, cover);
                foreach (Part one in flash.Parts)
                    one.Flush();
                for (int k = 0; k < 40; k++)
                {
                    var box = new Box(system, flash);
                    if (box.Put("a", Many(100 + k, 'a')) != 0 || box.Change(1, "d" + k) != 0)
                        return "change " + k + " is refused";
                    flash = flash.Dead(new Random(k));
                    var found = new Box(system, flash).All();
                    if (found.Count != k + 3 || !found.ContainsKey("old") || found["a"].Length != 100 + k)
                        return "after change " + k + " there are " + found.Count + " names";
                }
                return null;
            });
        // As many names as the page allows, made by hand: a program needs hours for them.
        Test("many/200,000 short names", () => Uses(With(Names_(200000, i => "n" + i)), 200000, Say));
        Test("many/20,000 names that begin alike", () =>
            Uses(With(Names_(20000, i => new string('€', 230) + (100000 + i * 7919 % 100000))), 20000, Say)
        );
        // The lists as long as they may be: 16 MB each.
        Test("many/65,000 names of 200 letters", () =>
            Uses(With(Names_(65000, i => i + new string('x', 200))), 65000, Say)
        );
        // It is put aside, which takes steps for each byte.
        Test("many/900 MB of content, and lists that nobody can read", () =>
        {
            string at = New();
            using (var f = File.Create(Path.Combine(at, "files.0")))
                f.SetLength(900 << 20);
            foreach (string list in new[] { "files.1", "files.2" })
                File.WriteAllBytes(Path.Combine(at, list), Many(5000, 'x'));
            var s = For(at);
            s.MaxBytes = 1L << 32;
            string end = End(() => s.WriteFile("new", T("x")));
            s.Close();
            long aside = new FileInfo(Path.Combine(at, "files.0.damaged")).Length;
            foreach (string one in Directory.GetFiles(at))
                File.Delete(one);
            return end == "" && aside == 900 << 20
                ? null
                : "ends with '" + end + "', and " + aside + " bytes are aside";
        });
        // What a large game may have.
        Test("many/3 folders in each other, and 5,000 files at the end", () => Uses(With(Deep(3, 5000)), 5000, Say));
        Test("many/2,000 folders in each other, and 15,000 files at the end", () =>
            Uses(With(Deep(2000, 15000)), 15000, Say)
        );
    }

    // Folders in each other, and files in the last one.
    static List<Entry> Deep(int folders, int files)
    {
        var all = new List<Entry>();
        for (int i = 1; i <= folders; i++)
            all.Add(
                new Entry
                {
                    Number = i,
                    Up = i - 1,
                    Name = "d",
                    IsFolder = true,
                }
            );
        for (int i = 1; i <= files; i++)
            all.Add(
                new Entry
                {
                    Number = folders + i,
                    Up = folders,
                    Name = "f" + i,
                }
            );
        return all;
    }

    static void Say(string what)
    {
        if (only != null)
            Console.WriteLine("   " + what);
    }
}
