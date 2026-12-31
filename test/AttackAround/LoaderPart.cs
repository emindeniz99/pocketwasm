// The folder of modules: files that are damaged, exchanged or locked, a device without room or rights, two writers, a game that ends between any two steps. Linux only: it uses /sys, /dev/shm and symbolic links.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using PocketWasm;

static class LoaderPart
{
    static byte[] U(int n)
    {
        var r = new List<byte>();
        do
        {
            r.Add((byte)(n > 127 ? n & 127 | 128 : n));
            n >>= 7;
        } while (n != 0);
        return r.ToArray();
    }

    // A small module whose function "which" gives a number, so each file is another one. fill: bytes of a custom section, to make it longer.
    static byte[] File_(int which, int fill = 0)
    {
        var b = new List<byte> { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0, 1, 5, 1, 0x60, 0, 1, 0x7F, 3, 2, 1, 0, 7, 9, 1, 5 };
        b.AddRange(Encoding.ASCII.GetBytes("which"));
        b.AddRange(new byte[] { 0, 0 });
        b.AddRange(
            new byte[]
            {
                10,
                8,
                1,
                6,
                0,
                0x41,
                (byte)(which & 127 | 128),
                (byte)(which >> 7 & 127 | 128),
                (byte)(which >> 14),
                0x0B,
            }
        );
        if (fill > 0)
        {
            b.Add(0);
            b.AddRange(U(fill + 2));
            b.Add(1);
            b.Add((byte)'x');
            b.AddRange(new byte[fill]);
        }
        return b.ToArray();
    }

    static string Which(Module m)
    {
        return m == null ? "none" : new Instance(m).Call("which") + "";
    }

    static string Find(
        string folder,
        string name = "plugin",
        int version = 0,
        FileCheck check = null,
        int last = int.MaxValue
    )
    {
        string r = null;
        string end = Tests.End(() => r = Which(new Loader(folder, check).Find(name, version, last)));
        return end == "" ? r : end;
    }

    static int folders;

    static string New()
    {
        string r = Path.Combine(
            Path.GetTempPath(),
            "around-" + Guid.NewGuid().ToString("N").Substring(0, 8) + "-" + folders++
        );
        Directory.CreateDirectory(r);
        return r;
    }

    static string Copy(string folder)
    {
        string r = New();
        foreach (string f in Directory.GetFiles(folder))
            File.Copy(f, Path.Combine(r, Path.GetFileName(f)));
        return r;
    }

    static string Place(string folder, int place, string name = "plugin")
    {
        return folder + "/" + name + "." + place;
    }

    static string At(string folder, int place)
    {
        return File.Exists(Place(folder, place))
            ? Convert.ToBase64String(File.ReadAllBytes(Place(folder, place)))
            : null;
    }

    // What is there when the game ends in the middle of Keep, after n bytes, or after all of them. Keep says itself where it writes: to the one place whose file is another one then. The other one it may not touch.
    static void KeepCut(string folder, int version, byte[] file, int written, FileCheck check = null)
    {
        string whole = Copy(folder);
        new Loader(whole, check).Keep("plugin", version, file);
        int to = At(whole, 0) != At(folder, 0) ? 0 : 1;
        if (At(whole, to) == null || At(whole, 1 - to) != At(folder, 1 - to))
            throw new InvalidOperationException("Keep changed both places, or none, for version " + version);
        byte[] b = File.ReadAllBytes(Place(whole, to));
        File.WriteAllBytes(Place(folder, to), b.Take(written < 0 ? b.Length : Math.Min(written, b.Length)).ToArray());
    }

    // Another process of the same game, which keeps a new version again and again.
    public static int KeepMany(string folder)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var l = new Loader(folder, null);
        byte[] file = File_(5);
        for (int i = 2; clock.ElapsedMilliseconds < 8000; i++)
            try
            {
                l.Keep("plugin", i, file);
            }
            catch (IOException) { }
        return 0;
    }

    static void Other(Tests t)
    {
#if IL2CPP
        t.Note("NOT TRIED: a second process, which a program of IL2CPP cannot start");
#else
        string f = New(),
            end = "";
        new Loader(f, null).Keep("plugin", 1, File_(5));
        int none = 0,
            rounds = 0;
        using (
            var other = System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(
                    Environment.ProcessPath,
                    "\"" + typeof(LoaderPart).Assembly.Location + "\" keepmany \"" + f + "\""
                )
            )
        )
        {
            var l = new Loader(f, null);
            while (!other.HasExited)
            {
                rounds++;
                try
                {
                    if (l.Find("plugin") == null)
                        none++;
                }
                catch (Exception e)
                {
                    end = e.GetType().Name;
                }
            }
        }
        t.Same("find while another process keeps: exceptions", end, "");
        t.Check(
            "find while another process keeps",
            none == 0,
            none + " of " + rounds + " times nothing, and there was a good file all the time"
        );
#endif
    }

    public static int KeepOnce(string folder)
    {
        var l = new Loader(folder, null);
        l.Keep("plugin", 1, File_(1));
        l.Keep("plugin", 2, File_(2));
        // Over version 1, while version 2 lies beside it.
        l.Keep("plugin", 3, File_(3));
        // The same number again: another file, and the one before goes.
        l.Keep("plugin", 3, File_(4));
        return 0;
    }

    // trace: what strace saw of KeepOnce.
    public static void All(Tests t, string trace)
    {
        if (trace != null)
            Synced(t, File.ReadAllLines(trace));
        Damaged(t);
        Ends(t);
        Device(t);
        Names(t);
        Two(t);
        Other(t);
        Versions(t);
        Signed(t);
        Changed(t);
    }

    // A good file may go, by a deletion or by another one that is written over it, only when the newer one is on the disk. Without fsync, or fdatasync, a file system may do the second thing first, and a battery that dies between leaves none.
    static void Synced(Tests t, string[] lines)
    {
        string steps = "";
        // Two in a row: the good file once more before the next one, for the app that wrote it may have ended before its flush. proof/Loader.tla.
        foreach (string l in lines)
            if (l.Contains("fsync(") || l.Contains("fdatasync("))
                steps += "disk ";
            else if (l.Contains("/plugin.") && !l.Contains("plugin.lock"))
                foreach (int place in new[] { 0, 1 })
                    if (l.Contains("plugin." + place) && (l.Contains("O_CREAT") || l.Contains("O_TRUNC")))
                        steps += "write " + place + " ";
                    // An unlink of what is not there does nothing.
                    else if (l.Contains("plugin." + place) && l.Contains("unlink(") && !l.Contains("ENOENT"))
                        steps += "delete " + place + " ";
        t.Same(
            "each file is on the disk before the one in the other place goes",
            steps,
            "write 0 disk disk write 1 disk disk write 0 disk disk write 1 disk delete 0 "
        );
    }

    static void Damaged(Tests t)
    {
        string bad = "";
        string f = New();
        new Loader(f, null).Keep("plugin", 3, File_(3));
        byte[] whole = File.ReadAllBytes(Place(f, 0));
        for (int i = 0; i <= whole.Length; i++)
        {
            File.WriteAllBytes(Place(f, 0), whole.Take(i).ToArray());
            string cut = Find(f);
            if (cut != (i == whole.Length ? "3" : "none"))
                bad += "cut " + i + ": " + cut + " ";
            for (int bit = 0; i < whole.Length && bit < 8; bit++)
            {
                byte[] b = (byte[])whole.Clone();
                b[i] ^= (byte)(1 << bit);
                File.WriteAllBytes(Place(f, 0), b);
                string got = Find(f);
                if (got != "none")
                    bad += "bit " + i + ": " + got + " ";
            }
            File.WriteAllBytes(Place(f, 0), whole.Concat(new byte[i + 1]).ToArray());
            string more = Find(f);
            if (more != "none")
                bad += "zeros behind " + i + ": " + more + " ";
            File.WriteAllBytes(Place(f, 0), new byte[i]);
            string zeros = Find(f);
            if (zeros != "none")
                bad += "only zeros " + i + ": " + zeros + " ";
        }
        t.Same("damaged files are not used", bad, "");
        // What random damage does to the good one beside: nothing.
        var random = new Random(1);
        for (int i = 0; i < 2000; i++)
        {
            byte[] b = (byte[])whole.Clone();
            for (int k = random.Next(1, 9); k > 0; k--)
                b[random.Next(b.Length)] = (byte)random.Next(256);
            if (b.SequenceEqual(whole))
                continue;
            File.WriteAllBytes(Place(f, 0), b);
            File.WriteAllBytes(Place(f, 1), whole);
            string got = Find(f);
            if (got != "3")
            {
                bad += got;
                break;
            }
        }
        t.Same("a damaged file beside a good one", bad, "");
    }

    // Each state of the folder that a chain of three downloads can leave when each of them is cut anywhere. There is always the newest one that was kept whole. And beside it the one before, but for a write that was cut over that one, or one of the same number.
    static void Ends(Tests t)
    {
        string bad = "",
            start = New();
        int states = 0;
        new Loader(start, null).Keep("plugin", 1, File_(1));
        Action<string, int, int> step = null;
        // cut: so many bytes were written, or -1 for all, or -2 for all and then the same file again, which changes nothing.
        step = (folder, version, last) =>
        {
            foreach (int cut in new[] { 0, 1, 20, 40, -1, -2 })
            {
                string here = Copy(folder);
                KeepCut(here, version, File_(version), cut < 0 ? -1 : cut);
                if (cut == -2)
                    new Loader(here, null).Keep("plugin", version, File_(version));
                int newest = cut < 0 ? version : last;
                string want = newest + ", before it " + (cut < 0 ? last + "" : "none"),
                    got = Find(here) + ", before it " + Find(here, last: newest - 1);
                states++;
                if (got != want)
                    bad += "version " + version + " cut " + cut + ": " + got + " and not " + want + "; ";
                if (version < 4)
                    step(here, version + 1, cut < 0 ? version : last);
            }
        };
        step(start, 2, 1);
        t.Same("the game ends between two steps, three times one after the other", bad, "");
        t.Note(states + " states of the folder");

        // The game takes version 2 of the two, for its configuration changed. The next download is cut.
        string f = New();
        new Loader(f, null).Keep("plugin", 2, File_(2));
        File.Move(Place(f, 0), Place(f, 1));
        byte[] good = File.ReadAllBytes(Place(f, 1));
        string other = New();
        new Loader(other, null).Keep("plugin", 3, File_(3));
        File.Copy(Place(other, 0), Place(f, 0));
        FileCheck check = (n, v, file) => v != 3;
        t.Same("before", Find(f, "plugin", 0, check), "2");
        KeepCut(f, 4, File_(4), 10, check);
        t.Same("a file that the game refuses is written over first", Find(f, "plugin", 0, check), "2");
    }

#if IL2CPP
    [System.Runtime.InteropServices.DllImport("libc")]
    static extern int symlink(string to, string link);
#endif

    static void Device(Tests t)
    {
        // A disk that is full: a folder in memory with a limit cannot be made without rights, so a link leads to the device that is always full.
        string f = New();
        new Loader(f, null).Keep("plugin", 1, File_(1));
#if IL2CPP
        symlink("/dev/full", Place(f, 1));
#else
        File.CreateSymbolicLink(Place(f, 1), "/dev/full");
#endif
        // Find would read that device for ever, so only the write is tried, and then the link goes.
        string end = null;
        var write = new Thread(() => end = Tests.End(() => File.WriteAllBytes(Place(f, 1), File_(2))))
        {
            IsBackground = true,
        };
        write.Start();
        write.Join(5000);
        t.Check("a full disk is an IOException", end != null && end.StartsWith("IOException"), end);
        File.Delete(Place(f, 1));
        t.Same("and the old one is there", Find(f), "1");

        // Folders without rights: one of the kernel's, where not even root writes.
        t.Check(
            "a folder without rights",
            Tests
                .End(() => new Loader("/sys", null).Keep("plugin", 1, File_(1)))
                .StartsWith("UnauthorizedAccessException"),
            Tests.End(() => new Loader("/sys", null).Keep("plugin", 1, File_(1)))
        );
        t.Same("find in a folder that is not there", Find("/nowhere/at/all"), "none");

        // One of the two files cannot be read, because another program has it open: a virus scanner, a backup, the second game. The good one is the other.
        foreach (int locked in new[] { 0, 1 })
        {
            f = New();
            new Loader(f, null).Keep("plugin", 1, File_(1));
            KeepCut(f, 2, File_(2), -1);
            using (new FileStream(Place(f, locked), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                t.Same("one file cannot be read: " + locked, Find(f), locked == 0 ? "2" : "1");
                // A download comes just then. Whether it can be kept or not, a whole one is there at each moment.
                Tests.End(() => new Loader(f, null).Keep("plugin", 3, File_(3)));
                t.Check(
                    "one file cannot be read, and a new one comes: " + locked,
                    Find(f) is "1" or "2" or "3",
                    Find(f)
                );
            }
            t.Check("and after that: " + locked, Find(f) is "2" or "3", Find(f));
        }
        // The old one cannot be deleted: Keep has done its work, for the new one is there.
        f = New();
        new Loader(f, null).Keep("plugin", 1, File_(1));
        using (File.Open(Place(f, 0), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            // On Windows, and in Unity, nobody can flush a file then. Keep says so, or it has done its work.
            string said = Tests.End(() => new Loader(f, null).Keep("plugin", 1, File_(2))),
                there = Find(f);
            t.Check(
                "while another one reads the old one",
                said == "" ? there == "2" : said.StartsWith("IOException") && there == "1",
                said + there
            );
        }
    }

    static void Names(Tests t)
    {
        string f = New();
        foreach (
            string name in new[] { "../plugin", "a/b", "a\\b", "a.b", "A", "ä", "a b", "a\0b", ":", "a:b", "*", "~" }
        )
            t.Check(
                "name " + name.Replace("\0", "(zero)"),
                Tests.End(() => new Loader(f, null).Keep(name, 1, File_(1))).StartsWith("ArgumentException")
                    && Tests.End(() => new Loader(f, null).Find(name)).StartsWith("ArgumentException")
            );
        string longName = new string('a', 300);
        t.Same("a name of 300 letters: find", Find(f, longName), "none");
        string end = null;
        try
        {
            new Loader(f, null).Keep(longName, 1, File_(1));
            end = "kept";
        }
        catch (IOException)
        {
            end = "IOException";
        }
        catch (Exception e)
        {
            end = e.GetType().Name;
        }
        t.Same("a name of 300 letters: keep", end, "IOException");
        t.Same("nothing was written", Directory.GetFiles(f).Length, 0);
        string taken = "";
        foreach (string name in new[] { "con", "prn", "aux", "nul", "com1", "lpt1" })
            if (Tests.End(() => new Loader(f, null).Keep(name, 1, File_(1))) == "")
                taken += name + " ";
        t.Same("names that Windows keeps for devices", taken, "");
    }

    // Two games, or two threads, that keep the same new version at once. .NET locks files between processes the same way as between two streams of one.
    static void Two(Tests t)
    {
        int lost = 0,
            find = 0,
            rounds = 0;
        string firstFind = null,
            other = null;
        byte[][] files = Enumerable.Range(0, 200).Select(i => File_(i + 1, 3000)).ToArray();
        string f = New();
        new Loader(f, null).Keep("plugin", 1, files[0]);
        var barrier = new Barrier(3);
        bool stop = false;
        int version = 1;
        ThreadStart writer = () =>
        {
            for (; ; )
            {
                barrier.SignalAndWait();
                if (Volatile.Read(ref stop))
                    return;
                try
                {
                    new Loader(f, null).Keep("plugin", version, files[version % 200]);
                }
                catch (IOException) { }
                catch (Exception e)
                {
                    other = e.GetType().Name;
                }
                barrier.SignalAndWait();
            }
        };
        Thread one = new Thread(writer),
            two = new Thread(writer);
        one.Start();
        two.Start();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 8000)
        {
            rounds++;
            version++;
            barrier.SignalAndWait();
            // A third one that only starts.
            string meanwhile = Find(f);
            if (meanwhile.Contains("Exception"))
            {
                find++;
                firstFind = firstFind ?? meanwhile;
            }
            barrier.SignalAndWait();
            if (Find(f) == "none")
            {
                lost++;
                new Loader(f, null).Keep("plugin", version, files[version % 200]);
            }
        }
        stop = true;
        barrier.SignalAndWait();
        t.Note(rounds + " rounds of two that write: lost " + lost + ", find failed " + find);
        t.Same("two that keep at once lose nothing", lost > 0 ? "all files gone" : "", "");
        t.Same("find while another one keeps", find > 0 ? "an exception" : "", "");
        if (firstFind != null)
            t.Note(firstFind);
        t.Same("two at once: other exceptions", other, "");
    }

    static void Versions(Tests t)
    {
        string f = New();
        new Loader(f, null).Keep("plugin", 5, File_(5));
        t.Same("a higher one than asked for", Find(f, "plugin", 3), "5");
        t.Same("a lower one", Find(f, "plugin", 6), "none");
        // Another name's file: the game's check gets the name and says no; without a check nobody does.
        new Loader(f, null).Keep("rules", 7, File_(7));
        File.Copy(Place(f, 0, "rules"), Place(f, 0), true);
        t.Same(
            "the file of another name, with a check",
            Find(f, "plugin", 0, (n, v, file) =>
                new Instance(new Module(file)).Call("which") == (n == "plugin" ? 5 : 7)
            ),
            "none"
        );
        foreach (int v in new[] { int.MinValue, -1, 0, int.MaxValue })
        {
            f = New();
            new Loader(f, null).Keep("plugin", v, File_(1));
            t.Same("version " + v, Find(f, "plugin", v), "1");
        }
        // A broken download never takes the place of a good one.
        f = New();
        new Loader(f, null).Keep("plugin", 5, File_(5));
        foreach (
            byte[] b in new[]
            {
                new byte[0],
                new byte[] { 1 },
                File_(6).Take(30).ToArray(),
                Encoding.ASCII.GetBytes("<html>404</html>"),
            }
        )
        {
            t.Same(
                "a broken download of " + b.Length,
                Tests.End(() => new Loader(f, null).Keep("plugin", 6, b)),
                "WasmTrap Malformed"
            );
            t.Same("the good one after " + b.Length, Find(f), "5");
        }
        t.Same(
            "null is no file",
            Tests.End(() => new Loader(f, null).Keep("plugin", 6, null)).Split(':')[0],
            "ArgumentNullException"
        );
    }

    static void Signed(Tests t)
    {
        // VersionOf reads bytes that nobody has checked.
        var random = new Random(3);
        string bad = "";
        byte[] start = File_(1)
            .Concat(
                new byte[]
                {
                    0,
                    0x0E,
                    5,
                    (byte)'a',
                    (byte)'b',
                    (byte)'o',
                    (byte)'u',
                    (byte)'t',
                    6,
                    (byte)'p',
                    (byte)'l',
                    (byte)'u',
                    (byte)'g',
                    (byte)'i',
                    (byte)'n',
                    3,
                }
            )
            .ToArray();
        t.Same("the version of a file", Signature.VersionOf(start), 3);
        FileCheck check = Signature.Of(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());
        for (int i = 0; i < 100000; i++)
        {
            byte[] b = start.Take(random.Next(4) == 0 ? random.Next(start.Length + 1) : start.Length).ToArray();
            for (int k = random.Next(6); k > 0 && b.Length > 0; k--)
                b[random.Next(b.Length)] = (byte)random.Next(256);
            string end = Tests.End(() => Signature.VersionOf(b));
            if (end != "")
                bad = end;
            if (i % 100 == 0)
            {
                end = Tests.End(() =>
                {
                    if (check("plugin", 3, b))
                        throw new Exception("taken");
                });
                if (end != "WasmTrap Malformed")
                    bad = end;
            }
        }
        t.Same("random files and their version", bad, "");
    }

    // The game downloads into one array again and again. Functions are read at their first call, long after the check, so the text of Module and Loader asks for a copy then. The file on the disk is a copy of its own.
    static void Changed(Tests t)
    {
        byte[] room = File_(1);
        string f = New();
        var i = new Instance(new Loader(f, null).Keep("plugin", 1, (byte[])room.Clone()));
        File_(2).CopyTo(room, 0);
        t.Same(
            "the array of a download is used again",
            i.Call("which") + " " + new Instance(new Loader(f, null).Find("plugin")).Call("which"),
            "1 1"
        );
    }
}
