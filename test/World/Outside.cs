// Everything that the C# of the game gets from outside: the clock, chance, and the disk. These classes have the names of those of .NET and stand in no namespace, so the sources of the core and of the sample take them in place of the real ones, without a changed line.
using System;
using System.Collections.Generic;
using System.IO;

/// <summary>The app is gone in the middle of what it did. Nothing that it still does reaches the disk or the network.</summary>
sealed class Killed : Exception { }

/// <summary>Numbers that follow from a seed (SplitMix64).</summary>
sealed class Dice
{
    ulong state;

    public Dice(ulong seed, ulong of = 0)
    {
        state = seed;
        state = Next() ^ of * 0x9E3779B97F4A7C15;
        Next();
    }

    public ulong Next()
    {
        ulong z = state += 0x9E3779B97F4A7C15;
        z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9;
        z = (z ^ z >> 27) * 0x94D049BB133111EB;
        return z ^ z >> 31;
    }

    public int Below(int n)
    {
        return (int)(Next() % (ulong)n);
    }

    /// <summary>So many times in a hundred.</summary>
    public bool Is(int percent)
    {
        return Below(100) < percent;
    }

    public double From(double low, double high)
    {
        return low + (Next() >> 11) / 9007199254740992.0 * (high - low);
    }

    public T Of<T>(params T[] all)
    {
        return all[Below(all.Length)];
    }
}

static class Outside
{
    public static Disk Disk;
    public static Dice Dice = new Dice(1);

    /// <summary>What the clock of the phone says: milliseconds since 1970.</summary>
    public static double Clock;
}

/// <summary>The disk of one phone. What was written is there for the next start when the app is killed; when the battery dies, only what was flushed is, and of the rest any part.</summary>
sealed class Disk
{
    public sealed class Kept
    {
        // Null: it is not there. Safe is what a phone without power finds.
        public byte[] Now,
            Safe;
        public FileStream Open;

        // Who holds it to read. No other program gets it then, and nobody may write.
        public int Readers;
    }

    readonly SortedDictionary<string, Kept> files = new SortedDictionary<string, Kept>(StringComparer.Ordinal);
    readonly HashSet<string> folders = new HashSet<string> { "/data" };

    /// <summary>What was done to the disk since the app started, and at which of these things the app is killed.</summary>
    public int Done,
        KillAt;
    public bool IsDead;

    /// <summary>Bytes that are free, and whether another program sometimes has a file.</summary>
    public long Room = Plenty;
    const long Plenty = 1L << 60;
    public int Busy;

    /// <summary>Another program holds a file for a while, not for one look at it.</summary>
    public ulong Turn;
    public Dice Dice;

    /// <summary>Each thing that changes the disk. True: the app dies while it does it.</summary>
    public bool Dies()
    {
        if (IsDead)
            throw new Killed();
        return ++Done == KillAt && (IsDead = true);
    }

    static uint Sum(string text)
    {
        uint sum = 0;
        foreach (char one in text)
            sum = sum * 31 + one;
        return sum;
    }

    void Look(string path)
    {
        if (IsDead)
            throw new Killed();
        bool isHeld = files.TryGetValue(path, out Kept one) && one.Readers > 0;
        if (Busy > 0 && !isHeld && new Dice(Turn, (ulong)Sum(path)).Is(Busy))
            throw new IOException("another program has " + path);
    }

    public Kept Find(string path)
    {
        return files.TryGetValue(path, out Kept one) && one.Now != null ? one : null;
    }

    public bool Exists(string path)
    {
        if (IsDead)
            throw new Killed();
        return Find(path) != null;
    }

    public byte[] Read(string path)
    {
        Look(path);
        Kept one = Find(path) ?? throw new FileNotFoundException(path);
        if (one.Open != null)
            throw new IOException("in use: " + path);
        return (byte[])one.Now.Clone();
    }

    public Kept Open(string path, bool isNew, FileStream by)
    {
        Look(path);
        if (!folders.Contains(Path.GetDirectoryName(path)))
            throw new DirectoryNotFoundException(path);
        if (!files.TryGetValue(path, out Kept one))
            files[path] = one = new Kept();
        if (one.Open != null || one.Readers > 0)
            throw new IOException("in use: " + path);
        if (isNew || one.Now == null)
        {
            bool dies = Dies();
            Room += one.Now?.Length ?? 0;
            one.Now = new byte[0];
            if (dies)
                throw new Killed();
        }
        one.Open = by;
        return one;
    }

    public void Write(Kept to, byte[] bytes, int at, int count)
    {
        bool dies = Dies();
        int before = to.Now.Length,
            fits = (int)Math.Min(count, Math.Max(0, Room)),
            n = dies ? Dice.Below(fits + 1) : fits;
        // A new array each time: the one that is safe stays.
        var all = new byte[before + n];
        Array.Copy(to.Now, all, before);
        Array.Copy(bytes, at, all, before, n);
        to.Now = all;
        Room -= n;
        if (dies)
            throw new Killed();
        if (n < count)
            throw new IOException("no space left on device", 28);
    }

    public void Flush(Kept one)
    {
        // Killed here: the system may have it on the disk, or not.
        if (Dies())
            throw new Killed();
        one.Safe = one.Now;
    }

    public void Delete(string path)
    {
        Look(path);
        Kept one = Find(path);
        if (one == null)
            return;
        if (one.Open != null || one.Readers > 0)
            throw new IOException("in use: " + path);
        bool dies = Dies();
        Room += one.Now.Length;
        one.Now = null;
        if (dies)
            throw new Killed();
    }

    public void MakeFolder(string path)
    {
        if (!folders.Contains(path) && Dies())
            throw new Killed();
        while (path.Length > 1 && folders.Add(path))
            path = Path.GetDirectoryName(path);
    }

    public bool HasFolder(string path)
    {
        return folders.Contains(path);
    }

    public string[] In(string folder)
    {
        Look(folder);
        if (!folders.Contains(folder))
            throw new DirectoryNotFoundException(folder);
        var all = new List<string>();
        foreach (KeyValuePair<string, Kept> one in files)
            if (one.Value.Now != null && Path.GetDirectoryName(one.Key) == folder)
                all.Add(one.Key);
        return all.ToArray();
    }

    /// <summary>The app is not there any more. When the power went with it, what was not flushed is on the disk, or not, or in part, each file as chance wants.</summary>
    public void Start(bool lostPower, Dice dice)
    {
        foreach (Kept one in files.Values)
        {
            one.Open = null;
            one.Readers = 0;
            if (lostPower && one.Now != one.Safe)
                switch (dice.Below(4))
                {
                    case 0:
                        one.Now = one.Safe;
                        break;
                    case 1:
                        if (one.Now == null)
                            break;
                        // The length came to the disk, and not all blocks did.
                        for (int at = 0; at < one.Now.Length; at += 512)
                            if (dice.Is(50))
                                Array.Clear(one.Now, at, Math.Min(512, one.Now.Length - at));
                        break;
                    case 2:
                        if (one.Now != null)
                            Array.Resize(ref one.Now, dice.Below(one.Now.Length + 1));
                        break;
                }
            one.Safe = one.Now;
        }
        IsDead = false;
        Done = KillAt = Busy = 0;
        Room = Plenty;
        Dice = dice;
    }

    /// <summary>One file becomes rubbish, or goes: a bad memory chip, a cleaner app, a curious player. Its path, or null.</summary>
    public string Damage(Dice dice)
    {
        string[] all = Array.FindAll(new List<string>(files.Keys).ToArray(), path => files[path].Now?.Length > 0);
        if (all.Length == 0)
            return null;
        string at = all[dice.Below(all.Length)];
        Kept one = files[at];
        switch (dice.Below(3))
        {
            case 0:
                one.Now = null;
                break;
            case 1:
                Array.Resize(ref one.Now, dice.Below(one.Now.Length));
                break;
            default:
                one.Now = (byte[])one.Now.Clone();
                one.Now[dice.Below(one.Now.Length)] ^= (byte)(1 << dice.Below(8));
                break;
        }
        one.Safe = one.Now;
        return at;
    }
}

static class File
{
    public static bool Exists(string path)
    {
        return Outside.Disk.Exists(path);
    }

    public static byte[] ReadAllBytes(string path)
    {
        return Outside.Disk.Read(path);
    }

    public static FileStream OpenRead(string path)
    {
        Outside.Disk.Read(path);
        return new FileStream(Outside.Disk.Find(path));
    }

    public static void Delete(string path)
    {
        Outside.Disk.Delete(path);
    }
}

static class Directory
{
    public static bool Exists(string path)
    {
        return Outside.Disk.HasFolder(path);
    }

    public static void CreateDirectory(string path)
    {
        Outside.Disk.MakeFolder(path);
    }

    public static string[] GetFiles(string path)
    {
        return Outside.Disk.In(path);
    }
}

sealed class FileStream : IDisposable
{
    readonly Disk disk = Outside.Disk;
    readonly Disk.Kept file;
    readonly string path;
    readonly bool goes;
    bool reads;

    /// <summary>One that only reads.</summary>
    public FileStream(Disk.Kept file)
    {
        this.file = file;
        file.Readers++;
        reads = true;
    }

    public FileStream(
        string path,
        FileMode mode,
        FileAccess access,
        FileShare share = FileShare.Read,
        int buffer = 4096,
        FileOptions how = FileOptions.None
    )
    {
        this.path = path;
        goes = how == FileOptions.DeleteOnClose;
        file = disk.Open(path, mode == FileMode.Create, this);
    }

    public void Write(byte[] bytes, int at, int count)
    {
        disk.Write(file, bytes, at, count);
    }

    public void Flush(bool toDisk)
    {
        if (toDisk)
            disk.Flush(file);
    }

    public void Dispose()
    {
        if (reads && !disk.IsDead)
            file.Readers--;
        reads = false;
        // One of an app that is gone.
        if (file.Open != this || disk.IsDead)
            return;
        file.Open = null;
        if (goes)
            file.Now = null;
    }
}

struct Guid
{
    byte[] b;

    public static Guid NewGuid()
    {
        var b = new byte[16];
        BitConverter.GetBytes(Outside.Dice.Next()).CopyTo(b, 0);
        BitConverter.GetBytes(Outside.Dice.Next()).CopyTo(b, 8);
        return new Guid { b = b };
    }

    public byte[] ToByteArray()
    {
        return b;
    }

    public string ToString(string form)
    {
        return Convert.ToHexString(b).ToLowerInvariant();
    }

    public override int GetHashCode()
    {
        return BitConverter.ToInt32(b, 0);
    }
}

// All phones of a world are three hours before UTC, wherever the computer is that plays it.
static class TimeZoneInfo
{
    public static readonly Zone Local = new Zone();

    public sealed class Zone
    {
        public TimeSpan GetUtcOffset(DateTime at)
        {
            return TimeSpan.FromHours(3);
        }
    }
}

struct DateTime
{
    System.DateTime d;

    public DateTime(int year, int month, int day)
    {
        d = new System.DateTime(year, month, day);
    }

    public DateTime(long ticks, DateTimeKind kind)
    {
        d = new System.DateTime(ticks, kind);
    }

    public static DateTime UtcNow
    {
        get { return new DateTime { d = System.DateTime.UnixEpoch.AddMilliseconds(Outside.Clock) }; }
    }

    public long Ticks
    {
        get { return d.Ticks; }
    }

    public DateTime AddSeconds(double n)
    {
        return new DateTime { d = d.AddSeconds(n) };
    }

    public DateTime AddMilliseconds(double n)
    {
        return new DateTime { d = d.AddMilliseconds(n) };
    }

    public string ToString(string form)
    {
        return d.ToString(form);
    }

    public static DateTime Parse(string text, IFormatProvider of, System.Globalization.DateTimeStyles how)
    {
        return new DateTime { d = System.DateTime.Parse(text, of, how) };
    }

    public static bool TryParse(
        string text,
        IFormatProvider of,
        System.Globalization.DateTimeStyles how,
        out DateTime made
    )
    {
        bool good = System.DateTime.TryParse(text, of, how, out System.DateTime d);
        made = new DateTime { d = d };
        return good;
    }

    public static TimeSpan operator -(DateTime a, DateTime b)
    {
        return a.d - b.d;
    }

    public static bool operator <(DateTime a, DateTime b)
    {
        return a.d < b.d;
    }

    public static bool operator >(DateTime a, DateTime b)
    {
        return a.d > b.d;
    }
}

/// <summary>A signature that costs nothing: a sum of the key and the text. test/Signatures looks at the real one, and here it would take most of the time.</summary>
static class Ed25519
{
    public static byte[] Sign(byte[] key, byte[] file, int length)
    {
        using (
            var sum = System.Security.Cryptography.IncrementalHash.CreateHash(
                System.Security.Cryptography.HashAlgorithmName.SHA512
            )
        )
        {
            sum.AppendData(key);
            sum.AppendData(file, 0, length);
            return sum.GetHashAndReset();
        }
    }

    public static bool Check(byte[] key, byte[] signature, byte[] file, int length)
    {
        return Sign(key, file, length).AsSpan().SequenceEqual(signature);
    }
}
