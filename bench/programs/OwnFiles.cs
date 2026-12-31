// The game of bench/own-files.sh. It runs a program with output and a clock. IO: it saves with System.IO itself. REAL: with plugins/files/RealFolder.cs. LIST: it lists a folder itself. GUEST: a class with Save and Load for guests; WASM_GUESTS alone is what each class with [Guest] brings.
using System;
using System.IO;
using System.Text;
using PocketWasm;

#if WASM_GUESTS
[Guest("other")]
public sealed partial class Other
{
    public int Gold { get; set; }
}
#endif

#if GUEST
[Guest("files")]
public sealed partial class SavedFiles
{
    static string At(int slot) => Path.Combine(Own.Folder, "slot" + slot + ".json");
    public void Save(int slot, string text) => File.WriteAllText(At(slot), text);
    public string Load(int slot) => File.Exists(At(slot)) ? File.ReadAllText(At(slot)) : null;
}
#endif

static class Own
{
    public static string Folder;

    static int Main(string[] a)
    {
        Folder = a[1];
        var services = new Services { Write = (stream, bytes) => Console.Write(Encoding.UTF8.GetString(bytes) + stream) };
#if IO
        Directory.CreateDirectory(Path.Combine(a[1], "saves"));
        string save = Path.Combine(a[1], "saves/one");
        if (File.Exists(save))
            Console.Write(File.ReadAllText(save) + File.ReadAllBytes(save).Length);
        File.WriteAllText(save + ".new", a[0]);
        File.Delete(save);
        File.Move(save + ".new", save);
#endif
#if LIST
        foreach (string one in Directory.GetFiles(a[1]))
            Console.Write(one);
#endif
#if REAL
        var folder = new RealFolder(a[1]);
        services.More = folder.AddTo;
#endif
        var imports = new Imports();
#if WASM_GUESTS
        new Other().AddTo(imports);
#endif
#if GUEST
        new SavedFiles().AddTo(imports);
#endif
        // Not from the disk, so that this game does not have System.IO by it.
        var program = new Module(Convert.FromBase64String(a[0]));
        int code = Services.Run(services.Start(program, new Module(Convert.FromBase64String(a[2])), others: imports));
#if REAL
        folder.Close();
#endif
        return code;
    }
}
