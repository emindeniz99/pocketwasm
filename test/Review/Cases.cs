// One test for each finding of the review. The names are those of docs/research/2026-12-26-review.md and of known.txt.
using System;
using System.IO;
using WasmCore;

static class Cases
{
    static Module system;

    // plugins/files/files.wasm, or the file that FILES_WASM names.
    public static Module FileSystem([System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        return system = system
            ?? new Module(
                File.ReadAllBytes(
                    System.Environment.GetEnvironmentVariable("FILES_WASM")
                        ?? Path.Combine(Path.GetDirectoryName(here), "../../plugins/files/files.wasm")
                )
            );
    }

    public static void All(Tests t)
    {
        t.Run("a C# function that reads a range copies it outside of the limit", HostCopy);
        t.Run("a kept file of 2 GB", Largest);
        t.Run("a higher-version index that does not parse drops a good index", FallbackLostIndex);
    }

    // FileTree keeps two index files so one is always whole after a crash (TwoPlaces). KeptFile.Read proves a file is
    // whole by a checksum, not that its content parses. When the higher-version whole index fails Load (a torn write,
    // or one a module shaped), the constructor clears the tree instead of reading the other whole index, and the next
    // save deletes it. So a torn index write can erase every name, the host game's own files included.
    static string FallbackLostIndex()
    {
        string dir = NewFolder();
        var write = new Services { Files = FileSystem(), Folder = dir };
        write.WriteFile("a", new byte[] { 1 });
        write.WriteFile("b", new byte[] { 2 });
        write.Close();
        // After two writes TwoPlaces leaves one index whole and deletes the other. Put a competing one in the free slot:
        // a valid KeptFile (format 1, per FileTree.Format in Files.cs) whose body cannot parse, with a version that wins.
        int free = File.Exists(dir + "/index.0") ? 1 : 0;
        KeptFile.Write(dir + "/index." + free, int.MaxValue, 1, new byte[] { 0xFF, 0xFF, 0xFF, 0x7F });
        string[] names = new Services { Files = FileSystem(), Folder = dir }.FileNames();
        return Array.IndexOf(names, "a") >= 0 && Array.IndexOf(names, "b") >= 0
            ? null
            : "an unparseable higher-version index lost the good one: names are now ["
                + string.Join(", ", names)
                + "] instead of [a, b]";
    }

    // A state can be as long as an array of C# may be, and the file has 20 bytes more. That is an error of files, which SavedStart takes, and no other exception. Nobody writes the bytes, so the array takes no memory.
    static string Largest()
    {
        string path = NewFolder() + "/state.0";
        foreach (int length in new[] { 0x7FFFFFC7, 0x7FFFFFC7 - 19 })
            try
            {
                KeptFile.Write(path, 1, 1, new byte[length]);
                return length + " bytes were written";
            }
            catch (IOException) { }
        return File.Exists(path) ? "there is a file" : null;
    }

    static string NewFolder()
    {
        string dir = Path.Combine(
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile),
            ".cache",
            "csharp-wasm-core-tests",
            "review-files",
            Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(dir);
        return dir;
    }

    // Limits.Bytes is the promise for the memory of a store. A memory that nobody wrote to takes no room, but Call.Text of all of it makes a copy and a string in C#, which the store does not count.
    static string HostCopy()
    {
        const long limit = 64 << 20;
        var store = new Store(new Limits { Bytes = limit });
        long seen = 0;
        var imports = new Imports().Add("host", "log", "ii:", c =>
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            seen = c.Text(0).Length;
            seen = GC.GetAllocatedBytesForCurrentThread() - before;
            return 0;
        });
        var one = new Instance(
            Wat.Module(
                @"(module (import ""host"" ""log"" (func $log (param i32 i32)))
                (memory 960)
                (func (export ""run"") (call $log (i32.const 0) (i32.const 0x3C00000))))"
            ),
            imports,
            store
        );
        string ends = Wat.Ends(() => one.Call("run"));
        return seen <= limit
            ? null
            : "one call made C# take "
                + (seen >> 20)
                + " MB for a store whose limit is "
                + (limit >> 20)
                + " MB, and ended with "
                + ends;
    }
}
