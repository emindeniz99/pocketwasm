#if FILES
// For cut.sh: a program does the same row of things with its files each time, and is ended somewhere. "filework MODULES FOLDER SEED FIRST": does them from FIRST on, and writes what each one said into FOLDER/../said.
// "filecheck MODULES FOLDER SEED": the files have to be those after the things that were done, with the one that was cut either done or not, and nothing may be left over.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using WasmCore;

static class CutPart
{
    const int Create = 1,
        Folder = 2,
        New = 4,
        Empty = 8,
        Reads = 16,
        Writes = 32,
        Count = 45;

    sealed class Thing
    {
        public string What,
            A,
            B,
            Text = "";
    }

    static List<Thing> Things(int seed)
    {
        var random = new Random(seed);
        var r = new List<Thing>();
        string Name()
        {
            return new[] { "", "sub/", "other/" }[random.Next(3)] + "abcde"[random.Next(5)];
        }
        r.Add(new Thing { What = "folder", A = "sub" });
        r.Add(new Thing { What = "folder", A = "other" });
        for (int i = 0; i < Count; i++)
        {
            int k = random.Next(12);
            string text = i + new string((char)('a' + i % 26), random.Next(4) * 700 + 5);
            r.Add(
                new Thing
                {
                    What =
                        k < 2 ? "put"
                        : k < 5 ? "game"
                        : k < 8 ? "rename"
                        : k < 9 ? "remove"
                        : k < 10 ? "replace"
                        : k < 11 ? "open remove"
                        : "add",
                    A = Name(),
                    B = Name(),
                    Text = text,
                }
            );
        }
        return r;
    }

    // Does it on a list of names: null when it cannot be done.
    static Dictionary<string, string> Model(Dictionary<string, string> was, Thing t)
    {
        var r = new Dictionary<string, string>(was);
        switch (t.What)
        {
            case "folder":
                if (r.ContainsKey(t.A))
                    return null;
                r[t.A] = "/";
                return r;
            case "put":
            case "game":
                r[t.A] = t.Text;
                return r;
            case "add":
                if (!r.ContainsKey(t.A))
                    return null;
                r[t.A] += t.Text;
                return r;
            case "rename":
                if (!r.ContainsKey(t.A))
                    return null;
                string text = r[t.A];
                r.Remove(t.A);
                r[t.B] = text;
                return r;
            case "replace":
                r[t.A] = t.Text;
                return r;
            default:
                return r.Remove(t.A) ? r : null;
        }
    }

    static bool Do(FilesPart.App a, Thing t)
    {
        switch (t.What)
        {
            case "folder":
                return a.Change(1, t.A) >= 0;
            case "put":
            case "add":
            {
                long f = a.Open(t.A, t.What == "put" ? Create | Empty | Writes : Writes);
                if (f < 0)
                    return false;
                if (t.What == "add")
                    a["seek", f, 0, 2].ToString();
                bool good = a.Write(f, t.Text) == t.Text.Length;
                return a["close", f, -1] >= 0 && good;
            }
            case "game":
                try
                {
                    a.Services.WriteFile(t.A, Encoding.UTF8.GetBytes(t.Text));
                    return true;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    return false;
                }
            case "rename":
                return a.Change(3, t.A, t.B) >= 0;
            // As a careful program saves: beside, to the disk, and then the name.
            case "replace":
            {
                long f = a.Open("new", Create | Empty | Writes);
                if (f < 0)
                    return false;
                bool good = a.Write(f, t.Text) == t.Text.Length;
                if (a["close", f, -1] < 0 || !good)
                    return false;
                return a.Change(3, "new", t.A) >= 0;
            }
            case "remove":
                return a.Change(0, t.A) >= 0;
            default:
            {
                long f = a.Open(t.A, Reads);
                if (f < 0)
                    return false;
                bool good = a.Change(0, t.A) >= 0;
                a.Read(f);
                return a["close", f, -1] >= 0 && good;
            }
        }
    }

    public static int Work(string modules, string folder, int seed)
    {
        FilesPart.Load(modules);
        var a = new FilesPart.App(folder, 1 << 24);
        string said = Path.Combine(folder, "..", "said");
        int first = File.Exists(said) ? File.ReadAllLines(said).Length : 0;
        var all = Things(seed);
        for (int i = first; i < all.Count; i++)
        {
            bool good = Do(a, all[i]);
            File.AppendAllText(said, (good ? "yes" : "no") + "\n");
        }
        a.Services.Close();
        return 0;
    }

    public static int Check(string modules, string folder, int seed)
    {
        FilesPart.Load(modules);
        string file = Path.Combine(folder, "..", "said");
        string[] said = File.Exists(file) ? File.ReadAllLines(file) : new string[0];
        var all = Things(seed);
        // Each state that the files may be in. A thing that said no may have done a part of a text, where it writes into a file that is there.
        var may = new List<Dictionary<string, string>> { new Dictionary<string, string>() };
        var loose = new HashSet<string>();
        for (int i = 0; i <= said.Length && i < all.Count; i++)
        {
            var next = new List<Dictionary<string, string>>();
            Thing t = all[i];
            foreach (var one in may)
            {
                var then = Model(one, t);
                bool cut = i == said.Length || said[i] == "cut",
                    yes = !cut && said[i] == "yes";
                if (yes && then == null)
                    continue;
                if (then != null && (yes || cut))
                    next.Add(then);
                if (!yes)
                {
                    next.Add(one);
                    if (t.What == "put" && !one.ContainsKey(t.A))
                    {
                        var made = new Dictionary<string, string>(one);
                        made[t.A] = "";
                        next.Add(made);
                    }
                }
            }
            if (i == said.Length || said[i] != "yes")
                if (t.What == "put" || t.What == "add")
                    loose.Add(t.A);
            if (i < said.Length && said[i] == "yes" && t.What != "add")
            {
                loose.Remove(t.A);
                if (t.What == "rename")
                    loose.Remove(t.B);
            }
            if (next.Count == 0)
            {
                Console.WriteLine("said yes to what cannot be: " + i + " " + t.What + " " + t.A);
                return 1;
            }
            may = next;
        }
        string end = Tests.End(() => new FilesPart.App(folder, 1 << 24).Services.FileNames());
        if (end != "")
        {
            Console.WriteLine("it does not begin: " + end);
            return 1;
        }
        var a = new FilesPart.App(folder, 1 << 24);
        var names = a.Services.FileNames();
        string about =
            said.Length < all.Count ? said.Length + " " + all[said.Length].What + " " + all[said.Length].A : "the end";
        var got = names
            .Where(n => n != "new")
            .ToDictionary(n => n, n => Encoding.UTF8.GetString(a.Services.ReadFile(n)));
        bool Is(Dictionary<string, string> one)
        {
            var files = one.Where(x => x.Value != "/").ToDictionary(x => x.Key, x => x.Value);
            return files.Count == got.Count
                && files.All(x =>
                    got.TryGetValue(x.Key, out string text) && (text == x.Value || loose.Contains(x.Key))
                );
        }
        if (!may.Any(Is))
        {
            Console.WriteLine(
                "cut in "
                    + about
                    + ": the files are "
                    + string.Join(", ", got.Select(x => x.Key + "=" + Short(x.Value)))
                    + " and may be "
                    + string.Join(
                        " or ",
                        may.Select(one =>
                            string.Join(", ", one.Where(x => x.Value != "/").Select(x => x.Key + "=" + Short(x.Value)))
                        )
                    )
            );
            return 1;
        }
        a.Services.Close();
        int there = Directory.GetFiles(folder).Count(f => !Path.GetFileName(f).StartsWith("index."));
        if (there != names.Length)
        {
            Console.WriteLine(
                "cut in " + about + ": " + (there - names.Length) + " files without a name are left over"
            );
            return 2;
        }
        return 0;
    }

    // For the part torn: 300 files at the first run. At each later one the program gives one of them the times that make the first block of the index end like a whole file, as in Torn of test/Wasi, and goes on with other changes.
    public static int Torn(string modules, string folder)
    {
        FilesPart.Load(modules);
        var a = new FilesPart.App(folder, 1 << 24);
        Func<int, string> name = i => (i == 0 ? new string('n', 28) : "") + "f" + (100 + i);
        if (a.Services.FileNames().Length == 0)
        {
            for (int i = 0; i < 300; i++)
                a.Services.WriteFile(name(i), new byte[1]);
            a.Services.Close();
            return 0;
        }
        string index = Directory.GetFiles(folder, "index.?")[0];
        byte[] block = File.ReadAllBytes(index).Take(4096).ToArray();
        long read = 0,
            written = -1;
        for (uint free = 1; written < 0; free++)
        {
            read = (long)0x40000000 << 32 | free;
            BitConverter.GetBytes(read).CopyTo(block, 4096 - 16);
            BitConverter.GetBytes(1).CopyTo(block, 4096 - 8);
            written = (long)Reader.Sum(block, 4092) << 32 | 1;
        }
        if (a["times", 3, 0, a.Text(0, name(112)), read, written] != 0)
            throw new Exception("no times");
        a.Services.WriteFile("more", new byte[5]);
        a.Change(1, "folder");
        a.Change(0, "more");
        a.Change(2, "folder");
        a.Services.Close();
        return 0;
    }

    public static int TornCheck(string modules, string folder)
    {
        FilesPart.Load(modules);
        var a = new FilesPart.App(folder, 1 << 24);
        int names = a.Services.FileNames().Count(n => n != "more");
        a.Services.WriteFile("later", new byte[1]);
        a.Services.Close();
        int after = a.Services.FileNames().Count(n => n != "more");
        if (names != 300 || after != 301)
            Console.WriteLine(names + " names of 300, and " + after + " after one more");
        return names == 300 && after == 301 ? 0 : 1;
    }

    static string Short(string s)
    {
        return s.Length + ":" + (s.Length > 4 ? s.Substring(0, 4) : s);
    }
}
#endif
