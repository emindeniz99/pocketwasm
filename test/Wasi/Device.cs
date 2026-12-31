// The files of a program on a device that this test plays: it is full from some change on, or the game ends there, or the battery dies and the disk has any part of what nobody flushed. The next start has to find what was there before the call or after it, whole, and to work on.
// The file system asks and says through cut.h, so what goes to the disk is what goes there in a game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;

static partial class Program
{
    // The file system with cut.h in it.
    static Module cut;

    sealed class Device
    {
        const int Write = 11,
            Size = 12;

        public readonly App App;
        public readonly string Folder;

        // What is on the disk for sure, and what was written since, for each of the three files.
        readonly List<byte>[] sure = { new List<byte>(), new List<byte>(), new List<byte>() };
        readonly List<(long At, byte[] Bytes)>[] later =
        {
            new List<(long, byte[])>(),
            new List<(long, byte[])>(),
            new List<(long, byte[])>(),
        };

        // So many changes are done, and what the next ones get, and how many: 1 to 5 as in cut.h.
        public int Left = int.MaxValue,
            Answer = 1,
            Many = int.MaxValue,
            Changes;

        // Asked after each change.
        public Action Changed;

        // before: the app of this device was killed, and what it wrote and nobody flushed is still on its way to the disk.
        public Device(string folder, long most = 64 << 20, Limits limits = null, Device before = null)
        {
            Folder = folder;
            for (int i = 0; i < 3; i++)
                if (before != null)
                {
                    sure[i].AddRange(before.sure[i]);
                    later[i].AddRange(before.later[i]);
                }
                else if (File.Exists(Path(i)))
                    sure[i].AddRange(Raw.Read(Path(i)));
            App = new App(
                new Services
                {
                    Files = cut,
                    Folder = folder,
                    MaxBytes = most,
                    Read = n =>
                    {
                        if (Left-- > 0 || Many < int.MaxValue && Many-- <= 0)
                            return new byte[0];
                        int now = Answer;
                        if (now == 2)
                            Answer = 3;
                        return new byte[now];
                    },
                    Write = (stream, b) => Say(b),
                },
                limits
            );
        }

        string Path(int i)
        {
            return System.IO.Path.Combine(Folder, "files." + i);
        }

        void Say(byte[] b)
        {
            int what = (int)BitConverter.ToInt64(b, 0),
                a = (int)BitConverter.ToInt64(b, 8);
            long at = BitConverter.ToInt64(b, 16);
            if (a > 2 || what == Size && at == -1)
                return;
            if (what == 99)
            {
                later[a].Clear();
                return;
            }
            Changes++;
            if (what == Size && at >= 0)
                later[a].Add((at, null));
            else if (what == Size)
            {
                sure[a] = new List<byte>(Raw.Read(Path(a)));
                later[a].Clear();
            }
            else
                later[a].Add((at, Raw.Read(Path(a)).Skip((int)at).Take((int)BitConverter.ToInt64(b, 24)).ToArray()));
            Changed?.Invoke();
        }

        // What the disk may have: random null, the game ends and the system writes all that it has; otherwise the battery dies, and any of the last writes are there, one of them in part.
        public string After(Random random)
        {
            string r = New();
            for (int i = 0; i < 3; i++)
            {
                var b = new List<byte>(sure[i]);
                foreach (var (at, bytes) in later[i])
                {
                    if (random != null && random.Next(3) == 0)
                        continue;
                    if (bytes == null)
                    {
                        if (at < b.Count)
                            b.RemoveRange((int)at, b.Count - (int)at);
                        continue;
                    }
                    int from = 0,
                        to = bytes.Length;
                    // A disk writes whole sectors.
                    if (random != null && random.Next(3) == 0)
                        from = random.Next(to / 512 + 1) * 512;
                    if (random != null && random.Next(3) == 0)
                        to = Math.Max(from, random.Next(to / 512 + 1) * 512);
                    while (b.Count < at + to)
                        b.Add(0);
                    for (int k = from; k < to; k++)
                        b[(int)at + k] = bytes[k];
                }
                File.WriteAllBytes(System.IO.Path.Combine(r, "files." + i), b.ToArray());
            }
            return r;
        }
    }

    static string State(Services s)
    {
        var r = new StringBuilder();
        foreach (string name in Sorted(s))
        {
            byte[] b = s.ReadFile(name);
            r.Append(name).Append('=').Append(b.Length).Append(':').Append(Sum(b, b.Length)).Append("; ");
        }
        return r.ToString();
    }

    // What the next start finds, and whether it works on.
    static string Next(string folder)
    {
        var s = new Services { Files = system, Folder = folder };
        try
        {
            string r = State(s);
            var b = new byte[9000];
            for (int i = 0; i < b.Length; i++)
                b[i] = (byte)(i * 3);
            s.WriteFile("later/z", b);
            s.Close();
            string then = State(s);
            s.Close();
            // A game that ended is no damage.
            if (Disk(folder).Contains("damaged"))
                return "damaged: " + Disk(folder);
            string z = "later/z=9000:" + Sum(b, b.Length) + "; ";
            return then.Replace(z, "") == r && then.Contains(z) ? r : "does not work on: " + r + " then " + then;
        }
        catch (Exception e) when (e is IOException || e is WasmTrap)
        {
            return e.GetType().Name + " " + e.Message;
        }
    }

    // What a program or the game does with files, in calls. Each gives what it says, less than 0 when it did not work.
    static List<Func<App, long>> Calls(Random random)
    {
        string[] names = { "a", "b", "c", "d/a", "d/b" };
        string one = names[random.Next(5)],
            two = names[random.Next(5)];
        int size = random.Next(3) == 0 ? random.Next(40000) : random.Next(5000),
            what = random.Next(9),
            at = random.Next(12000);
        var bytes = new byte[size];
        random.NextBytes(bytes);
        var r = new List<Func<App, long>>();
        void Put(int from, int length, string name, int how, int cut)
        {
            long f = 0;
            r.Add(a => f = a.Open(name, how));
            for (int k = 0; k < length; k += 10000)
            {
                int k_ = k;
                r.Add(a =>
                {
                    if (f < 0)
                        return f;
                    int n = Math.Min(10000, length - k_);
                    a.Instance.Memory.Write(1000, bytes.AsSpan(k_, n));
                    return a["move", f, 1000, n, 1, from + k_];
                });
            }
            if (cut >= 0)
                r.Add(a => f < 0 ? f : a["size", f, cut]);
            r.Add(a => f < 0 ? f : a["close", f, -1]);
        }
        switch (what)
        {
            case 0:
            case 1:
                r.Add(a =>
                {
                    try
                    {
                        a.Services.WriteFile(one, bytes);
                        return 0;
                    }
                    catch (Exception e) when (e is IOException || e is ArgumentException)
                    {
                        return -1;
                    }
                });
                break;
            case 2:
                r.Add(a => a.Change(0, one));
                break;
            case 3:
                r.Add(a => a.Change(3, one, two));
                break;
            // As a program saves: a new file, then the name of the old one.
            case 4:
            case 5:
                Put(0, size, "new", Create | Empty | Writes, -1);
                r.Add(a => a.Change(3, "new", one));
                break;
            // Emptied and written anew.
            case 6:
                Put(0, size, one, Create | Empty | Writes, -1);
                break;
            // Behind its end, and another length.
            case 7:
                Put(at, size, "new", Create | Empty | Writes, random.Next(2) == 0 ? random.Next(50000) : -1);
                break;
            default:
                r.Add(a => a.Change(1, "d"));
                break;
        }
        return r;
    }

    // Two things in a row: the game is killed, the battery dies, the disk refuses to say that it has something, or forgets it then, or is full; and once more. Then the battery dies.
    static void Twice(int seed, int rounds)
    {
        var random = new Random(seed);
        string[] kinds = { "killed", "battery", "refused", "forgotten", "full" };
        int bad = 0,
            looks = 0;
        var seen = new HashSet<string>();
        for (int round = 0; round < rounds; round++)
        {
            var device = new Device(New());
            string trail = "";
            void Run(HashSet<string> to)
            {
                foreach (var call in Calls(new Random(random.Next())))
                {
                    call(device.App).ToString();
                    to?.Add(State(device.App.Services));
                }
            }
            for (int i = 0; i < 4; i++)
                Run(null);
            device.App.Services.Flush();
            // What the next start may find: what was there when all was on the disk for the last time, and each state since.
            var may = new HashSet<string> { State(device.App.Services) };
            void Flushed()
            {
                try
                {
                    device.App.Services.Flush();
                    may.Clear();
                    trail += " flushed";
                }
                catch (IOException)
                {
                    trail += " not flushed";
                }
                may.Add(State(device.App.Services));
            }
            void Look(string found, string when)
            {
                looks++;
                if (!may.Contains(found) && bad++ < 5)
                    Check(
                        false,
                        "round "
                            + round
                            + ":"
                            + trail
                            + when
                            + " finds "
                            + found
                            + " and not "
                            + string.Join(" or ", may)
                    );
            }
            for (int e = 0; e < 2; e++)
            {
                int kind = e == 0 ? round % 5 : round / 5 % 5,
                    of = random.Next();
                trail += ", " + kinds[kind];
                if (kind < 2)
                {
                    // Only in the memory is what an error left there.
                    if (State(device.App.Services) != Next(device.After(null)))
                        Flushed();
                    var whole = new Device(device.After(null));
                    foreach (var call in Calls(new Random(of)))
                    {
                        call(whole.App).ToString();
                        may.Add(State(whole.App.Services));
                    }
                    whole.App.Services.Close();
                }
                device.Left = random.Next(16);
                device.Many = kind < 2 ? int.MaxValue : random.Next(1, 4);
                device.Answer =
                    kind < 2 ? random.Next(2, 4)
                    : kind < 4 ? kind + 2
                    : 1;
                foreach (var call in Calls(new Random(of)))
                {
                    call(device.App).ToString();
                    if (kind < 2 && device.Left < 0)
                        break;
                    may.Add(State(device.App.Services));
                }
                bool hit = device.Left < 0;
                device.Left = int.MaxValue;
                if (kind >= 2)
                {
                    if (hit)
                        seen.Add(kinds[kind] + e);
                    if (random.Next(2) == 0)
                        Run(may);
                    if (random.Next(3) == 0)
                        Flushed();
                    continue;
                }
                seen.Add(kinds[kind] + e);
                Device was = device;
                device = kind == 0 ? new Device(device.After(null), before: device) : new Device(device.After(random));
                was.App.Services.Close();
                string found = State(device.App.Services);
                Look(found, " the next start");
                if (kind == 1)
                    may.Clear();
                may.Add(found);
                if (random.Next(2) == 0)
                    Run(may);
                if (random.Next(3) == 0)
                    Flushed();
            }
            for (int i = 0; i < 3; i++)
                Look(Next(device.After(random)), " and after the battery died the next start");
            Flushed();
            Look(Next(device.After(random)), " and after a flush the next start");
            device.App.Services.Close();
            Clear();
        }
        Same(seen.Count, 10, "each of them, first and second");
        Check(bad == 0, bad + " of " + looks + " starts after two things in a row are wrong");
        Console.WriteLine(rounds + " times two things in a row, " + looks + " starts");
    }

    static void Cuts(int seed, int rounds)
    {
        var random = new Random(seed);
        string now = New();
        int ends = 0,
            dead = 0,
            full = 0,
            fuel = 0,
            bad = 0;
        void Wrong_(string what)
        {
            if (bad++ < 5)
                Check(false, what);
        }
        string Copy(string from)
        {
            string r = New();
            foreach (string f in Directory.GetFiles(from))
                File.Copy(f, Path.Combine(r, Path.GetFileName(f)));
            return r;
        }
        for (int round = 0; round < rounds; round++)
        {
            int of = random.Next();
            var calls = Calls(new Random(of));
            // The game or the battery ends at each change.
            var device = new Device(now = Copy(now));
            string kept = State(device.App.Services);
            for (int i = 0; i < calls.Count; i++)
            {
                var found = new List<string>();
                device.Changed = () =>
                {
                    found.Add(Next(device.After(null)));
                    found.Add(Next(device.After(random)));
                    ends += 2;
                };
                long said = calls[i](device.App);
                device.Changed = null;
                string is_ = State(device.App.Services);
                foreach (string one in found)
                    if (one != kept && one != is_)
                        Wrong_(
                            "round "
                                + round
                                + ", call "
                                + i
                                + " of "
                                + calls.Count
                                + " which says "
                                + said
                                + ": the next start finds "
                                + one
                                + " and not "
                                + kept
                                + " or "
                                + is_
                        );
                // What is on the disk when the call ends: all of it, when it is one that keeps.
                string next = Next(device.After(random));
                if (next != kept && next != is_)
                    Wrong_("round " + round + ", after call " + i + ": " + next + " and not " + kept + " or " + is_);
                if (i == calls.Count - 1 && next != is_)
                    Wrong_("round " + round + ", after the last call: " + next + " and not " + is_);
                kept = next;
            }
            string after = State(device.App.Services);
            device.App.Services.Close();
            // The same with a device that is full or gone from some change on, and with few steps.
            string start = null;
            for (int kind = 1; kind <= 3; kind++)
            for (int k = 0; k < 40; k++)
            {
                calls = Calls(new Random(of));
                var limits = new Limits();
                var other = new Device(Copy(now), 64 << 20, limits);
                // now has the end of this round: go back by playing on it is not possible, so each kind plays the round once more on top of it.
                start = State(other.App.Services);
                if (kind < 3)
                {
                    other.Left = k;
                    other.Answer = kind;
                }
                else
                    limits.Fuel = 3000 + k * 16000;
                bool stopped = false;
                string is_ = start,
                    was = start;
                var may = new HashSet<string> { start };
                foreach (var call in calls)
                {
                    long said = 0;
                    try
                    {
                        said = call(other.App);
                    }
                    catch (WasmTrap)
                    {
                        stopped = true;
                    }
                    stopped |= kind < 3 && other.Left < 0;
                    if (stopped)
                        break;
                    was = is_;
                    may.Add(is_ = State(other.App.Services));
                }
                if (!stopped)
                    break;
                limits.Fuel = 10000000000;
                if (kind == 2)
                {
                    dead++;
                    // Its state is the disk's; the end of the call that was cut may be there too.
                    calls = Calls(new Random(of));
                    var whole = new Device(Copy(now));
                    foreach (var call in calls)
                    {
                        call(whole.App).ToString();
                        may.Add(State(whole.App.Services));
                    }
                    whole.App.Services.Close();
                    string next = Next(other.After(null));
                    if (!may.Contains(next))
                        Wrong_(
                            "round " + round + ", gone at " + k + ": " + next + " and not " + string.Join(" or ", may)
                        );
                    continue;
                }
                if (kind == 1)
                    full++;
                else
                    fuel++;
                // The game goes on, there is room again, and the disk has what it says.
                other.Left = int.MaxValue;
                string live = State(other.App.Services);
                try
                {
                    other.App.Services.Flush();
                    if (State(other.App.Services) != live)
                        Wrong_("round " + round + ", kind " + kind + " at " + k + ": Flush changes " + live);
                    string next = Next(other.After(random));
                    if (next != live)
                        Wrong_(
                            "round "
                                + round
                                + ", kind "
                                + kind
                                + " at "
                                + k
                                + ": the disk has "
                                + next
                                + " and not "
                                + live
                        );
                    if (calls.Count == 1 && live != is_ && live != after)
                        Wrong_(
                            "round "
                                + round
                                + ", kind "
                                + kind
                                + " at "
                                + k
                                + ": half a change: "
                                + live
                                + " and not "
                                + is_
                                + " or "
                                + after
                        );
                    other.App.Services.Close();
                }
                catch (Exception e) when (e is IOException || e is WasmTrap)
                {
                    Wrong_("round " + round + ", kind " + kind + " at " + k + ": " + e.Message);
                }
            }
            Clear(now);
        }
        Check(
            ends > rounds * 4 && dead > rounds && full > rounds && fuel > rounds / 2,
            "cuts: " + ends + " " + dead + " " + full + " " + fuel
        );
        Check(bad == 0, bad + " cuts are wrong");
        Console.WriteLine(
            rounds
                + " rounds: the game or the battery ended "
                + ends
                + " times, the device was gone "
                + dead
                + ", full "
                + full
                + ", the steps ended "
                + fuel
        );
    }
}
