// threads PROGRAM: a program of Rust for threads (program.rs), in a store that runs one thing at a time.
// First as a game gets it: no thread starts, and the program hears an error. Then with a host that runs a thread while the main call waits for it: Threads.cs, the sample of docs/atomics.md.
using System;
using System.IO;
using System.Text;
using System.Threading;
using WasmCore;

static class Program
{
    static int bad;

    static void Check(string what, string want, string got)
    {
        if (want == got)
            return;
        bad++;
        Console.WriteLine("WRONG " + what + "\n  wanted " + want + "\n  got    " + got);
    }

    static int Main(string[] a)
    {
        byte[] file = File.ReadAllBytes(a[0]);
        const string start = "once|1003 499500 6|",
            none = "no thread: Resource temporarily unavailable (os error 6)|";
        // What the program says: no thread starts.
        Check("alone", start + none + "end|", new Host(file, false).Run(""));
        Check(
            "a wait",
            start + none + "timed out: true, after 50 ms or more: true|end|",
            new Host(file, false).Run("wait")
        );
        // Without Begin nothing can wait.
        Check("a wait in a plain call", start + none + "Trap", new Host(file, false).Plain("wait"));
        // With threads that run while the others wait.
        const string joined = "a thread|joined|";
        Check("a thread", start + joined + "end|", new Host(file, true).Run(""));
        // 1003 and four times 1000, 499500 and 1000 * (1 + 2 + 3 + 4), the squares, the sum.
        Check("four threads", start + joined + "5003 509500 30 10|end|", new Host(file, true).Run("join"));
        // Both wait for each other by turns. The later call would have to end first, so nobody goes on.
        Check("questions and answers", start + joined + "everything waits", new Host(file, true).Run("ask"));
        Console.WriteLine(bad == 0 ? "6 runs of a program for threads, none wrong" : bad + " wrong");
        return bad;
    }

    sealed class Host
    {
        readonly byte[] file;
        readonly bool starts;
        readonly Wasi wasi = new Wasi();
        readonly StringBuilder said = new StringBuilder();

        public Host(byte[] file, bool starts)
        {
            this.file = file;
            this.starts = starts;
            wasi.Write = (stream, bytes) => said.Append(Encoding.UTF8.GetString(bytes));
        }

        string Said
        {
            get { return said.ToString().Replace('\n', '|'); }
        }

        public string Run(string argument)
        {
            wasi.Arguments = new[] { "main", argument };
            Func<double, bool> update;
            if (starts)
                update = new Threads(file, wasi).Update;
            else
                update = One().Begin("_start").RunFor;
            // A wait with a time ends by itself. A game would come back in the next frame.
            for (var from = DateTime.UtcNow; !update(2); Thread.Sleep(1))
                if ((DateTime.UtcNow - from).TotalSeconds > 2)
                    return Said + "everything waits";
            return Said;
        }

        public string Plain(string argument)
        {
            wasi.Arguments = new[] { "main", argument };
            try
            {
                Wasi.Run(One());
                return Said;
            }
            catch (WasmTrap e)
            {
                return Said + e.Kind;
            }
        }

        // As a game has it that starts no thread.
        Instance One()
        {
            var store = new Store();
            var module = new Module(file);
            return new Instance(
                module,
                wasi.AddTo(new Imports().Add("env", "memory", store.MemoryFor(module)), module),
                store
            );
        }
    }
}
