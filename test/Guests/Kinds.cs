// A class with every type that can cross, for guests that give each value back. rust/src/lib.rs, c/kinds.c, script.js and script.lua use it.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WasmCore;

namespace Tests
{
    /// <summary>How rare a thing is.</summary>
    public enum Rarity
    {
        Common,
        Rare,
        VeryRare,
    }

    // Numbers that do not count from 0, and a second name for one.
    public enum Side
    {
        Left = -5,
        Right = 7,
        Links = Left,
        Middle = 70000,
    }

    [Guest]
    public partial struct Point
    {
        public float X,
            Y;
    }

    // One register, so it comes back as the result itself.
    [Guest]
    public partial struct Price
    {
        public double Gold;
    }

    /// <summary>A thing with everything in it.</summary>
    [Guest]
    public partial struct Thing
    {
        public byte Tiny;

        /// <summary>What players read.</summary>
        public string Name;
        public long Large;
        public Rarity Rarity { get; set; }
        public Point? At;
        public string? Note;
        public Point[] Path;
        public bool IsOpen;

        [GuestHidden]
        public string Secret;

        public string Label
        {
            [GuestHidden]
            get { return Name + "!"; }
        }
    }

    /// <summary>Somebody of the game.</summary>
    [Guest]
    public partial class Hero
    {
        public string Name { get; set; } = "";
        public int Hp { get; private set; } = 100;

        /// <summary>Takes some points.</summary>
        /// <param name="damage">is not in the files</param>
        public virtual int Hit(int damage)
        {
            return Hp -= damage;
        }

        public Hero Friend(Hero other)
        {
            return other.Hp > Hp ? other : this;
        }
    }

    [Guest]
    public sealed partial class Boss : Hero
    {
        public int Armour = 3;

        public override int Hit(int damage)
        {
            return base.Hit(damage / Armour);
        }
    }

    [Guest]
    public sealed partial class Item
    {
        public string Name = "sword";
    }

    /// <summary>Gives back what it gets.</summary>
    [Guest("kinds")]
    public sealed partial class Kinds
    {
        [GuestHidden]
        public readonly Dictionary<string, Hero> Heroes = new Dictionary<string, Hero>();

        [GuestHidden]
        public readonly List<string> Log = new List<string>();

        [GuestHidden]
        public readonly List<TaskCompletionSource<int?>> Asked = new List<TaskCompletionSource<int?>>();

        [GuestHidden]
        public readonly TaskCompletionSource<string> Text2 = new TaskCompletionSource<string>();

        [GuestHidden]
        public WeakReference? Made;

        [GuestHidden]
        public Func<int, string>? Back;

        [GuestHidden]
        public Action? Paying;

        public string Back2(int n, string[] x) => Back!(n);

        public double Gold { get; set; } = 100;
        public int Count { get; private set; }
        public Rarity Best = Tests.Rarity.VeryRare;

        public bool Bool(bool x) => x;

        public byte U8(byte x) => x;

        public sbyte S8(sbyte x) => x;

        public ushort U16(ushort x) => x;

        public short S16(short x) => x;

        public uint U32(uint x) => x;

        public int S32(int x) => x;

        public ulong U64(ulong x) => x;

        public long S64(long x) => x;

        public float F32(float x) => x;

        public double F64(double x) => x;

        public string Text(string x) => x;

        public byte[] Bytes(byte[] x) => x;

        public Rarity Rarity(Rarity x) => x;

        public Side Side(Side x) => x;

        public int? Maybe(int? x) => x;

        public string? MaybeText(string? x) => x;

        public Point Point(Point x) => x;

        public Price Price(Price x) => x;

        public Thing Thing(Thing x) => x;

        public Thing? MaybeThing(Thing? x) => x;

        public Thing[] Things(Thing[] x) => x;

        public List<string> Texts(List<string> x) => x;

        public int[][] Lists(int[][] x) => x;

        public string?[] Holes(string?[] x) => x;

        public Rarity[] Rarities(Rarity[] x) => x;

        public Side[] Sides(Side[] x) => x;

        public void Say(string text)
        {
            Log.Add(text);
        }

        // More than 16 registers, so the guest gives a place.
        public string Many(string a, long b, Thing c, bool d, string? e, double f)
        {
            return a
                + b
                + c.Name
                + c.Path.Length
                + d
                + e
                + f.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // As many registers as a call may have, and one more.
        public string Sixteen(string a, string b, string c, string d, string e, string f, string g, string h) =>
            a + b + c + d + e + f + g + h;

        public string Seventeen(
            string a,
            string b,
            string c,
            string d,
            string e,
            string f,
            string g,
            string h,
            bool i
        ) => a + b + c + d + e + f + g + h + i;

        // What C# gets, and not only what comes back.
        public string Sided(Side x) => x + " " + (int)x;

        // An answer that is longer than its call.
        public string Letters(int count) => new string('x', Math.Max(0, Math.Min(count, 300000)));

        [GuestCanFail]
        public double Pay(double price)
        {
            Paying?.Invoke();
            if (!(price >= 0 && price <= Gold))
                throw new InvalidOperationException("not enough gold: " + Gold);
            return Gold -= price;
        }

        [GuestCanFail]
        public void Check(bool good)
        {
            if (!good)
                throw new ArgumentException("not good");
        }

        public int Broken()
        {
            throw new InvalidOperationException("broken");
        }

        public string Nothing() => null!;

        public Hero? Find(string name) => Heroes.TryGetValue(name, out Hero? hero) ? hero : null;

        public Hero Make(string name)
        {
            Count++;
            var hero = new Hero { Name = name };
            Made = new WeakReference(hero);
            return hero;
        }

        public Hero[] All() => Heroes.Values.ToArray();

        public Item Sword { get; } = new Item();

        public string Use(Item item) => "used " + item.Name;

        public int Strength(Hero[] team, Hero? last) => team.Sum(h => h.Hp) + (last == null ? 0 : last.Hp);

        public Task<int?> Ask(string text, string[] buttons)
        {
            Log.Add(text + ": " + string.Join("/", buttons));
            var t = new TaskCompletionSource<int?>();
            Asked.Add(t);
            return t.Task;
        }

        public Task<string> Load(string name) =>
            name == "now" ? Task.FromResult("page " + name)
            : name == "bad" ? Task.FromException<string>(new InvalidOperationException("no such page"))
            : Text2.Task;

#if UNITY_WEBGL
        // Task.Delay needs a thread, and a page has none: it never ends there. So the frame looks at the clock.
        static readonly List<(DateTime, TaskCompletionSource<int>)> waits =
            new List<(DateTime, TaskCompletionSource<int>)>();
#endif

        static Task Delay(int milliseconds)
        {
#if UNITY_WEBGL
            var t = new TaskCompletionSource<int>();
            waits.Add((DateTime.UtcNow.AddMilliseconds(milliseconds), t));
            return t.Task;
#else
            return Task.Delay(milliseconds);
#endif
        }

        /// <summary>The time until the next frame. A page does not sleep.</summary>
        internal static void Frame()
        {
            DateTime from = DateTime.UtcNow;
            do System.Threading.Thread.Sleep(1);
            while (DateTime.UtcNow < from.AddMilliseconds(1));
            Due();
        }

        /// <summary>In a page: ends what waited long enough.</summary>
        internal static void Due()
        {
#if UNITY_WEBGL
            foreach ((DateTime when, TaskCompletionSource<int> one) in waits.ToArray())
                if (when <= DateTime.UtcNow && waits.Remove((when, one)))
                    one.SetResult(0);
#endif
        }

        [GuestCanFail]
        public async Task<string> Get(string name)
        {
            await Delay(20);
            return name == "bad" ? throw new InvalidOperationException("no such file") : "file " + name;
        }

        // An answer that comes later and is one register.
        public async Task<int> Soon(int x)
        {
            await Delay(5);
            return x;
        }

        public ValueTask Later() => new ValueTask(Task.CompletedTask);

        public string Optional(string a, int b = 5, string? c = "none", Rarity d = Tests.Rarity.Rare, float e = 1.5f) =>
            a + b + (c ?? "-") + d + e.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Whatever a script has. Compiled guests do not see it.</summary>
        public object? Any(object? x) => x;

        // How many there were, and then themselves.
        public object[] Rest(string first, params object[] more)
        {
            var all = new List<object> { first + more.Length };
            all.AddRange(more);
            return all.ToArray();
        }

        /// <summary>A list, for once not of all arguments.</summary>
        public int Size(object[] list, object? other = null) => list.Length + (other == null ? 0 : 100);
    }
}
