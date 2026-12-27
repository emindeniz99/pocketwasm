#if !WASM_NO_SERVICES
using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace WasmCore
{
    /// <summary>
    /// What a program needs of the device, as a few plain functions: texts such as arguments, the time, random bytes, streams, and files in one folder. A module that comes as a download makes an interface such as WASI of them, so an app
    /// does not have to contain it: plugins/wasi. The functions belong to the module "app"; what each one takes and gives stands at it in plugins/files/files.c.
    /// <para>Files: a program sees the folder as its root and nothing else. Names, folders and open files are the work of another module, <see cref="Files"/>. Here are only the bytes of the three files in which it keeps all of them, and the limit for these.
    /// The game reads and writes the files of the program with <see cref="ReadFile"/> and <see cref="WriteFile"/>.</para>
    /// <para>What a program wrote is on the disk when it closes the file or calls fd_sync, when it ends, and after <see cref="Flush"/> or <see cref="Close"/>. When the system ends the app before that, it is gone.</para>
    /// <para>One thread at a time: a second one gets an InvalidOperationException. One Services for each folder: a second one gets an IOException.</para>
    /// </summary>
    public sealed class Services
    {
        /// <summary>The file system: plugins/files/files.wasm. Always needed, also by a program without files. It can come from a server: compare its SHA-256 or its signature, as for all code.</summary>
        public Module Files;

        /// <summary>The arguments of the program, the first one is its name.</summary>
        public string[] Arguments = { "main" };

        /// <summary>Variables of the environment, as "NAME=value".</summary>
        public string[] Environment = new string[0];

        /// <summary>Gets what the program writes: 1 for standard output, 2 for errors, and the bytes.</summary>
        public Action<int, byte[]> Write;

#if !UNITY_5_3_OR_NEWER
        bool isTold;
#endif

        /// <summary>Gives what the program reads: at most so many bytes, none at the end.</summary>
        public Func<int, byte[]> Read;

        /// <summary>Fills an array with random bytes. Without it they come from new GUIDs, whose bytes the system chooses.</summary>
        public Action<byte[]> Random;

        /// <summary>The time in nanoseconds since 1970. Without it, the clock of the system.</summary>
        public Func<long> Now;

        /// <summary>The folder that the program may use, such as one below Application.persistentDataPath. It has to be there. Null: no files. Give each program its own, and two that run at one time never the same.</summary>
        public string Folder;

        /// <summary>Whether the program may only read there.</summary>
        public bool IsReadOnly;

        /// <summary>How many bytes the files in the folder may take together, with those that are there at the start; up to 4 GB. Each file counts as a multiple of 4,096, and each file and folder 2,048 more for its name. A file of one byte counts 6,144.</summary>
        public long MostBytes = 64 << 20;

        /// <summary>How many files and folders a program may have open.</summary>
        public int MostOpen = 64;

        /// <summary>Lets the program sleep for so many nanoseconds. With <c>call.Wait()</c> the program pauses until the game says <c>Done()</c>. Without it a sleep ends at once, because nothing here may hold up the game.</summary>
        public Action<Call, long> Sleep;

        // Some errors of WASI.
        const int Denied = 2,
            Failed = 29,
            Missing = 44,
            NoRoom = 51,
            Later = 58;

        // What a program gets. The first four are no work for the disk.
        const string Functions =
            "text iiii:i time i:l random ii: exit i: kind i:i open iiii:i close ii:i note il:l move iiiil:i seek ili:l size il:l change iiiiiii:i entry iiii:i info iiii:i times iiill:i";

        readonly long start = Stopwatch.GetTimestamp();

        // Null until somebody asks for one, and after an error: bytes that found no room may wait in a stream for the next write.
        readonly FileStream[] disk = new FileStream[6];

        // The file system, in a store of its own: it is there before and after a program, and what it holds is no program's memory.
        Instance system;
        readonly Limits limits = new Limits
        {
            Bytes = 256 << 20,
            Registers = 1 << 12,
            Depth = 100,
        };

        bool isReady;

        // The number of the program that calls, and how many there were: each has files of its own open.
        int of,
            programs;

        // The steps that a call got on top of those that its program had left: a change that began comes to its end. The program pays for them then.
        long held;

        // The thread that is in a call.
        int user;

        // How many bytes the three files had when somebody wrote for the first time, or after the game wrote; and how many it writes now.
        long there = -1,
            more;

        // The memory of the program that calls. When the game calls: its path, and its bytes.
        Memory program;
        string path;
        byte[] own;
        Exception error;

        /// <summary>Gives a module the functions.</summary>
        public Imports AddTo(Imports imports)
        {
            Instance system = System();
            int number = ++programs;
            Action ended = () => Own(".left", null, null, number);
            string[] all = Functions.Split(' ');
            for (int i = 0; i < all.Length; i += 2)
            {
                Function f = system.Function(all[i]);
                var a = new long[f.Type.Params.Length];
                int cost = i < 8 ? 0 : 5000;
                imports.Add("app", all[i], all[i + 1], c =>
                {
                    for (int k = 0; k < a.Length; k++)
                        a[k] = c.Long(k);
                    c.Spend(cost);
                    c.Memory.Store.Ended = ended;
                    return Ask(c, f, a, number);
                });
            }
            // By itself, because the game may answer it later. sleep(nanoseconds)
            return imports.Add("app", "sleep", "l:", c =>
            {
                c.Spend(1000);
                Sleep?.Invoke(c, c.Long(0));
                return 0;
            });
        }

        // A program calls the file system, which takes its steps from what the program has left.
        long Ask(Call c, Function f, long[] a, int number)
        {
            int thread = Enter();
            Memory was = program;
            int wasOf = of;
            long wasHeld = held;
            Store store = system.Store;
            long before = store.Fuel,
                left = c.Memory.Store.Left;
            program = c.Memory;
            of = number;
            try
            {
                // What is there already is read with steps of its own, at the start and after a call that ended in the middle.
                held = 1;
                bool wasReady = isReady || Call(system.Function(".start"), Most, 0) >= 0;
                isReady = false;
                held = 0;
                long r = Call(f, left, a);
                isReady = wasReady;
                c.Spend(left + held - store.Unused);
                return r;
            }
            finally
            {
                program = was;
                of = wasOf;
                held = wasHeld;
                store.Fuel = before;
                user = thread;
            }
        }

        // What the game asks for has an end too, whatever the file system is: some ten seconds.
        const long Most = 2000000000;

        // Gives what stood there before, for the end of the call.
        int Enter()
        {
            int me = global::System.Environment.CurrentManagedThreadId,
                was = global::System.Threading.Interlocked.CompareExchange(ref user, me, 0);
            if (was != 0 && was != me)
                throw new InvalidOperationException(
                    "another thread uses these Services now, and they are for one at a time"
                );
            return was;
        }

        long Call(Function f, long fuel, params long[] a)
        {
            // The first is for a call from outside, the second for one inside of another: a function of the game that writes may read a file.
            limits.Fuel = system.Store.Fuel = fuel;
            // Another store would pay for the call, and could not give more than it has. These functions say themselves who pays, and how much.
            Store from = Store.Running;
            if (from == null || from == system.Store)
                return f.Call(a);
            long had = from.Fuel;
            from.Fuel = 1L << 61;
            try
            {
                return f.Call(a);
            }
            finally
            {
                from.Fuel = had;
            }
        }

        Instance System()
        {
            if (system != null)
                return system;
            if (Files == null)
                throw new InvalidOperationException(
                    "the file system is missing: load files.wasm (plugins/files, or Files in the Unity package) and give it to Services.Files"
                );
            return system = new Instance(Files, new Imports().Add("app", "door", "iiliii:l", Door), new Store(limits));
        }

        /// <summary>Makes a program and the module that it needs for its interface, which stands between it and these functions: plugins/wasi for programs of WASI.</summary>
        /// <param name="name">The module name of the interface in the imports of the program.</param>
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
            Extern memory = one.Export("memory");
            if (memory == null)
                Fail.Unlinkable("the program exports no memory");
            one.Link(name, new Instance(between, AddTo(new Imports().Add("env", "memory", memory)), one.Store));
            return one;
        }

        /// <summary>Runs a program: its function _start. Gives the number that it ends with. What it wrote into files is on the disk then and all are closed, or this throws an IOException.</summary>
        public static int Run(Instance instance)
        {
            return instance.Run();
        }

        /// <summary>Says that a program ended which <see cref="Run"/> did not run, such as one with Begin: closes what it has open, and it is on the disk then.</summary>
        public static void End(Store store)
        {
            store.End(true);
        }

        /// <summary>Puts what programs wrote and did not close on the disk. Call it when the game goes to the background, from OnApplicationPause: the system may end it there without a word. A program goes on after it.</summary>
        public void Flush()
        {
            if (system != null)
                Own(".flush");
        }

        /// <summary>Closes all files. Call it when the program is not used any more, and before anybody else uses the folder.</summary>
        public void Close()
        {
            int thread = Enter();
            try
            {
                if (system != null)
                    Own(".end");
            }
            finally
            {
                user = thread;
                there = -1;
                isReady = false;
                for (int i = 0; i < 6; i++)
                    Forget(i);
            }
        }

        // ---- for the game

        /// <summary>The files that are there, with / between the names of folders, in no order to count on.</summary>
        public string[] FileNames()
        {
            byte[] all = Get(".names", null);
            return all.Length == 0 ? new string[0] : Encoding.UTF8.GetString(all).Split('\0');
        }

        /// <summary>What a file has, or null when there is none of this name.</summary>
        public byte[] ReadFile(string path)
        {
            return Get(".get", path);
        }

        // First how much it is, then all of it.
        byte[] Get(string what, string path)
        {
            int thread = Enter();
            try
            {
                long size = Own(what, path, null, 0);
                if (size < 0)
                    return null;
                // The most that an array can have.
                if (size > 0x7FFFFFC7)
                    throw new IOException(path + " has " + size + " bytes, and no array has so many");
                var r = new byte[size];
                Own(what, path, r, 1);
                return r;
            }
            finally
            {
                user = thread;
            }
        }

        /// <summary>Makes a file, with the folders before it, or puts the new content in the place of the old one, in one step. It is on the disk when this ends. The limits of the program do not count here.</summary>
        public void WriteFile(string path, byte[] bytes)
        {
            if (Folder == null)
                throw new InvalidOperationException("the services have no Folder");
            if (IsReadOnly)
                throw new InvalidOperationException("the services only read: IsReadOnly");
            if (Own(".put", path, bytes, bytes.Length) > 0)
                throw new ArgumentException(
                    "a path has names of whole letters with / between them, and a file cannot have the name of a folder: "
                        + path
                );
        }

        long Own(string what, string path = null, byte[] bytes = null, long a = 0)
        {
            Function f = System().Function(what);
            string wasPath = this.path;
            byte[] wasOwn = own;
            int thread = Enter();
            long before = system.Store.Fuel,
                wasHeld = held,
                r;
            held = 1;
            this.path = path;
            own = bytes;
            error = null;
            try
            {
                more = what == ".put" ? bytes.Length : 0;
                r = Call(f, Most + 4 * more, a);
                if (more > 0 && r >= 0)
                    there = Math.Max(there, Disk(0).Length + Disk(1).Length + Disk(2).Length);
            }
            finally
            {
                more = 0;
                held = wasHeld;
                user = thread;
                this.path = wasPath;
                own = wasOwn;
                system.Store.Fuel = before;
            }
            // -1: no such file.
            if (r < -1)
                throw new IOException(
                    "the files in "
                        + Folder
                        + ": "
                        + (
                            error != null ? error.Message
                            : r == -Later
                                ? "a later files.wasm wrote them. This one does not know the form, and touched nothing"
                            : "error " + -r
                        ),
                    error != null ? error.HResult : 0
                );
            return r;
        }

        // ---- the door for the file system: see files.c

        long Door(Call c)
        {
            int what = c.Int(0),
                a = c.Int(1),
                p = c.Int(3),
                n = c.Int(4),
                whose = c.Int(5);
            long at = c.Long(2);
            Memory m = whose == 1 && program != null ? program : c.Memory;
            byte[] b;
            // A module that lies asks for no array that its memory has not.
            if (whose != 2 || what < 8)
                (what == 8 ? c.Memory : m).Check(p, n);
            if (what != 9)
                c.Spend(n);
            if (what > 9)
            {
                c.Spend(1000);
                a = (int)((uint)a % 6);
            }
            try
            {
                switch (what)
                {
                    // A text of a list, two bytes a letter; its length when there is no room.
                    case 0:
                        string s = path ?? "";
                        if (a < 2)
                        {
                            string[] list = a == 0 ? Arguments : Environment;
                            if ((ulong)at >= (ulong)list.Length)
                                return -1;
                            s = list[at];
                        }
                        b = new byte[n];
                        for (int i = 0; i < n && i < 2 * s.Length; i++)
                            b[i] = (byte)(s[i >> 1] >> (i & 1) * 8);
                        m.Write(p, b);
                        return s.Length;
                    case 1:
                        return a != 0 ? (long)((Stopwatch.GetTimestamp() - start) * 1e9 / Stopwatch.Frequency) + 1
                            : Now != null ? Now()
                            : (DateTime.UtcNow.Ticks - 621355968000000000) * 100;
                    case 2:
                        // A new GUID takes a while.
                        c.Spend(n * 7L);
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
                        b = Read?.Invoke(n) ?? new byte[0];
                        n = Math.Min(n, b.Length);
                        m.Write(p, b.AsSpan(0, n));
                        return n;
                    case 6:
                        b = Copy(m, p, n);
                        if (n > 0)
                            Write?.Invoke(a, b);
#if !UNITY_5_3_OR_NEWER
                        if (Write == null)
                            Fail.Unheard(ref isTold);
#endif
                        return n;
                    case 7:
                        return a == 0 ? MostBytes
                            : a == 1 ? MostOpen
                            : a == 4 ? of
                            : (a == 2 ? Folder != null : IsReadOnly) ? 1
                            : 0;
                    // Between the file system and the others: out of it (1) or into it.
                    case 8:
                        if (whose == 2 && a != 0)
                            c.Memory.Read(p, n).CopyTo(own.AsSpan((int)at));
                        else if (whose == 2)
                            c.Memory.Write(p, own.AsSpan((int)at, n));
                        else if (a != 0)
                            m.Write((int)at, c.Memory.Read(p, n));
                        else
                            c.Memory.Write(p, m.Read((int)at, n));
                        return 0;
                    // Whether a program has so many steps left, and a place in its memory. 1: from here on the call goes on to its end.
                    case 9:
                        c.Spend(at);
                        c.Memory.Store.Fuel += at;
                        if (a != 0 && held == 0)
                            c.Memory.Store.Fuel += held = 1L << 31;
                        return 0;
                }
                if (what < 10)
                    return -Failed;
                FileStream f = Disk(a);
                switch (what)
                {
                    case 10:
                        b = whose == 2 ? own : new byte[n];
                        f.Position = at;
                        for (int i = whose == 2 ? p : 0, end = i + n, r; i < end && (r = f.Read(b, i, end - i)) > 0; )
                            i += r;
                        // What the file does not have is zeros.
                        if (whose != 2)
                            m.Write(p, b);
                        return n;
                    case 11:
                        b = whose == 2 ? own : Copy(m, p, n);
                        if (!Fits(a, at + n))
                            return -NoRoom;
                        f.Position = at;
                        f.Write(b, whose == 2 ? p : 0, n);
                        f.Flush();
                        return n;
                    // The size, and what it becomes, or -1, or -2: all of it is on the disk when this ends.
                    default:
                        if (at == -2)
                        {
                            c.Spend(200000);
                            f.Flush(true);
                        }
                        if (at >= 0)
                            f.SetLength(Math.Min(at, f.Length));
                        return f.Length;
                }
            }
            // Not what a function of the game throws. .NET says with an ArgumentException that the device takes no file of this size.
            catch (Exception e) when (what > 7 && (KeptFile.IsOfFiles(e) || e is ArgumentException))
            {
                error = e;
                if (what > 9)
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

        // The first is all blocks, two are the index, and three what was damaged.
        string Path(int i)
        {
            return Folder + "/files." + i % 3 + (i > 2 ? ".damaged" : "");
        }

        FileStream Disk(int i)
        {
            return disk[i] = disk[i]
                ?? new FileStream(
                    Path(i),
                    IsReadOnly ? FileMode.Open : FileMode.OpenOrCreate,
                    IsReadOnly ? FileAccess.Read : FileAccess.ReadWrite,
                    // .NET on Linux and macOS lets a second one in with anything else.
                    IsReadOnly ? FileShare.Read : FileShare.None,
                    1
                );
        }

        // Whether the three together may have so many bytes, whatever the file system thinks. The index stands beside its limit, and so does what the game wrote.
        bool Fits(int i, long size)
        {
            if (there < 0)
                there = Disk(0).Length + Disk(1).Length + Disk(2).Length;
            if (size <= Disk(i).Length)
                return true;
            for (int k = i / 3 * 3; k < i / 3 * 3 + 3; k++)
                if (k != i)
                    size += Disk(k).Length;
            return size - more - (1 << 20) <= Math.Max(MostBytes, there);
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
    }
}
#endif
