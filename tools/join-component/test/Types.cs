// Each type of an interface from the game into a component, back into the game, and the same way back, and a module that lies: types TYPES.wasm BAD.wasm TWO.wasm FOLDER. The C# between is Types.cs, Bad.cs and Two.cs, which join-component wrote.
using System;
using System.IO;
using System.Linq;
using TypesPlugin;
using WasmCore;

static class TypesTest
{
    static int tests,
        wrong;
    static string seen;

    static string Show(object v)
    {
        if (v == null)
            return "null";
        if (v is string text)
            return "\"" + text + "\"";
        if (v is Array all)
            return "[" + string.Join(",", all.Cast<object>().Select(Show)) + "]";
        System.Type t = v.GetType();
        return t.IsPrimitive || t.IsEnum
            ? v is double d
                ? d.ToString("R")
                : v.ToString()
            : "{" + string.Join(",", t.GetFields().Select(f => f.Name + ":" + Show(f.GetValue(v)))) + "}";
    }

    static void Same(string what, object got, object want)
    {
        tests++;
        if (Show(got) == Show(want))
            return;
        wrong++;
        Console.WriteLine("WRONG " + what + ": " + Show(got) + ", want " + Show(want));
    }

    sealed class Game : IBoth
    {
        public All Everything(All x)
        {
            seen = Show(x);
            return x;
        }

        public string Few(bool a, sbyte b, ushort c, long d, float e, double f, int g, string h)
        {
            return a + " " + b + " " + c + " " + d + " " + e + " " + f + " " + char.ConvertFromUtf32(g) + " " + h;
        }

        public TupleOfDoubleOptionAndShapeAndResultOfByteOrString Maybe(double? a, ResultOfByteOrString b, Shape c)
        {
            return new TupleOfDoubleOptionAndShapeAndResultOfByteOrString
            {
                Item1 = a,
                Item2 = c,
                Item3 = b,
            };
        }

        public string[] Many(
            string a,
            string b,
            string c,
            string d,
            string e,
            string f,
            string g,
            string h,
            byte i,
            double j
        )
        {
            return new[] { a, b, c, d, e, f, g, h, i.ToString(), j.ToString() };
        }

        public Color Small(sbyte a, Color b, Rights c)
        {
            return (Color)(((int)b + a + (int)c) % 3);
        }

        public short Minus(short a)
        {
            return (short)(a - 1);
        }

        public float Object(string text, uint r)
        {
            return text.Length + r / 2f;
        }

        public int Calls;

        public void Nothing()
        {
            Calls++;
        }
    }

    static Shape[] Shapes()
    {
        return new[]
        {
            new Shape { Case = Shape.Cases.Nothing },
            new Shape { Case = Shape.Cases.Circle, Circle = -1.5f },
            new Shape { Case = Shape.Cases.Text, Text = "gr\u00fc\u00dfe \U0001F600" },
            new Shape
            {
                Case = Shape.Cases.Corners,
                Corners = new[]
                {
                    new Point
                    {
                        X = -128,
                        Y = 1e300,
                        On = true,
                    },
                    new Point(),
                },
            },
            new Shape { Case = Shape.Cases.Long, Long = ulong.MaxValue },
        };
    }

    static All One(int i)
    {
        bool isOdd = i % 2 == 1;
        return new All
        {
            A = isOdd,
            B = 255,
            C = -32768,
            D = 65535,
            E = int.MinValue,
            F = uint.MaxValue,
            G = long.MinValue,
            H = ulong.MaxValue,
            I = 1.5f,
            J = -0.1,
            K = 0x1F600,
            L = isOdd ? "" : "l\u00e4nge",
            M = Enumerable.Range(0, i * 50).Select(x => (byte)x).ToArray(),
            N = new ushort[] { 1, 65535 },
            O = new[] { new[] { "a", "" }, new string[0], new[] { "b\u00fc" } },
            P = isOdd ? 7u : (uint?)null,
            Q = isOdd ? null : "some",
            R = isOdd
                ? new ResultOfPointOrString
                {
                    IsOk = true,
                    Ok = new Point { X = 1, Y = 2 },
                }
                : new ResultOfPointOrString { Error = "why" },
            S = new ResultOfNothingOrColor { IsOk = isOdd, Error = isOdd ? Color.Red : Color.DarkGreen },
            T = new TupleOfByteAndStringAndLong
            {
                Item1 = 3,
                Item2 = "t",
                Item3 = -4,
            },
            U = Color.Blue,
            V = Rights.Read | Rights.Run,
            W = Shapes()[i % 5],
            X = Shapes(),
            Y = isOdd ? new Point { On = true } : null,
            Z = new double?[] { null, 0.5, null },
        };
    }

    sealed class Told : BadPlugin.IGame
    {
        public void Tell(byte[][] all)
        {
            Same("what the module may not tell", all.Length, 0);
        }
    }

    // Whatever the module gives, the game sees a WasmTrap and nothing else.
    static void Lies(string file)
    {
        var one = new BadPlugin.Bad(File.ReadAllBytes(file), null, new Told());
        var lies = new (string, Action)[]
        {
            ("a length that overflows", () => one.Overflow()),
            ("a text outside memory", () => one.Outside()),
            ("a length below 0", () => one.Minus()),
            ("1,000 lists in one place", () => one.Same()),
            ("the same as an argument", () => one.Tells()),
            ("a case that is not there", () => one.Case()),
            ("half a character", () => one.Letter()),
            ("a result that is neither", () => one.Result()),
            ("an option that is neither", () => one.Option()),
        };
        foreach (var (what, lie) in lies)
        {
            string got = "nothing";
            try
            {
                lie();
            }
            catch (Exception e)
            {
                got = e.GetType().Name;
            }
            Same(what, got, "WasmTrap");
        }
        Same("three lists in one place", one.Few().Length, 3);
    }

    static int Main(string[] a)
    {
        var game = new Game();
        var one = new Types(File.ReadAllBytes(a[0]), new Services { Folder = a[3] }.AddTo(new Imports()), game);
        for (int i = 0; i < 10; i++)
        {
            Same("everything " + i, one.Everything(One(i)), One(i));
            Same("everything in the game " + i, seen, Show(One(i)));
        }
        string few = "-5 65535 -9223372036854775808 0.25 -1E+200 \U0001F600 text";
        string said = one.Few(true, -5, 65535, long.MinValue, 0.25f, -1e200, 0x1F600, "text");
        Same("few", said.Substring(said.IndexOf('|') + 1), "True " + few);
        foreach (Shape shape in Shapes())
        foreach (double? some in new double?[] { null, -2.5 })
        foreach (
            var result in new[]
            {
                new ResultOfByteOrString { IsOk = true, Ok = 200 },
                new ResultOfByteOrString { Error = "no" },
            }
        )
            Same("maybe", one.Maybe(some, result, shape), game.Maybe(some, result, shape));
        Same(
            "many",
            one.Many("a", "b", "", "d", "e", "f", "g", "h", 9, 0.5),
            new[] { "a", "b", "", "d", "e", "f", "g", "h", "9", "0.5" }
        );
        foreach (Color c in new[] { Color.Red, Color.DarkGreen, Color.Blue })
            Same("small", one.Small(1, c, Rights.Write), game.Small(1, c, Rights.Write));
        Same("minus", one.Minus(-32767), (short)-32768);
        Same("names that C# has", one.Object("four", 3), 5.5f);
        one.Nothing();
        Same("nothing", game.Calls, 1);
        // What was given is freed: memory does not grow.
        for (int i = 0; i < 300; i++)
            one.Everything(One(i % 10));
        long before = one.Instance.Memory.Pages;
        // 20,000 handles, were they not used again, are 5 pages.
        for (int i = 0; i < 20000; i++)
            one.Nothing();
        for (int i = 0; i < 3000; i++)
            one.Everything(One(i % 10));
        Same("pages after 23,000 calls more", one.Instance.Memory.Pages, before);
        Same("the context of two components", new TwoPlugin.Two(File.ReadAllBytes(a[2]), null).Context(), 700u);
        Lies(a[1]);
        Console.WriteLine("types: " + tests + " tests, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
