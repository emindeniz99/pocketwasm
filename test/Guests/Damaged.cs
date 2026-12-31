// An engine that sends bytes which are no values, or values that lie about their size: liar.wat. Each ends in an error for the script or in a WasmTrap, and C# makes nothing large for it.
using System;
using System.Collections.Generic;
using PocketWasm;
using PocketWasm.Generated;
using static Tests.Checks;

namespace Tests
{
    static class Damaged
    {
#if !WASM_NO_GUEST_PLUGINS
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
            var scripts = new ScriptHost { MaxBytes = 1 << 20, MaxObjects = 50 }.Add(kinds);
            scripts.Failed += e => { };
            var engine = new Instance(new PocketWasm.Module(file), scripts.AddTo(new Imports()));
            scripts.Start(engine);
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
            Is(scripts.Objects <= scripts.MaxObjects * 5 / 4, "objects");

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
                        // Nothing runs after a trap without Checkpoint: a new one.
                        kinds = new Kinds();
                        scripts = new ScriptHost { MaxBytes = 1 << 20 }.Add(kinds);
                        engine = new Instance(engine.Module, scripts.AddTo(new Imports()));
                        scripts.Start(engine);
                    }
                }
            foreach (int place in new[] { -1, 262144, int.MinValue })
            {
                scripts = new ScriptHost().Add(new Kinds());
                engine = new Instance(engine.Module, scripts.AddTo(new Imports()));
                scripts.Start(engine);
                engine.Call("set", place, 1024);
                Is(Fails(() => scripts.Run("")) is ScriptError, "an answer at " + place);
                scripts = new ScriptHost().Add(new Kinds());
                engine = new Instance(engine.Module, scripts.AddTo(new Imports()));
                scripts.Start(engine);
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
            var twice = new ScriptHost().Add(kinds);
            engine = new Instance(engine.Module, twice.AddTo(new Imports()));
            twice.Start(engine);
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
            Is(Fails(() => twice.Run("")) is ScriptError, "a script after that");
            // What scripts begin with cannot be dropped, and dropping nobody does nothing.
            foreach (int number in new[] { 1, 0, -1, 99, int.MaxValue })
                engine.Call("drop", number, 1);
            Same(scripts.Objects, 1, "what scripts begin with");
        }
#endif

        // A stop takes back all that an engine changed since Checkpoint, each time, and the store has the room again.
        public static void Changes(byte[] file)
        {
            ScriptHost scripts = new ScriptHost().Add(new Kinds());
            var store = new Store(new Limits { Fuel = 100000, Bytes = 1 << 20 });
            scripts.Start(new Instance(new PocketWasm.Module(file), scripts.AddTo(new Imports()), store));
            string run(string script)
            {
                try
                {
                    return scripts.Run(script) + "";
                }
                catch (ScriptError e)
                {
                    return e.Message.Split(':')[0];
                }
            }
            Same(run(""), "20100", "an engine that changes, its start");
            scripts.Checkpoint();
            long used = store.BytesUsed;
            for (int i = 0; i < 50; i++)
            {
                Same(run(new string('x', 200)), "the script was stopped", "an engine that changes, stop " + i);
                // Once more at once: the first one has not changed what the engine goes back to.
                run(new string('x', 200));
                Same(store.BytesUsed, used, "the room of an engine that changes, stop " + i);
                Same(run(""), "130501", "an engine that changes, back after stop " + i);
                Same(run(""), "240902", "an engine that changes, on after stop " + i);
            }
        }

#if !WASM_NO_GUEST_PLUGINS
        // An engine whose functions have other types than those of guest.h: each export stands for each other one in turn.
        public static void Shapes(byte[] liar, byte[] mute)
        {
            string[] names =
                {
                    "guest_start",
                    "guest_room",
                    "guest_run",
                    "guest_call",
                    "guest_done",
                    "guest_collect",
                    "guest_forget",
                    "drop",
                },
                shapes =  { "iii:i", "i:i", "ii:i", "ii:i", "iii:", ":", ":i", "ii:" };
            int refused = 0;
            for (int i = 0; i < 7; i++)
            for (int k = 0; k < 8; k++)
            for (int uses = 0; uses < 2; uses++)
            {
                // StartRestored does not start. Start asks an engine that has room for bytes already whether it has started.
                if (uses > 0 && names[i] == "guest_start")
                    continue;
                byte[] file = (byte[])liar.Clone();
                file[After(file, names[i])] = liar[After(liar, names[k])];
                var scripts = new ScriptHost().Add(new Kinds());
                var engine = new Instance(new PocketWasm.Module(file), scripts.AddTo(new Imports()));
                engine.Call("sum", uses > 0 ? BitConverter.ToInt32(scripts.Beginning(), 0) : 0);
                engine.Call("set", 4096, 8192);
                engine.Memory.Write(4096, new byte[] { 2, 0, 0, 0, 0, 0 });
                Action begin = () => scripts.Start(engine);
                if (uses > 0)
                    begin = () => scripts.StartRestored(engine);
                string what = names[k] + " as " + names[i];
                if (shapes[i] == shapes[k])
                {
                    begin();
                    Same(scripts.Run(""), null, what);
                    continue;
                }
                refused++;
                Traps(TrapKind.Unlinkable, "another function " + names[i], begin, what);
            }
            Same(refused, 87, "other shapes");
            var one = new ScriptHost().Add(new Kinds());
            Traps(
                TrapKind.Unlinkable,
                "no memory",
                () => one.Start(new Instance(new PocketWasm.Module(mute), one.AddTo(new Imports()))),
                "an engine without a memory"
            );
        }

        // Where the number of the function stands behind its name.
        static int After(byte[] file, string name)
        {
            byte[] text = System.Text.Encoding.UTF8.GetBytes((char)name.Length + name + "\0");
            for (int i = 0; ; i++)
            {
                int n = 0;
                while (n < text.Length && file[i + n] == text[n])
                    n++;
                if (n == text.Length)
                    return i + n;
            }
        }

        // An app stays on phones for years, and an engine of a later day can ask for a function more. One whose bridge has another form is refused.
        public static void Newer(byte[] newer, byte[] another)
        {
            var one = new ScriptHost();
            one.Start(new Instance(new PocketWasm.Module(newer), one.AddTo(new Imports())));
            Same(one.Run("x"), null, "an engine that does without what this app lacks");
            Traps(
                TrapKind.Unlinkable,
                "guest-2.zone",
                () => new Instance(new PocketWasm.Module(another), new ScriptHost().AddTo(new Imports())),
                "an engine with another bridge"
            );
        }

        // An engine that asks the game while it forgets, or that ends in its start.
        public static void Starts(byte[] file)
        {
            var module = new PocketWasm.Module(file);
            var kinds = new Kinds { Back = n => "nobody asks for this" };
            string[] lines = ((IGuest)kinds).Type.Text.Split('\n');
            foreach (bool isSame in new[] { true, false })
            {
                var scripts = new ScriptHost().Add(kinds);
                Instance make(int uses)
                {
                    var engine = new Instance(module, scripts.AddTo(new Imports()));
                    engine.Call("sum", isSame ? BitConverter.ToInt32(scripts.Beginning(), 0) : 7);
                    engine.Call("set", 4096, 8192);
                    engine.Memory.Write(4096, new byte[] { 2, 0, 0, 0, 0, 0 });
                    engine.Memory.Write(2048, new byte[] { 3, 1, 0, 0, 0, 8, 0, 0, 0, 0 });
                    engine.Call("use", uses);
                    return engine;
                }
                Instance old = make(Array.IndexOf(lines, "m back2") - 1);
                if (isSame)
                    scripts.StartRestored(old);
                else
                {
                    Traps(
                        TrapKind.Unlinkable,
                        "another version",
                        () => scripts.StartRestored(old),
                        "another version that asks the game"
                    );
                    // Its object stays with nobody, and neither does what broke it.
                    old = make(Array.IndexOf(lines, "g sword") - 1);
                    old.Memory.Write(2048, new byte[10]);
                    Is(Fails(() => scripts.StartRestored(old)) is WasmTrap, "another version that asks for an object");
                    Same(scripts.Objects, 1, "objects of an engine that was not taken");
                    old = make(Array.IndexOf(lines, "m text") - 1);
                    old.Memory.Write(2048, new byte[] { 6, 255, 255, 255, 255, 0, 0, 0, 0, 0 });
                    Traps(
                        TrapKind.Trap,
                        "values that are none",
                        () => scripts.StartRestored(old),
                        "one that sends no values"
                    );
                    old = make(-1);
                    old.Call("sum", 0);
                    scripts.Start(old);
                }
                old.Call("use", -1);
                Same(scripts.Run(""), null, "a script after an engine that asks the game while it forgets");
            }
            var stopped = new ScriptHost().Add(kinds);
            var ends = new Instance(module, stopped.AddTo(new Imports()));
            ends.Call("use", -2);
            // A good answer, if somebody asked it for one.
            ends.Call("set", 4096, 8192);
            ends.Memory.Write(4096, new byte[] { 2, 0, 0, 0, 0, 0 });
            Traps(TrapKind.Trap, "unreachable", () => stopped.Start(ends), "an engine that ends in its start");
            Is(Fails(() => stopped.Run("")) is ScriptError, "a script in an engine that ended in its start");
        }

        static long Allocated()
        {
            // Mono does not count.
            return Environment.Version.Major >= 5 ? GC.GetAllocatedBytesForCurrentThread() : 0;
        }
#endif
    }
}
