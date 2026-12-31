// A real disk that something else fills to the last byte, while a program deletes and saves, and the app starts again. For .NET (Program.cs) and for the app of phone/, so it keeps to C# 9 and takes nothing of the tests.
// The first start fills the disk and ends there. The second one finds it full, goes on, and gives all of it back. Each step is said in a line.
using System;
using System.IO;
using PocketWasm;

static class FullDisk
{
    const int Files = 40,
        Size = 20000;
    static int made;

    // What was lost or is another one. That a full disk refuses something is a line and no fault.
    public static int Wrong;

    static string Filler(string root)
    {
        return Path.Combine(root, "filler");
    }

    // Everything that takes the room, and nothing else.
    static void Empty(string root)
    {
        if (Directory.Exists(Filler(root)))
            Directory.Delete(Filler(root), true);
    }

    // Until not one more sector is there. Gives the bytes. A new file each time: a disk that writes each block to a new place has no room in an old one.
    public static long Fill(string root)
    {
        Directory.CreateDirectory(Filler(root));
        string name = Path.Combine(Filler(root), "f" + made++);
        long all = 0;
        foreach (int part in new[] { 4 << 20, 1 << 16, 4096, 512 })
            try
            {
                using (var s = new FileStream(name, FileMode.Append, FileAccess.Write, FileShare.None, 1))
                    for (var b = new byte[part]; ; all += part)
                    {
                        // Not zeros, which some disks do not write.
                        for (int i = 0; i < part; i += 8)
                            b[i] = (byte)(all >> 9 ^ i);
                        s.Write(b, 0, part);
                        s.Flush(true);
                    }
            }
            catch (IOException) { }
        return all;
    }

    static byte[] Bytes(int seed, int length)
    {
        var b = new byte[length];
        for (int i = 0; i < length; i++)
            b[i] = (byte)(seed * 31 + i / 100);
        return b;
    }

    static bool Same(byte[] a, byte[] b)
    {
        if (a == null || a.Length != b.Length)
            return false;
        for (int i = 0; i < a.Length; i++)
            if (a[i] != b[i])
                return false;
        return true;
    }

    static string End(Action a)
    {
        try
        {
            a();
            return "works";
        }
        catch (Exception e) when (e is IOException || e is WasmTrap || e is UnauthorizedAccessException)
        {
            return "is refused (" + e.GetType().Name + ")";
        }
    }

    static Services For(Module files, string root)
    {
        return new Services { Files = files, Folder = Path.Combine(root, "files") };
    }

    // How many of the files are there, each whole. save has to be one of the two.
    static int Look(Services s, Action<string> say, string when, int save, int other)
    {
        int there = 0;
        for (int i = 0; i < Files; i++)
        {
            byte[] b = s.ReadFile("f" + i);
            if (b != null)
                there++;
            if (b != null && !Same(b, Bytes(i, Size)))
            {
                Wrong++;
                say("WRONG " + when + ": f" + i + " has other bytes");
            }
        }
        byte[] is_ = s.ReadFile("save");
        int which =
            Same(is_, Save(save)) ? save
            : Same(is_, Save(other)) ? other
            : 0;
        if (which == 0)
        {
            Wrong++;
            say("WRONG " + when + ": save has " + (is_ == null ? "nothing" : is_.Length + " bytes of something else"));
        }
        say(when + ": " + there + " files, all whole; save number " + which);
        return there;
    }

    // Number 2 is longer than number 1, so it needs room.
    static byte[] Save(int number)
    {
        return Bytes(100 + number, number * 7000);
    }

    static void Delete(Services s, string root, int from, int to, Action<string> say, string when)
    {
        var app = new App(s);
        int works = 0;
        long said = 0;
        for (int i = from; i < to; i++)
        {
            long r = app.Change(0, "f" + i);
            if (r == 0)
                works++;
            else
                said = r;
            Fill(root);
        }
        say(
            when
                + ": a program deletes, and something else takes what becomes free: "
                + works
                + " of "
                + (to - from)
                + " work"
                + (works < to - from ? ", the others say " + said : "")
        );
    }

    // root is a folder that this may use. start: 1, 2 and so on. False: end the app, and start it again.
    public static bool Run(Module files, string root, int start, Action<string> say)
    {
        // Too often: give the room back, whatever is.
        if (start > 3)
        {
            Empty(root);
            say("start " + start + ": gave up, and the disk has its room again");
            Wrong++;
            return true;
        }
        Services s = For(files, root);
        if (start == 1)
        {
            Empty(root);
            string folder = Path.Combine(root, "files");
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            for (int i = 0; i < Files; i++)
                s.WriteFile("f" + i, Bytes(i, Size));
            s.WriteFile("save", Save(1));
            long all = Fill(root) + Fill(root);
            say("filled " + (all >> 20) + " MB");
            say("full: WriteFile over save, which needs more room, " + End(() => s.WriteFile("save", Save(2))));
            Look(s, say, "full", 1, 2);
            Delete(s, root, 0, 10, say, "full");
            say("full: Close " + End(s.Close));
            s = For(files, root);
            Look(s, say, "full, after Close", 1, 2);
            // The app ends here with its files open, and the disk stays full.
            return false;
        }
        say("start " + start + ", the disk has " + Fill(root) + " bytes more, which are taken now");
        int there = Look(s, say, "full, after a start", 1, 2);
        Delete(s, root, 10, 20, say, "full, after a start");
        int left = Look(s, say, "full, after the deletes", 1, 2);
        // The game deletes something of its own.
        string first = Directory.GetFiles(Filler(root))[0];
        File.Delete(first);
        say("the game deleted a file of its own: WriteFile over save " + End(() => s.WriteFile("save", Save(2))));
        Empty(root);
        say("the disk has its room again: WriteFile over save " + End(() => s.WriteFile("save", Save(2))));
        s.Close();
        s = For(files, root);
        if (Look(s, say, "with room, after Close", 2, 2) != left || there < left)
        {
            Wrong++;
            say("WRONG files went that nobody deleted");
        }
        s.Close();
        foreach (string one in Directory.GetFiles(Path.Combine(root, "files")))
            if (one.EndsWith(".damaged", StringComparison.Ordinal))
            {
                Wrong++;
                say("WRONG a full disk counts as damage: " + Path.GetFileName(one));
            }
        return true;
    }
}
