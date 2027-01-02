#if !WASM_NO_SERVICES
using System;
using System.Diagnostics;
using System.Text;

namespace PocketWasm
{
    /// <summary>
    /// What a program needs of the device, as a few plain functions: texts such as arguments, the time, random bytes, streams, and files in one folder. A module that comes as a download makes an interface such as WASI of them, so an app
    /// does not have to contain it: plugins/wasi. The functions belong to the module "app"; what each one takes and gives stands at it in plugins/files/files.c.
    /// <para>Files: a program sees the folder as its root and nothing else. Names, folders and open files are the work of another module, <see cref="Files"/>. Here are only the bytes of the three files in which it keeps all of them, and the limit for these.
    /// The game reads and writes the files of the program with <see cref="ReadFile"/> and <see cref="WriteFile"/>.</para>
    /// <para>What a program wrote is on the disk when it closes the file or calls fd_sync, when it ends, and after <see cref="Flush"/> or <see cref="Close"/>. When the system ends the app before that, it is gone.</para>
    /// <para>One thread at a time: a second one gets an InvalidOperationException. One Services for each folder: a second one gets an IOException.</para>
    /// </summary>
    public sealed partial class Services
    {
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

        /// <summary>Lets the program sleep for so many nanoseconds, in your way: with <c>call.Later()</c> it pauses until the game says <c>Done()</c>. Without it a call that <see cref="Function.Begin"/> made waits by itself, and its <see cref="Execution.Run"/> does nothing until the time is over. In any other call a sleep ends at once, for nothing here may hold up the game.</summary>
        public Action<Call, long> Sleep;

        /// <summary>Gives functions of your own in the place of those here, each time a module gets them: plugins/files/RealFolder.cs, or files from a pack of your game.</summary>
        public Action<Services, Imports> More;

        // What a program gets. The first four have nothing to do with files.
        const string Functions =
            "text iiii:i time i:l random ii: exit i: kind i:i open iiii:i close ii:i note il:l move iiiil:i seek ili:l size il:l change iiiiiii:i entry iiii:i info iiii:i times iiill:i";

        readonly long start = Stopwatch.GetTimestamp();

        /// <summary>Gives a module the functions.</summary>
        public Imports AddTo(Imports imports)
        {
#if !WASM_NO_FILES
            // Here it says what is missing, and not in the first call.
            if (Files != null || Folder != null)
                System();
            int number = ++programs;
            Action ended = () => Own(".left", null, null, number);
#endif
            // Without a file system: which stream a number is, or -1, and what the program keeps with it.
            var streams = new[] { 0, 1, 2 };
            var notes = new long[3];
            string[] all = Functions.Split(' ');
            for (int i = 0; i < all.Length; i += 2)
            {
                int what = i / 2;
                string name = all[i];
                imports.Add("app", name, all[i + 1], c =>
#if !WASM_NO_FILES
                    // In the call, for the component of Unity knows only then whether its module brings one.
                    Files != null ? Ask(c, what, name, number, ended) :
#endif
                        Answer(c, what, streams, notes)
                );
            }
            // By itself, because the game may answer it later. sleep(nanoseconds)
            imports.Add("app", "sleep", "l:", c =>
            {
                c.Spend(1000);
                if (Sleep != null)
                    Sleep(c, c.Long(0));
#if !WASM_NO_PAUSE
                else
                    c.Sleep(c.Long(0));
#endif
                return 0;
            });
            // What a later plugin asks for, and this app has not.
            imports.AddUnknown("app").AddUnknown("http").AddUnknown("sockets").AddUnknown("wasm");
            More?.Invoke(this, imports);
            return imports;
        }

        // Without a file system: texts, time, random bytes, the end and the three streams. No other number is open, and the libraries of C and Rust make "no such file" of that.
        // The numbers of Functions. files.c says what each one takes, and answers the same.
        long Answer(Call c, int what, int[] streams, long[] notes)
        {
            const int BadFile = 8,
                NoFolder = 54,
                NoPlaces = 70;
            c.Spend(what < 4 ? 200 : 5000);
            Memory m = c.Memory;
            int file = c.Int(what == 11 ? 1 : 0),
                stream = (uint)file < 3 ? streams[file] : -1;
            bool isOpen = stream >= 0;
            switch (what)
            {
                case 0:
                    string text = Text(c.Int(0), c.Int(1));
                    if (text == null)
                        return -1;
                    byte[] b = Encoding.UTF8.GetBytes(text);
                    c.Spend(b.Length);
                    m.Write(c.Int(2), b.AsSpan(0, (int)Ints.Min((uint)c.Int(3), (uint)b.Length)));
                    return b.Length;
                case 1:
                    return Time(c.Int(0));
                case 2:
                    Fill(c, m, c.Int(0), c.Int(1));
                    return 0;
                case 3:
                    throw Ended(c.Int(0));
            }
            if (!isOpen)
                return -BadFile;
            switch (what)
            {
                case 4:
                    return 2 + (stream == 0 ? 16 : 32);
                case 6:
                    int to = c.Int(1);
                    if (to != -1 && ((uint)to > 2 || streams[to] < 0))
                        return -BadFile;
                    if (to == file)
                        return 0;
                    if (to >= 0)
                        (streams[to], notes[to]) = (stream, notes[file]);
                    (streams[file], notes[file]) = (-1, 0);
                    return 0;
                case 7:
                    long note = notes[file];
                    if (c.Long(1) >= 0)
                        notes[file] = c.Long(1);
                    return note;
                case 8:
                    bool writes = c.Int(3) != 0;
                    return writes == (stream == 0) ? -BadFile
                        : c.Long(4) >= 0 ? -NoPlaces
                        : writes ? Wrote(c, m, file, c.Int(1), c.Int(2))
                        : Gave(c, m, c.Int(1), c.Int(2));
                case 9:
                    return -NoPlaces;
                // About the open one with a length of -1.
                case 13:
                    if (c.Int(2) != -1)
                        return -NoFolder;
                    var info = new byte[64];
                    info[0] = info[24] = 1;
                    info[16] = 2;
                    m.Write(c.Int(3), info);
                    return 0;
                case 10:
                    return -BadFile;
                case 14:
                    return c.Int(2) == -1 ? -BadFile : -NoFolder;
                default:
                    return -NoFolder;
            }
        }

        string Text(int list, long i)
        {
            string[] all =
                list == 0 ? Arguments
                : list == 1 ? Environment
                : null;
            return all == null || (ulong)i >= (ulong)all.Length ? null : all[i];
        }

        long Time(int clock)
        {
            return clock != 0 ? (long)((Stopwatch.GetTimestamp() - start) * 1e9 / Stopwatch.Frequency) + 1
                : Now != null ? Now()
                : (DateTime.UtcNow.Ticks - 621355968000000000) * 100;
        }

        void Fill(Call c, Memory m, int p, int n)
        {
            // A new GUID takes a while.
            m.Check(p, n);
            c.Spend(n * 8L);
            var b = new byte[n];
            if (Random != null)
                Random(b);
            else
                for (int i = 0, r = 0; i < n; i++, r >>= 8)
                    b[i] = (byte)(r = (i & 3) == 0 ? Guid.NewGuid().GetHashCode() : r);
            m.Write(p, b);
        }

        static WasmTrap Ended(int code)
        {
            return new WasmTrap(TrapKind.Exit, "the program ended itself", null, code);
        }

        // What the game gives the program, and what it gets.
        int Gave(Call c, Memory m, int p, int n)
        {
            m.Check(p, n);
            c.Spend(n);
            byte[] b = Read?.Invoke(n) ?? new byte[0];
            n = Ints.Min(n, b.Length);
            m.Write(p, b.AsSpan(0, n));
            return n;
        }

        int Wrote(Call c, Memory m, int stream, int p, int n)
        {
            m.Check(p, n);
            c.Spend(n);
            if (n > 0)
                Write?.Invoke(stream, m.Read(p, n).ToArray());
#if !UNITY_5_3_OR_NEWER
            if (Write == null)
                Fail.Unheard(ref isTold);
#endif
            return n;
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
    }
}
#endif
