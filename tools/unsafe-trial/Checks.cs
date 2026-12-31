using System;
using System.IO;
using PocketWasm;

static class M
{
    static int bad;

    static void Is(string n, Func<string> f, string want)
    {
        string got;
        try
        {
            got = f();
        }
        catch (WasmTrap e)
        {
            got = e.Message;
        }
        if (got != want)
        {
            bad++;
            Console.WriteLine("WRONG " + n + ": " + got);
        }
    }

    static int Main(string[] a)
    {
        Instance i = null;
        i = new Instance(new Module(File.ReadAllBytes(a[0])), new Imports().Add("h", "grow", null, c =>
            {
                i.Call("more");
                return 0;
            }));
        Is("far", () => i.Call("far").ToString(), "out of bounds memory access");
        Is("grown", () => i.Call("grown").ToString(), "7");
        Is("from C#", () => i.Call("from_c").ToString(), "9");
        return bad;
    }
}
