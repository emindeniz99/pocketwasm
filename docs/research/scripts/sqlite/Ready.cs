// The file of sqlite.org as it is, in memory. C# calls SQLite's own functions.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using PocketWasm;

static class Ready
{
    static Instance w;
    static Memory m;
    static long db;
    static Stopwatch watch = new Stopwatch();

    static int Put(string s)
    {
        byte[] b = Encoding.UTF8.GetBytes(s + "\0");
        int at = (int)w.Call("sqlite3_malloc", b.Length);
        m.Write(at, b);
        return at;
    }

    static string Text(long at)
    {
        int n = 0;
        while (m.Read((int)at + n, 1)[0] != 0)
            n++;
        return m.Text((int)at, n);
    }

    static void Good(long code)
    {
        if (code != 0 && code != 100 && code != 101)
            throw new Exception(Text(w.Call("sqlite3_errmsg", db)));
    }

    static int Prepare(string sql)
    {
        int at = Put(sql),
            to = (int)w.Call("sqlite3_malloc", 4);
        Good(w.Call("sqlite3_prepare_v2", db, at, -1, to, 0));
        int s = m.ReadInt(to);
        w.Call("sqlite3_free", at);
        w.Call("sqlite3_free", to);
        return s;
    }

    static void Run(string sql)
    {
        int s = Prepare(sql);
        while (w.Call("sqlite3_step", s) == 100) { }
        Good(w.Call("sqlite3_finalize", s));
    }

    static void Step(string name, long r)
    {
        Console.WriteLine(
            name.PadRight(44) + watch.Elapsed.TotalMilliseconds.ToString("F2").PadLeft(10) + " ms   " + r
        );
        watch.Restart();
    }

    static int Main(string[] a)
    {
        watch.Start();
        var module = new Module(File.ReadAllBytes(a[0]));
        Step("read and check the file", 0);
        var store = new Store(new Limits { Fuel = 100000000000, Bytes = 256 << 20 });
        m = new Memory(store, 2048, 32768);
        var i = new Imports { MissingFunctionsTrap = true }
            .Add("env", "memory", m)
            .Add("env", "emscripten_date_now", ":d", c => Bits.Of(1766750000000.0))
            .Add("env", "emscripten_get_now", ":d", c => Bits.Of(watch.Elapsed.TotalMilliseconds))
            .Add("env", "emscripten_get_heap_max", ":i", c => 128 << 20)
            .Add("env", "emscripten_resize_heap", "i:i", c => 0)
            .Add("env", "_tzset_js", null, c => 0)
            .Add("env", "__syscall_getcwd", "ii:i", c =>
            {
                m.Write(c.Int(0), new byte[] { 47, 0 });
                return 2;
            });
        foreach (
            string f in "openat faccessat fstat64 lstat64 newfstatat stat64 readlinkat unlinkat fcntl64 ioctl".Split(
                ' '
            )
        )
            i.Add("env", "__syscall_" + f, null, c => -44); // no such file
        w = new Instance(module, new Wasi().AddTo(i, module), store);
        w.Call("__wasm_call_ctors");
        int name = Put(":memory:"),
            to = Put("....");
        long code = w.Call("sqlite3_open_v2", name, to, 6, 0);
        db = m.ReadInt(to);
        Good(code);
        Run("CREATE TABLE item(id INTEGER PRIMARY KEY, name TEXT, kind INTEGER, power REAL)");
        Step("start, open, make a table", 0);
        Function bindInt = w.Function("sqlite3_bind_int"),
            bindDouble = w.Function("sqlite3_bind_double"),
            bindText = w.Function("sqlite3_bind_text"),
            step = w.Function("sqlite3_step"),
            reset = w.Function("sqlite3_reset"),
            column = w.Function("sqlite3_column_double");
        int room = (int)w.Call("sqlite3_malloc", 64);
        Run("BEGIN");
        int s = Prepare("INSERT INTO item VALUES(?,?,?,?)");
        for (int k = 1; k <= 10000; k++)
        {
            byte[] b = Encoding.UTF8.GetBytes("sword " + k * 7919 % 10007);
            m.Write(room, b);
            bindInt.Call(s, 1, k);
            bindText.Call(s, 2, room, b.Length, -1);
            bindInt.Call(s, 3, k % 20);
            bindDouble.Call(s, 4, Bits.Of(k * 0.5));
            Good(step.Call(s));
            reset.Call(s);
        }
        w.Call("sqlite3_finalize", s);
        Run("COMMIT");
        Step("write 10,000 rows in one transaction", w.Call("sqlite3_total_changes", db));
        Run("CREATE INDEX by_name ON item(name)");
        Step("make an index", 0);
        double sum = 0;
        s = Prepare("SELECT power FROM item WHERE id = ?");
        for (int k = 0; k < 1000; k++)
        {
            bindInt.Call(s, 1, k * 37 % 10000 + 1);
            if (step.Call(s) == 100)
                sum += (long)Bits.Double(column.Call(s, 0));
            reset.Call(s);
        }
        w.Call("sqlite3_finalize", s);
        Step("1,000 lookups by number", (long)sum);
        sum = 0;
        s = Prepare("SELECT kind, count(*), avg(power) FROM item GROUP BY kind ORDER BY 3 DESC");
        while (step.Call(s) == 100)
            sum += Bits.Double(column.Call(s, 1)) * (long)Bits.Double(column.Call(s, 2));
        w.Call("sqlite3_finalize", s);
        Step("group and average all 10,000 rows", (long)sum);
        s = Prepare("SELECT count(*) FROM item WHERE name LIKE '%99%'");
        step.Call(s);
        long n = (long)Bits.Double(column.Call(s, 0));
        w.Call("sqlite3_finalize", s);
        Step("look into the text of all rows", n);
        Console.WriteLine(
            "SQLite " + Text(w.Call("sqlite3_libversion")) + ", memory " + (store.BytesUsed >> 10) + " KB"
        );
        return 0;
    }
}
