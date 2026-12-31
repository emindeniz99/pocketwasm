// A language as a plugin that writes its own WebAssembly: joins TINY.wasm [ROUNDS]. The same program once by walking through it, once as a module that the plugin made of it and joined to itself. Also a program for il2cpp.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using PocketWasm;

static class Program
{
    const string code =
        @"
fn fib(n) { if (n < 2) { return n; } return fib(n - 1) + fib(n - 2); }
fn primes(n) {
  i = 2; count = 0;
  while (i < n) {
    k = 2; good = 1;
    while (k * k < i + 1 && good) { if (i % k == 0) { good = 0; } k = k + 1; }
    count = count + good; i = i + 1;
  }
  return count;
}
fn collatz(n) { most = 0; while (n > 1) { x = n; steps = 0; while (x != 1) { if (x % 2 == 0) { x = x / 2; } else { x = 3 * x + 1; } steps = steps + 1; } if (steps > most) { most = steps; } n = n - 1; } return most; }
";
    static readonly string[] names = { "fib", "primes", "collatz" };
    static readonly int[] arguments =  { 20, 3000, 1000 },
        results =  { 6765, 430, 178 };

    static Instance tiny;

    // Gives the plugin a program. Null, or what is wrong with it.
    static string Read(string text)
    {
        byte[] u = Encoding.UTF8.GetBytes(text + "\0");
        tiny.Memory.Write((int)tiny.Call("text"), u);
        return Text(tiny.Call("read"));
    }

    static string Text(long at)
    {
        if (at == 0)
            return null;
        int length = 0;
        while (tiny.Memory[(int)at + length] != 0)
            length++;
        return tiny.Memory.Text((int)at, length);
    }

    static int Main(string[] a)
    {
        var module = new Module(File.ReadAllBytes(a[0]));
        var store = new Store(new Limits { Bytes = 16 << 20 });
        tiny = new Instance(module, new Joiner().AddTo(new Imports()), store);
        int rounds = a.Length > 1 ? int.Parse(a[1]) : 3,
            wrong = 0;
        Console.WriteLine("a program with a fault: " + Read("fn f(n) { return n + ; }"));
        string problem = Read(code);
        if (problem != null)
        {
            Console.WriteLine("the program misses " + problem);
            return 1;
        }

        var walked = new double[names.Length];
        for (int i = 0; i < names.Length; i++)
            walked[i] = Time(i, rounds, ref wrong);
        var w = Stopwatch.StartNew();
        long bytes = tiny.Call("translate");
        double made = w.Elapsed.TotalMilliseconds;
        if (bytes == 0)
        {
            Console.WriteLine("not joined: " + Text(tiny.Call("problem")));
            return 1;
        }
        Console.WriteLine("translated into " + bytes + " bytes and joined in " + made.ToString("F2") + " ms");
        for (int i = 0; i < names.Length; i++)
        {
            double fast = Time(i, rounds, ref wrong);
            Console.WriteLine(
                names[i]
                    + "("
                    + arguments[i]
                    + "): "
                    + walked[i].ToString("F2")
                    + " ms, translated "
                    + fast.ToString("F2")
                    + " ms, "
                    + (walked[i] / fast).ToString("F1")
                    + " times as fast"
            );
        }

        // A game that changes the program again and again: each new one lets go of the one before.
        long before = store.BytesUsed;
        for (int i = 0; i < 200; i++)
        {
            Read("fn f(n) { return n * " + i + "; }");
            tiny.Call("translate");
            if ((int)tiny.Call("run", 0, 10) != i * 10)
                wrong++;
        }
        Console.WriteLine(
            "200 programs one after the other: " + (store.BytesUsed - before) + " bytes more than before"
        );
        if (store.BytesUsed > before + 20000)
            wrong++;
        Console.WriteLine(wrong == 0 ? "good" : wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }

    static double Time(int i, int rounds, ref int wrong)
    {
        double best = double.MaxValue;
        for (int k = 0; k < rounds; k++)
        {
            var w = Stopwatch.StartNew();
            int r = (int)tiny.Call("run", i, arguments[i]);
            best = Math.Min(best, w.Elapsed.TotalMilliseconds);
            if (r != results[i])
            {
                Console.WriteLine(names[i] + " gives " + r + ", not " + results[i]);
                wrong++;
            }
        }
        return best;
    }
}
