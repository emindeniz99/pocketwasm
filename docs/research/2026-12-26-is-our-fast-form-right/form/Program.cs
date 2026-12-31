// form.sh: runs Work.cs on the changed core and prints what its register code is made of.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using PocketWasm;

static class Program
{
    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Work.File_ = name => File.ReadAllBytes(Path.Combine(a[0], name));
        string only = a.Length > 1 ? a[1] : null;
        var code = new List<string>();
        var ran = new List<string>();
        var calls = new List<string>();
        var more = new List<string>();
        foreach (var group in Work.All().GroupBy(s => s.Group == "Event" ? "Event " + s.Name : s.Group))
        {
            if (only != null && !group.Key.Contains(only))
                continue;
            foreach (Step s in group)
            {
                Form.Clear();
                Func<string> run = s.Ready();
                if (s.Name != "start" && s.Group != "Event")
                    Form.Zero();
                string got = run();
                Console.Error.WriteLine(s.Group + " " + s.Name + ": " + (got.Length > 60 ? got.Substring(0, 60) : got));
                string what = s.Group + ", " + s.Name;
                if (s.Name == "start" || s.Group == "Event")
                    calls.Add(Form.Calls(what));
                if (s.Group != "C" || s.Name == "loop")
                    if (s.Name != "start" || s.Group != "Event")
                        code.Add(Form.Code(what));
                ran.Add(Form.Running(what));
                if (s.Name == "objects" || s.Name == "events" || s.Name == "hunt" || s.Name == "sort" || s.Name == "loop" || s.Group == "Lua" && s.Name == "fib")
                    more.Add("**" + what + "**\n\n" + Form.RunHeads() + "\n" + Form.Hottest(4) + "\n\n" + Form.Mix(24) + "\n");
            }
        }
        // Everything in the files.
        foreach (string name in new[] { "quickjs-alone", "lua", "hunt" })
        {
            if (only != null)
                break;
            Form.Clear();
            var module = Work.Read(name);
            var i = new Instance(module, new Imports { MissingFunctionsTrap = true });
            while (!i.Prepare(1000)) { }
            code.Add(Form.Code("all of " + name + ".wasm"));
        }
        Console.WriteLine("### The code\n\n" + Form.Heads() + "\n" + string.Join("\n", code));
        Console.WriteLine("\n### What runs\n\n" + Form.RunHeads() + "\n" + string.Join("\n", ran));
        Console.WriteLine("\n### How often functions are called\n\n" + Form.CallHeads() + "\n" + string.Join("\n", calls));
        Console.WriteLine("\n### Where it goes\n\n" + string.Join("\n", more));
        return 0;
    }
}
