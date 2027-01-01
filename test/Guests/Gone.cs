#nullable enable
// Objects of the game that are gone while a guest has them: one that Unity's Destroy ended, which equals null though C# still has it, and one that a saved state means in another game.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PocketWasm;
using static Tests.Checks;

namespace Tests
{
    // What UnityEngine.Object does with ==.
    public class UnityThing
    {
        bool isGone;

        [GuestHidden]
        public void Destroy()
        {
            isGone = true;
        }

        public static bool operator ==(UnityThing? a, UnityThing? b)
        {
            return ReferenceEquals(a, b) || (a is null || a.isGone) && (b is null || b.isGone);
        }

        public static bool operator !=(UnityThing? a, UnityThing? b)
        {
            return !(a == b);
        }

        public override bool Equals(object? o)
        {
            return ReferenceEquals(this, o);
        }

        public override int GetHashCode()
        {
            return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
        }
    }

    [Guest]
    public partial class Foe : UnityThing
    {
        public int Hp { get; set; } = 100;

        public int Hit(int by) => Hp -= by;

        [GuestCanFail]
        public int Bite() => Hp -= 1;
    }

    [Guest]
    public partial class Giant : Foe
    {
        public int Height() => 9;

        // No guest sees these. C# takes them first where it has a Giant, also in the code of the generator: guests have those of Foe.
        [GuestHidden]
        public new int Hp { get; set; } = -1;

        private int Hit(long by) => -1;

        [GuestHidden]
        public int Hits() => Hit(1);
    }

    [Guest]
    public partial struct Blow
    {
        public Foe Who;
        public int Points;
    }

    [Guest("scene")]
    public partial class Scene : UnityThing
    {
        [GuestHidden]
        public Foe Next = new Foe();

        [GuestHidden]
        public int Reads;

        [GuestHidden]
        public string Got = "";

        // A property that does something, as many of Unity do.
        public Foe Nearest
        {
            get
            {
                Reads++;
                return Next;
            }
        }

        public Foe Find() => Next;

        public Foe? Seek() => Next;

        public Foe[] All() =>
            new[]
            {
                new Foe { Hp = 1 },
                Next,
            };

        public Blow Last() => new Blow { Who = Next, Points = 5 };

        public Task<Foe> Wait() => Task.FromResult(Next);

        public void Take(Foe foe) =>
            Got =
                foe is null ? "none"
                : foe == null ? "a destroyed one"
                : "a foe";
    }

    static class Gone
    {
        static string Words(Action f)
        {
            Exception? e = Fails(f);
            return e == null ? "no error" : e.GetType().Name + ": " + e.Message;
        }

        public static void Scripts(Language l)
        {
            var scene = new Scene();
            ScriptHost s = new ScriptHost().Add(scene);
            var engine = new Instance(l.Module, Play.Imports(l, s));
            Play.Begin(engine);
            s.Start(engine);
            object? run(string code) => s.Run((l.Name == "Lua" && !code.Contains(" = ") ? "return " : "") + code);
            string none = l.Of("null", "nil", "None");
            run("foe = scene.find()");
            Same(
                run(l.Of("scene.nearest === foe", "scene.nearest == foe", "scene.nearest is foe")),
                true,
                l.Name + ", a foe that is there"
            );
            Same(scene.Reads, 1, l.Name + ", a property is read once");
            foreach (Foe one in new[] { scene.Next, new Giant() })
            {
                scene.Next = one;
                run("foe = scene.find()");
                one.Destroy();
                foreach (
                    string ask in new[]
                    {
                        "scene.find()",
                        "scene.nearest",
                        "scene.seek()",
                        l.Of("scene.all()[1]", "scene.all()[2]", "scene.all()[1]"),
                        l.Of("scene.last().who", "scene.last().who", "scene.last().who"),
                        l.Of("(await scene.wait())", "scene.wait()", "(await scene.wait())"),
                    }
                )
                    Same(
                        run(l.Of(ask + " === " + none, ask + " == " + none, ask + " is " + none)),
                        true,
                        l.Name + ", a destroyed foe is none: " + ask
                    );
                foreach (
                    string use in new[]
                    {
                        l.Of("foe.hit(1)", "foe:hit(1)", "foe.hit(1)"),
                        "foe.hp",
                        l.Of("foe.bite()", "foe:bite()", "foe.bite()"),
                    }
                )
                {
                    string words = Words(() => run(use));
                    Is(
                        words.Contains("the game has destroyed this " + one.GetType().Name),
                        l.Name + ", a script uses a destroyed foe: " + use + ": " + words
                    );
                }
                Is(
                    Words(() => run("foe.hp = 7")).Contains("the game has destroyed"),
                    l.Name + ", a script sets something of a destroyed foe"
                );
                Same(one.Hp, 100, l.Name + ", nothing reached it");
                // In a method it is what it is everywhere in C#.
                run("scene.take(foe)");
                Same(scene.Got, "a destroyed one", l.Name + ", a destroyed foe as an argument");
            }
            // What a class below hides stays hidden.
            var giant = new Giant();
            scene.Next = giant;
            run("foe = scene.find()");
            Same(run("foe.hp == 100"), true, l.Name + ", reads what the class below hides");
            run("foe.hp = 50");
            Same(
                run(l.Of("foe.hit(1) == 49", "foe:hit(1) == 49", "foe.hit(1) == 49")),
                true,
                l.Name + ", calls what the class below hides"
            );
            Same(((Foe)giant).Hp + " " + giant.Hp, "49 -1", l.Name + ", writes what the class below hides");
            scene.Next = new Foe();
            Same(
                run(l.Of("scene.find() !== null", "scene.find() ~= nil", "scene.find() is not None")),
                true,
                l.Name + ", the next foe is there"
            );
            scene.Destroy();
            Is(
                Words(() => run("scene.find()")).Contains("the game has destroyed this Scene"),
                l.Name + ", a scene that is destroyed"
            );
        }

#if !WASM_NO_GUEST_PLUGINS
        static Instance Start(Module module, Scene scene, byte[]? state = null)
        {
            Imports imports = scene.AddTo(new Imports(), new GuestHost { MaxObjects = 300 });
#if !WASM_NO_SNAPSHOTS
            if (state != null)
                return Instance.FromState(state, module, imports);
#endif
            return new Instance(module, imports);
        }

        public static void Plugins(byte[] file)
        {
            var module = new Module(file);
            var scene = new Scene();
            Instance guest = Start(module, scene);
            long foe = guest.Call("nearest");
            Same(scene.Reads, 1, "a plugin, a property is read once");
            Same(guest.Call("hp", foe), 100L, "a plugin, a foe that is there");
            guest.Call("seek", 64);
            Same(guest.Memory.ReadInt(64), 1, "a plugin, a foe that may be none is there");
            foreach (Foe one in new[] { scene.Next, new Giant() })
            {
                scene.Next = one;
                foe = guest.Call("find");
                one.Destroy();
                foreach (string ask in new[] { "find", "nearest", "all", "last" })
                {
                    string words = Words(() =>
                        guest.Call(ask, ask == "all" || ask == "last" ? new long[] { 64 } : new long[0])
                    );
                    Is(
                        words.StartsWith("InvalidOperationException: a Foe for a guest is null"),
                        "a plugin, a destroyed foe is none: " + ask + ": " + words
                    );
                }
                guest.Call("seek", 64);
                Same(guest.Memory.ReadInt(64), 0, "a plugin, a destroyed foe that may be none");
                Same(
                    Words(() => guest.Call("hit", foe, 1)),
                    "InvalidOperationException: the game has destroyed this Foe",
                    "a plugin uses a destroyed foe"
                );
                guest.Call("bite", foe, 64);
                Same(guest.Memory.ReadInt(64) & 255, 1, "a plugin uses a destroyed foe, and gets the error itself");
                Same(
                    guest.Memory.Text(guest.Memory.ReadInt(68), guest.Memory.ReadInt(72)),
                    "the game has destroyed this Foe",
                    "a plugin, the words of the error"
                );
                Same(one.Hp, 100, "a plugin, nothing reached it");
                guest.Call("drop", foe);
            }
            scene.Destroy();
            Is(
                Words(() => guest.Call("find")).Contains("the game has destroyed this Scene"),
                "a plugin, a scene that is destroyed"
            );
            // A class without an == of its own pays nothing for all this.
            Is(
                typeof(Hero).GetMethod("GuestAlive") == null,
                "a class whose objects cannot be destroyed has a look for that"
            );
#if !WASM_NO_SNAPSHOTS
            Numbers(module);
#endif
        }

        // A number means the object that it was given for, or nobody: after a drop, after a state is brought back, and in the next game.
#if !WASM_NO_SNAPSHOTS
        static void Numbers(Module module)
        {
            var scene = new Scene();
            Instance guest = Start(module, scene);
            void nobody(Instance g, long number, string what)
            {
                string words = Words(() => g.Call("hp", number));
                Is(words.StartsWith("WasmTrap: ") && words.Contains("Foe"), what + ": " + words);
            }
            long ada = guest.Call("find");
            byte[] state = guest.Save();
            guest.Call("drop", ada);
            nobody(guest, ada, "a foe that was dropped");
            scene.Next = new Foe { Hp = 1 };
            for (int i = 0; i < 100; i++)
                guest.Call("drop", guest.Call("find"));
            guest.Call("find");
            nobody(guest, ada, "a foe that was dropped, when others came");
            guest.Restore(state);
            guest.Call("find");
            nobody(guest, ada, "a foe of a state that was brought back");

            // Two states by turns: what came after the first one has no number that the second one knows.
            // The same foe would have the number that it has.
            scene.Next = new Foe();
            long second = guest.Call("find");
            byte[] later = guest.Save();
            guest.Call("drop", second);
            guest.Restore(state);
            for (int i = 0; i < 250; i++)
            {
                scene.Next = new Foe();
                guest.Call("find");
            }
            guest.Restore(later);
            nobody(guest, second, "a foe of a later state that was brought back");

            // Three games, each of which goes on from the one before.
            var all = new List<long> { ada };
            for (int game = 0; game < 3; game++)
            {
                scene = new Scene();
                guest = Start(module, scene, state);
                for (int i = 0; i < 40; i++)
                {
                    scene.Next = new Foe();
                    all.Add(guest.Call("find"));
                }
                foreach (long old in all.GetRange(0, all.Count - 40))
                    nobody(guest, old, "a foe of an earlier game");
                state = guest.Save();
            }
            Same(new HashSet<long>(all).Count, 121, "numbers of three games");

            // A foe that the plugin got twice goes when it let go of it twice, also when the table grew in between.
            scene = new Scene();
            guest = Start(module, scene);
            long twice = guest.Call("find");
            Same(guest.Call("find"), twice, "the number of the same foe");
            for (int i = 0; i < 100; i++)
            {
                scene.Next = new Foe();
                guest.Call("find");
            }
            guest.Call("drop", twice);
            Same(guest.Call("hp", twice), 100L, "a foe that it got twice and dropped once");
            guest.Call("drop", twice);
            nobody(guest, twice, "a foe that it got twice and dropped twice");

            // One that comes back is a new one, so a number from before means nobody still.
            scene = new Scene();
            guest = Start(module, scene);
            long before = guest.Call("find");
            guest.Call("drop", before);
            long back = guest.Call("find");
            Is(back != before, "a foe that comes back has the number that it had");
            nobody(guest, before, "the number that a foe had before it came back");
            Same(guest.Call("hp", back), 100L, "a foe that came back");

            // Hours of a game: ten foes that stay and many that come and go. What C# keeps for them does not grow.
            for (int i = 0; i < 10; i++)
            {
                scene.Next = new Foe();
                guest.Call("find");
            }
            long bytes = 0;
            for (int i = 0; i < 300000; i++)
            {
                if (i == 1000)
                    bytes = GC.GetTotalMemory(true);
                scene.Next = new Foe();
                guest.Call("drop", guest.Call("find"));
            }
            bytes = GC.GetTotalMemory(true) - bytes;
#if !UNITY_WEBGL
            // A page collects between two frames only, and this is one.
            Is(bytes < 200000, "after 300,000 foes C# keeps " + bytes + " bytes more");
#endif
            Same(guest.Call("hp", back), 100L, "a foe that stayed for hours");

            // Near the last number that there is, which stands behind the sum of the module, against a table that does not think.
            for (int i = 0; i < 4; i++)
                state[20 + i] = (byte)(int.MaxValue - 2000 >> i * 8);
            scene = new Scene();
            guest = Start(module, scene, state);
            var held = new Dictionary<long, int>();
            var random = new Random(3);
            for (int i = 1; i < 6000; i++)
            {
                if (held.Count < 300 && random.Next(i % 1000 < 500 ? 3 : 2) > 0)
                {
                    scene.Next = new Foe { Hp = i };
                    long number = guest.Call("find");
                    Is(number > 0 && !held.ContainsKey(number), "a number that somebody has: " + number);
                    held[number] = i;
                }
                else if (held.Count > 0)
                {
                    var one = new List<long>(held.Keys)[random.Next(held.Count)];
                    Same(guest.Call("hp", one), (long)held[one], "the foe of number " + one);
                    guest.Call("drop", one);
                    held.Remove(one);
                }
            }
            foreach (KeyValuePair<long, int> one in held)
                Same(guest.Call("hp", one.Key), (long)one.Value, "a foe that stayed");
            Is(held.Count > 100, "foes that stayed: " + held.Count);
        }
#endif
#endif
    }
}
