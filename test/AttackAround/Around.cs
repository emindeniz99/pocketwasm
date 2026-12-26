// around loader|states|scripts|quick|files KNOWN MODULES [TRACE | SEED COUNT]; around keep FOLDER: what strace looks at. around nest MODULES KB: script and game call each other too deep, on a thread with so much stack; the process ends when that is too little. See README.md.
using System;

static class Around
{
    static int Main(string[] a)
    {
#if !MONO
        if (a[0] == "keep")
            return LoaderPart.KeepOnce(a[1]);
        if (a[0] == "keepmany")
            return LoaderPart.KeepMany(a[1]);
#endif
#if FILES
        if (a[0] == "keepfile")
            return FilesPart.KeepOnce(a[1], a[2]);
        if (a[0] == "filework")
            return CutPart.Work(a[1], a[2], int.Parse(a[3]));
        if (a[0] == "filecheck")
            return CutPart.Check(a[1], a[2], int.Parse(a[3]));
        if (a[0] == "tornwork")
            return CutPart.Torn(a[1], a[2]);
        if (a[0] == "torncheck")
            return CutPart.TornCheck(a[1], a[2]);
#endif
        if (a[0] == "nest")
            return ScriptsPart.Nest(a[1], int.Parse(a[2]));
        var tests = new Tests(a[1], a[0]);
#if !MONO
        if (a[0] == "loader")
            LoaderPart.All(tests, a.Length > 3 ? a[3] : null);
#endif
        if (a[0] == "states")
            StatesPart.All(tests, a[2], a.Length > 3 ? int.Parse(a[3]) : 1, a.Length > 4 ? int.Parse(a[4]) : 25000);
        else if (a[0] == "scripts")
            ScriptsPart.All(tests, a[2]);
#if FILES
        else if (a[0] == "files")
            FilesPart.All(tests, a[2], a.Length > 3 ? a[3] : null);
#endif
        else if (a[0] == "quick")
            QuickPart.All(tests, a[2]);
        return tests.Done();
    }
}
