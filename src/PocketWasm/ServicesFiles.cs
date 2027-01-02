#if !WASM_NO_SERVICES
using System;
using System.IO;
using System.Text;

namespace PocketWasm
{
    // The files of programs.
    partial class Services
    {
#if WASM_NO_FILES
        const string Off =
            "this build has no files for programs: the tick Files for programs, or without the define WASM_NO_FILES";

        /// <summary>Not in this build.</summary>
        [Obsolete(Off, true)]
        public Module Files;

        /// <summary>Not in this build.</summary>
        [Obsolete(Off, true)]
        public string Folder;

        /// <summary>Nothing to do without files.</summary>
        public void Flush() { }

        /// <summary>Nothing to do without files.</summary>
        public void Close() { }
#else
        /// <summary>The file system: plugins/files/files.wasm. Needed when there is a <see cref="Folder"/>; a program without files needs neither. It can come from a server: compare its SHA-256 or its signature, as for all code.</summary>
        public Module Files;

        /// <summary>The folder that the program may use, such as one below Application.persistentDataPath. It has to be there. Null: no files. Give each program its own, and two that run at one time never the same.</summary>
        public string Folder;

        /// <summary>Stands in the names of the three files in <see cref="Folder"/>, such as files-shop.0 with "-shop". So many programs have their files in one folder of the device, such as Application.persistentDataPath, and no code of .NET that makes folders comes into the app, 4 KB.</summary>
        public string Label = "";

        /// <summary>Gets a sentence when the device refuses a program something, or has files that nobody can read, for the log. The program only learns a number.</summary>
        public Action<string> Refused;

        /// <summary>Whether the program may only read there.</summary>
        public bool IsReadOnly;

        /// <summary>How many bytes the files in the folder may take together, with those that are there at the start; up to 4 GB. Each file counts as a multiple of 4,096, and each file and folder 2,048 more for its name. A file of one byte counts 6,144.</summary>
        public long MaxBytes = 64 << 20;

        /// <summary>How many files and folders a program may have open.</summary>
        public int MaxOpen = 64;

        // Some errors of WASI.
        const int Denied = 2,
            Failed = 29,
            Missing = 44,
            NoRoom = 51,
            Later = 58;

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

        // The arguments of each function, on their way.
        readonly long[][] given = new long[15][];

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

        // A program calls the file system, which takes its steps from what the program has left.
        long Ask(Call c, int what, string name, int number, Action ended)
        {
            Function f = System().Function(name);
            int count = f.Type.Params.Length;
            // The same one each time, unless a game gave another file system.
            long[] a = given[what] = given[what]?.Length == count ? given[what] : new long[count];
            for (int k = 0; k < a.Length; k++)
                a[k] = c.Long(k);
            c.Spend(what < 4 ? 0 : 5000);
            c.Memory.Store.Ended = ended;
            int thread = Enter();
            Memory was = program;
            int wasOf = of;
            long wasHeld = held;
            Store store = system.Store;
            long before = store.Fuel,
                left = c.Memory.Store.Left,
                began = 0;
            program = c.Memory;
            of = number;
            error = null;
            try
            {
                // What is there already is read with steps of its own, at the start and after a call that ended in the middle.
                held = 1;
                if (!isReady)
                    began = Call(system.Function(".start"), Enough(), 0);
                isReady = false;
                held = 0;
                long r = Call(f, left, a);
                isReady = began >= 0;
                if (error != null || began < 0)
                    Refused?.Invoke(Why(began));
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

        // The steps for what no program pays, so that it has an end whatever the file system is. An honest one takes under 50 million for a call, 14 for each byte of the lists at the start, and 2.5 for each of the content when it puts that aside.
        long Enough()
        {
            long n = 100000000;
            for (int i = 0; i < 3 && Folder != null; i++)
                try
                {
                    n += Disk(i).Length * (i == 0 ? 4 : 20);
                }
                // The file system finds that out too, and says it.
                catch (Exception e) when (KeptFile.IsOfFiles(e)) { }
            return n;
        }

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
            limits.Fuel = f.Store.Fuel = fuel;
            // Another store would pay for the call, and could not give more than it has. These functions say themselves who pays, and how much.
            Store from = Store.Caller;
            if (from == null || from == f.Store)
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
                Forget();
            }
        }

        void Forget()
        {
            there = -1;
            isReady = false;
            for (int i = 0; i < 6; i++)
                Forget(i);
            // The next program may come with another one, and with other numbers here.
            system = null;
        }

        /// <summary>Closes all files and deletes them, such as for a player who wants nothing to be kept. Gives whether all are gone. A program that goes on has an empty folder.</summary>
        public bool Delete()
        {
            bool isGone = true;
            Forget();
            for (int i = 0; i < 6; i++)
                isGone &= KeptFile.Delete(Path(i));
            return isGone;
        }

        string Path(int i)
        {
            return Folder + "/files" + Label + "." + i % 3 + (i > 2 ? ".damaged" : "");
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
            Store store = system.Store;
            long before = store.Fuel,
                wasHeld = held,
                r;
            held = 1;
            this.path = path;
            own = bytes;
            error = null;
            try
            {
                more = what == ".put" ? bytes.Length : 0;
                // What the game reads or writes takes 1.2 for each byte.
                r = Call(f, Enough() + 4L * (bytes == null ? 0 : bytes.Length), a);
                if (more > 0 && r >= 0)
                    there = Ints.Max(there, Disk(0).Length + Disk(1).Length + Disk(2).Length);
            }
            finally
            {
                more = 0;
                held = wasHeld;
                user = thread;
                this.path = wasPath;
                own = wasOwn;
                store.Fuel = before;
            }
            // -1: no such file.
            if (r < -1)
                throw new IOException(Why(r), error != null ? error.HResult : 0);
            return r;
        }

        string Why(long r)
        {
            return "the files in "
                + Folder
                + ": "
                + (
                    error != null ? error.Message
                    : r == -Later
                        ? "a later files.wasm wrote them. This one does not know the form, and touched nothing"
                    : "error " + -r
                );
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
            // The others take their steps themselves.
            if (what != 9 && what != 2 && what != 5 && what != 6)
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
                        string s = a < 2 ? Text(a, at) : path ?? "";
                        if (s == null)
                            return -1;
                        b = new byte[n];
                        for (int i = 0; i < n && i < 2 * s.Length; i++)
                            b[i] = (byte)(s[i >> 1] >> (i & 1) * 8);
                        m.Write(p, b);
                        return s.Length;
                    case 1:
                        return Time(a);
                    case 2:
                        Fill(c, m, p, n);
                        return 0;
                    case 4:
                        throw Ended(a);
                    case 5:
                        return Gave(c, m, p, n);
                    case 6:
                        return Wrote(c, m, a, p, n);
                    case 7:
                        return a == 0 ? MaxBytes
                            : a == 1 ? MaxOpen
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
                            c.Memory.Store.Fuel += held = Enough();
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
                            f.SetLength(Ints.Min(at, f.Length));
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
            return size - more - (1 << 20) <= Ints.Max(MaxBytes, there);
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
#endif
    }
}
#endif
