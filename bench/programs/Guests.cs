// A call from a guest to C#, for guests.sh: nanoseconds and bytes of garbage, with one class for a plugin in C, QuickJS and Lua, and for QuickJS also with JSON, with handles, and with typed functions in place of packed bytes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using PocketWasm;

[Guest]
public partial struct Row
{
    public string Name;
    public int Price;
    public double Weight;
}

[Guest]
public sealed partial class Unit
{
    public int Hp { get; set; }
}

[Guest("b")]
public sealed partial class Border
{
    public readonly Row[] Ten = new Row[10];

    public Unit Unit { get; } = new Unit();

    public Border()
    {
        for (int i = 0; i < 10; i++)
            Ten[i] = new Row
            {
                Name = "thing " + i,
                Price = i * 100,
                Weight = i + 0.5,
            };
    }

    public double Add(double a, double b) => a + b;

    public string Say(string text) => text;

    public Row[] Rows() => Ten;

    public int Count(Row[] rows) => rows.Length;

    // The same three with JSON: the number of the function, then a list of the arguments.
    public string Json(string text)
    {
        var r = new JsonReader(text, 1);
        var w = new StringBuilder();
        r.Skip('[');
        switch (text[0])
        {
            case '0':
                double a = r.Number();
                r.Skip(',');
                return Add(a, r.Number()).ToString("R", CultureInfo.InvariantCulture);
            case '1':
                JsonWriter.Text(w, Say(r.Text()));
                return w.ToString();
            case '2':
                Row[] rows = Rows();
                w.Append('[');
                for (int i = 0; i < rows.Length; i++)
                {
                    w.Append(i == 0 ? "{\"name\":" : ",{\"name\":");
                    JsonWriter.Text(w, rows[i].Name);
                    w.Append(",\"price\":").Append(rows[i].Price);
                    w.Append(",\"weight\":").Append(rows[i].Weight.ToString("R", CultureInfo.InvariantCulture)).Append('}');
                }
                return w.Append(']').ToString();
            default:
                var got = new List<Row>();
                for (r.Skip('['); !r.Is(']'); r.Is(','))
                {
                    var one = new Row();
                    for (r.Skip('{'); !r.Is('}'); r.Is(','))
                    {
                        string name = r.Text();
                        r.Skip(':');
                        if (name == "name")
                            one.Name = r.Text();
                        else if (name == "price")
                            one.Price = (int)r.Number();
                        else
                            one.Weight = r.Number();
                    }
                    got.Add(one);
                }
                return Count(got.ToArray()).ToString();
        }
    }
}

static class JsonWriter
{
    public static void Text(StringBuilder w, string s)
    {
        w.Append('"');
        foreach (char c in s)
            if (c == '"' || c == '\\' || c < ' ')
                w.Append("\\u").Append(((int)c).ToString("x4"));
            else
                w.Append(c);
        w.Append('"');
    }
}

// What a generator would use: no tree of values.
struct JsonReader
{
    readonly string s;
    int at;

    public JsonReader(string s, int at)
    {
        this.s = s;
        this.at = at;
    }

    public bool Is(char c)
    {
        if (s[at] != c)
            return false;
        at++;
        return true;
    }

    public void Skip(char c)
    {
        if (!Is(c))
            throw new FormatException();
    }

    public double Number()
    {
        int from = at;
        while (at < s.Length && s[at] != ',' && s[at] != ']' && s[at] != '}')
            at++;
        return double.Parse(s.AsSpan(from, at - from), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    public string Text()
    {
        Skip('"');
        int end = at;
        while (s[end] != '"' && s[end] != '\\')
            end++;
        if (s[end] == '\\')
            throw new FormatException("not in this test");
        string r = s.Substring(at, end - at);
        at = end + 1;
        return r;
    }
}

// QuickJS as npm has it: C# takes each value apart with functions of the module, as samples/two-engines does, but without a box or an array for a call.
sealed class Handles
{
    readonly Border border = new Border();
    Instance wasm;
    Function isNumber,
        isString,
        number,
        text,
        newNumber,
        newText,
        newObject,
        newArray,
        free,
        freeText,
        set,
        put,
        get,
        element;
    int room;
    readonly int[] names = new int[3];
    readonly long[] a1 = new long[1],
        a2 = new long[2],
        a3 = new long[3],
        r = new long[1];

    public Function Start(Module module)
    {
        Imports imports = new Imports { MissingFunctionsTrap = true }.Add("env", "host_call", null, Called);
        new Wasi().AddTo(imports, module);
        wasm = new Instance(module, imports, new Store(new Limits { Fuel = long.MaxValue }));
        wasm.Call("_initialize");
        wasm.Call("qjs_init");
        isNumber = wasm.Function("qjs_is_number");
        isString = wasm.Function("qjs_is_string");
        number = wasm.Function("qjs_get_float64");
        text = wasm.Function("qjs_get_string_len");
        newNumber = wasm.Function("qjs_new_number");
        newText = wasm.Function("qjs_new_string");
        newObject = wasm.Function("qjs_new_object");
        newArray = wasm.Function("qjs_new_array");
        free = wasm.Function("qjs_free_value");
        freeText = wasm.Function("qjs_free_cstring");
        set = wasm.Function("qjs_set_prop_string");
        put = wasm.Function("qjs_define_prop_uint32");
        get = wasm.Function("qjs_get_prop_string");
        element = wasm.Function("qjs_get_prop_uint32");
        room = (int)wasm.Call("wasm_malloc", 256);
        for (int i = 0; i < 3; i++)
            names[i] = Name(new[] { "name", "price", "weight" }[i]);
        long global = wasm.Call("qjs_get_global");
        foreach (string f in new[] { "add", "say", "rows", "count" })
        {
            int at = Name(f);
            wasm.Call("qjs_set_prop_string", global, at, wasm.Call("qjs_new_host_function", at, f.Length, 0));
        }
        return wasm.Function("qjs_eval");
    }

    int Name(string s)
    {
        byte[] b = Encoding.UTF8.GetBytes(s + "\0");
        int at = (int)wasm.Call("wasm_malloc", b.Length);
        wasm.Memory.Write(at, b);
        return at;
    }

    public void Run(string code)
    {
        long value = wasm.Call("qjs_eval", Name(code), Encoding.UTF8.GetByteCount(code), names[0], 0);
        if (wasm.Call("qjs_is_exception", value) != 0)
            throw new Exception("the script failed");
    }

    long One(Function f, long a)
    {
        a1[0] = a;
        f.Call(a1, r);
        return r[0];
    }

    long Two(Function f, long a, long b)
    {
        a2[0] = a;
        a2[1] = b;
        f.Call(a2, r);
        return r[0];
    }

    long Three(Function f, long a, long b, long c)
    {
        a3[0] = a;
        a3[1] = b;
        a3[2] = c;
        f.Call(a3, r);
        return r[0];
    }

    readonly long[] a4 = new long[4];

    void Four(Function f, long a, long b, long c, long d)
    {
        a4[0] = a;
        a4[1] = b;
        a4[2] = c;
        a4[3] = d;
        f.Call(a4, r);
    }

    double Number(long value)
    {
        if (One(isNumber, value) == 0)
            throw new Exception();
        return Bits.Double(One(number, value));
    }

    string Text(long value)
    {
        if (One(isString, value) == 0)
            throw new Exception();
        long at = Two(text, value, room);
        string s = wasm.Memory.Text((int)at, wasm.Memory.ReadInt(room));
        One(freeText, at);
        return s;
    }

    readonly byte[] letters = new byte[256];

    long NewText(string s)
    {
        int length = Encoding.UTF8.GetBytes(s, 0, s.Length, letters, 0);
        wasm.Memory.Write(room, new ReadOnlySpan<byte>(letters, 0, length));
        return Two(newText, room, length);
    }

    void Set(long o, int name, long value)
    {
        Three(set, o, name, value);
        One(free, value);
    }

    long Called(Call c)
    {
        Memory m = c.Memory;
        int list = c.Int(4);
        switch (m[c.Int(0)])
        {
            case (byte)'a':
                return One(newNumber, Bits.Of(border.Add(Number(m.ReadInt(list)), Number(m.ReadInt(list + 4)))));
            case (byte)'s':
                return NewText(border.Say(Text(m.ReadInt(list))));
            case (byte)'r':
            {
                Row[] rows = border.Rows();
                newArray.Call(new long[0], r);
                long all = r[0];
                for (int i = 0; i < rows.Length; i++)
                {
                    newObject.Call(new long[0], r);
                    long one = r[0];
                    Set(one, names[0], NewText(rows[i].Name));
                    Set(one, names[1], One(newNumber, Bits.Of((double)rows[i].Price)));
                    Set(one, names[2], One(newNumber, Bits.Of(rows[i].Weight)));
                    Four(put, all, i, one, 7);
                    One(free, one);
                }
                return all;
            }
            default:
            {
                long all = m.ReadInt(list),
                    length = Two(get, all, Length());
                var rows = new Row[(int)Number(length)];
                One(free, length);
                for (int i = 0; i < rows.Length; i++)
                {
                    long one = Two(element, all, i),
                        value = Two(get, one, names[0]);
                    rows[i].Name = Text(value);
                    One(free, value);
                    value = Two(get, one, names[1]);
                    rows[i].Price = (int)Number(value);
                    One(free, value);
                    value = Two(get, one, names[2]);
                    rows[i].Weight = Number(value);
                    One(free, value);
                    One(free, one);
                }
                return One(newNumber, Bits.Of((double)border.Count(rows)));
            }
        }
    }

    int length;

    int Length()
    {
        return length != 0 ? length : length = Name("length");
    }
}

static class Program
{
#if ENABLE_IL2CPP
    [DllImport("__Internal")]
    static extern void il2cpp_gc_disable();

    [DllImport("__Internal")]
    static extern void il2cpp_gc_enable();
#endif

    const int Calls = 500,
        Rounds = 20;

    static string only;

    static void Measure(string name, Action<int> f)
    {
        if (only != null && !name.Contains(only))
            return;
        f(Calls);
        double best = double.MaxValue;
        for (int i = 0; i < Rounds; i++)
        {
            var w = Stopwatch.StartNew();
            f(Calls);
            best = Math.Min(best, w.Elapsed.TotalMilliseconds);
        }
#if ENABLE_IL2CPP
        GC.Collect();
        il2cpp_gc_disable();
        long before = GC.GetTotalMemory(false);
        f(Calls);
        long bytes = GC.GetTotalMemory(false) - before;
        il2cpp_gc_enable();
#else
        long before = GC.GetAllocatedBytesForCurrentThread();
        f(Calls);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
#endif
        Console.WriteLine("{0} {1:F0} {2:F0}", name, best * 1e6 / Calls, bytes / (double)Calls);
    }

    const string JavaScript =
        @"
        var line = 'hello world', ten = b.rows();
        function empty(n) { for (let i = 0; i < n; i++) ; }
        function number(n) { for (let i = 0; i < n; i++) b.add(i, 2); }
        function text(n) { for (let i = 0; i < n; i++) b.say(line); }
        function rows(n) { for (let i = 0; i < n; i++) b.rows(); }
        function pass(n) { for (let i = 0; i < n; i++) b.count(ten); }
        function property(n) { const u = b.unit; for (let i = 0; i < n; i++) u.hp; }
        function write(n) { const u = b.unit; for (let i = 0; i < n; i++) u.hp = i; }
        function json_number(n) { for (let i = 0; i < n; i++) JSON.parse(b.json('0' + JSON.stringify([i, 2]))); }
        function json_text(n) { for (let i = 0; i < n; i++) JSON.parse(b.json('1' + JSON.stringify([line]))); }
        function json_rows(n) { for (let i = 0; i < n; i++) JSON.parse(b.json('2[]')); }
        function json_pass(n) { for (let i = 0; i < n; i++) JSON.parse(b.json('3' + JSON.stringify([ten]))); }
        function called(x) { return x; }",
        Lua =
            @"
        line = 'hello world' ten = b.rows()
        function empty(n) for i = 1, n do end end
        function number(n) local b = b for i = 1, n do b.add(i, 2) end end
        function text(n) local b = b for i = 1, n do b.say(line) end end
        function rows(n) local b = b for i = 1, n do b.rows() end end
        function pass(n) local b = b for i = 1, n do b.count(ten) end end
        function property(n) local u, s = b.unit for i = 1, n do s = u.hp end end
        function write(n) local u = b.unit for i = 1, n do u.hp = i end end
        function called(x) return x end",
        Python =
            @"
line, ten = 'hello world', b.rows()
def empty(n):
    for i in range(n): pass
def number(n):
    for i in range(n): b.add(i, 2)
def text(n):
    for i in range(n): b.say(line)
def rows(n):
    for i in range(n): b.rows()
def pass_(n):
    for i in range(n): b.count(ten)
def property(n):
    u = b.unit
    for i in range(n): u.hp
def write(n):
    u = b.unit
    for i in range(n): u.hp = i
def called(x): return x
globals()['pass'] = pass_",
        WithHandles =
            @"
        var line = 'hello world', ten = rows();
        function empty_(n) { for (let i = 0; i < n; i++) ; }
        function number(n) { for (let i = 0; i < n; i++) add(i, 2); }
        function text(n) { for (let i = 0; i < n; i++) say(line); }
        function rows_(n) { for (let i = 0; i < n; i++) rows(); }
        function pass(n) { for (let i = 0; i < n; i++) count(ten); }";

    static void Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        only = a.Length > 5 ? a[5] : null;
        var border = new Border();
        var plugin = new Instance(new Module(File.ReadAllBytes(a[0])), border.AddTo(new Imports()));
        foreach (string name in new[] { "empty", "number", "text", "rows", "pass", "property", "write" })
        {
            Function f = plugin.Function(name);
            var n = new long[1];
            var none = new long[0];
            Measure("plugin." + name, count => { n[0] = count; f.Call(n, none); });
        }
        foreach (string engine in new[] { "quickjs", "lua", "python" })
        {
            // It is there when somebody has built it: test/Guests/python.sh.
            string file = engine == "python" ? Path.Combine(Path.GetDirectoryName(a[2]), "python.wasm") : a[engine == "lua" ? 2 : 1];
            if (!File.Exists(file))
                continue;
            var module = new Module(File.ReadAllBytes(file));
            var scripts = new ScriptHost().Add(border);
            var instance = new Instance(module, new Wasi().AddTo(scripts.AddTo(new Imports()), module));
            if (instance.Export("_initialize") != null)
                instance.Call("_initialize");
            scripts.Start(instance);
            scripts.Run(engine == "lua" ? Lua : engine == "python" ? Python : JavaScript);
            foreach (string name in new[] { "empty", "number", "text", "rows", "pass", "property", "write", "json_number", "json_text", "json_rows", "json_pass" })
                if (engine == "quickjs" || !name.StartsWith("json"))
                    Measure(engine + "." + name, count => scripts.Call(name, count));
            var one = new object[] { 5 };
            Measure(engine + ".called", count => { for (int i = 0; i < count; i++) scripts.Call("called", one); });
        }
        var handles = new Handles();
        handles.Start(new Module(File.ReadAllBytes(a[3])));
        handles.Run(WithHandles);
        foreach (string name in new[] { "empty_", "number", "text", "rows_", "pass" })
            Measure("handles." + name.Trim('_'), count => handles.Run(name + "(" + count + ")"));
        Typed(border, new Module(File.ReadAllBytes(a[4])));
    }

    // C# gives the class as to a plugin, and the module has the rest.
    static void Typed(Border border, Module module)
    {
        var engine = new Instance(module, new Wasi().AddTo(border.AddTo(new Imports()), module), new Store(new Limits { Fuel = long.MaxValue }));
        engine.Call("_initialize");
        int Put(string text)
        {
            byte[] b = Encoding.UTF8.GetBytes(text + "\0");
            int at = (int)engine.Call("cabi_realloc", 0, 0, 1, b.Length);
            engine.Memory.Write(at, b);
            return at;
        }
        if (engine.Call("guest_begin", Put(JavaScript), Encoding.UTF8.GetByteCount(JavaScript)) == 0)
            throw new Exception("the script failed");
        Function loop = engine.Function("guest_loop");
        var r = new long[1];
        foreach (string name in new[] { "empty", "number", "text", "rows", "pass" })
        {
            var three = new long[] { Put(name), name.Length, 0 };
            Measure("typed." + name, count =>
            {
                three[2] = count;
                loop.Call(three, r);
                if (r[0] == 0)
                    throw new Exception("the script failed");
            });
        }
    }
}
