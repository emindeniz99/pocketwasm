using System;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;

// plugins/files/RealFolder.cs: beside the official tests, that nothing leaves the folder, and the limit.
static partial class Program
{
    static bool Rounds()
    {
        string file = Path.Combine(New(), "time");
        File.WriteAllText(file, "");
        var time = new DateTime(630000000000000001, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(file, time);
        return File.GetLastWriteTimeUtc(file) != time;
    }

    static void Real()
    {
        string root = New(),
            outside = New();
        File.WriteAllText(Path.Combine(outside, "secret"), "of the game");
        Directory.CreateDirectory(Path.Combine(root, "d"));
        File.WriteAllText(Path.Combine(root, "d/old"), "0123456789");
        var folder = new RealFolder(root) { MaxBytes = 1000 };
        var app = new App(new Services { More = folder.AddTo });
        string up = "../" + Path.GetFileName(outside) + "/secret";
        foreach (
            string path in new[] { up, "d/../" + up, "d/../../x", "..", "/etc/passwd", Path.Combine(outside, "secret") }
        )
        {
            Same(app.Open(path, Reads), -76, "real: open " + path);
            Same(app.Open(path, Create | Writes), -76, "real: make " + path);
            Same(app.Change(0, path), -76, "real: remove " + path);
            Same(app.Change(3, "d/old", path), -76, "real: move to " + path);
            Same(app.Info(path), -76, "real: info of " + path);
        }
        // Somebody else made these.
        bool isLinked =
            Raw.Link(Path.Combine(root, "link"), Path.Combine(outside, "secret"))
            && Raw.Link(Path.Combine(root, "way"), outside);
        if (!isLinked)
            Console.WriteLine("no links on this disk: not tried");
        foreach (string path in isLinked ? new[] { "link", "way", "way/secret", "way/new" } : new string[0])
        {
            Same(app.Open(path, Reads), -76, "real: through a link " + path);
            Same(app.Open(path, Create | Writes), -76, "real: write through a link " + path);
            Same(app.Change(0, path), -76, "real: remove through a link " + path);
        }
        File.Delete(Path.Combine(root, "link"));
        File.Delete(Path.Combine(root, "way"));
        Check(File.ReadAllText(Path.Combine(outside, "secret")) == "of the game", "real: what is outside stays");
        Same(Directory.GetFileSystemEntries(outside).Length, 1, "real: and nothing comes");

        // 10 bytes are there, and 990 have room.
        long f = app.Open("new", Create | Writes);
        Same(app["move", f, 0, 991, 1, 0], -51, "real: more than the limit");
        Same(app["move", f, 0, 990, 1, 0], 990, "real: up to the limit");
        Same(app["move", f, 0, 990, 1, 0], 990, "real: over what is there");
        Same(app["move", f, 0, 1, 1, -2], -51, "real: one more");
        Same(app["size", f, 991], -51, "real: a size over the limit");
        Same(app["size", f, 5], 5, "real: smaller");
        Same(app.Write(f, "abc", 100), 3, "real: behind the end");
        Same(app["close", f, -1], 0, "real: close");
        byte[] b = File.ReadAllBytes(Path.Combine(root, "new"));
        Check(b.Length == 103 && b[50] == 0 && b[102] == 'c', "real: a file of the device: " + b.Length);
        Same(app.Change(3, "new", "d/old"), 0, "real: over another one");
        Check(
            File.ReadAllBytes(Path.Combine(root, "d/old")).Length == 103 && !File.Exists(Path.Combine(root, "new")),
            "real: it has the other name"
        );
        f = app.Open("x", Create | Writes);
        Same(app["move", f, 0, 898, 1, 0], -51, "real: 897 are left");
        Same(app["move", f, 0, 897, 1, 0], 897, "real: and they fit");
        Same(app.Change(0, "d/old"), 0, "real: remove");
        Same(app["move", f, 0, 103, 1, -2], 103, "real: its room is free");
        Same(app.Change(2, "d"), 0, "real: an empty folder");
        folder.Close();
        Same(app.Write(f, "x"), -8, "real: closed by the game");

        // A folder with something open in it gets another name.
        folder = new RealFolder(root) { MaxBytes = -1 };
        app = new App(new Services { More = folder.AddTo });
        app.Change(1, "a").ToString();
        f = app.Open("a", IsFolder);
        Same(app.Change(3, "a", "b"), 0, "real: another name for a folder");
        Same(app.Open("in", Create | Writes, (int)f), 5, "real: an open folder goes with it");
        Check(File.Exists(Path.Combine(root, "b/in")), "real: and the file is there");
        Same(app.Write(1, "x"), 1, "real: the streams work beside it");
        folder.Close();
        // The number of a file is the same in both ways to ask.
        foreach (string one in Directory.GetFiles(root))
            File.Delete(one);
        Check(new DirectoryInfo(root).GetFileSystemInfos().Single().Name == "b", "real: nothing else is there");
    }
}
