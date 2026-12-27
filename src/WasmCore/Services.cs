#if !WASM_NO_SERVICES
using System;
using System.IO;
using System.Text;

namespace WasmCore
{
    /// <summary>
    /// What a program needs of the device, as a few plain functions: texts such as arguments, the time, random bytes, streams, and files in one folder. A module that comes as a download makes an interface such as WASI of them, so an app
    /// does not have to contain it: plugins/wasi. The functions belong to the module "app"; what each one takes and gives stands at its number in this file.
    /// <para>Files: a program sees the folder as its root and nothing else. The names are only in an index in that folder: Files.cs. The game reads and writes the files of the program with <see cref="ReadFile"/> and <see cref="WriteFile"/>.</para>
    /// </summary>
    public sealed class Services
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

        /// <summary>The folder that the program may use, such as one below Application.persistentDataPath. It has to be there. Null: no files. Give each program its own, and two that run at one time never the same.</summary>
        public string Folder;

        /// <summary>Whether the program may only read there.</summary>
        public bool IsReadOnly;

        /// <summary>How many bytes the files in the folder may take together, with those that are there at the start. A device gives out blocks, so each file counts as a multiple of 4,096, and each file and folder 2,048 more for its name. A file of one byte counts 6,144.</summary>
        public long MostBytes = 64 << 20;

        /// <summary>How many files and folders the program may have open.</summary>
        public int MostOpen = 64;

        /// <summary>Lets the program sleep for so many nanoseconds. With <c>call.Wait()</c> the program pauses until the game says <c>Done()</c>. Without it a sleep ends at once, because nothing here may hold up the game.</summary>
        public Action<Call, long> Sleep;

        // The numbers of errors are those of WASI, because a list of errors has to come from somewhere.
        const int Denied = 2,
            BadFile = 8,
            Exists = 20,
            NoText = 25,
            Invalid = 28,
            Failed = 29,
            IsFolder = 31,
            TooMany = 33,
            LongName = 37,
            Missing = 44,
            NoRoom = 51,
            NoFolder = 54,
            NotEmpty = 55,
            ReadOnly = 69,
            NoPlace = 70,
            Outside = 76;

        // How a file is opened.
        const int Create = 1,
            Folder_ = 2,
            New = 4,
            Empty = 8,
            ForReading = 16,
            ForWriting = 32;

        // An open file, a folder with what is in it, which is looked up when the program asks for the first name, or one of the streams 0, 1 and 2 without a node.
        sealed class Open
        {
            public int Number;
            public Node Node;
            public Node[] Names;
            public long Place,
                Note;
            public bool Reads,
                Writes;
        }

        Open[] open;
        FileTree files;

        // The largest place in a file, so that a sum of two is still right.
        const long Farthest = 1L << 60;
        readonly long start = System.Diagnostics.Stopwatch.GetTimestamp();

        /// <summary>Gives a module the functions.</summary>
        public Imports AddTo(Imports imports)
        {
            // text(which, i, to, room): the length of argument i (which 0) or variable i (1) as UTF-8, or -1. Writes as much of it as there is room.
            Add(imports, "text", "iiii:i", c =>
            {
                string[] list = c.Int(0) == 0 ? Arguments : Environment;
                if ((uint)c.Int(1) >= (uint)list.Length)
                    return -1;
                return Give(c, Encoding.UTF8.GetBytes(list[c.Int(1)]), 2);
            });
            // time(clock): nanoseconds since 1970 (clock 0), or since some moment, never going back (any other).
            Add(imports, "time", "i:l", c =>
                c.Int(0) != 0
                    ? (long)(
                        (System.Diagnostics.Stopwatch.GetTimestamp() - start)
                        * 1e9
                        / System.Diagnostics.Stopwatch.Frequency
                    ) + 1
                    : Time()
            );
            // random(to, length)
            Add(imports, "random", "ii:", c =>
            {
                int length = c.Bytes(0).Length;
                // A new GUID takes a while.
                c.Spend(length * 4L);
                var b = new byte[length];
                if (Random != null)
                    Random(b);
                // Of the 16 bytes of a GUID, 7 and 8 have fixed bits, so take the first six.
                else
                    for (int i = 0; i < length; i += 6)
                        Array.Copy(Guid.NewGuid().ToByteArray(), 0, b, i, Math.Min(6, length - i));
                c.Memory.Write(c.Int(0), b);
                return 0;
            });
            // sleep(nanoseconds)
            Add(imports, "sleep", "l:", c =>
            {
                c.Spend(1000);
                Sleep?.Invoke(c, c.Long(0));
                return 0;
            });
            // exit(code)
            Add(imports, "exit", "i:", c =>
                throw new WasmTrap(TrapKind.Exit, "the program ended itself", null, c.Int(0))
            );

            // Files. What is open has a number: 0, 1 and 2 are the streams for reading, writing and errors, 3 is the root when there is a folder. A path is an open folder, a place and a length. What fails gives an error less than 0.
            // kind(file): 2 for a stream, 3 for a folder, 4 for a file, with 16 when it can be read and 32 when it can be written.
            File(imports, "kind", "i:i", c =>
            {
                Open one = One(c.Int(0));
                return one == null
                    ? -BadFile
                    : (
                        one.Node == null ? 2
                        : one.Node.IsFolder ? 3
                        : 4
                    )
                        + (one.Reads ? ForReading : 0)
                        + (one.Writes ? ForWriting : 0);
            });
            // open(folder, path, length, how): how 1: make it when it is not there. 2: it has to be a folder. 4: it must not be there. 8: empty it, which needs 32. 16: to read. 32: to write.
            File(imports, "open", "iiii:i", c => OpenOne(c));
            // close(file, as): closes it (as -1), or gives it the number of another open one, which is closed.
            File(imports, "close", "ii:i", c =>
            {
                int i = c.Int(0),
                    to = c.Int(1);
                Open one = One(i);
                if (one == null || to != -1 && One(to) == null)
                    return -BadFile;
                if (to == i)
                    return 0;
                Open goes = to == -1 ? one : open[to];
                if (IsFile(goes))
                    c.Spend(files.Work + files.CostOfClose(goes.Node));
                open[i] = null;
                if (to != -1)
                {
                    open[to] = one;
                    one = goes;
                }
                if (IsFile(one))
                    files.Close(one.Node);
                return 0;
            });
            // note(file, new): a number that the program can keep with an open file, 0 at first. Gives the one before; a new one less than 0 changes nothing.
            File(imports, "note", "il:l", c =>
            {
                Open one = One(c.Int(0));
                if (one == null)
                    return -BadFile;
                long was = one.Note;
                if (c.Long(1) >= 0)
                    one.Note = c.Long(1);
                return was;
            });
            // move(file, at, length, write, offset): reads (write 0) or writes at an offset, or where the last one ended (-1), or at the end of the file (-2). How many bytes; when it reads, 0 at the end. A stream takes no offset.
            File(imports, "move", "iiiil:i", c => Move(c));
            // seek(file, offset, from): from the start (0), where it is (1) or the end (2). The new place.
            File(imports, "seek", "ili:l", c =>
            {
                Open one = One(c.Int(0));
                if (one == null || !IsFile(one))
                    return one != null && one.Node == null ? -NoPlace : -BadFile;
                if ((uint)c.Int(2) > 2)
                    return -Invalid;
                long to =
                    c.Long(1)
                    + (
                        c.Int(2) == 0 ? 0
                        : c.Int(2) == 1 ? one.Place
                        : one.Node.Size
                    );
                if (c.Long(1) > Farthest || to < 0 || to > Farthest)
                    return -Invalid;
                return one.Place = to;
            });
            // size(file, new): the size in bytes. new: what it becomes, or -1, or -2: all of it is on the disk when this ends.
            File(imports, "size", "il:l", c =>
            {
                Open one = One(c.Int(0));
                long size = c.Long(1);
                if (one == null || !IsFile(one))
                    return -BadFile;
                if (size == -2 && !IsReadOnly)
                {
                    c.Spend(FileTree.Flush);
                    one.Node.Stream.Flush(true);
                }
                if (size < 0)
                    return one.Node.Size;
                if (!one.Writes)
                    return -Invalid;
                if (size > Farthest || !files.Fits(one.Node, size))
                    return -NoRoom;
                // Some devices have no holes in files and write each byte that a longer size adds, such as a card with FAT.
                c.Spend(Math.Max(0, size - one.Node.Size));
                files.Resize(one.Node, size);
                return size;
            });
            // change(what, folder, path, length, folder2, path2, length2): removes a file (0), makes a folder (1), removes one (2), gives a file or folder another name (3).
            File(imports, "change", "iiiiiii:i", c => Change(c));
            // entry(folder, i, to, room): name i in a folder, or -1 behind the last one. 24 bytes, then the name as UTF-8; gives the length of all of it, and writes as much as there is room. 0: i + 1; 8: the number of info; 16: the length of the
            // name; 20: a byte, 3 for a folder, 4 for a file. The first two are . and .. Asking for the first one looks the folder up again.
            File(imports, "entry", "iiii:i", c =>
            {
                Open one = One(c.Int(0));
                int i = c.Int(1);
                if (one == null)
                    return -BadFile;
                if (one.Node == null || !one.Node.IsFolder)
                    return -NoFolder;
                if (one.Names == null || i == 0)
                {
                    one.Names = files.In(one.Node);
                    c.Spend(files.Work);
                }
                if (i < 0 || i - 2 >= one.Names.Length)
                    return -1;
                Node node =
                    i == 0 ? one.Node
                    : i == 1 ? one.Node.Parent ?? one.Node
                    : one.Names[i - 2];
                byte[] text = Encoding.UTF8.GetBytes(
                    i == 0 ? "."
                    : i == 1 ? ".."
                    : node.Name
                );
                var b = new byte[24 + text.Length];
                BitConverter.GetBytes(i + 1L).CopyTo(b, 0);
                BitConverter.GetBytes(node.Number + 1L).CopyTo(b, 8);
                BitConverter.GetBytes(text.Length).CopyTo(b, 16);
                b[20] = (byte)(node.IsFolder ? 3 : 4);
                text.CopyTo(b, 24);
                return Give(c, b, 2);
            });
            // info(folder, path, length, to): 64 bytes about a file or folder. A length of -1: about the open one. 0: the device; 8: a number of its own; 16: a byte, 2 for a stream, 3 for a folder and 4 for a file; 24: 1; 32: the size; 40, 48, 56: the
            // times of the last access, the last change of the content and of the file, in nanoseconds since 1970.
            File(imports, "info", "iiii:i", c =>
            {
                int error = Named(c, out Node node);
                if (error != 0)
                    return -error;
                var b = new byte[64];
                long[] all =
                {
                    1,
                    node == null ? 0 : node.Number + 1L,
                    node == null ? 2
                    : node.IsFolder ? 3
                    : 4,
                    1,
                    node?.Size ?? 0,
                    node?.Read ?? 0,
                    node?.Written ?? 0,
                    node?.Written ?? 0,
                };
                for (int i = 0; i < 8; i++)
                    BitConverter.GetBytes(all[i]).CopyTo(b, i * 8);
                c.Memory.Write(c.Int(3), b);
                return 0;
            });
            // times(folder, path, length, read, written): sets the times of info; less than 0 leaves one as it is. A length of -1: of the open one.
            File(imports, "times", "iiill:i", c =>
            {
                int error = Named(c, out Node node);
                if (error != 0 || node == null)
                    return -(error != 0 ? error : BadFile);
                if (IsReadOnly)
                    return -ReadOnly;
                c.Spend(files.Cost);
                long read = node.Read,
                    written = node.Written;
                if (c.Long(3) >= 0)
                    node.Read = c.Long(3);
                if (c.Long(4) >= 0)
                    node.Written = c.Long(4);
                try
                {
                    files.Save();
                }
                catch
                {
                    node.Read = read;
                    node.Written = written;
                    throw;
                }
                return 0;
            });
            return imports;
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

        /// <summary>Runs a program: its function _start. Gives the number that it ends with.</summary>
        public static int Run(Instance instance)
        {
            return instance.Run();
        }

        /// <summary>Closes all files. Call it when the program is not used any more, and before anybody else uses the folder.</summary>
        public void Close()
        {
            Open[] all = open;
            FileTree of = files;
            Exception first = null;
            open = null;
            files = null;
            if (all == null)
                return;
            foreach (Open one in all)
                try
                {
                    if (one != null && IsFile(one))
                        of.Close(one.Node);
                }
                catch (Exception e) when (KeptFile.IsOfFiles(e))
                {
                    first = first ?? e;
                }
            // The others are closed all the same.
            if (first != null)
                throw new IOException("a file could not be closed", first);
        }

        // ---- for the game

        /// <summary>The files that are there, with / between the names of folders.</summary>
        public string[] FileNames()
        {
            Start();
            return files == null ? new string[0] : files.Names();
        }

        /// <summary>What a file has, or null when there is none of this name.</summary>
        public byte[] ReadFile(string path)
        {
            Start();
            return
                files != null
                && Resolve(files.Root, path, out _, out _, out Node node, out _) == 0
                && node != null
                && !node.IsFolder
                ? files.Get(node)
                : null;
        }

        /// <summary>Makes a file, with the folders before it, or puts the new content in the place of the old one, in one step. The limits of the program do not count here.</summary>
        public void WriteFile(string path, byte[] bytes)
        {
            Start();
            if (files == null)
                throw new InvalidOperationException("the services have no Folder");
            Node at = files.Root;
            string[] parts = path.Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0 || parts[i] == "." || parts[i] == ".." || parts[i].IndexOf('\0') >= 0)
                    throw new ArgumentException("a path has names with / between them");
                Node node = files.Find(at, parts[i]);
                if (node != null && node.IsFolder != i < parts.Length - 1)
                    throw new ArgumentException("a file has the name of a folder: " + path);
                if (i < parts.Length - 1)
                    at = node ?? files.AddFolder(at, parts[i]);
            }
            files.Put(at, parts[parts.Length - 1], bytes);
        }

        void Start()
        {
            if (open != null)
                return;
            // First what can fail: the next call tries it again.
            FileTree tree = Folder == null ? null : new FileTree(Folder, IsReadOnly, MostBytes, Time);
            open = new Open[8];
            for (int k = 0; k < 3; k++)
                open[k] = new Open
                {
                    Number = k,
                    Reads = k == 0,
                    Writes = k > 0,
                };
            if (tree == null)
                return;
            files = tree;
            open[3] = new Open { Node = files.Root };
        }

        long Time()
        {
            return Now != null ? Now() : (DateTime.UtcNow.Ticks - 621355968000000000) * 100;
        }

        static void Add(Imports imports, string name, string type, HostFunction function)
        {
            imports.Add("app", name, type, function);
        }

        // Each call of the system takes as long as thousands of steps. What the system refuses is an error for the program, never an exception.
        void File(Imports imports, string name, string type, HostFunction function)
        {
            Add(imports, name, type, c =>
            {
                c.Spend(5000);
                try
                {
                    Start();
                    return function(c);
                }
                catch (FileNotFoundException)
                {
                    return -Missing;
                }
                catch (DirectoryNotFoundException)
                {
                    return -Missing;
                }
                catch (UnauthorizedAccessException)
                {
                    return -Denied;
                }
                catch (IOException e)
                {
                    return KeptFile.IsNoRoom(e) ? -NoRoom : -Failed;
                }
                // A file that the system closed and did not open again.
                catch (ObjectDisposedException)
                {
                    return -Failed;
                }
            });
        }

        // The rest of the arguments from i on: a place and how much room is there. Gives the whole length.
        static int Give(Call c, byte[] b, int i)
        {
            c.Spend(b.Length);
            int room = c.Bytes(i).Length;
            c.Memory.Write(c.Int(i), b.AsSpan(0, Math.Min(room, b.Length)));
            return b.Length;
        }

        Open One(int i)
        {
            return (uint)i < (uint)open.Length ? open[i] : null;
        }

        static bool IsFile(Open one)
        {
            return one.Node != null && !one.Node.IsFolder;
        }

        // ---- names

        // The path that three arguments from i on name: an open folder, a place, a length. As below.
        int Resolve(Call c, int i, out Node parent, out string name, out Node node, out bool isFolder)
        {
            parent = node = null;
            name = null;
            isFolder = false;
            Open from = One(c.Int(i));
            if (from == null)
                return BadFile;
            if (from.Node == null || !from.Node.IsFolder)
                return NoFolder;
            ReadOnlySpan<byte> bytes = c.Bytes(i + 1);
            if (bytes.Length > 4096)
                return LongName;
            // Each part looks through all names.
            long parts = 1;
            foreach (byte b in bytes)
                if (b == '/')
                    parts++;
            c.Spend(bytes.Length + parts * files.Work);
            string path;
            try
            {
                path = new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (ArgumentException)
            {
                return NoText;
            }
            return Resolve(from.Node, path, out parent, out name, out node, out isFolder);
        }

        // Gives an error or 0. node: what is there, or null; then parent and name say where it would be. isFolder: whether the path ends in a way that only a folder can. A path cannot leave the folder that it starts from.
        int Resolve(Node from, string path, out Node parent, out string name, out Node node, out bool isFolder)
        {
            parent = from;
            node = null;
            name = null;
            isFolder = false;
            if (path.Length == 0 || from.IsGone)
                return Missing;
            if (path[0] == '/')
                return Outside;
            if (path.IndexOf('\0') >= 0)
                return Invalid;
            foreach (string part in path.Split('/'))
            {
                isFolder = part.Length == 0 || part == "." || part == "..";
                if (part.Length == 0 || part == ".")
                    continue;
                if (part.Length > 255)
                    return LongName;
                if (name != null)
                {
                    Node next = files.Find(parent, name);
                    if (next == null)
                        return Missing;
                    if (!next.IsFolder)
                        return NoFolder;
                    parent = next;
                    name = null;
                }
                if (part != "..")
                    name = part;
                else if (parent == from)
                    return Outside;
                else
                    parent = parent.Parent;
            }
            node = name == null ? parent : files.Find(parent, name);
            return 0;
        }

        // What the first three arguments name: below a folder, or with a length of -1 the open one itself, which is null for a stream.
        int Named(Call c, out Node node)
        {
            node = null;
            if (c.Int(2) == -1)
            {
                Open one = One(c.Int(0));
                node = one?.Node;
                return one == null ? BadFile : 0;
            }
            int error = Resolve(c, 0, out _, out _, out node, out bool isFolder);
            return error != 0 ? error
                : node == null ? Missing
                : isFolder && !node.IsFolder ? NoFolder
                : 0;
        }

        // ---- the functions

        long OpenOne(Call c)
        {
            int error = Resolve(c, 0, out Node parent, out string name, out Node node, out bool isFolder),
                how = c.Int(3),
                i = 4;
            if (error != 0)
                return -error;
            while (i < open.Length && open[i] != null)
                i++;
            if (i >= MostOpen)
                return -TooMany;
            if (node != null && (how & (Create | New)) == (Create | New))
                return -Exists;
            if (node == null && (how & Create) == 0)
                return -Missing;
            if ((isFolder || (how & Folder_) != 0) && (node == null || !node.IsFolder))
                return node != null ? -NoFolder
                    : (how & Folder_) != 0 ? -Invalid
                    : -Missing;
            var one = new Open { Node = node };
            if (node != null && node.IsFolder)
            {
                if ((how & (ForWriting | Empty | Create)) != 0)
                    return -IsFolder;
            }
            else
            {
                if (IsReadOnly && (node == null || (how & (ForWriting | Empty)) != 0))
                    return -ReadOnly;
                if ((how & (ForWriting | Empty)) == Empty)
                    return -Invalid;
                if (node == null)
                {
                    if (!files.Fits(null, 0))
                        return -NoRoom;
                    c.Spend(files.Cost);
                    one.Node = files.AddFile(parent, name);
                }
                else
                    files.Open(node);
                one.Reads = (how & ForReading) != 0;
                one.Writes = (how & ForWriting) != 0;
                if ((how & Empty) != 0 && one.Node.Size > 0)
                    files.Resize(one.Node, 0);
            }
            if (i == open.Length)
                Array.Resize(ref open, i * 2);
            open[i] = one;
            return i;
        }

        long Move(Call c)
        {
            Open one = One(c.Int(0));
            if (one == null)
                return -BadFile;
            bool write = c.Int(3) != 0;
            ReadOnlySpan<byte> bytes = c.Bytes(1);
            c.Spend(bytes.Length);
            long at = c.Long(4);
            if (one.Node != null && one.Node.IsFolder)
                return -IsFolder;
            if (!(write ? one.Writes : one.Reads))
                return -BadFile;
            if (one.Node == null)
            {
                if (at >= 0)
                    return -NoPlace;
                if (write)
                {
                    if (bytes.Length > 0)
                        Write?.Invoke(one.Number, bytes.ToArray());
#if !UNITY_5_3_OR_NEWER
                    if (Write == null)
                        Fail.Unheard(ref isTold);
#endif
                    return bytes.Length;
                }
                byte[] got = Read?.Invoke(bytes.Length) ?? new byte[0];
                int count = Math.Min(bytes.Length, got.Length);
                c.Memory.Write(c.Int(1), got.AsSpan(0, count));
                return count;
            }
            if (at < -2 || at > Farthest)
                return -Invalid;
            long from =
                at == -1 ? one.Place
                : at == -2 ? one.Node.Size
                : at;
            int n = bytes.Length;
            if (write)
            {
                if (n > 0)
                {
                    if (!files.Fits(one.Node, from + n))
                        return -NoRoom;
                    // As for a longer size: what lies between the end and this place.
                    c.Spend(Math.Max(0, from - one.Node.Size));
                    files.Write(one.Node, from, bytes);
                }
            }
            else
            {
                var b = new byte[Math.Max(0, Math.Min(n, one.Node.Size - from))];
                one.Node.Stream.Position = from;
                n = one.Node.Stream.Read(b, 0, b.Length);
                c.Memory.Write(c.Int(1), b.AsSpan(0, n));
            }
            if (at < 0)
                one.Place = from + n;
            return n;
        }

        long Change(Call c)
        {
            int error = Resolve(c, 1, out Node parent, out string name, out Node node, out bool isFolder),
                what = c.Int(0);
            if (error != 0)
                return -error;
            if (IsReadOnly)
                return -ReadOnly;
            if ((uint)what > 3 || name == null)
                return -Invalid;
            Node gone = null,
                toParent = null;
            string toName = null;
            if (what == 1)
            {
                if (node != null)
                    return -Exists;
                if (!files.Fits(null, 0))
                    return -NoRoom;
                c.Spend(files.Cost);
                files.AddFolder(parent, name);
                return 0;
            }
            if (node == null)
                return -Missing;
            if (what == 0 && node.IsFolder)
                return -IsFolder;
            if (!node.IsFolder && (isFolder || what == 2))
                return -NoFolder;
            if (what < 3)
            {
                gone = node;
                node = null;
            }
            else
            {
                error = Resolve(c, 4, out toParent, out toName, out gone, out isFolder);
                if (error != 0)
                    return -error;
                if (isFolder && !node.IsFolder)
                    return -NoFolder;
                if (gone == node)
                    return 0;
                if (toName == null)
                    return -Invalid;
                for (Node up = toParent; up != null; up = up.Parent)
                    if (up == node)
                        return -Invalid;
                if (gone != null && gone.IsFolder != node.IsFolder)
                    return node.IsFolder ? -NoFolder : -IsFolder;
                if (gone != null && gone.IsFolder && files.In(gone).Length > 0)
                    return -NotEmpty;
            }
            if (what == 2 && files.In(gone).Length > 0)
                return -NotEmpty;
            c.Spend(files.Cost);
            files.Change(node, toParent, toName, gone);
            return 0;
        }
    }
}
#endif
