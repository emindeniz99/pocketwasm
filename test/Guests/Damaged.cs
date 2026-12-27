// An engine that sends bytes which are no values, or values that lie about their size: liar.wat. Each ends in an error for the script or in a WasmTrap, and C# makes nothing large for it.
using System;
using System.Collections.Generic;
using WasmCore;
using WasmCore.Generated;
using static Tests.Checks;

namespace Tests
{
    static class Damaged
    {
        static void Int(List<byte> to, int x)
        {
            for (int i = 0; i < 4; i++)
                to.Add((byte)(x >> i * 8));
        }

        static readonly string[] Texts =
        {
            "",
            "a",
            "name",
            "tiny",
            "large",
            "rarity",
            "rare",
            "at",
            "x",
            "y",
            "path",
            "isOpen",
            "left",
            "Ada",
            "größter",
        };

        static void Text(Random r, List<byte> to)
        {
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(Texts[r.Next(Texts.Length)]);
            to.Add(6);
            Int(to, bytes.Length);
            to.AddRange(bytes);
        }

        // Something that an engine could send.
        static void Value(Random r, List<byte> to, int deep)
        {
            int kind = r.Next(deep > 4 ? 7 : 12);
            switch (kind)
            {
                case 3:
                    to.Add(3);
                    Int(to, r.Next(3) == 0 ? r.Next(-3, 300) : r.Next());
                    break;
                case 4:
                case 5:
                    to.Add((byte)kind);
                    Int(to, r.Next(2) == 0 ? 0 : r.Next());
                    Int(to, r.Next(3) == 0 ? 0x7FF00000 : r.Next());
                    break;
                case 6:
                case 7:
                    Text(r, to);
                    break;
                case 8:
                case 10:
                    int count = r.Next(5);
                    to.Add(8);
                    Int(to, count);
                    while (count-- > 0)
                        Value(r, to, deep + 1);
                    break;
                case 9:
                    int fields = r.Next(9);
                    to.Add(9);
                    Int(to, fields);
                    while (fields-- > 0)
                    {
                        Text(r, to);
                        Value(r, to, deep + 1);
                    }
                    break;
                case 11:
                    to.Add(11);
                    Int(to, r.Next(-1, 6));
                    break;
                default:
                    to.Add((byte)kind);
                    break;
            }
        }

        public static void All(byte[] file, int count)
        {
            var kinds = new Kinds();
            kinds.Heroes.Add("Ada", new Hero { Name = "Ada" });
            var scripts = new ScriptHost { MostBytes = 1 << 20, MostObjects = 50 }.Give(kinds);
            scripts.Failed += e => { };
            var engine = new Instance(new WasmCore.Module(file), scripts.AddTo(new Imports()));
            scripts.First(engine);
            Function send = engine.Function("send");
            int members = ((IGuest)kinds).Type.Text.Split('\n').Length;
            var r = new Random(7);
            int good = 0,
                errors = 0,
                traps = 0;
            long most = 0;
            for (int i = 0; i < count; i++)
            {
                var bytes = new List<byte>();
                for (int n = r.Next(1, 7); n > 0; n--)
                    Value(r, bytes, 0);
                for (int n = r.Next(3); n > 0 && bytes.Count > 1; n--)
                    if (r.Next(3) > 0)
                        bytes[r.Next(bytes.Count)] = (byte)r.Next(256);
                    else
                        bytes.RemoveAt(r.Next(bytes.Count));
                engine.Memory.Write(2048, bytes.ToArray());
                long before = Allocated();
                Exception e = Fails(() =>
                {
                    long size = send.Call(
                        r.Next(0, 5) == 0 ? r.Next(-1, 6) : 1,
                        r.Next(-1, members),
                        2048,
                        bytes.Count,
                        200000
                    );
                    if (engine.Memory[2048] == 0)
                        good++;
                    else
                        errors++;
                });
                most = Math.Max(most, Allocated() - before);
                if (e is WasmTrap trap && trap.Kind != TrapKind.Engine)
                    traps++;
                else if (e != null)
                    Is(false, "damaged bytes, number " + i + ": " + e);
            }
            Is(
                good > count / 50 && errors > count / 10 && traps > count / 100,
                "of each kind some: " + good + " good, " + errors + " errors, " + traps + " traps"
            );
            Is(most < 3 << 20, "C# made " + most + " bytes for one call");
            // Members that wait stay in the list; nobody answers them.
            Is(scripts.Objects <= scripts.MostObjects * 5 / 4, "objects");

            // A text whose length is below zero, for a member that takes one.
            string[] lines = ((IGuest)kinds).Type.Text.Split('\n');
            foreach (int size in new[] { -1, -5, int.MinValue, 100 })
            {
                var bytes = new List<byte> { 6 };
                Int(bytes, size);
                bytes.AddRange(new byte[20]);
                engine.Memory.Write(2048, bytes.ToArray());
                Traps(
                    TrapKind.Trap,
                    "values that are none",
                    () => send.Call(1, Array.IndexOf(lines, "m text") - 1, 2048, bytes.Count, 1000),
                    "a text of " + size + " bytes"
                );
            }

            // As the answer of a script, with a length in front.
            foreach (int length in new[] { -1, 0, 1, int.MaxValue, 200000, 5 })
                for (int i = 0; i < 300; i++)
                {
                    var bytes = new List<byte>();
                    Int(bytes, length);
                    bytes.Add((byte)(i < 200 ? 0 : r.Next(5)));
                    Value(r, bytes, 0);
                    if (length == 5)
                    {
                        int size = bytes.Count - 4;
                        bytes[0] = (byte)size;
                        bytes[1] = (byte)(size >> 8);
                    }
                    engine.Memory.Write(2048, bytes.ToArray());
                    engine.Call("set", 2048, 1024);
                    Exception e = Fails(() => scripts.Call("f"));
                    if (e != null && !(e is ScriptError))
                    {
                        Is(false, "a damaged answer: " + e);
                        return;
                    }
                    if (e is ScriptError && e.InnerException is WasmTrap)
                    {
                        // Nothing runs after a trap without Remember: a new one.
                        kinds = new Kinds();
                        scripts = new ScriptHost { MostBytes = 1 << 20 }.Give(kinds);
                        engine = new Instance(engine.Module, scripts.AddTo(new Imports()));
                        scripts.First(engine);
                    }
                }
            foreach (int place in new[] { -1, 262144, int.MinValue })
            {
                scripts = new ScriptHost().Give(new Kinds());
                engine = new Instance(engine.Module, scripts.AddTo(new Imports()));
                scripts.First(engine);
                engine.Call("set", place, 1024);
                Is(Fails(() => scripts.Run("")) is ScriptError, "an answer at " + place);
                scripts = new ScriptHost().Give(new Kinds());
                engine = new Instance(engine.Module, scripts.AddTo(new Imports()));
                scripts.First(engine);
                engine.Call("set", 0, place);
                Is(Fails(() => scripts.Run("")) is ScriptError, "room at " + place);
                Traps(
                    TrapKind.Trap,
                    "out of bounds",
                    () => engine.Call("send", 1, 0, place, 10, 100),
                    "a call from " + place
                );
                Traps(TrapKind.Trap, "out of bounds", () => engine.Call("answer", place), "an answer to " + place);
            }
            Traps(TrapKind.Limit, "bytes", () => engine.Call("send", 1, 0, 0, -1, 100), "a call with too much");

            // The game catches that a script inside of a script was stopped. The outer one cannot go on either, although its engine would give an answer.
            kinds = new Kinds();
            var twice = new ScriptHost().Give(kinds);
            engine = new Instance(engine.Module, twice.AddTo(new Imports()));
            twice.First(engine);
            engine.Memory.Write(2048, new byte[] { 3, 1, 0, 0, 0, 8, 0, 0, 0, 0 });
            engine.Memory.Write(4096, new byte[] { 2, 0, 0, 0, 0, 0 });
            engine.Call("set", 4096, 8192);
            engine.Call("use", Array.IndexOf(((IGuest)kinds).Type.Text.Split('\n'), "m back2") - 1);
            kinds.Back = n =>
            {
                Is(Fails(() => twice.Call("f")) is WasmTrap, "a trap inside of a script");
                return "went on";
            };
            Is(
                Fails(() => twice.Run("")) is ScriptError stopped && stopped.Message.Contains("unreachable"),
                "a script goes on behind a trap"
            );
            Is(Fails(() => twice.Run("")) is InvalidOperationException, "a script after that");
            // What scripts begin with cannot be dropped, and dropping nobody does nothing.
            foreach (int number in new[] { 1, 0, -1, 99, int.MaxValue })
                engine.Call("drop", number, 1);
            Same(scripts.Objects, 1, "what scripts begin with");
        }

        static long Allocated()
        {
            // Mono does not count.
            return Environment.Version.Major >= 5 ? GC.GetAllocatedBytesForCurrentThread() : 0;
        }
    }
}
