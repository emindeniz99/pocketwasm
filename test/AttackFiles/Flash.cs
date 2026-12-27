// A device of its own for files.wasm, without Services: six files in memory, and what of them would be there when the battery dies. Other than the one of test/Wasi it remembers over the end of the app what nobody flushed yet.
using System;
using System.Collections.Generic;
using WasmCore;

sealed class Gone : Exception { }

// One file as the app sees it, as the disk has it for sure, and the changes between the two.
sealed class Part
{
    public byte[] Now = new byte[0],
        Sure = new byte[0];
    public int Length,
        SureLength;
    public readonly List<(long At, byte[] Bytes)> Later = new List<(long, byte[])>();

    static void Grow(ref byte[] b, long n)
    {
        if (b.Length < n)
            Array.Resize(ref b, (int)Math.Max(n, 2L * b.Length));
    }

    static void Put(ref byte[] b, ref int length, long at, byte[] bytes, int from, int to)
    {
        if (to <= from)
            return;
        Grow(ref b, at + to);
        Array.Copy(bytes, from, b, at + from, to - from);
        length = Math.Max(length, (int)at + to);
    }

    static void Cut(byte[] b, ref int length, long to)
    {
        if (to >= length)
            return;
        Array.Clear(b, (int)to, length - (int)to);
        length = (int)to;
    }

    public void Write(long at, byte[] bytes)
    {
        Later.Add((at, bytes));
        Put(ref Now, ref Length, at, bytes, 0, bytes.Length);
    }

    public void Shorten(long to)
    {
        if (to >= Length)
            return;
        Later.Add((to, null));
        Cut(Now, ref Length, to);
    }

    public void Flush()
    {
        foreach (var (at, bytes) in Later)
            if (bytes == null)
                Cut(Sure, ref SureLength, at);
            else
                Put(ref Sure, ref SureLength, at, bytes, 0, bytes.Length);
        Later.Clear();
    }

    public Part Copy()
    {
        var r = new Part
        {
            Now = Now.AsSpan(0, Length).ToArray(),
            Sure = Sure.AsSpan(0, SureLength).ToArray(),
            Length = Length,
            SureLength = SureLength,
        };
        r.Later.AddRange(Later);
        return r;
    }

    // The battery dies. how: 0 none of the last changes is there, 1 all, 2 any of them, and of a write any sectors.
    public Part Dead(Random random, int how)
    {
        var r = new Part { Now = Sure.AsSpan(0, SureLength).ToArray(), Length = SureLength };
        foreach (var (at, bytes) in Later)
        {
            if (how == 0 || (how == 2 && random.Next(3) == 0))
                continue;
            if (bytes == null)
            {
                Cut(r.Now, ref r.Length, at);
                continue;
            }
            int from = 0,
                to = bytes.Length;
            if (how == 2 && random.Next(4) == 0)
                from = Math.Min(to, random.Next(to / 512 + 1) * 512);
            if (how == 2 && random.Next(4) == 0)
                to = Math.Max(from, random.Next(to / 512 + 1) * 512);
            Put(ref r.Now, ref r.Length, at, bytes, from, to);
        }
        r.Sure = (byte[])r.Now.Clone();
        r.SureLength = r.Length;
        return r;
    }
}

sealed class Flash
{
    public const int Files = 6;
    public readonly Part[] Parts = new Part[Files];
    public long Changes,
        Written;

    // What happens at change number At: 'k' the app ends before it, 'h' in the middle of a write, 'a' after it; 'f' no room, for Many changes; 'e' the disk refuses to flush and keeps what is waiting; 'l' it refuses and forgets it, as Linux does; 'd' and what is in memory goes back too, as with btrfs.
    public long At = long.MaxValue;
    public int Many = 1;
    public char What;
    public bool Hit;

    // More bytes than this are not there: a device with a size.
    public long Room = long.MaxValue;

    public Flash()
    {
        for (int i = 0; i < Files; i++)
            Parts[i] = new Part();
    }

    public Flash Copy()
    {
        var r = new Flash();
        for (int i = 0; i < Files; i++)
            r.Parts[i] = Parts[i].Copy();
        return r;
    }

    // which: files that are treated by their own way, so that also "only file 0 is new" and "only the index is new" come up.
    public Flash Dead(Random random)
    {
        var r = new Flash();
        int same = random.Next(3),
            how = random.Next(3);
        for (int i = 0; i < Files; i++)
            r.Parts[i] = Parts[i].Dead(random, same == 0 ? how : random.Next(3));
        return r;
    }

    bool Now()
    {
        long i = Changes++;
        if (i < At || i >= At + Many)
            return false;
        Hit = true;
        return true;
    }

    public long Write(int file, long at, byte[] b)
    {
        if (Now())
        {
            if (What == 'f')
                return -51;
            if (What == 'h')
                Parts[file].Write(at, b.AsSpan(0, b.Length / 2 / 512 * 512).ToArray());
            if (What == 'a')
                Parts[file].Write(at, b);
            if (What == 'k' || What == 'h' || What == 'a')
                throw new Gone();
        }
        long all = Math.Max(0, at + b.Length - Parts[file].Length);
        foreach (Part one in Parts)
            all += one.Length;
        if (all > Room)
            return -51;
        Parts[file].Write(at, b);
        if (file > 0)
            Written += b.Length;
        return b.Length;
    }

    public long Size(int file, long to)
    {
        if (to == -1)
            return Parts[file].Length;
        if (Now())
        {
            if (What == 'e' && to == -2)
                return -29;
            if (What == 'd' && to == -2)
            {
                Parts[file] = Parts[file].Dead(null, 0);
                return -29;
            }
            if (What == 'l' && to == -2)
            {
                Parts[file].Later.Clear();
                return -29;
            }
            if (What == 'a')
                Change(file, to);
            if (What == 'k' || What == 'h' || What == 'a')
                throw new Gone();
        }
        Change(file, to);
        return Parts[file].Length;
    }

    void Change(int file, long to)
    {
        if (to == -2)
            Parts[file].Flush();
        else
            Parts[file].Shorten(to);
    }
}

// files.wasm as it is, on a Flash. Memory is that of the program.
sealed class Box
{
    public readonly byte[] Memory = new byte[1 << 20];
    public Flash Flash;
    public long Clock = 1000000,
        MostBytes = 64 << 20,
        MostOpen = 64;
    public bool IsReadOnly;
    public long Fuel = 1L << 50;
    readonly Limits limits = new Limits
    {
        Bytes = 1L << 32,
        Registers = 1 << 12,
        Depth = 100,
    };
    readonly Instance system;
    string path = "";

    // The memory of a real program, in the place of Memory.
    public Memory Program;
    public string[] Arguments = { "main" };
    public Action<int, byte[]> Said;
    byte[] own;

    public Box(Module module, Flash flash)
    {
        Flash = flash;
        system = new Instance(module, new Imports().Add("app", "door", "iiliii:l", Door), new Store(limits));
    }

    public long Used;
    long held;

    public long this[string name, params long[] a]
    {
        get
        {
            limits.Fuel = Fuel;
            held = 0;
            long r = system.Function(name).Call(a);
            Used = Fuel + held - system.Store.Fuel;
            if (Used > Fuel)
                throw new WasmTrap(TrapKind.Limit, "the program has not the steps for it");
            return r;
        }
    }

    long Door(Call c)
    {
        int what = c.Int(0),
            a = c.Int(1),
            p = c.Int(3),
            n = c.Int(4),
            whose = c.Int(5);
        long at = c.Long(2);
        void Get(byte[] b)
        {
            if (whose == 1 && Program != null)
                Program.Write(p, b);
            else if (whose == 0)
                c.Memory.Write(p, b);
            else
                b.CopyTo(whose == 1 ? Memory : own, p);
        }
        byte[] Have()
        {
            if (whose == 1 && Program != null)
                return Program.Read(p, n).ToArray();
            return whose == 0 ? c.Memory.Read(p, n).ToArray() : (whose == 1 ? Memory : own).AsSpan(p, n).ToArray();
        }
        switch (what)
        {
            case 0:
                if (a < 2 && (a == 1 || at >= Arguments.Length))
                    return -1;
                string text = a == 0 ? Arguments[at] : path;
                var s = new byte[n];
                for (int i = 0; i < n && i < 2 * text.Length; i++)
                    s[i] = (byte)(text[i >> 1] >> (i & 1) * 8);
                c.Memory.Write(p, s);
                return text.Length;
            case 2:
                Get(new byte[n]);
                return 0;
            case 4:
                throw new WasmTrap(TrapKind.Exit, "exit", null, a);
            case 5:
                return 0;
            case 6:
                Said?.Invoke(a, Have());
                return n;
            case 1:
                return Clock += 1000;
            case 7:
                return a == 0 ? MostBytes
                    : a == 1 ? MostOpen
                    : a == 2 ? 1
                    : IsReadOnly ? 1
                    : 0;
            case 8:
                if (whose == 1 && Program != null)
                {
                    if (a != 0)
                        Program.Write((int)at, c.Memory.Read(p, n));
                    else
                        c.Memory.Write(p, Program.Read((int)at, n));
                    return 0;
                }
                byte[] other = whose == 2 ? own : Memory;
                if (a != 0)
                    c.Memory.Read(p, n).ToArray().CopyTo(other, (int)at);
                else
                    c.Memory.Write(p, other.AsSpan((int)at, n).ToArray());
                return 0;
            case 9:
                if (system.Store.Fuel < at)
                    c.Spend(at);
                // As in Services: from here on the call goes on to its end, and the program pays for that then.
                if (a != 0 && held == 0)
                    system.Store.Fuel += held = 1L << 31;
                return 0;
            case 10:
                var r = new byte[n];
                Part f = Flash.Parts[a];
                if (at < f.Length)
                    Array.Copy(f.Now, at, r, 0, Math.Min(n, f.Length - at));
                Get(r);
                return n;
            case 11:
                return Flash.Write(a, at, Have());
            case 12:
                c.Spend(1000);
                return Flash.Size(a, at);
        }
        throw new Exception("the door has no " + what);
    }

    const string Functions =
        "text iiii:i time i:l random ii: exit i: kind i:i open iiii:i close ii:i note il:l move iiiil:i seek ili:l size il:l change iiiiiii:i entry iiii:i info iiii:i times iiill:i";

    // A program of WASI on this device, as Services runs it. Gives the code that it ends with.
    public int Run(Module program, Module wasi, params string[] arguments)
    {
        Arguments = arguments;
        var all = new Limits { Fuel = 1L << 50, Bytes = 1L << 30 };
        var one = new Instance(program, new Imports { MissingFunctionsTrap = true }, new Store(all));
        var app = new Imports().Add("env", "memory", one.Export("memory"));
        string[] f = Functions.Split(' ');
        for (int i = 0; i < f.Length; i += 2)
        {
            Function of = system.Function(f[i]);
            int n = f[i + 1].IndexOf(':');
            app.Add("app", f[i], f[i + 1], c =>
            {
                var a = new long[n];
                for (int k = 0; k < n; k++)
                    a[k] = c.Long(k);
                limits.Fuel = system.Store.Fuel = 1L << 50;
                held = 0;
                return of.Call(a);
            });
        }
        app.Add("app", "sleep", "l:", c => 0);
        one.Link("wasi_snapshot_preview1", new Instance(wasi, app, one.Store));
        Program = one.Memory;
        try
        {
            one.Call("_start");
            return 0;
        }
        catch (WasmTrap e) when (e.Kind == TrapKind.Exit)
        {
            return e.Code;
        }
        finally
        {
            Program = null;
        }
    }

    public int Text(int at, string s)
    {
        return System.Text.Encoding.UTF8.GetBytes(s, 0, s.Length, Memory, at);
    }

    public long Open(string name, int how, int from = 3)
    {
        return this["open", from, 0, Text(0, name), how];
    }

    public long Change(int what, string name, string to = "")
    {
        return this["change", what, 3, 0, Text(0, name), 3, 5000, Text(5000, to)];
    }

    public long Write(long file, byte[] b, long at)
    {
        b.CopyTo(Memory, 100000);
        return this["move", file, 100000, b.Length, 1, at];
    }

    public byte[] Read(long file, int n, long at)
    {
        long r = this["move", file, 100000, n, 0, at];
        return r < 0 ? null : Memory.AsSpan(100000, (int)r).ToArray();
    }

    public long Put(string name, byte[] b)
    {
        path = name;
        own = b;
        return this[".put", b.Length];
    }

    public byte[] Get(string name)
    {
        path = name;
        long n = this[".get", 0];
        if (n < 0)
            return null;
        own = new byte[n];
        return this[".get", 1] < 0 ? null : own;
    }

    // Files with their bytes and folders with null, as a program finds them.
    public SortedDictionary<string, byte[]> All()
    {
        // Whoever only looks meets no accident, also when this is the first call of a start.
        long at = Flash.At;
        Flash.At = long.MaxValue;
        try
        {
            return All("", null);
        }
        finally
        {
            Flash.At = at;
        }
    }

    SortedDictionary<string, byte[]> All(string folder, SortedDictionary<string, byte[]> to)
    {
        to = to ?? new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        long f = Open(folder == "" ? "." : folder, 2);
        if (f < 0)
            throw new Exception("folder '" + folder + "': " + f);
        var names = new List<string>();
        var folders = new List<bool>();
        for (int i = 2; ; i++)
        {
            long r = this["entry", f, i, 500000, 5000];
            if (r == -1)
                break;
            if (r < 0)
                throw new Exception("entry: " + r);
            names.Add(System.Text.Encoding.UTF8.GetString(Memory, 500024, BitConverter.ToInt32(Memory, 500016)));
            folders.Add(Memory[500020] == 3);
        }
        this["close", f, -1].ToString();
        for (int i = 0; i < names.Count; i++)
        {
            string name = folder == "" ? names[i] : folder + "/" + names[i];
            if (to.ContainsKey(name))
                throw new Exception("two of the name " + name);
            to[name] = folders[i] ? null : Get(name) ?? throw new Exception("no bytes of " + name);
            if (folders[i])
                All(name, to);
        }
        return to;
    }
}
