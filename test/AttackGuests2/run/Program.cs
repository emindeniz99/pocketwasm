// FOLDER KNOWN PART: plug, js, lua, python, crowd or chaos. files FOLDER writes the files for guests.
using System;
using System.Linq;

static class Program
{
    static int Main(string[] a)
    {
        if (a[0] == "files")
        {
#if GUEST_FILES
            PocketWasm.Generated.GuestFiles.Write(a[1]);
#endif
            return 0;
        }
        int bad = 0;
        Script.From(a[0]);
        foreach (
            string part in a.Length > 2 ? new[] { a[2] } : Script.Languages.Concat(new[] { "plug", "crowd", "chaos" })
        )
            bad |=
                part == "plug" ? Plug.All(a[0], a[1])
                : part == "chaos" ? Chaos.All(a[0], a[1])
                : part == "crowd" ? Crowd.All(a[0], a[1])
                : Script.All(a[0], a[1], part);
        return bad;
    }
}
