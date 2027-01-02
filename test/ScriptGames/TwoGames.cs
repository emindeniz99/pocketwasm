// The parts of the stage that came with topple.js and sand.lua, the world in 3D, and both games: each level of the first is won by a player who aims, and for each level of the second a solver finds the way.
using System;
using System.Collections.Generic;
using System.Linq;
using PocketWasm.Samples.Games;
using UnityEngine;

static partial class Program
{
    static double[] Place(string thing, string of = "stage")
    {
        return Numbers(Run(of + ".place(" + thing + ")"));
    }

    static string Near(double[] got, double within, params double[] wanted)
    {
        return got.Length == wanted.Length && got.Zip(wanted, (a, b) => Math.Abs(a - b) <= within).All(x => x)
            ? "near"
            : "[" + string.Join(", ", got.Select(x => x.ToString("0.###"))) + "]";
    }

    // ---- forms, parts and the finger

    static void Corners()
    {
        New(null);
        Do(
            "script",
            "a.js",
            "function build() { a = stage.add('box', 10, 0, 8, 2, 'red'); b = stage.add('circle', 14, 0, 2); stage.corners(a, [-4, -1, 4, -1, 4, 1]) } let a, b"
        );
        Frames(1);
        MeshRenderer form = Scene.All.OfType<MeshRenderer>().Single(m => m.gameObject.name == "Form");
        Mesh mesh = form.gameObject.GetComponent<MeshFilter>().sharedMesh;
        Is("a form of three corners", mesh.vertices.Length + " " + mesh.triangles.Length, "3 3");
        Is("in the colour of the thing", mesh.colors.All(c => c.r > 0.85f && c.g < 0.35f), true);
        Run("stage.corners(a, [-4, -1, 4, -1, 4, 1, -4, 1], ['#ff0000', '#ff000000', '#00ff0080', '#0000ff'])");
        Frames(1);
        Is("another number of corners", mesh.vertices.Length + " " + mesh.triangles.Length, "4 6");
        Is(
            "a colour for each corner, and how much one sees of it",
            string.Join(" ", mesh.colors.Select(c => c.r + "," + c.g + "," + c.b + "," + c.a.ToString("0.0"))),
            "1,0,0,1.0 1,0,0,0.0 0,1,0,0.5 0,0,1,1.0"
        );
        Has("two corners", Run("stage.corners(a, [0, 0, 1, 1])"), "3 to 32 corners");
        Has("a colour too few", Run("stage.corners(a, [0, 0, 1, 0, 1, 1], ['red'])"), "one colour for each corner: 3");
        Has("no colour", Run("stage.corners(a, [0, 0, 1, 0, 1, 1], ['red', 'red', '#ff00zz80'])"), "no colour");
        Run("stage.remove(a); c = stage.add('sand', 0, 0, 5, 5)");
        Frames(2);
        form = Scene
            .All.OfType<MeshRenderer>()
            .Single(m => m.gameObject.name == "Form" && m.gameObject.activeInHierarchy);
        Is("sand has grains", form.sharedMaterial.mainTexture is Texture2D && mesh.uv.Length == 4, true);

        // One that goes along.
        Run(
            "a = stage.add('box', 10, 0, 8, 2); b = stage.add('circle', 14, 0, 2); stage.join(b, a); stage.turn(a, 90)"
        );
        Frames(1);
        Is("a part turns with its whole", Near(Place("b"), 0.001, 10, 4), "near");
        Run("stage.scale(a, 0.5); stage.move(a, 20, 5, 0.1, 'straight')");
        Frames(10);
        Is("goes with it and gets smaller with it", Near(Place("b"), 0.001, 20, 7), "near");
        Has("a part has no parts", Run("stage.join(c, b)"), "has nothing that goes along with it");
        Has("nor can a whole be a part", Run("stage.join(a, c)"), "has nothing that goes along with it");
        Run("stage.join(b, 0); stage.move(a, 0, 0)");
        Frames(1);
        Is("let loose it stays", Near(Place("b"), 0.001, 20, 7), "near");
        // One that joins a whole that is turned already.
        Run("stage.scale(a, 1); stage.turn(a, 90); stage.move(b, 0, 6); stage.join(b, a); stage.turn(a, 180)");
        Frames(1);
        Is("a part of one that is turned", Near(Place("b"), 0.001, -6, 0), "near");
        Run("stage.remove(a, 0.1)");
        Frames(1);
        Is("a part leaves with its whole", Run("stage.place(b).length"), 0);
        Frames(10);

        Is("no finger", Run("stage.finger()"), "[]");
        game.Do(
            new ScriptGames.Command
            {
                @do = "touch",
                x = -20,
                y = 10,
                toX = 20,
                toY = 10,
                seconds = 0.5f,
            }
        );
        Frames(15);
        Is("a finger on its way", Near(Numbers(Run("stage.finger()")), 2, 0, 10), "near");
        Frames(40);
        Is("and gone again", Run("stage.finger()"), "[]");

        // A moment that is kept has its own corners, for a script changes them in place.
        Run("state = { c }; stage.group(c, 'c'); stage.corners(c, [0, 0, 1, 0, 1, 1])");
        Frames(70);
        Run("stage.corners(c, [0, 0, 7, 0, 7, 7])");
        Frames(2);
        Run("while (true) {}");
        Has("after a loop the corners are those of before", Do("look").text, "\"corners\":[0,0,1,0,1,1]");
    }

    // ---- the world in 3D

    const string Floor =
        "stage.view(100, 100); world.material('wood', '#c08040', 'wood'); world.material('iron', '#404040', 'metal', 8); world.material('glass', '#a0f0ff', 'glass');"
        + "function build() { world.look(0, 20, 20, 2); world.add('box', 0, -0.5, 0, 10, 1, 10, 'wood', 0, true) }"
        + "function box(x, y, kind) { const id = world.add('box', x, y, 0, 1, 1, 1, kind || 'wood'); world.group(id, 'a'); return id } var a, b, c;";

    static void Solids()
    {
        New(null);
        Is("a world", Do("script", "w.js", Floor).ok, true);
        Run("a = box(0, 5.5)");
        Frames(1);
        Is("the camera is one for a world", Scene.All.OfType<Camera>().Single().orthographic, false);
        // Half of g t²: 5 metres take a second.
        Frames(45);
        double high = Place("a", "world")[1];
        Is("it falls as on earth", Math.Abs(high - (5.5 - 5 * 46 * 46 / 3600.0)) < 0.25, true);
        Is("and is not still", Run("world.still()"), "false");
        Frames(120);
        Is("it lies on the floor", Near(Place("a", "world"), 0.06, 0, 0.5, 0), "near");
        Is("and is still", Run("world.still()"), "true");
        int steps = ((Falls)Physics.Outside).Steps;
        Frames(60);
        Is("what rests takes no step of the physics", ((Falls)Physics.Outside).Steps - steps, 0);
        double[] knock = Numbers(Run("world.knocks(3)"));
        Is("the floor was hit with the speed of five metres", knock.Length >= 3 && Math.Abs(knock[2] - 10) < 1.5, true);
        Is("heard once, and by one of both", knock.Length + Run("world.knocks(0)"), "3[]");
        Run("world.gravity(-5)");
        Frames(60);
        // Half of g t² again, upwards, and who slept woke up.
        Is("gravity the other way", Math.Abs(Place("a", "world")[1] - 3) < 0.3, true);
        Run("world.gravity(10)");
        Frames(150);
        Is("and back", Near(Place("a", "world"), 0.1, 0, 0.5, 0) + Run("world.still()"), "neartrue");
        Run("world.knocks()");

        // What is under the finger.
        double[] at = Numbers(Run("world.seen(...world.place(a))"));
        double[] under = Numbers(Run("world.under(" + at[0] + ", " + at[1] + ")"));
        Is("under the finger", under.Length == 4 && under[0] + "" == Run("a") && Math.Abs(under[3] + 0.5) < 0.05, true);
        Is(
            "and back to the screen",
            Near(Numbers(Run("world.seen(" + string.Join(",", under.Skip(1)) + ")")), 0.05, at),
            "near"
        );
        under = Numbers(Run("world.under(0, 49)"));
        Is("the sky is nothing, and far away", under[0] + " " + (under[3] > 0), "0 True");
        Run("world.look(90, 20, 20, 2)");
        Is(
            "the eye goes around",
            Near(Numbers(Run("world.eye()")), 0.01, 20 * Math.Cos(Math.PI / 9), 2 + 20 * Math.Sin(Math.PI / 9), 0),
            "near"
        );
        Is("what is behind it is not on the screen", Run("world.seen(90, 0, 0)"), "[]");
        // To the right of who looks from the right is the other side.
        Is("right and left", Numbers(Run("world.seen(0, 0, 3)"))[0] > 1, true);
        Run("world.look(0, 20, 20, 2)");

        // A push, a heavy one, a blast.
        Run("world.push(a, 6, 0, 0); b = box(3, 0.5, 'iron')");
        Frames(90);
        Is("iron stops wood", Place("a", "world")[0] < 2.2 && Math.Abs(Place("b", "world")[0] - 3) < 0.7, true);
        Run("world.remove(a); world.remove(b); a = box(1, 0.5); b = box(-4, 0.5); world.blast(0, 0, 0, 3, 8)");
        Frames(20);
        Is("a blast", Place("a", "world")[0] > 1.5 && Place("a", "world")[1] > 0.6, true);
        Is("who is far away hears nothing of it", Near(Place("b", "world"), 0.05, -4, 0.5, 0), "near");
        Is("the lower ones", Run("world.push(b, -30, 0, 0); world.below(-3)"), "[]");
        Frames(90);
        Is("over the edge", Run("world.below(-3).includes(b)"), "true");
        Frames(900);
        Is("and far down it is gone by itself", Run("world.place(b)"), "[]");

        // Parts.
        Run("a = box(0, 0.5); c = world.add('rock', 0, 1.5, 0, 1, 1, 1, 'wood'); world.join(c, a)");
        Frames(30);
        Is("a part goes up to the rest of it", Near(Place("c", "world"), 0.05, 0, 1.5, 0), "near");
        at = Numbers(Run("world.seen(0, 1.5, 0)"));
        Is("one sees the whole", Numbers(Run("world.under(" + at[0] + ", " + at[1] + ")"))[0] + "", Run("a"));
        Run("world.push(a, 4, 3, 0)");
        Frames(20);
        double[] whole = Place("a", "world"),
            part = Place("c", "world");
        double far = Math.Sqrt(whole.Zip(part, (x, y) => (x - y) * (x - y)).Sum());
        Is("they fly together", Math.Abs(far - 1) < 0.02 && whole[0] > 0.8, true);
        Has("no part of a part", Run("world.join(box(0, 9), c)"), "a part has one whole");
        Run("world.remove(a)");
        Frames(1);
        Is("both are gone", Run("world.place(c)"), "[]");

        // What a script does wrong.
        Has(
            "no such form",
            Run("world.add('egg', 0, 0, 0, 1, 1, 1, 'wood')"),
            "should be one of: box, ball, post, barrel, cone, rock"
        );
        Has("no such material", Run("world.add('box', 0, 0, 0, 1, 1, 1, 'tin')"), "no material \"tin\"");
        Has(
            "not a number",
            Run("world.add('box', 0 / 0, 0, 0, 1, 1, 1, 'wood')"),
            "not a number that the world can take"
        );
        Has("nothing is not a size", Run("world.add('box', 0, 0, 0, 0, 1, 1, 'wood')"), "not a size");
        Has(
            "too many",
            Run("for (let i = 0; i < 300; i++) world.add('box', i, 50, 0, 1, 1, 1, 'wood')"),
            "there are 200 solid things already"
        );

        Is(
            "room for as many in the place of those that go",
            Run(
                    "for (const id of world.below(999)) world.remove(id); for (let i = 0; i < 150; i++) world.add('box', i, 50, 0, 1, 1, 1, 'wood')"
                )
                .Contains("error"),
            false
        );

        // Another game: nothing of the world is left.
        Is("another game", Do("script", "b.js", "function build() { stage.text('flat', 0, 0, 9) }").ok, true);
        Frames(2);
        Is("the camera is flat again", Scene.All.OfType<Camera>().Single().orthographic, true);
        Is("no body is left", Scene.All.OfType<Rigidbody>().Count(), 0);
        Is("no word of an error", Said().Contains("error"), false);
    }

    static void SolidsStay()
    {
        New(null);
        Do("script", "w.js", Floor);
        Run(
            "a = box(0, 3); b = world.add('box', 4, 0.5, 0, 1, 1, 1, 'wood'); world.push(a, 1, 9, 0); state = { a, b }"
        );
        Frames(20);
        double[] before = Place("a", "world");
        // In the middle of its flight.
        ScriptGames.Answer changed = Do("script", "w.js", Floor.Replace("#c08040", "#ff0000") + "const more = 1;");
        Is("a change", changed.text, "w.js has changed, and its state is still there.");
        Is("it is where it was", Near(Place("state.a", "world"), 0.3, before), "near");
        Is("who is in no group is gone", Run("world.place(state.b)"), "[]");
        Frames(10);
        Is("and it flies on", Place("state.a", "world")[1] > before[1] + 0.5, true);
        Frames(200);
        Is("one floor, not two", Run("world.still()") + Scene.All.OfType<BoxCollider>().Count(), "true2");
        // Another weight of what it is made of.
        float mass = Scene.All.OfType<Rigidbody>().Single().mass;
        Do("script", "w.js", Floor.Replace("'wood');", "'wood', 3);"));
        Frames(2);
        Is("heavier wood", Math.Round(Scene.All.OfType<Rigidbody>().Single().mass / mass), 3);

        // The pace, and a loop that puts all back.
        Run("stage.pace(0); world.push(state.a, 0, 9, 0)");
        before = Place("state.a", "world");
        Frames(30);
        Is("pace 0 holds the world too", Near(Place("state.a", "world"), 0.001, before), "near");
        Run("stage.pace(1)");
        Frames(150);
        Said();
        before = Place("state.a", "world");
        Run("world.remove(state.a)");
        Run("while (true) {}");
        Frames(2);
        Is("after a loop it is there again", Near(Place("state.a", "world"), 0.1, before), "near");

        // Ten minutes of things that come and go.
        Run("for (const id of world.below(99)) world.remove(id)");
        Frames(5);
        int objects = Scene.Made.Count;
        long most = 0;
        for (int i = 0; i < 400; i++)
        {
            Run(
                "a = box(Math.random() * 4 - 2, 4, ['wood', 'iron', 'glass']["
                    + i
                    + " % 3]); world.burst(0, 1, 0, 'red', 30); world.flash(a)"
            );
            Frames(4);
            Run("world.remove(a, 0.05)");
            Frames(5);
            most = Math.Max(most, Scene.Made.Count);
        }
        Is("nothing is left of 400 things", Scene.Made.Count <= objects && most < objects + 12, true);
        Is("no word of an error", Said().Contains("error: w.js"), false);
    }

    // What the guide shows for the world, without its types.
    static void Guide()
    {
        New(null);
        string code = Text("guide").Split("```ts\n").Single(part => part.StartsWith("world.material"));
        Is(
            "the lines of the guide",
            Do(
                "script",
                "guide.js",
                code.Substring(0, code.IndexOf("```")).Replace(": string", "").Replace(": number", "")
            ).ok,
            true
        );
        Frames(60);
        Is("six boxes", Run("world.below(9).length") + Run("world.still()"), "6true");
        Tap(0, 3);
        for (int i = 0; i < 20; i++)
            Frames(10);
        Is("a tap throws some of them from the table", int.Parse(Run("world.below(9).length")) < 5, true);
        Is("no word of an error", Said().Contains("error"), false);
    }

    // ---- topple.js

    static void Topple()
    {
        New("topple.js");
        Frames(60);
        Is("all stands", Run("gone()") + " " + Run("state.balls"), "0 5");
        double turn = double.Parse(Run("state.turn"));
        Pull(0, 0, 25, 0);
        Is("a pull turns the tower", turn - double.Parse(Run("state.turn")) > 20 && Run("state.balls") == "5", true);
        Tap(0, 2);
        Is("a tap shoots", Run("state.balls") + " " + Run("state.shot.length"), "4 1");
        Frames(5);

        // Another script while the ball flies.
        Run("state.wait = 0");
        Pull(0, 0, 0.5f, 0);
        game.Do(
            new ScriptGames.Command
            {
                @do = "touch",
                x = 0,
                y = 8,
                toX = 0,
                toY = 8,
                seconds = 0.03f,
            }
        );
        Frames(8);
        double[] ball = Place("state.shot[state.shot.length - 1]", "world");
        ScriptGames.Answer a = Do("script", "topple.js", Text("topple.js").Replace("BALL = 0.9", "BALL = 3"));
        Is(
            "a change in the middle of a throw",
            a.ok + " " + a.text,
            "True topple.js has changed, and its state is still there."
        );
        double[] then = Place("state.shot[state.shot.length - 1]", "world");
        Is("the ball is where it was", Near(then, 0.6, ball), "near");
        Frames(4);
        then = Place("state.shot[state.shot.length - 1]", "world");
        Is("and flies on", Math.Sqrt(then.Zip(ball, (x, y) => (x - y) * (x - y)).Sum()) > 0.8, true);
        Frames(60);
        string balls = Run("state.balls");
        Run("state.wait = 0; shoot(0, 0)");
        Frames(1);
        Is("the next one is large", Scene.All.OfType<SphereCollider>().Max(s => s.radius), 1.5);

        // What falls counts, and who sees the end can go on.
        Run("start(1); build()");
        Frames(30);
        string all = Run("state.all");
        Run("for (const id in state.blocks) world.push(Number(id), 9, 6, 0)");
        for (int i = 0; i < 60 && Run("state.end") == "\"\""; i++)
            Frames(20);
        Is("all is gone", all + Run("state.end") + Run("gone()"), "16\"xxx\"1");
        Frames(60);
        Has("the window", Seen(), "All of it!");
        Tap(0, -17);
        Is("the next level", Run("state.level") + " " + Run("state.balls") + Run("state.end"), "2 5\"\"");
        Is("it is kept", PlayerPrefs.All["script-games/topple.js"].ToString().Contains("stars1"), true);

        // The tree.
        Run("start(4); build()");
        Frames(60);
        Run("world.push(state.tree, -9, 4, 0)");
        Frames(200);
        Is("without the tree the level is lost", Run("state.end"), "\"tree\"");
        Frames(60);
        Has("and says why", Seen(), "The tree fell!");
        Do("script", "topple.js", Text("topple.js").Replace("Once more", "Try again"));
        Frames(60);
        Has("a change while the window is open", Seen(), "Try again");
        Tap(0, -17);
        Is("the same level again", Run("state.level") + Run("state.end"), "4\"\"");

        // Glass and a barrel.
        Run("start(2); build()");
        Frames(40);
        string[] kinds = Run("Object.values(state.blocks)").Trim('[', ']').Split(',');
        Run(
            "for (const id in state.blocks) if (state.blocks[id] === 'barrel') fuse.push({ id: Number(id), wait: 0.05 })"
        );
        Frames(12);
        Is(
            "a barrel goes off",
            Run("Object.values(state.blocks)").Contains("barrel")
                + " "
                + (kinds.Length - int.Parse(Run("Object.keys(state.blocks).length")) >= 1),
            "False True"
        );
        Frames(240);
        Is("and takes others with it", double.Parse(Run("gone()")) > 0.3, true);
        // Numbers that somebody tries at once.
        foreach (
            string one in new[]
            {
                "GRAVITY = -3",
                "GRAVITY = 1",
                "BALL = 0.1",
                "BOUNCE = 1",
                "BALLS = 20",
                "BLAST = 60",
                "SPEED = 90",
            }
        )
        {
            string name = one.Substring(0, one.IndexOf(' ')),
                line = Text("topple.js").Split('\n').Single(l => l.StartsWith("const " + name + " "));
            a = Do("script", "topple.js", Text("topple.js").Replace(line, "const " + one));
            Is(one, a.ok + " " + a.text, "True topple.js has changed, and its state is still there.");
            for (int i = 0; i < 4; i++)
            {
                Run("state.wait = 0; shoot(" + (i * 9 - 14) + ", 3)");
                Frames(50);
            }
            Run("start(" + (one.Length % 8 + 1) + "); build()");
            Frames(20);
        }
        Is("no word of an error", Said().Contains("error"), false);
    }

    static void ToppleLevels()
    {
        New("topple.js");
        int all = int.Parse(Run("levels.length")),
            perfect = 0;
        string stars = "";
        long mostSteps = 0;
        for (int level = 1; level <= all; level++)
        {
            Run("start(" + level + "); build()");
            Frames(300);
            Is("level " + level + " stands by itself", Run("gone()") + Run("world.still()"), "0true");
            // A player who stands behind a thing and shoots at it, so that it goes the short way over the edge.
            var any = new System.Random(level);
            int best = 0;
            for (int game = 0; game < 12 && best < 3; game++)
            {
                Run("start(" + level + "); build()");
                Frames(30);
                for (int shot = 0; shot < 20 && Run("state.end") == "\"\"" && Run("state.balls") != "0"; shot++)
                {
                    double[] aim = Numbers(
                        Run(
                            "(() => { const ids = Object.keys(state.blocks), [x, y, z] = world.place(Number(ids[Math.floor("
                                + any.NextDouble()
                                + " * ids.length)])); state.turn = Math.atan2(-x, z) * 180 / Math.PI + "
                                + (any.NextDouble() * 40 - 20)
                                + "; state.tilt = "
                                + (5 + any.NextDouble() * 15)
                                + "; look(0); state.wait = 0; return world.seen(x, y, z) })()"
                        )
                    );
                    if (aim.Length < 2)
                        continue;
                    game_(aim);
                    for (int i = 0; i < 24 && Run("world.still() || state.end !== ''") != "true"; i++)
                    {
                        Frames(10);
                        Calls(out long steps, out _);
                        mostSteps = Math.Max(mostSteps, steps);
                    }
                }
                for (int i = 0; i < 60 && Run("state.end") == "\"\""; i++)
                    Frames(10);
                best = Math.Max(best, Run("state.end").Count(c => c == 'x'));
            }
            Is(
                "one table, one foot and one ring",
                Scene.All.OfType<MeshCollider>().Count(m => m.attachedRigidbody == null),
                3
            );
            Is("level " + level + " can be won", best > 0, true);
            perfect += best == 3 ? 1 : 0;
            stars += best;
        }
        Is("and most of them with three stars: " + stars, perfect >= 5, true);
        Is("no frame takes more than a tenth of its steps: " + mostSteps, mostSteps < 500000, true);
        Is("no word of an error", Said().Contains("error"), false);

        void game_(double[] aim)
        {
            game.Do(
                new ScriptGames.Command
                {
                    @do = "touch",
                    x = (float)aim[0],
                    y = (float)aim[1],
                    toX = (float)aim[0],
                    toY = (float)aim[1],
                    seconds = 0.03f,
                }
            );
            Frames(6);
        }
    }

    // ---- sand.lua

    static int[][] Jars()
    {
        return Run("state.jars")
            .Trim('[', ']')
            .Split("],[")
            .Select(j => j.Split(',').Select(int.Parse).ToArray())
            .ToArray();
    }

    // From the rules alone, and not from the script: the upper layers of one colour go onto the same colour or into an empty jar.
    static int Fits(int[] from, int[] to)
    {
        int high = from.Count(c => c > 0),
            toHigh = to.Count(c => c > 0);
        if (high == 0 || toHigh == to.Length || toHigh > 0 && to[toHigh - 1] != from[high - 1])
            return 0;
        int count = 0;
        while (count < high && from[high - 1 - count] == from[high - 1])
            count++;
        return Math.Min(count, to.Length - toHigh);
    }

    // The pours that sort all jars, or null when there are none.
    static List<(int, int)> Solve(int[][] first)
    {
        var seen = new HashSet<string>();
        var way = new List<(int, int)>();
        return Try(first) ? way : null;

        bool Try(int[][] jars)
        {
            if (jars.All(j => j.All(c => c == j[0])))
                return true;
            // The place of a jar does not matter.
            if (
                !seen.Add(
                    string.Join(
                        "|",
                        jars.Select(j => string.Join("", j.Select(c => (char)('0' + c))))
                            .OrderBy(x => x, StringComparer.Ordinal)
                    )
                )
            )
                return false;
            for (int a = 0; a < jars.Length; a++)
            for (int b = 0; b < jars.Length; b++)
            {
                int count = a == b ? 0 : Fits(jars[a], jars[b]);
                // One colour into an empty jar changes nothing.
                if (count == 0 || jars[b][0] == 0 && jars[a].All(c => c == 0 || c == jars[a][0]))
                    continue;
                int[][] next = jars.Select(j => (int[])j.Clone()).ToArray();
                int high = next[a].Count(c => c > 0),
                    toHigh = next[b].Count(c => c > 0);
                for (int i = 0; i < count; i++)
                {
                    next[b][toHigh + i] = next[a][high - 1 - i];
                    next[a][high - 1 - i] = 0;
                }
                way.Add((a, b));
                if (Try(next))
                    return true;
                way.RemoveAt(way.Count - 1);
            }
            return false;
        }
    }

    static void TapJar(int jar)
    {
        double[] at = Numbers(Run("{ jars[" + (jar + 1) + "].x, jars[" + (jar + 1) + "].y }"));
        game.Do(
            new ScriptGames.Command
            {
                @do = "touch",
                x = (float)at[0],
                y = (float)at[1],
                toX = (float)at[0],
                toY = (float)at[1],
                seconds = 0.02f,
            }
        );
        Frames(7);
    }

    static void Sand()
    {
        New("sand.lua");
        // Three levels with two taps for each pour, as a player does it.
        for (int level = 1; level <= 3; level++)
        {
            Is("level " + level, Run("state.level"), level);
            List<(int, int)> way = Solve(Jars());
            foreach ((int from, int to) in way)
            {
                TapJar(from);
                TapJar(to);
                Frames(75);
            }
            Is("sorted", Run("state.isOver"), "true");
            Frames(90);
            Has("it says so", Seen(), "Sorted!");
            Tap(0, -55);
        }

        // One pour, and another script in the middle of it.
        int[][] before = Jars();
        int count = before.Sum(j => j.Count(c => c > 0));
        (int a, int b) = Solve(before)[0];
        TapJar(a);
        TapJar(b);
        Frames(15);
        Is("it pours", Run("#state.pours"), 1);
        double time = double.Parse(Run("state.pours[1].time"));
        ScriptGames.Answer changed = Do("script", "sand.lua", Text("sand.lua").Replace("#c9533b", "#ff0000"));
        Is(
            "a change in the middle of a pour",
            changed.ok + " " + changed.text,
            "True sand.lua has changed, and its state is still there."
        );
        Is("the pour goes on", double.Parse(Run("state.pours[1].time")) >= time, true);
        double turned = double.Parse(Run("math.abs(state.pours[1].time)"));
        Frames(3);
        Is("from where it was", double.Parse(Run("state.pours[1].time")) > turned, true);
        Frames(90);
        Is("to its end", Run("#state.pours"), 0);
        Is("no grain is lost", Jars().Sum(j => j.Count(c => c > 0)), count);

        // Back again.
        Tap(-29, -55);
        Is(
            "undo",
            string.Join("|", Jars().Select(j => string.Join(",", j))),
            string.Join("|", before.Select(j => string.Join(",", j)))
        );
        int jars = Jars().Length;
        Tap(0, -55);
        Tap(0, -55);
        Is("one jar more, and not two", Jars().Length, jars + 1);
        // What does not fit does not go.
        before = Jars();
        int full = 0,
            other = Enumerable.Range(1, jars - 3).First(j => Fits(before[full], before[j]) == 0);
        TapJar(full);
        TapJar(other);
        Is(
            "another colour: the other jar is chosen",
            Run("chosen")
                + " "
                + (
                    string.Join("|", Jars().Select(j => string.Join(",", j)))
                    == string.Join("|", before.Select(j => string.Join(",", j)))
                ),
            other + 1 + " True"
        );
        TapJar(other);
        Is("a second tap puts it back", Run("chosen"), "null");

        // One colour on another, where there is room; and back twice, each pour by itself.
        Run("begin(1) state.jars = { { 1, 1, 2, 0 }, { 2, 0, 0, 0 }, { 1, 0, 0, 0 } } build()");
        TapJar(0);
        TapJar(2);
        Is("red does not go on blue", Run("#state.pours") + Run("chosen"), "03");
        TapJar(2);
        foreach (int to in new[] { 1, 2 })
        {
            TapJar(0);
            TapJar(to);
            Frames(80);
        }
        Is("each on its own", Run("state.jars"), "[[0,0,0,0],[2,2,0,0],[1,1,1,0]]");
        Tap(-29, -55);
        Is("one back", Run("state.jars"), "[[1,1,0,0],[2,2,0,0],[1,0,0,0]]");
        Tap(-29, -55);
        Is("and the other one", Run("state.jars"), "[[1,1,2,0],[2,0,0,0],[1,0,0,0]]");

        // Who is fast: the next jar pours while the heap in it still sinks.
        Run(
            "begin(1) state.jars = { { 1, 1, 1, 0 }, { 2, 2, 2, 1 }, { 2, 0, 0, 0 }, { 0, 0, 0, 0 }, { 0, 0, 0, 0 } } build()"
        );
        Run("pour(1, 5, 3, 1)");
        Frames(54);
        Is("the sand is there, and the heap is not flat yet", Run("isBusy(5)") + Run("#state.pours"), "false1");
        Run("pour(5, 4, 3, 1)");
        Frames(6);
        Is("two at once", Run("#state.pours"), 2);
        Frames(120);
        Is(
            "and all is where it belongs",
            Run("state.jars[4]") + Run("state.jars[5]") + Run("#state.pours"),
            "[1,1,1,0][0,0,0,0]0"
        );
        // Nothing of a picture that somebody forgot: as high as the sand is.
        Is(
            "with the sand as high as it is",
            Do("look").text.Contains("\"corners\":[-3.8,-16.5,3.8,-16.5,5.3,-15,5.3,6.75"),
            true
        );

        // Each pair of places, so that no jar leaves the screen while it pours.
        Run("begin(20)");
        double widest = 0,
            least = 999;
        int places = Jars().Length;
        for (int from = 1; from <= places; from++)
        for (int to = 1; to <= places; to += 2)
        {
            if (from == to)
                continue;
            Run(
                "(function() for j = 1, #state.jars do for i = 1, 4 do state.jars[j][i] = 0 end end state.jars["
                    + from
                    + "][1] = 1 build() pour("
                    + from
                    + ", "
                    + to
                    + ", 1, 1) end)()"
            );
            for (int i = 0; i < 9; i++)
            {
                Frames(4);
                double[] at = Numbers(
                    Run(
                        "(function() local p, t = stage.place(jars["
                            + from
                            + "].whole), #state.pours return { p[1], p[2], t } end)()"
                    )
                );
                if (i == 4)
                {
                    widest = Math.Max(widest, Math.Abs(at[0]) + 19);
                    least = Math.Min(least, at[1]);
                }
            }
            Frames(70);
        }
        Is("a jar that pours stays on the screen: " + widest, widest < 47, true);

        // Numbers that somebody tries at once.
        foreach (
            string one in new[]
            {
                "SLOPE = 0",
                "LAYERS = 3",
                "KINDS = 2",
                "KINDS = 9",
                "EMPTY = 1",
                "SPEED = 5",
                "HEAP = 0",
            }
        )
        {
            string name = one.Substring(0, one.IndexOf(' ')),
                line = Text("sand.lua").Split('\n').Single(l => l.StartsWith("local " + name + " "));
            changed = Do("script", "sand.lua", Text("sand.lua").Replace(line, "local " + one), name != "SLOPE");
            Is(one, changed.ok, true);
            foreach ((int from, int to) in (Solve(Jars()) ?? new List<(int, int)>()).Take(6))
            {
                TapJar(from);
                TapJar(to);
                Frames(60);
            }
        }
        // While it plays, with jars of another height.
        Do("script", "sand.lua", Text("sand.lua"), true);
        Said();
        changed = Do("script", "sand.lua", Text("sand.lua").Replace("LAYERS = 4", "LAYERS = 5"));
        Frames(30);
        Is("other jars in the middle of a game", changed.ok + Said().Contains("error").ToString(), "TrueFalse");
    }

    static void SandLevels()
    {
        New("sand.lua");
        var wrong = new List<int>();
        int longest = 0;
        // The same on each phone, or the proof below is one for this machine.
        Is("the first level", Run("deal(1)"), "[[2,3,2,3],[2,2,1,1],[3,1,3,1],[0,0,0,0],[0,0,0,0]]");
        for (int level = 1; level <= 200; level++)
        {
            Run("state.jars = deal(" + level + ")");
            int[][] jars = Jars();
            foreach (IGrouping<int, int> color in jars.SelectMany(j => j).Where(c => c > 0).GroupBy(c => c))
                if (color.Count() != 4)
                    wrong.Add(level);
            List<(int, int)> way = Solve(jars);
            if (way == null)
                wrong.Add(level);
            longest = Math.Max(longest, way?.Count ?? 0);
        }
        Is("each of 200 levels can be solved", string.Join(",", wrong), "");
        Is("the longest way of the solver has some steps", longest > 20, true);

        // Somebody who taps anywhere, for a long time: no error, no frame with too much work, and nothing is left behind.
        var any = new System.Random(5);
        long most = 0;
        int things = 0,
            thingsAtFirst = 0;
        Run("begin(20)");
        for (int i = 0; i < 2500; i++)
        {
            if (i % 250 == 0)
                Run("begin(20)");
            game.Do(
                new ScriptGames.Command
                {
                    @do = "touch",
                    x = any.Next(-44, 45),
                    y = any.Next(-45, 50),
                    seconds = 0,
                }
            );
            for (int f = 0; f < 4; f++)
            {
                Frames(2);
                Calls(out long steps, out things);
                most = Math.Max(most, steps);
            }
            if (i == 20)
                thingsAtFirst = Scene.Made.Count;
        }
        Is("no frame takes more than a tenth of its steps: " + most, most < 500000, true);
        Is(
            "nothing is left behind: " + thingsAtFirst + " " + Scene.Made.Count,
            Scene.Made.Count < thingsAtFirst * 1.5,
            true
        );
        Is("no word of an error", Said().Contains("error"), false);
    }
}
