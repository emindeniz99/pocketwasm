// FOLDER KNOWN PART: plug, js, lua or crowd. files FOLDER writes the files for guests.
using System;

static class Program
{
    static int Main(string[] a)
    {
        if (a[0] == "files")
        {
#if GUEST_FILES
            WasmCore.Generated.GuestFiles.Write(a[1]);
#endif
            return 0;
        }
        int bad = 0;
        foreach (string part in a.Length > 2 ? new[] { a[2] } : new[] { "plug", "js", "lua", "crowd" })
            bad |=
                part == "plug" ? Plug.All(a[0], a[1])
                : part == "crowd" ? Crowd.All(a[0], a[1])
                : Script.All(a[0], a[1], part == "lua");
        return bad;
    }
}

static class Allocated
{
    // Neither Mono nor IL2CPP counts: there these tests say nothing.
#if MONO
    public const bool Counts = false;
    public static long Bytes
    {
        get { return 0; }
    }
#else
    public const bool Counts = true;
    public static long Bytes
    {
        get { return GC.GetAllocatedBytesForCurrentThread(); }
    }
#endif
}
