// FOLDER KNOWN [part]: plug, js, lua, or checked for a program with checked arithmetic. With a fourth argument, js or lua on a thread with so many KB of stack.
using System;

static class Program
{
    static int Main(string[] a)
    {
        int bad = 0;
        if (a.Length > 2 && a[2] == "checked")
            return Plug.Checked(a[0], a[1]);
        if (a.Length > 3)
            return Script.Stack(a[0], a[2] == "lua", int.Parse(a[3]));
        if (a.Length < 3 || a[2] == "plug")
            bad |= Plug.All(a[0], a[1]);
        foreach (string one in new[] { "js", "lua" })
            if (a.Length < 3 || a[2] == one)
                bad |= Script.All(a[0], a[1], one == "lua");
        return bad;
    }
}

static class Allocated
{
    // Neither Mono nor IL2CPP counts: there these tests say nothing.
    public static long Bytes
    {
#if MONO
        get { return 0; }
#else
        get { return GC.GetAllocatedBytesForCurrentThread(); }
#endif
    }
}
