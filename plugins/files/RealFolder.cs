// #define NO_LISTS as the first line: no program can list or remove a folder, and MaxBytes counts only what programs wrote since the start. A game that does neither itself is some 80 KB smaller then, zipped: so much of .NET is behind Directory.GetFiles and Directory.Delete.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PocketWasm;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

/// <summary>
/// Gives programs a folder of the device as it is, with its real names, for a game that runs only its own programs. Copy this file into the game. <c>var folder = new RealFolder(path); services.More = folder.AddTo;</c> and <c>folder.Close()</c> when the program ended.
/// <para>Not for programs of others: it is made against mistakes and not against attacks. When the battery ends in the middle of a write, a file has what the device made of it. plugins/files/README.md has the file system for the other cases.</para>
/// </summary>
public sealed class RealFolder
{
    /// <summary>How many bytes the files may have together before no program can write more. Less than 0: no limit.</summary>
    public long MaxBytes = 64 << 20;

    const int Denied = 2,
        BadFile = 8,
        Exists = 20,
        Invalid = 28,
        Failed = 29,
        IsFolder = 31,
        TooMany = 33,
        Missing = 44,
        NoRoom = 51,
        NoFolder = 54,
        NotEmpty = 55,
        NotSupported = 58,
        NoPlaces = 70,
        Outside = 76;

    const int Create = 1,
        Folder = 2,
        New = 4,
        Empty = 8,
        Reads = 16,
        Writes = 32;

    sealed class Open
    {
        // One of the three streams, or -1.
        public int Stream = -1;
        public string Path;

        // Null for a folder.
        public FileStream File;
        public bool Reads,
            Writes;
        public long Note;
        public List<string> Names;
    }

    readonly string root;
    readonly List<Open[]> programs = new List<Open[]>();
    long used = -1;

    /// <param name="folder">The folder that programs see as their root. It has to be there.</param>
    public RealFolder(string folder)
    {
        root = Path.GetFullPath(folder).TrimEnd('/', '\\');
    }

    /// <summary>For <c>Services.More</c>: the functions for files, in the place of those of Services.</summary>
    public void AddTo(Services services, Imports imports)
    {
        var open = new Open[64];
        for (int i = 0; i < 3; i++)
            open[i] = new Open
            {
                Stream = i,
                Reads = i == 0,
                Writes = i > 0,
            };
        open[3] = new Open { Path = root };
        programs.Add(open);
        void Add(string name, string type, Func<Call, Open[], long> f)
        {
            imports.Add("app", name, type, c => Try(c, open, f));
        }
        // plugins/files/files.c says what each one takes and gives.
        Add("kind", "i:i", (c, all) =>
            One(c, all, 0) is Open o ? Kind(o) + (o.Reads ? Reads : 0) + (o.Writes ? Writes : 0) : -BadFile
        );
        Add("open", "iiii:i", OpenFile);
        Add("close", "ii:i", CloseFile);
        Add("note", "il:l", (c, all) =>
        {
            if (!(One(c, all, 0) is Open o))
                return -BadFile;
            long was = o.Note;
            if (c.Long(1) >= 0)
                o.Note = c.Long(1);
            return was;
        });
        Add("move", "iiiil:i", (c, all) => Move(services, c, One(c, all, 0)));
        Add("seek", "ili:l", (c, all) =>
        {
            Open o = One(c, all, 0);
            if (o?.File == null)
                return o != null && o.Stream >= 0 ? -NoPlaces : -BadFile;
            int from = c.Int(2);
            if ((uint)from > 2)
                return -Invalid;
            long to =
                c.Long(1)
                + (
                    from == 0 ? 0
                    : from == 1 ? o.File.Position
                    : o.File.Length
                );
            return to < 0 ? -Invalid : o.File.Position = to;
        });
        Add("size", "il:l", (c, all) =>
        {
            FileStream file = One(c, all, 0)?.File;
            long to = c.Long(1);
            if (file == null)
                return -BadFile;
            if (to >= 0)
            {
                if (!file.CanWrite)
                    return -Invalid;
                if (!Grows(to - file.Length))
                    return -NoRoom;
                file.SetLength(to);
            }
            else if (to == -2 && file.CanWrite)
                file.Flush(true);
            return file.Length;
        });
        Add("change", "iiiiiii:i", Change);
        Add("entry", "iiii:i", Entry);
        Add("info", "iiii:i", Info);
        Add("times", "iiill:i", (c, all) =>
        {
            int e = Named(c, all, out string path, out Open o);
            if (e != 0 || path == null)
                return e != 0 ? e : -BadFile;
            bool isFolder = Directory.Exists(path);
            if (c.Long(3) >= 0 && isFolder)
                Directory.SetLastAccessTimeUtc(path, Time(c.Long(3)));
            else if (c.Long(3) >= 0)
                File.SetLastAccessTimeUtc(path, Time(c.Long(3)));
            if (c.Long(4) >= 0 && isFolder)
                Directory.SetLastWriteTimeUtc(path, Time(c.Long(4)));
            else if (c.Long(4) >= 0)
                File.SetLastWriteTimeUtc(path, Time(c.Long(4)));
            return 0;
        });
    }

    /// <summary>Closes the files that programs left open. Those programs find nothing open afterwards.</summary>
    public void Close()
    {
        foreach (Open[] all in programs)
            for (int i = 0; i < all.Length; i++)
            {
                all[i]?.File?.Dispose();
                all[i] = null;
            }
        programs.Clear();
        used = -1;
    }

    // What the device refuses is an answer for the program.
    static long Try(Call c, Open[] all, Func<Call, Open[], long> f)
    {
        c.Spend(5000);
        try
        {
            return f(c, all);
        }
        catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException)
        {
            return -Missing;
        }
        catch (UnauthorizedAccessException)
        {
            return -Denied;
        }
        catch (Exception e) when (e is IOException || e is ArgumentException || e is NotSupportedException)
        {
            // No room: 28 of Linux, macOS and phones, 39 and 112 of Windows.
            int code = e.HResult & 0xFFFF;
            return e is IOException ? (code == 28 || code == 39 || code == 112 ? -NoRoom : -Failed) : -Invalid;
        }
    }

    static Open One(Call c, Open[] all, int parameter)
    {
        uint i = (uint)c.Int(parameter);
        return i < (uint)all.Length ? all[i] : null;
    }

    static int Kind(Open o)
    {
        return o.Stream >= 0 ? 2
            : o.File == null ? 3
            : 4;
    }

    // Whether there is room for so many bytes more. They count then.
    bool Grows(long bytes)
    {
        if (MaxBytes < 0)
            return true;
        if (used < 0)
            used = Sum(root);
        if (bytes > 0 && used + bytes > MaxBytes)
            return false;
        used += bytes;
        return true;
    }

    static long Sum(string folder)
    {
        long sum = 0;
#if !NO_LISTS
        foreach (string file in Directory.GetFiles(folder))
            sum += new FileInfo(file).Length;
        foreach (string one in Directory.GetDirectories(folder))
            if (!IsLink(one))
                sum += Sum(one);
#endif
        return sum;
    }

    static bool IsLink(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException)
        {
            return false;
        }
    }

    // The path on the device: part after part from an open folder on, never above the root and never through a link. ends: whether it can only be a folder.
    int Resolve(Call c, Open from, int at, int length, out string path, out bool ends)
    {
        path = null;
        ends = false;
        if (from == null)
            return -BadFile;
        if (Kind(from) != 3)
            return -NoFolder;
        if ((uint)length > 4096)
            return -37;
        string text = Encoding.UTF8.GetString(c.Memory.Read(at, length).ToArray());
        if (text.Length == 0)
            return -Missing;
        if (text[0] == '/')
            return -Outside;
        if (text.IndexOf('\0') >= 0)
            return -Invalid;
        string here = from.Path;
        string[] parts = text.Split('/');
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            ends = part.Length == 0 || part == "." || part == "..";
            if (part.Length == 0 || part == ".")
                continue;
            if (here != from.Path && !Directory.Exists(here))
                return File.Exists(here) ? -NoFolder : -Missing;
            if (part == "..")
            {
                if (here == from.Path)
                    return -Outside;
                here = Path.GetDirectoryName(here);
                continue;
            }
            // Windows has more ways to say another folder.
            if (Path.DirectorySeparatorChar == '\\' && part.IndexOfAny(new[] { '\\', ':' }) >= 0)
                return -Invalid;
            here = here + Path.DirectorySeparatorChar + part;
            if (IsLink(here))
                return -Outside;
        }
        path = here;
        return 0;
    }

    long OpenFile(Call c, Open[] all)
    {
        int e = Resolve(c, One(c, all, 0), c.Int(1), c.Int(2), out string path, out bool ends),
            how = c.Int(3),
            i = 4;
        if (e != 0)
            return e;
        while (i < all.Length && all[i] != null)
            i++;
        if (i == all.Length)
            return -TooMany;
        bool isFolder = Directory.Exists(path),
            isThere = isFolder || File.Exists(path);
        if (isThere && (how & (Create | New)) == (Create | New))
            return -Exists;
        if (!isThere && (how & Create) == 0)
            return -Missing;
        if ((ends || (how & Folder) != 0) && !isFolder)
            return isThere ? -NoFolder
                : (how & Folder) != 0 ? -Invalid
                : -Missing;
        if (isFolder)
        {
            if ((how & (Writes | Empty | Create)) != 0)
                return -IsFolder;
            all[i] = new Open { Path = path };
            return i;
        }
        if ((how & (Writes | Empty)) == Empty)
            return -Invalid;
        var file = new FileStream(
            path,
            isThere ? FileMode.Open : FileMode.CreateNew,
            (how & Writes) != 0 ? FileAccess.ReadWrite : FileAccess.Read | (isThere ? 0 : FileAccess.Write),
            FileShare.ReadWrite | FileShare.Delete,
            1
        );
        if ((how & Empty) != 0)
        {
            Grows(-file.Length);
            file.SetLength(0);
        }
        all[i] = new Open
        {
            Path = path,
            File = file,
            Reads = (how & Reads) != 0,
            Writes = (how & Writes) != 0,
        };
        return i;
    }

    static long CloseFile(Call c, Open[] all)
    {
        Open o = One(c, all, 0);
        int file = c.Int(0),
            to = c.Int(1);
        if (o == null || (to != -1 && One(c, all, 1) == null))
            return -BadFile;
        if (to == file)
            return 0;
        all[file] = null;
        Open goes = o;
        if (to != -1)
            (goes, all[to]) = (all[to], o);
        goes.File?.Dispose();
        return 0;
    }

    long Move(Services services, Call c, Open o)
    {
        int at = c.Int(1),
            length = c.Int(2);
        bool writes = c.Int(3) != 0;
        long offset = c.Long(4);
        if (o == null)
            return -BadFile;
        if (Kind(o) == 3)
            return -IsFolder;
        if (!(writes ? o.Writes : o.Reads))
            return -BadFile;
        if (offset >= 0 && o.Stream >= 0)
            return -NoPlaces;
        if (offset < -2)
            return -Invalid;
        // A place outside of the memory ends the program here.
        ReadOnlySpan<byte> place = c.Memory.Read(at, length);
        c.Spend(length);
        byte[] b;
        if (o.Stream >= 0 && writes)
        {
            if (length > 0)
                services.Write?.Invoke(o.Stream, place.ToArray());
            return length;
        }
        if (o.Stream >= 0)
        {
            b = services.Read?.Invoke(length) ?? new byte[0];
            length = Math.Min(length, b.Length);
            c.Memory.Write(at, b.AsSpan(0, length));
            return length;
        }
        FileStream file = o.File;
        long was = file.Position,
            from = offset == -1 ? was
            : offset == -2 ? file.Length
            : offset;
        if (writes)
        {
            if (length > 0 && !Grows(Math.Max(0, from + length - file.Length)))
                return -NoRoom;
            file.Position = from;
            file.Write(place.ToArray(), 0, length);
            // Unity's FileStream keeps some bytes back, whatever its buffer is.
            file.Flush();
        }
        else
        {
            file.Position = from;
            b = new byte[(int)Math.Max(0, Math.Min(length, file.Length - from))];
            length = file.Read(b, 0, b.Length);
            c.Memory.Write(at, b.AsSpan(0, length));
        }
        if (offset >= 0)
            file.Position = was;
        return length;
    }

    long Change(Call c, Open[] all)
    {
        int what = c.Int(0),
            e = Resolve(c, One(c, all, 1), c.Int(2), c.Int(3), out string path, out bool ends);
        if (e != 0)
            return e;
        if ((uint)what > 3 || path == root)
            return -Invalid;
        bool isFolder = Directory.Exists(path),
            isThere = isFolder || File.Exists(path);
        if (what == 1)
        {
            if (isThere)
                return -Exists;
            // .NET makes the folders before it too.
            if (!Directory.Exists(Path.GetDirectoryName(path)))
                return -Missing;
            Directory.CreateDirectory(path);
            return 0;
        }
        if (!isThere)
            return -Missing;
        if (what == 0 && isFolder)
            return -IsFolder;
        if (!isFolder && (ends || what == 2))
            return -NoFolder;
        if (what == 0)
        {
            long size = new FileInfo(path).Length;
            File.Delete(path);
            Grows(-size);
            return 0;
        }
        if (what == 2)
        {
            return Remove(path);
        }
        e = Resolve(c, One(c, all, 4), c.Int(5), c.Int(6), out string to, out ends);
        if (e != 0)
            return e;
        if (to == path)
            return 0;
        if (ends && !isFolder)
            return -NoFolder;
        if (to == root || to.StartsWith(path + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            return -Invalid;
        bool isOther = Directory.Exists(to);
        if (isFolder)
        {
            if (File.Exists(to))
                return -NoFolder;
            if (isOther && (e = Remove(to)) != 0)
                return e;
            Directory.Move(path, to);
            // What is open below it is found under the new name.
            foreach (Open[] one in programs)
            foreach (Open o in one)
                if (
                    o?.Path != null
                    && (o.Path + Path.DirectorySeparatorChar).StartsWith(
                        path + Path.DirectorySeparatorChar,
                        StringComparison.Ordinal
                    )
                )
                    o.Path = to + o.Path.Substring(path.Length);
            return 0;
        }
        if (isOther)
            return -IsFolder;
        if (File.Exists(to))
        {
            Grows(-new FileInfo(to).Length);
            File.Replace(path, to, null);
        }
        else
            File.Move(path, to);
        return 0;
    }

    // Only an empty folder goes. .NET says of another one that it could not be removed, and not why.
    static int Remove(string folder)
    {
#if NO_LISTS
        return -NotSupported;
#else
        try
        {
            Directory.Delete(folder);
            return 0;
        }
        catch (IOException) when (Directory.Exists(folder))
        {
            return -NotEmpty;
        }
#endif
    }

    static long Entry(Call c, Open[] all)
    {
#if NO_LISTS
        return -NotSupported;
#else
        Open o = One(c, all, 0);
        int i = c.Int(1);
        if (o == null)
            return -BadFile;
        if (Kind(o) != 3)
            return -NoFolder;
        if (i < 0)
            return -1;
        if (o.Names == null || i == 0)
        {
            o.Names = new List<string> { ".", ".." };
            foreach (string one in Directory.GetFileSystemEntries(o.Path))
                o.Names.Add(Path.GetFileName(one));
        }
        string path = o.Path;
        bool isFolder = true;
        for (; ; o.Names.RemoveAt(i))
        {
            if (i >= o.Names.Count)
                return -1;
            if (i < 2)
                break;
            path = o.Path + Path.DirectorySeparatorChar + o.Names[i];
            isFolder = Directory.Exists(path);
            // One that a program removed meanwhile, and links, are left out.
            if ((isFolder || File.Exists(path)) && !IsLink(path))
                break;
        }
        byte[] name = Encoding.UTF8.GetBytes(o.Names[i]),
            b = new byte[24 + name.Length];
        Put(b, 0, i + 1);
        Put(b, 8, Number(path));
        Put(b, 16, name.Length);
        b[20] = (byte)(isFolder ? 3 : 4);
        name.CopyTo(b, 24);
        c.Memory.Write(c.Int(2), b.AsSpan(0, (int)Math.Min((uint)c.Int(3), (uint)b.Length)));
        return b.Length;
#endif
    }

    // The file or folder of info and times: by its path, or the open one with a length of -1. No path: a stream.
    int Named(Call c, Open[] all, out string path, out Open o)
    {
        o = One(c, all, 0);
        if (c.Int(2) != -1)
        {
            Open from = o;
            o = null;
            int e = Resolve(c, from, c.Int(1), c.Int(2), out path, out bool ends);
            return e != 0 ? e
                : Directory.Exists(path) ? 0
                : !File.Exists(path) ? -Missing
                : ends ? -NoFolder
                : 0;
        }
        path = o?.Path;
        return o == null ? -BadFile : 0;
    }

    long Info(Call c, Open[] all)
    {
        int e = Named(c, all, out string path, out Open o);
        if (e != 0)
            return e;
        var b = new byte[64];
        b[0] = b[24] = 1;
        b[16] = 2;
        if (path != null)
        {
            bool isFolder = o != null ? o.File == null : Directory.Exists(path);
            b[16] = (byte)(isFolder ? 3 : 4);
            Put(b, 8, Number(path));
            Put(
                b,
                32,
                isFolder ? 0
                    : o != null ? o.File.Length
                    : new FileInfo(path).Length
            );
            Put(b, 40, Time(isFolder ? Directory.GetLastAccessTimeUtc(path) : File.GetLastAccessTimeUtc(path)));
            long written = Time(isFolder ? Directory.GetLastWriteTimeUtc(path) : File.GetLastWriteTimeUtc(path));
            Put(b, 48, written);
            Put(b, 56, written);
        }
        c.Memory.Write(c.Int(3), b);
        return 0;
    }

    // System.IO does not say the number of a file, so it comes from the path: another one after a rename.
    static long Number(string path)
    {
        ulong n = 14695981039346656037;
        foreach (char one in path)
            n = unchecked((n ^ one) * 1099511628211);
        return (long)(n >> 1);
    }

    static readonly DateTime since = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    static long Time(DateTime of)
    {
        return Math.Max(0, (of - since).Ticks * 100);
    }

    static DateTime Time(long nanoseconds)
    {
        return since.AddTicks(nanoseconds / 100);
    }

    static void Put(byte[] b, int at, long value)
    {
        for (int i = 0; i < 8 && at + i < b.Length; i++)
            b[at + i] = (byte)(value >> i * 8);
    }
}
