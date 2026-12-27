// Random programs on files.wasm beside a dictionary: what a program sees is what the dictionary has, and after any end what is there is a state that the page promises.
using System;
using System.Collections.Generic;
using System.Linq;
using WasmCore;

sealed class Model
{
    sealed class Node
    {
        public int Id,
            Users;
        public bool IsFolder,
            Changed;
        public byte[] Data = new byte[0];
    }

    // Everything at one moment: each path with its node and bytes. BytesOnly: this state shall not be found, but parts of its bytes may be there, as after a write that failed.
    sealed class Moment
    {
        public readonly Dictionary<string, (int Id, bool IsFolder, byte[] Data)> All =
            new Dictionary<string, (int, bool, byte[])>();
        public bool BytesOnly;
        public string By;
    }

    SortedDictionary<string, Node> tree = new SortedDictionary<string, Node>(StringComparer.Ordinal);
    Dictionary<long, Node> open = new Dictionary<long, Node>();
    int ids;
    List<Moment> may = new List<Moment>();

    // What a file had before its app ended without a flush. A disk that refused bytes over others and forgot them can bring those back later: the page says so.
    readonly Dictionary<int, List<byte[]>> before_ = new Dictionary<int, List<byte[]>>();
    readonly Module[] versions;

    // Each start takes one of the versions, as a player who gets another files.wasm and the old one again.
    Module module
    {
        get { return versions[versions.Length == 1 ? 0 : random.Next(versions.Length)]; }
    }

    readonly Random random;
    readonly string kinds;
    readonly List<string> log = new List<string>();
    public string Wrong;
    public static long Looks,
        Ends,
        Faults;

    // kinds: the letters of Flash.What that happen, 's' for steps that are used up, 't' for a limit that is soon reached, 'o' a change that said an error may be there after all, 'r' for an app that starts again without a flush.
    public Model(Module[] versions, int seed, string kinds)
    {
        this.versions = versions;
        random = new Random(seed);
        this.kinds = kinds;
    }

    Moment Now(string by)
    {
        var r = new Moment { By = by };
        foreach (var one in tree)
            r.All[one.Key] = (one.Value.Id, one.Value.IsFolder, one.Value.Data);
        return r;
    }

    (SortedDictionary<string, Node>, Dictionary<long, Node>) Keep()
    {
        var copies = new Dictionary<Node, Node>();
        Node C(Node n)
        {
            if (!copies.TryGetValue(n, out Node r))
                copies[n] = r = new Node
                {
                    Id = n.Id,
                    Users = n.Users,
                    IsFolder = n.IsFolder,
                    Changed = n.Changed,
                    Data = n.Data,
                };
            return r;
        }
        var t = new SortedDictionary<string, Node>(StringComparer.Ordinal);
        foreach (var one in tree)
            t[one.Key] = C(one.Value);
        var o = new Dictionary<long, Node>();
        foreach (var one in open)
            o[one.Key] = C(one.Value);
        return (t, o);
    }

    static string Say(SortedDictionary<string, byte[]> all)
    {
        return string.Join(" ", all.Select(x => x.Key + (x.Value == null ? "/" : ":" + x.Value.Length)));
    }

    static string Say(Moment m)
    {
        return (m.BytesOnly ? "(" : "")
            + string.Join(
                " ",
                m.All.OrderBy(x => x.Key, StringComparer.Ordinal)
                    .Select(x => x.Key + (x.Value.IsFolder ? "/" : ":" + x.Value.Data.Length))
            )
            + (m.BytesOnly ? ")" : "")
            + " <"
            + m.By
            + ">";
    }

    // What files had before the app ended, on a disk that refuses and forgets: the next app sees the new bytes that a program wrote over them, and nobody can tell it that the disk never got them.
    readonly List<(long Id, byte[] Data)> forgotten = new List<(long, byte[])>();

    // Null when what was found is one of the moments, with bytes of a file that were in this file since the last one that is sure.
    string Match(SortedDictionary<string, byte[]> found, out Moment which)
    {
        string why =
            "no such names: " + Say(found) + "\n     may be: " + string.Join("\n             ", may.Select(Say));
        which = null;
        foreach (Moment m in Enumerable.Reverse(may))
        {
            if ((m.BytesOnly && !kinds.Contains('o')) || m.All.Count != found.Count)
                continue;
            bool same = true;
            foreach (var one in m.All)
                same &=
                    found.TryGetValue(one.Key, out byte[] b)
                    && b == null == one.Value.IsFolder
                    && (b == null || b.Length == one.Value.Data.Length);
            if (!same)
                continue;
            string bad = null;
            foreach (var one in m.All)
            {
                byte[] b = found[one.Key];
                if (b == null || b.AsSpan().SequenceEqual(one.Value.Data))
                    continue;
                var forms = may.SelectMany(x => x.All.Values)
                    .Where(x => x.Id == one.Value.Id)
                    .Select(x => x.Data)
                    .Distinct()
                    .ToList();
                if (before_.TryGetValue(one.Value.Id, out var more))
                    forms.AddRange(more);
                int least = forms.Min(x => x.Length);
                forms.AddRange(forgotten.Where(x => x.Id == one.Value.Id).Select(x => x.Data));
                for (int i = 0; i < b.Length && bad == null; i++)
                    if (!(b[i] == 0 && i >= least) && !forms.Any(x => i < x.Length && x[i] == b[i]))
                        bad =
                            one.Key
                            + " has at "
                            + i
                            + " of "
                            + b.Length
                            + " the byte "
                            + b[i]
                            + ", which was never there; want "
                            + one.Value.Data[i]
                            + ", state "
                            + Say(m);
                if (bad != null)
                    break;
            }
            if (bad == null)
            {
                which = m;
                return null;
            }
            why = bad;
        }
        return why;
    }

    void Fail(string what)
    {
        Wrong = Wrong ?? what + "\n     " + string.Join("\n     ", log);
    }

    // What the next start finds on this device, and whether it works on. Null after a fault.
    SortedDictionary<string, byte[]> Look(Flash flash, string what, out Moment which)
    {
        which = null;
        Looks++;
        try
        {
            var box = new Box(module, flash);
            var r = box.All();
            string bad = Match(r, out which);
            if (bad == null && flash.Parts.Skip(3).Any(x => x.Length > 0))
                bad = "something counts as damaged";
            if (bad != null)
            {
                Fail(what + ": " + bad);
                return null;
            }
            return r;
        }
        catch (WasmTrap e)
        {
            Fail(what + ": trap " + e.Message);
        }
        catch (Exception e) when (!(e is Gone))
        {
            Fail(what + ": " + e.Message);
        }
        return null;
    }

    static string Folder(string path)
    {
        int i = path.LastIndexOf('/');
        return i < 0 ? "" : path.Substring(0, i);
    }

    bool CanStand(string path)
    {
        string f = Folder(path);
        return f == "" || (tree.TryGetValue(f, out Node n) && n.IsFolder);
    }

    string Name()
    {
        string[] folders = { "", "", "", "p/", "q/", "p/r/" };
        string[] names = { "a", "b", "c", "d", "p", "q", new string('n', 200) };
        return folders[random.Next(folders.Length)]
            + names[random.Next(10) == 0 ? random.Next(names.Length) : random.Next(4)];
    }

    string FolderName()
    {
        return new[] { "p", "q", "p/r", "q/r" }[random.Next(4)];
    }

    byte[] Bytes()
    {
        int n =
            random.Next(3) == 0 ? random.Next(40000)
            : random.Next(3) == 0 ? 4096 * random.Next(1, 5)
            : random.Next(5000);
        var b = new byte[n];
        // Never 0, so that a hole is known.
        byte one = (byte)random.Next(1, 256);
        for (int i = 0; i < n; i++)
            b[i] = (byte)(one + i / 512 * 7 | 1);
        return b;
    }

    static byte[] Sized(byte[] b, int n)
    {
        var r = new byte[n];
        Array.Copy(b, r, Math.Min(n, b.Length));
        return r;
    }

    Node New(bool folder, byte[] data = null)
    {
        return new Node
        {
            Id = ++ids,
            IsFolder = folder,
            Data = data ?? new byte[0],
        };
    }

    // One call. want: whether the dictionary can do it. does: changes the dictionary, after which the state is another one. sure: all is on the disk after it.
    sealed class Act
    {
        public string Name;
        public bool Can = true,
            Sure,
            Room;
        public Action Do = () => { };
        public Func<Box, long> Call;
        public Action<long> Then = r => { };
        public Node Writes,
            Of;
        public List<Moment> Between = new List<Moment>();
        public Action Failed = () => { };
    }

    Act Next()
    {
        int what = random.Next(20);
        if (what < 3)
        {
            string name = Name();
            byte[] b = Bytes();
            bool can = true;
            string at = "";
            var folders = new List<string>();
            foreach (string part in Folder(name).Split('/'))
                if (part != "")
                {
                    at += (at == "" ? "" : "/") + part;
                    if (!tree.TryGetValue(at, out Node f))
                        folders.Add(at);
                    else
                        can &= f.IsFolder;
                }
            can &= !tree.TryGetValue(name, out Node old) || !old.IsFolder;
            var a = new Act
            {
                Name = "put " + name + " " + b.Length,
                Can = can,
                Sure = true,
                Call = x =>
                {
                    long r = x.Put(name, b);
                    return r > 0 ? -28 : r;
                },
            };
            a.Do = () =>
            {
                foreach (string f in folders)
                {
                    tree[f] = New(true);
                    a.Between.Add(Now("put, folder " + f));
                }
                tree[name] = New(false, b);
            };
            return a;
        }
        if (what == 3)
        {
            string name = Name();
            return new Act
            {
                Name = "unlink " + name,
                Can = tree.TryGetValue(name, out Node n) && !n.IsFolder,
                Sure = true,
                Do = () => tree.Remove(name),
                Call = x => x.Change(0, name),
            };
        }
        if (what == 4 || what == 5)
        {
            string name = FolderName();
            return new Act
            {
                Name = "mkdir " + name,
                Can = CanStand(name) && !tree.ContainsKey(name),
                Sure = true,
                Room = true,
                Do = () => tree[name] = New(true),
                Call = x => x.Change(1, name),
            };
        }
        if (what == 6)
        {
            string name = FolderName();
            return new Act
            {
                Name = "rmdir " + name,
                Can =
                    tree.TryGetValue(name, out Node n)
                    && n.IsFolder
                    && !tree.Keys.Any(x => x.StartsWith(name + "/", StringComparison.Ordinal)),
                Sure = true,
                Do = () => tree.Remove(name),
                Call = x => x.Change(2, name),
            };
        }
        if (what < 9)
        {
            bool folder = random.Next(4) == 0;
            string from = folder ? FolderName() : Name(),
                to = folder && random.Next(3) > 0 ? FolderName() : Name();
            tree.TryGetValue(from, out Node n);
            tree.TryGetValue(to, out Node gone);
            bool can =
                n != null
                && CanStand(to)
                && !to.StartsWith(from + "/", StringComparison.Ordinal)
                && (
                    gone == null
                    || gone == n
                    || gone.IsFolder == n.IsFolder
                        && !tree.Keys.Any(x => x.StartsWith(to + "/", StringComparison.Ordinal))
                );
            return new Act
            {
                Name = "rename " + from + " " + to,
                Can = can,
                Sure = n != gone,
                Do = () =>
                {
                    if (n == gone)
                        return;
                    foreach (
                        string one in tree
                            .Keys.Where(x => x == from || x.StartsWith(from + "/", StringComparison.Ordinal))
                            .ToList()
                    )
                    {
                        Node m = tree[one];
                        tree.Remove(one);
                        tree[to + one.Substring(from.Length)] = m;
                    }
                },
                Call = x => x.Change(3, from, to),
            };
        }
        if (what < 12 && open.Count < 8)
        {
            string name = Name();
            int how =
                random.Next(4) == 0 ? 0
                : random.Next(2) == 0 ? 1
                : 9;
            tree.TryGetValue(name, out Node n);
            bool makes = n == null;
            var a = new Act
            {
                Name = "open " + name + " " + how,
                Can = CanStand(name) && (n == null ? how != 0 : !n.IsFolder),
                Sure = makes,
                Room = makes,
                Call = x => x.Open(name, how | 16 | 32),
            };
            a.Do = () =>
            {
                if (makes)
                    tree[name] = n = New(false);
                if ((how & 8) != 0 && n.Data.Length > 0)
                {
                    n.Data = new byte[0];
                    n.Changed = true;
                }
            };
            a.Then = r =>
            {
                n.Users++;
                if (open.ContainsKey(r))
                    Fail("open gives a number that is open: " + r);
                open[r] = n;
            };
            return a;
        }
        if (open.Count == 0)
            return new Act
            {
                Name = "flush",
                Call = x => x[".flush", 0],
                Do = () => { },
                Sure = tree.Values.Any(x => x.Changed),
            };
        var file = open.ElementAt(random.Next(open.Count));
        Node of = file.Value;
        if (what < 15)
        {
            byte[] b = Bytes();
            int at =
                random.Next(3) == 0 ? of.Data.Length
                : random.Next(3) == 0 ? 0
                : random.Next(30000);
            bool end = random.Next(4) == 0;
            if (end)
                at = of.Data.Length;
            return new Act
            {
                Name = "write " + file.Key + " " + b.Length + " at " + at,
                Room = true,
                Writes = of,
                Do = () =>
                {
                    if (b.Length == 0)
                        return;
                    byte[] r = Sized(of.Data, Math.Max(of.Data.Length, at + b.Length));
                    b.CopyTo(r, at);
                    of.Data = r;
                    of.Changed = true;
                },
                Call = x => x.Write(file.Key, b, end ? -2 : at) is long n && n >= 0 && n != b.Length ? -1000 - n : n,
            };
        }
        if (what == 15)
        {
            int to = random.Next(2) == 0 ? random.Next(of.Data.Length + 1) : random.Next(40000);
            return new Act
            {
                Name = "size " + file.Key + " " + to,
                Room = true,
                Writes = of,
                Do = () =>
                {
                    of.Data = Sized(of.Data, to);
                    of.Changed = true;
                },
                Call = x => x["size", file.Key, to],
            };
        }
        if (what == 16)
            return new Act
            {
                Name = "sync " + file.Key,
                Of = of,
                Sure = of.Changed && tree.ContainsValue(of),
                Call = x => x["size", file.Key, -2],
            };
        if (what == 17)
            return new Act
            {
                Name = "flush",
                Call = x => x[".flush", 0],
                Sure = tree.Values.Any(x => x.Changed),
            };
        bool last = of.Users == 1 && of.Changed && tree.ContainsValue(of);
        void Closed()
        {
            of.Users--;
            open.Remove(file.Key);
        }
        return new Act
        {
            Name = "close " + file.Key,
            Of = of,
            Sure = last,
            Do = Closed,
            Call = x => x["close", file.Key, -1],
            Failed = Closed,
        };
    }

    // An app lives until it ends in some way, and the next one goes on with what is there.
    public void Run(int lives)
    {
        var flash = new Flash();
        may.Add(Now("empty"));
        for (int life = 0; life < lives && Wrong == null; life++)
        {
            log.Add("-- start");
            var box = new Box(module, flash);
            bool tight = kinds.Contains('t') && random.Next(2) == 0;
            if (tight)
                box.MostBytes = random.Next(30000, 200000);
            char what = kinds[random.Next(kinds.Length)];
            while ("otr".Contains(what) && kinds.Trim('o', 't', 'r') != "")
                what = kinds[random.Next(kinds.Length)];
            flash.Hit = false;
            flash.What = what;
            flash.At = "khafel".Contains(what)
                ? flash.Changes + random.Next(random.Next(3) == 0 ? 5 : 60)
                : long.MaxValue;
            // Refused twice in a row, a change may be there after all, and whole: that is kind o.
            flash.Many = what == 'f' || kinds.Contains('o') ? random.Next(1, 4) : 1;
            bool gone = false,
                refused = false;
            Node of_ = null;
            int calls = random.Next(3, 30),
                steps = what == 's' ? random.Next(calls) : -1;
            for (int i = 0; i < calls && Wrong == null; i++)
            {
                Act a = Next();
                var before = Keep();
                Moment was = Now("before " + a.Name);
                if (a.Can)
                    a.Do();
                Moment then = Now(a.Name);
                may.AddRange(a.Between);
                may.Add(then);
                bool hit = flash.Hit;
                long r;
                log.Add(a.Name);
                box.Fuel = i == steps ? random.Next(3000, 900000) : 1L << 50;
                try
                {
                    r = a.Call(box);
                }
                catch (Gone)
                {
                    log.Add("   the app ends (" + what + ")");
                    gone = true;
                    break;
                }
                catch (WasmTrap e) when (i == steps)
                {
                    Faults++;
                    log.Add("   out of steps: " + e.Kind);
                    box.Fuel = 1L << 50;
                    var now = box.All();
                    may.Add(was);
                    string bad = Match(now, out Moment m);
                    if (bad != null)
                    {
                        Fail("after the steps ended: " + bad);
                        return;
                    }
                    long f = box[".flush", 0];
                    // Only a call of the game can break off, when it has as few steps as here, WriteFile and Flush. The next Flush says it once, when something of a program was lost by it.
                    if (f == -29 && (a.Name == "flush" || a.Name.StartsWith("put", StringComparison.Ordinal)))
                        f = box[".flush", 0];
                    if (f < 0)
                        Fail("flush after the steps ended: " + f);
                    Adopt(now, m);
                    may.Clear();
                    may.Add(Now("flushed after the steps ended"));
                    Look(flash.Dead(random), "the battery after the steps ended and a flush", out _);
                    box[".end", 0].ToString();
                    Look(flash.Copy(), "the next start after that", out _);
                    box = new Box(module, flash);
                    continue;
                }
                catch (WasmTrap e)
                {
                    Fail("trap: " + e.Message);
                    return;
                }
                box.Fuel = 1L << 50;
                log[log.Count - 1] += " = " + r;
                // The file system may have saved by itself for room, or when a file was closed that a refused write had touched, and has nothing more to do for this file.
                if ((tight || refused) && of_ != null && of_ != a.Of)
                    a.Sure = a.Sure && a.Of == null;
                of_ = a.Writes ?? of_;
                refused |= a.Can && r < 0 && a.Writes != null;
                bool faulty = flash.Hit && "fel".Contains(what) && flash.Changes >= flash.At;
                if (faulty && !hit)
                    Faults++;
                if (!a.Can && r >= 0)
                    Fail("this cannot work, and says " + r);
                if (a.Can && r < 0 && !faulty && !(tight && r == -51 && a.Room))
                    Fail("this has to work, and says " + r);
                if (Wrong != null)
                    return;
                if (a.Can && r < 0)
                {
                    // It did not happen. Bytes of a write may be there.
                    then.BytesOnly = true;
                    (tree, open) = before;
                    if (a.Failed.Target != null && a.Name.StartsWith("close", StringComparison.Ordinal))
                    {
                        long n = long.Parse(a.Name.Split(' ')[1]);
                        open[n].Users--;
                        open.Remove(n);
                    }
                    var now = box.All();
                    may.Add(Now("live"));
                    string bad = Match(now, out Moment m);
                    if (bad != null)
                        Fail("after an error the program sees: " + bad);
                    else
                        Adopt(now, m, true);
                    if (Wrong != null)
                        return;
                    // Of a file without a name only the open one shows what the write left.
                    if (a.Writes != null && !tree.ContainsValue(a.Writes))
                        foreach (var one in open)
                            if (one.Value.Id == a.Writes.Id)
                                one.Value.Data = box.Read(one.Key, 400000, 0);
                    may.RemoveAll(x => x.By == "live");
                    may.Add(Now("after an error"));
                }
                else if (a.Can)
                {
                    a.Then(r);
                    if (a.Sure)
                    {
                        may.Clear();
                        may.Add(Now(a.Name));
                        foreach (Node one in tree.Values)
                            one.Changed = false;
                    }
                }
                // What is on the disk now, if the battery dies.
                if (random.Next(3) == 0)
                    for (int k = 0; k < 3 && Wrong == null; k++)
                    {
                        Flash dead = flash.Dead(random);
                        if (Look(dead, "the battery dies after " + a.Name, out _) != null && k == 0)
                            Goes(dead);
                    }
                if (random.Next(5) == 0 && Wrong == null)
                    Look(flash.Copy(), "the app ends after " + a.Name, out _);
                if (random.Next(4) == 0 && Wrong == null)
                {
                    var now = box.All();
                    var want = Now("live");
                    foreach (var one in want.All)
                        if (
                            !now.TryGetValue(one.Key, out byte[] b)
                            || (b == null) != one.Value.IsFolder
                            || (b != null && !b.AsSpan().SequenceEqual(one.Value.Data))
                        )
                            Fail("the program sees another " + one.Key);
                    if (now.Count != want.All.Count)
                        Fail("the program sees " + Say(now) + " and not " + Say(want));
                    foreach (var one in open)
                        if (box.Read(one.Key, 400000, 0) is byte[] b && !b.AsSpan().SequenceEqual(one.Value.Data))
                            Fail("an open file has other bytes: " + one.Key);
                }
            }
            if (Wrong != null)
                return;
            Ends++;
            flash.At = long.MaxValue;
            if (!gone && random.Next(3) == 0)
            {
                long r = box[".end", 0];
                log.Add("end " + r);
                if (r < 0)
                    Fail("the end says " + r);
                if (tree.Values.Any(x => x.Changed))
                {
                    may.Clear();
                    may.Add(Now("end"));
                }
            }
            bool dies = !kinds.Contains('r') || random.Next(2) == 0;
            if (dies)
                flash = flash.Dead(random);
            log.Add(dies ? "-- the battery dies" : "-- the app ends");
            var found = Look(dies ? flash.Copy() : Again(flash), "the next start", out Moment which);
            if (found == null)
                return;
            if (!dies && kinds.Contains('l'))
                foreach (Moment m in may)
                foreach (var one in m.All.Values)
                {
                    if (!before_.TryGetValue(one.Id, out var list))
                        before_[one.Id] = list = new List<byte[]>();
                    if (!list.Contains(one.Data))
                        list.Add(one.Data);
                }
            Adopt(found, which);
            if (dies)
            {
                may.Clear();
                forgotten.Clear();
            }
            else if (kinds.Contains('l'))
                forgotten.AddRange(
                    may.SelectMany(x => x.All.Values)
                        .Where(x => !x.IsFolder)
                        .Select(x => ((long)x.Id, x.Data))
                        .Distinct()
                );
            may.Add(Now("found by the start"));
        }
    }

    // A copy that keeps what is waiting.
    static Flash Again(Flash f)
    {
        return f.Copy();
    }

    // The dictionary becomes what was found.
    void Adopt(SortedDictionary<string, byte[]> found, Moment which, bool keepOpen = false)
    {
        if (keepOpen)
        {
            foreach (var one in found)
                if (one.Value != null)
                    tree[one.Key].Data = one.Value;
                // WriteFile that fails leaves the folders that it made.
                else if (!tree.ContainsKey(one.Key))
                    tree[one.Key] = new Node { Id = which.All[one.Key].Id, IsFolder = true };
            return;
        }
        tree = new SortedDictionary<string, Node>(StringComparer.Ordinal);
        open = new Dictionary<long, Node>();
        foreach (var one in found)
            tree[one.Key] = new Node
            {
                Id = which.All[one.Key].Id,
                IsFolder = one.Value == null,
                Data = one.Value ?? new byte[0],
            };
    }

    void Goes(Flash dead)
    {
        try
        {
            var box = new Box(module, dead);
            var before = box.All();
            var b = new byte[9000];
            Array.Fill(b, (byte)77);
            if (before.ContainsKey("later"))
                return;
            if (box.Put("later", b) != 0)
                Fail("after the battery died, a new file does not work");
            var after = new Box(module, dead.Dead(random)).All();
            if (
                !after.Remove("later", out byte[] l)
                || !l.AsSpan().SequenceEqual(b)
                || after.Count != before.Count
                || after.Any(x =>
                    !before.TryGetValue(x.Key, out byte[] y)
                    || (y == null) != (x.Value == null)
                    || (y != null && !y.AsSpan().SequenceEqual(x.Value))
                )
            )
                Fail("after the battery died, a new file changes the others");
        }
        catch (WasmTrap e)
        {
            Fail("after the battery died, a new file traps: " + e.Message);
        }
    }
}
