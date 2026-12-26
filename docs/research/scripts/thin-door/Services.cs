#if !WASM_NO_SERVICES
using System;
using System.IO;
using System.Text;

namespace WasmCore
{
    /// <summary>The trial of a thin door, in the place of Services.cs and Files.cs. What needs the device: texts, time, random bytes, a sleep, streams, and the bytes of three files. Names, folders, open files and the index are in files.wasm.</summary>
    public sealed class Services
    {
        public string[] Arguments = { "main" };
        public string[] Environment = new string[0];
        public Action<int, byte[]> Write;
        public Func<int, byte[]> Read;
        public Action<byte[]> Random;
        public Func<long> Now;
        public string Folder;
        public bool IsReadOnly;
        public long MostBytes = 64 << 20;
        public int MostOpen = 64;
        public Action<Call, long> Sleep;

        /// <summary>files.wasm.</summary>
        public Module Files;
        const int Denied = 2,
            Failed = 29,
            Missing = 44,
            NoRoom = 51;

        readonly FileStream[] disk = new FileStream[3];
        readonly long start = System.Diagnostics.Stopwatch.GetTimestamp();
        Instance files;
        Memory program;
        bool isGame;

        // ---- the door for files.wasm: door(what, a, at, p, length, theirs), see files.c

        long Door(Call c)
        {
            int what = c.Int(0),
                a = c.Int(1),
                p = c.Int(3),
                n = c.Int(4);
            long at = c.Long(2);
            Memory m = c.Int(5) != 0 ? program : c.Memory;
            byte[] b;
            c.Spend((what < 9 ? 0 : 5000) + (uint)n);
            try
            {
                switch (what)
                {
                    case 0:
                        string[] list = a == 0 ? Arguments : Environment;
                        if ((ulong)at >= (ulong)list.Length)
                            return -1;
                        string s = list[at];
                        if (n > 0)
                            m.Write(p, Letters(s));
                        return s.Length;
                    case 1:
                        return a == 0 ? Time()
                            : (long)(
                                (System.Diagnostics.Stopwatch.GetTimestamp() - start)
                                * 1e9
                                / System.Diagnostics.Stopwatch.Frequency
                            ) + 1;
                    case 2:
                        // A new GUID takes a while.
                        c.Spend(n * 4L);
                        m.Read(p, n);
                        b = new byte[n];
                        if (Random != null)
                            Random(b);
                        else
                            for (int i = 0, r = 0; i < n; i++, r >>= 8)
                                b[i] = (byte)(r = (i & 3) == 0 ? Guid.NewGuid().GetHashCode() : r);
                        m.Write(p, b);
                        return 0;
                    case 4:
                        throw new WasmTrap(TrapKind.Exit, "the program ended itself", null, a);
                    case 5:
                        m.Read(p, n);
                        b = Read?.Invoke(n) ?? new byte[0];
                        n = Math.Min(n, b.Length);
                        m.Write(p, b.AsSpan(0, n));
                        return n;
                    case 6:
                        b = Copy(m, p, n);
                        if (n > 0)
                            Write?.Invoke(a, b);
                        return n;
                    case 7:
                        return a == 0 ? MostBytes
                            : a == 1 ? MostOpen
                            : a == 2 ? (Folder != null ? 1 : 0)
                            : IsReadOnly ? 1
                            : 0;
                    case 8:
                        if (a != 0)
                            program.Write((int)at, m.Read(p, n));
                        else
                            m.Write(p, program.Read((int)at, n));
                        return 0;
                }
                FileStream f = Disk(a);
                if (what == 9)
                {
                    b = new byte[(int)Math.Max(0, Math.Min((uint)n, f.Length - at))];
                    f.Position = at;
                    n = f.Read(b, 0, b.Length);
                    m.Write(p, b.AsSpan(0, n));
                    return n;
                }
                if (what == 10)
                {
                    b = Copy(m, p, n);
                    if (!Fits(a, at + n))
                        return -NoRoom;
                    c.Spend(Math.Max(0, at - f.Length));
                    f.Position = at;
#if THIN_TEST
                    // For Cut.cs: from this write on the device is full (1), or this one is half there and nothing after it (2).
                    if (Break != 0 && --Left < 0)
                    {
                        if (Break == 2 && Left == -1)
                        {
                            f.Write(b, 0, n / 2);
                            f.Flush();
                        }
                        throw Break == 1 ? new IOException("full", 28) : new IOException("dead");
                    }
#endif
                    f.Write(b, 0, n);
                    f.Flush();
                    return n;
                }
                if (at == -2)
                {
                    c.Spend(200000);
                    f.Flush(true);
                }
                if (at >= 0)
                    f.SetLength(Math.Min(at, f.Length));
                return f.Length;
            }
            // Not what a function of the game throws. .NET says with an ArgumentException that a device takes no file of this size.
            catch (Exception e) when (what > 8 && (KeptFile.IsOfFiles(e) || e is ArgumentException))
            {
                // After a failed write bytes may wait in the stream: a new one has none.
                Forget(a);
                return e is FileNotFoundException || e is DirectoryNotFoundException ? -Missing
                    : KeptFile.IsNoRoom(e) ? -NoRoom
                    : e is UnauthorizedAccessException ? -Denied
                    : -Failed;
            }
        }

        static byte[] Copy(Memory m, int p, int n)
        {
            ReadOnlySpan<byte> from = m.Read(p, n);
            var b = new byte[n];
            from.CopyTo(b);
            return b;
        }

        FileStream Disk(int i)
        {
            return disk[i] = disk[i] ?? new FileStream(
                Folder + "/" + i,
                IsReadOnly ? FileMode.Open : FileMode.OpenOrCreate,
                IsReadOnly ? FileAccess.Read : FileAccess.ReadWrite,
                FileShare.Read,
                1
            );
        }

        // Whether the files together may have so many bytes more. The index of the file system stands beside its limit.
        bool Fits(int i, long size)
        {
            long all = size;
            for (int k = 0; k < 3; k++)
                if (k != i)
                    all += Disk(k).Length;
            return isGame || size <= Disk(i).Length || all <= MostBytes + (1 << 20);
        }

        void Forget(int i)
        {
            FileStream was = disk[i];
            disk[i] = null;
            try
            {
                was?.Dispose();
            }
            catch (Exception e) when (KeptFile.IsOfFiles(e)) { }
        }

        void Open(Store store)
        {
            if (files != null && files.Store == store)
                return;
            // The game used the files before there was a program.
            Close();
            files = new Instance(
#if THIN_TEST
                Files ?? Shipped,
#else
                Files,
#endif
                new Imports()
                    .Add("app", "door", "iiliii:l", Door)
                    // By itself, because the game may answer it later, with Done().
                    .Add("app", "sleep", "l:", c =>
                    {
                        c.Spend(1000);
                        Sleep?.Invoke(c, c.Long(0));
                        return 0;
                    }),
                store
            );
        }

        public Instance Start(
            Module program,
            Module between,
            string name = "wasi_snapshot_preview1",
            Limits limits = null,
            Imports others = null
        )
        {
            Imports imports = others ?? new Imports();
            imports.MissingFunctionsTrap = true;
            var one = new Instance(program, imports, new Store(limits));
            var memory = one.Export("memory") as Memory;
            if (memory == null)
                Fail.Unlinkable("the program exports no memory");
            this.program = memory;
            Open(one.Store);
            one.Link(
                name,
                new Instance(between, new Imports().Add("env", "memory", memory).Add("app", files), one.Store)
            );
            return one;
        }

        public static int Run(Instance instance)
        {
            return instance.Run();
        }

        public void Close()
        {
            long r = files == null ? 0 : files.Call("end");
            for (int i = 0; i < 3; i++)
                Forget(i);
            if (r < 0)
                throw new IOException("a file could not be closed");
        }

        // ---- for the game

        // A text as C# has it. The encoders of .NET would bring those for five other sorts of text.
        static byte[] Letters(string s)
        {
            var b = new byte[2 * s.Length];
            for (int i = 0; i < b.Length; i++)
                b[i] = (byte)(s[i >> 1] >> (i & 1) * 8);
            return b;
        }

        // Bytes for the file system, in its memory.
        int Put(byte[] b)
        {
            if (files == null)
                Open(new Store());
            int at = (int)files.Call("room", b.Length + 1);
            files.Memory.Write(at, b);
            return at;
        }

        public string[] FileNames()
        {
            Put(new byte[0]);
            var r = new string[0];
            for (int at; (at = (int)files.Call("name", r.Length)) != 0; )
            {
                byte[] b = Copy(files.Memory, at + 4, BitConverter.ToInt32(Copy(files.Memory, at, 4), 0));
                Array.Resize(ref r, r.Length + 1);
                // In order.
                string s = Encoding.UTF8.GetString(b);
                int i = r.Length - 1;
                for (; i > 0 && string.CompareOrdinal(r[i - 1], s) > 0; i--)
                    r[i] = r[i - 1];
                r[i] = s;
                files.Call("free", at, b.Length + 5);
            }
            return r;
        }

        public byte[] ReadFile(string path)
        {
            byte[] name = Letters(path),
                r = null;
            int at = Put(name);
            long size = files.Call("get", at, path.Length, 0);
            if (size >= 0)
            {
                int to = (int)files.Call("room", size + 1);
                if (files.Call("get", at, path.Length, to) >= 0)
                    r = Copy(files.Memory, to, (int)size);
                files.Call("free", to, size + 1);
            }
            files.Call("free", at, name.Length + 1);
            return r;
        }

        public void WriteFile(string path, byte[] bytes)
        {
            if (Folder == null)
                throw new InvalidOperationException("the services have no Folder");
            byte[] name = Letters(path);
            int at = Put(name),
                from = Put(bytes);
            long r;
            isGame = true;
            try
            {
                r = files.Call("put", at, path.Length, from, bytes.Length);
            }
            finally
            {
                isGame = false;
            }
            files.Call("free", from, bytes.Length + 1);
            files.Call("free", at, name.Length + 1);
            if (r > 0)
                throw new ArgumentException("a path has names with / between them, and a file not the name of a folder: " + path);
            if (r < 0)
                throw new IOException(r == -NoRoom ? "no room on the device" : "a file could not be written");
        }

        long Time()
        {
            return Now != null ? Now() : (DateTime.UtcNow.Ticks - 621355968000000000) * 100;
        }

#if THIN_TEST
        // For the tests, which make modules over the functions of "app" without Start.
        public static Module Shipped;
        public static int Break,
            Left;
        static readonly string[] names = { "text iiii:i", "time i:l", "random ii:", "sleep l:", "exit i:", "kind i:i", "open iiii:i", "close ii:i", "note il:l", "move iiiil:i", "seek ili:l", "size il:l", "change iiiiiii:i", "entry iiii:i", "info iiii:i", "times iiill:i" };

        public Imports AddAll(Imports imports)
        {
            foreach (string one in names)
            {
                string name = one.Split(' ')[0],
                    type = one.Split(' ')[1];
                imports.Add("app", name, type, c =>
                {
                    program = c.Memory;
                    Open(c.Caller.Store);
                    var a = new long[type.IndexOf(':')];
                    for (int i = 0; i < a.Length; i++)
                        a[i] = type[i] == 'l' ? c.Long(i) : c.Int(i);
                    return files.Call(name, a);
                });
            }
            return imports;
        }
#endif
    }
}
#endif
