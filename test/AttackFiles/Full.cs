// A real disk that something else fills to the last byte, once or again after each change, while a program deletes its files. FOLDER is on a small disk of its own.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

static partial class Program
{
    static void Fill(string at)
    {
        // Another file each time: a disk that writes each block to a new place has no room in an old one.
        string name = Path.Combine(at, "filler" + folders++);
        foreach (int part in new[] { 1 << 20, 4096, 512 })
            try
            {
                using (var s = new FileStream(name, FileMode.Append, FileAccess.Write, FileShare.None, 1))
                    while (true)
                    {
                        s.Write(new byte[part], 0, part);
                        s.Flush(true);
                    }
            }
            catch (IOException) { }
    }

    static void Full(string disk)
    {
        foreach (bool again in new[] { false, true })
            Full(disk, again);
    }

    static void Full(string disk, bool again)
    {
        Console.WriteLine(again ? "filled again after each change:" : "filled once:");
        string at = Path.Combine(disk, "files" + again);
        Directory.CreateDirectory(at);
        var s = For(at);
        var app = new App(s);
        const int count = 40;
        for (int i = 0; i < count; i++)
            s.WriteFile("f" + (10 + i), Many(20000, (char)('a' + i % 26)));
        s.WriteFile("save", T("old"));
        Fill(disk);
        Fill(disk);
        var said = new Dictionary<string, int>();
        void Say(string what)
        {
            said[what] = said.TryGetValue(what, out int n) ? n + 1 : 1;
        }
        string save = End(() => s.WriteFile("save", Many(9000, 'n')));
        Say(
            "WriteFile "
                + save
                + (
                    S(s.ReadFile("save")) == "old"
                        ? ", and the old one is there"
                        : ", save has " + S(s.ReadFile("save"))
                )
        );
        for (int i = 0; i < count; i++)
        {
            long r = app.Change(0, "f" + (10 + i));
            Say("a delete says " + r);
            if (i % 10 == 3)
                Say("Close says '" + End(s.Close) + "'");
            if (again)
                Fill(disk);
        }
        End(s.Close);
        var next = For(at);
        string open = End(() =>
            Say("the next start has " + next.FileNames().Length + " files, save " + S(next.ReadFile("save")))
        );
        if (open != "")
            Say("the next start: " + open);
        End(next.Close);
        foreach (string one in Directory.GetFiles(disk, "filler*"))
            File.Delete(one);
        next = For(at);
        Say(
            "with room again: "
                + End(() => next.WriteFile("save", T("new")))
                + " "
                + next.FileNames().Length
                + " files, save "
                + S(next.ReadFile("save"))
        );
        End(next.Close);
        foreach (var one in said)
            Console.WriteLine("  " + one.Value + " times " + one.Key);
        Console.WriteLine(
            "  on the disk: " + string.Join(" ", Directory.GetFiles(at).Select(Path.GetFileName).OrderBy(x => x))
        );
    }
}
