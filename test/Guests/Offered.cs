// What a guest offers to C#: rust/src/offered.rs with what wit-bindgen makes of echo.wit, and offers.wat, which lies.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using PocketWasm;
using static Tests.Checks;

namespace Tests
{
#if !WASM_NO_GUEST_PLUGINS
    [GuestExports("")]
    public sealed partial class World
    {
        public partial string ShoutIt(string x);

        public partial int HowNow();
    }

    /// <summary>Gives back what it gets.</summary>
    [GuestExports("echo")]
    public sealed partial class Echo
    {
        public partial bool Bool(bool x);

        public partial byte U8(byte x);

        public partial sbyte S8(sbyte x);

        public partial ushort U16(ushort x);

        public partial short S16(short x);

        public partial uint U32(uint x);

        public partial int S32(int x);

        public partial ulong U64(ulong x);

        public partial long S64(long x);

        public partial float F32(float x);

        public partial double F64(double x);

        public partial string Text(string x);

        public partial byte[] Bytes(byte[] x);

        public partial Rarity Rarity(Rarity x);

        public partial Side Side(Side x);

        public partial int? Maybe(int? x);

        public partial string? MaybeText(string? x);

        public partial Point Point(Point x);

        public partial Price Price(Price x);

        public partial Thing Thing(Thing x);

        public partial Thing? MaybeThing(Thing? x);

        public partial Thing[] Things(Thing[] x);

        public partial List<string> Texts(List<string> x);

        public partial int[][] Lists(int[][] x);

        // More than 16 registers. Its parameters have the names that the generated code uses.
        public partial string Many(string a, long m, Thing r, bool to, string? all, double result);

        /// <summary>Adds up what it was told.</summary>
        public partial void Tell(string text);

        public partial int Told();

        /// <summary>Too much is an error.</summary>
        [GuestCanFail]
        public partial double Pay(double price);

        [GuestCanFail]
        public partial void Check(bool good);

        // This one stays in C#.
        public string Twice(string x) => Text(x) + Text(x);
    }

    // The same interface by its whole name, as a later game knows it: with a function that this plugin does not have.
    [GuestExports("guest:echo/echo")]
    public sealed partial class LaterEcho
    {
        [Guest("text")]
        public partial string Say(string x);

        [Guest("later")]
        public partial int FromTheNextGame(int x);
    }

    [GuestExports("liar:echo/wrong@1.0.0")]
    public sealed partial class Wrong
    {
        public partial int Number(int x);
    }

    static class Offered
    {
        static string Show(Thing? t)
        {
            return t is Thing x
                ? x.Tiny
                    + x.Name
                    + x.Large
                    + x.Rarity
                    + x.At?.X
                    + x.At?.Y
                    + (x.Note ?? "none")
                    + x.Path.Length
                    + x.IsOpen
                : "nothing";
        }

        public static void Good(byte[] file)
        {
            var kinds = new Kinds();
            Instance plugin = Compiled.Start(file, kinds);
            Exception? e = Fails(() => new LaterEcho(plugin));
            Is(
                e is WasmTrap trap && trap.Kind == TrapKind.Unlinkable && e.Message.Contains("guest:echo/echo#later"),
                "a plugin without a function: " + e
            );
            var later = new LaterEcho(plugin, canLack: true);
            Is(
                later.Has(nameof(later.Say)) && !later.Has(nameof(later.FromTheNextGame)) && !later.Has("Nobody"),
                "what it has"
            );
            Same(later.Say("still"), "still", "a function under another name");
            Is(Fails(() => later.FromTheNextGame(1)) is NotSupportedException, "a function that is not there");
            var echo = new Echo(plugin);

            Is(echo.Bool(true) && !echo.Bool(false), "bool");
            Same(echo.U8(255), (byte)255, "u8");
            Same(echo.S8(-128), (sbyte)-128, "s8");
            Same(echo.U16(65535), (ushort)65535, "u16");
            Same(echo.S16(-32768), (short)-32768, "s16");
            Same(echo.U32(uint.MaxValue), uint.MaxValue, "u32");
            Same(echo.S32(int.MinValue), int.MinValue, "s32");
            Same(echo.U64(ulong.MaxValue), ulong.MaxValue, "u64");
            Same(echo.S64(long.MinValue), long.MinValue, "s64");
            Same(echo.F32(1.25f), 1.25f, "f32");
            Same(echo.F64(0.1), 0.1, "f64");
            foreach (string text in new[] { "", "größter Schild 🛡", new string('x', 100000) })
                Same(echo.Text(text), text, "a text");
            Same(echo.Twice("ab"), "abab", "a method of C# in the same class");
            Same(string.Join(",", echo.Bytes(new byte[] { 0, 255, 7 })), "0,255,7", "bytes");
            Same(echo.Rarity(Tests.Rarity.VeryRare), Tests.Rarity.VeryRare, "an enum");
            Same(echo.Side(Tests.Side.Middle), Tests.Side.Middle, "an enum with values of its own");
            // One after another, because the registers are the same ones each time.
            Same(echo.Maybe(-1), -1, "an int?");
            Same(echo.Maybe(null), null!, "no int");
            Same(echo.MaybeText("a"), "a", "a string?");
            Same(echo.MaybeText(null), null!, "no string");
            Same(echo.Point(new Point { X = 3, Y = 4 }).Y, 4f, "a struct");
            Same(echo.Price(new Price { Gold = 9.5 }).Gold, 9.5, "a struct in one register");
            var full = new Thing
            {
                Tiny = 255,
                Name = "shield",
                Large = long.MinValue,
                Rarity = Tests.Rarity.Rare,
                At = new Point { X = 1.5f, Y = -2 },
                Path = new Point[3],
                IsOpen = true,
            };
            var other = new Thing
            {
                Name = "",
                Note = "",
                Path = new Point[0],
            };
            Same(Show(echo.Thing(full)), Show(full), "a struct with everything");
            Same(Show(echo.Thing(other)), Show(other), "a struct with little");
            Same(Show(echo.MaybeThing(full)), Show(full), "a struct?");
            Same(Show(echo.MaybeThing(null)), "nothing", "no struct");
            Thing[] things = echo.Things(new[] { full, other, full });
            Same(Show(things[0]) + Show(things[1]) + things.Length, Show(full) + Show(other) + 3, "a list of structs");
            Same(string.Join("|", echo.Texts(new List<string> { "a", "", "ü" })), "a||ü", "a list of texts");
            int[][] lists = echo.Lists(new[] { new int[0], new[] { 1, 2 }, new[] { 3 } });
            Same(lists[0].Length + "" + lists[1][1] + lists[2][0], "023", "lists in a list");
            Same(echo.Many("a", -5, full, true, null, 0.5), "a-5shield3truenone0.5", "more than 16 registers");
            echo.Tell("abc");
            echo.Tell("de");
            Same(echo.Told(), 5, "a function without a result");
            Same(echo.Pay(3), 97.0, "a result that can fail");
            Exception? failed = Fails(() => echo.Pay(1000));
            Is(failed is GuestFailed && failed.Message == "not enough gold: 97", "its error: " + failed);
            echo.Check(true);
            Is(Fails(() => echo.Check(false)) is GuestFailed, "an error without a value");
            Is(Fails(() => echo.Text(null!)) is InvalidOperationException, "null where the type has none");

            // The plugin gets its room back after each call.
            long before = plugin.Memory.Size;
            var large = new string('x', 100000);
            for (int i = 0; i < 300; i++)
                echo.Text(large);
            Is(plugin.Memory.Size - before < 2000000, "the plugin grew by " + (plugin.Memory.Size - before) + " bytes");
#if NET
            long had = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                echo.Point(new Point { X = i });
            Is(GC.GetAllocatedBytesForCurrentThread() - had < 10000, "garbage of a call with numbers");
#endif
        }

        public static void Lies(byte[] file)
        {
            Echo? echo = null;
            string said = "";
            long cost = 0;
            var imports = new Imports().Add("game", "again", "i:i", c =>
            {
                long fuel = c.Caller.Store.Fuel;
                if (c.Int(0) == 1)
                    said += echo!.U8(7);
                else
                    said += echo!.Text("inner").Length;
                cost = fuel - c.Caller.Store.Fuel;
                return 0;
            });
            Echo Start(int how)
            {
                var plugin = new Instance(
                    new Module(file),
                    imports,
                    new Store(new Limits { Fuel = 100000000, Bytes = 16 << 20 })
                );
                plugin.Call("how", how);
                return echo = new Echo(plugin, canLack: true, new GuestHost { MaxBytes = 1 << 20 });
            }

            Same(Start(0).Text("x"), "text", "an honest answer");
            var world = new World(new Instance(new Module(file), imports));
            Same(world.ShoutIt("x") + world.HowNow(), "text9", "functions that stand in the world itself");
            const string outside = "out of bounds";
            Traps(TrapKind.Trap, outside, () => Start(1).Text("x"), "a result outside");
            Traps(TrapKind.Trap, outside, () => Start(2).Text("x"), "a text outside");
            Traps(TrapKind.Limit, "bytes", () => Start(3).Text("x"), "a text without end");
            Traps(TrapKind.Trap, outside, () => Start(4).Text("x"), "room outside");
            Traps(TrapKind.Trap, "makes room", () => Start(5).Text("x"), "a call while it makes room");
            Traps(TrapKind.Trap, "unreachable", () => Start(6).Text("x"), "a trap when it gets its room back");
            Traps(TrapKind.Trap, "no such case", () => Start(0).Rarity(Tests.Rarity.Rare), "no such case");
            Traps(TrapKind.Trap, "no such case", () => Start(0).Maybe(1), "neither there nor not");
            Traps(TrapKind.Trap, "no such case", () => Start(0).Pay(1), "neither good nor bad");
            Traps(TrapKind.Limit, "bytes", () => Start(0).Lists(new int[0][]), "one list many times");
            Traps(TrapKind.Trap, "not in its memory", () => Start(1).Lists(new int[0][]), "a list outside");
            Same(Start(7).Text("outer") + said, "text7", "a call in a call");
            said = "";
            Start(8);
            Same(echo!.U8(1) + said, "9100000", "a call in a call, with a text of 100,000 bytes");
            Is(cost > 25000, "what C# reads while the guest runs costs fuel: " + cost);
            Exception? e = Fails(() => new Wrong(new Instance(new Module(file), imports), canLack: true));
            Is(
                e is WasmTrap t && t.Kind == TrapKind.Unlinkable && e.Message.Contains("l:i, not i:i"),
                "other registers than the game knows: " + e
            );
        }
    }
#endif
}
