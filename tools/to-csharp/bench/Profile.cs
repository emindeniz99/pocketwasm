// Which functions of QuickJS the programs of speed.sh use: runs them once and writes what Instance.Profile() gives. profile.sh builds it.
using System;
using System.IO;
using System.Text;
using PocketWasm;

static class Program
{
    static void Main(string[] a)
    {
        var i = new Instance(new Module(File.ReadAllBytes(a[0])), new Imports { MissingFunctionsTrap = true });
        void Eval(string s)
        {
            byte[] u = Encoding.UTF8.GetBytes(s + "\0");
            int m = (int)i.Call("wasm_malloc", u.Length);
            i.Memory.Write(m, u);
            i.Call("qjs_eval", m, u.Length - 1, m + u.Length - 1, 0);
        }
        i.Call("_initialize");
        i.Call("qjs_init");
        string games = File.ReadAllText(a[1]).TrimEnd().TrimEnd(';');
        Eval("var G=(" + games.Substring(games.IndexOf("(function", StringComparison.Ordinal)) + ");0");
        foreach (string n in a[3].Split(','))
            Eval("Number(G.game_" + n + "(Math.ceil(G.game_" + n + ".steps/20)))");
        File.WriteAllText(a[2], i.Profile());
    }
}
