// threads PROGRAM: a program of Rust for threads (program.rs), in a store that runs one thing at a time.
// First as a game gets it: no thread starts, and the program hears an error. Then with a host that runs a thread while the main call waits for it; Host has all that is needed for that.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using PocketWasm;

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
        // Both wait for each other by turns.
        Check("questions and answers", start + joined + "43|end|", new Host(file, true).Run("ask"));
        Console.WriteLine(bad == 0 ? "6 runs of a program for threads, none wrong" : bad + " wrong");
        return bad;
    }

    sealed class Host
    {
        readonly Store store = new Store { AnyOrder = true };
        readonly Module module;
        readonly Imports imports = new Imports();
        readonly Wasi wasi = new Wasi();
        readonly StringBuilder said = new StringBuilder();

        // Threads that did not begin yet: what the program gives for each.
        readonly Queue<long> threads = new Queue<long>();
        int count;

        public Host(byte[] file, bool starts)
        {
            module = new Module(file);
            wasi.Write = (stream, bytes) => said.Append(Encoding.UTF8.GetString(bytes));
            imports.Add("env", "memory", store.MemoryFor(module));
            if (starts)
                imports.Add("wasi", "thread-spawn", "i:i", c =>
                {
                    threads.Enqueue(c.Int(0));
                    return ++count;
                });
            wasi.AddTo(imports, module);
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            // Of a module of tools/lower: it waits by a function of the game.
            Lowered.AddTo(imports);
#endif
        }

        string Said
        {
            get { return said.ToString().Replace('\n', '|'); }
        }

        public string Run(string argument)
        {
            wasi.Arguments = new[] { "main", argument };
            return Ends(new Instance(module, imports, store).Begin("_start")) ? Said : Said + "everything waits";
        }

        public string Plain(string argument)
        {
            wasi.Arguments = new[] { "main", argument };
            try
            {
                Wasi.Run(new Instance(module, imports, store));
                return Said;
            }
            catch (WasmTrap e)
            {
                return Said + e.Kind;
            }
        }

        // A thread is another instance with the same memory. All of them take turns until the first call is done.
        bool Ends(Execution first)
        {
            var open = new List<Execution> { first };
            var from = DateTime.UtcNow;
            while (!first.IsDone)
            {
                while (threads.Count > 0)
                    open.Add(
                        new Instance(module, imports, store).Begin(
                            "wasi_thread_start",
                            count - threads.Count + 1,
                            threads.Dequeue()
                        )
                    );
                bool stands = true;
                foreach (Execution x in open)
                    if (!x.IsDone && !x.IsWaiting)
                    {
                        x.Run(100000);
                        stands = false;
                    }
                if (!stands)
                    from = DateTime.UtcNow;
                // A wait with a time ends by itself. A game would come back in the next frame.
                else if ((DateTime.UtcNow - from).TotalSeconds > 2)
                    break;
                else
                    Thread.Sleep(1);
            }
            foreach (Execution x in open)
                x.Stop();
            return first.Results != null;
        }
    }
}
