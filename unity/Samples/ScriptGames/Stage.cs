#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;
using System.Text;

namespace PocketWasm.Samples.Games
{
    /// <summary>What a sound is made of.</summary>
    public enum Tone
    {
        Soft,
        Square,
        Saw,
        Noise,
    }

    /// <summary>
    /// What a script can do, as "stage". Everything on the screen is a thing with a number. A script says once where a thing shall go and in which time, and C# moves it in each frame.
    /// The middle of the screen is 0, 0. x goes to the right and y goes up. A thing that is gone is no error: nothing happens.
    /// It knows nothing of Unity: StageView shows it.
    /// </summary>
    [Guest("stage")]
    public sealed partial class Stage
    {
        const int MostThings = 1500,
            MostLetters = 500,
            MostOfName = 40,
            MostKept = 100000, // letters that a game keeps on the device
            MostSounds = 8, // in a frame
            MostLooks = 500000; // at things and pairs in a frame, by Hits and Near, for no step of the script counts them

        internal World World { get; private set; } = new World();

        /// <summary>Puts another moment on the screen. What StageView made for a thing serves on when the thing is still there.</summary>
        internal void Set(World next)
        {
            foreach (Thing old in World.Things)
                if (old.Body != null)
                {
                    if (!old.IsGone && next.Find(old.Id) is Thing now && now.Body == null)
                        now.Body = old.Body;
                    else
                        Bodies.Add(old.Body);
                    old.Body = null;
                }
            foreach (Solid old in World.Space.Solids)
                if (old.Body != null)
                {
                    if (!old.IsGone && next.Space.Find(old.Id) is Solid now && now.Body == null)
                        now.Body = old.Body;
                    else
                        Bodies3D.Add(old.Body);
                    old.Body = null;
                }
            World = next;
            foreach (Thing t in next.Things)
                t.HasChanged = true;
            Set3D?.Invoke();
            // The finger holds nothing any more.
            held = ring = knob = 0;
            StickX = StickY = 0;
            Arrived.Clear();
            looks = 0;
        }

        /// <summary>The texts that one game keeps on the device.</summary>
        internal sealed class KeptTexts
        {
            public string Game = "";
            public readonly Dictionary<string, string> Texts = new Dictionary<string, string>();
            public int Letters; // in all of them, and in their names
            public bool HasChanged;
        }

        /// <summary>Those of the script that runs. ScriptGame brings them, and writes them to the device when they have changed.</summary>
        internal KeptTexts Kept = new KeptTexts();

        /// <summary>Pitch, last pitch, seconds.</summary>
        internal Action<float, float, float, Tone> Plays;

        /// <summary>The world in 3D: lets it go on by so many seconds, and forgets what it heard of another moment.</summary>
        internal Action<float> Moves;
        internal Action Set3D;
        internal Action<StringBuilder> Writes3D;
        int sounds,
            looks;

        readonly List<int> found = new List<int>();
        readonly List<Thing> some = new List<Thing>(),
            others = new List<Thing>();

        // ---- put things there

        /// <summary>How much of the world the screen shows at least, and the colour behind all. First 100 and 100.</summary>
        public void View(double width, double height, string back = "#1b2030")
        {
            World.Width = Size(width);
            World.Height = Size(height);
            World.Back = Colors.Of(back);
        }

        /// <summary>A picture of your own: a text for each row, and a letter for each point. w white, k black, r red, g green, b blue, y yellow, o orange, v violet, p pink, n brown, s gray, c cyan. A capital letter is darker, and a dot is a hole. All things with this picture change at once.</summary>
        public void Picture(string name, string[] rows)
        {
            if (rows.Length == 0 || rows.Length > 64 || World.Pictures.Count > 200)
                throw new ArgumentException("a picture has 1 to 64 rows, and a game 200 pictures");
            if (name.Length > MostOfName)
                throw new ArgumentException(
                    "the name of a picture has " + MostOfName + " letters at most: " + name.Length
                );
            foreach (string row in rows)
            {
                if (row.Length != rows[0].Length || row.Length == 0 || row.Length > 64)
                    throw new ArgumentException("all rows of \"" + name + "\" have the same length, 1 to 64");
                foreach (char letter in row)
                    Colors.OfLetter(letter);
            }
            World.Pictures[name] = rows;
            foreach (Thing t in World.Things)
                t.HasChanged = true;
        }

        /// <summary>Adds a thing and gives its number. look: circle, box, ring, triangle, diamond, star, glow, sand, or a picture of yours. Without a height it is as high as wide. A picture of yours in white keeps its colours.</summary>
        public int Add(string look, double x, double y, double width, double height = 0, string color = "white")
        {
            if (Array.IndexOf(Shapes, look) < 0 && !World.Pictures.ContainsKey(look))
                throw new ArgumentException(
                    "no picture \"" + look + "\": call picture first, or take one of " + string.Join(", ", Shapes)
                );
            return New(look, x, y, width, height == 0 ? width : height, color).Id;
        }

        internal static readonly string[] Shapes =
        {
            "circle",
            "box",
            "ring",
            "triangle",
            "diamond",
            "star",
            "glow",
            "sand", // a box full of grains
        };

        /// <summary>A text around this place. size: how high its letters are.</summary>
        public int Text(string words, double x, double y, double size, string color = "white")
        {
            Thing t = New("", x, y, size, size, color);
            t.Words = Short(words);
            t.Layer = 3;
            return t.Id;
        }

        /// <summary>A button. When the player presses it, touch gets "press" and its number.</summary>
        public int Button(string words, double x, double y, double width, double height, string color = "blue")
        {
            Thing t = New("box", x, y, width, height, color);
            t.Words = Short(words);
            t.Layer = 3;
            t.IsButton = true;
            return t.Id;
        }

        /// <summary>Gives a thing these corners in the place of its outline: [x, y, x, y] around its place, one after the other without a dent, 3 to 32 of them. With a colour for each corner they run into each other, and "#ffffff80" is half to be seen. Sand in a jar, light on glass, a hill. Call it again to change them.</summary>
        public void Corners(int thing, double[] points, string[] colors = null)
        {
            int n = points.Length / 2;
            if (n < 3 || n > 32 || points.Length % 2 != 0)
                throw new ArgumentException("corners are two numbers for each, and 3 to 32 corners");
            bool hasColors = colors != null && colors.Length > 0;
            if (hasColors && colors.Length != n)
                throw new ArgumentException("one colour for each corner: " + n + ", and not " + colors.Length);
            if (!(Find(thing) is Thing t))
                return;
            // A game changes them in each frame, so the lists stay. A moment that is kept has its own.
            if (t.Corners?.Length != points.Length)
                t.Corners = new float[points.Length];
            for (int i = 0; i < points.Length; i++)
                t.Corners[i] = Number(points[i]);
            if (!hasColors)
                t.Colors = null;
            else if (t.Colors?.Length != n)
            {
                t.Colors = new int[n];
                t.Alphas = new float[n];
            }
            for (int i = 0; hasColors && i < n; i++)
                t.Colors[i] = Colors.Of(colors[i], out t.Alphas[i]);
            t.HasChanged = true;
        }

        /// <summary>Lets a thing go along with another one, as it lies now: when that one moves, turns or gets smaller, so does this. When it goes, this one goes too. 0 lets it loose.</summary>
        public void Join(int thing, int to)
        {
            if (!(Find(thing) is Thing t))
                return;
            t.Whole = 0;
            if (!(Find(to) is Thing w) || w == t)
                return;
            if (w.Whole != 0 || World.Things.Exists(one => one.Whole == thing))
                throw new InvalidOperationException("what goes along with a thing has nothing that goes along with it");
            double angle = -w.Angle * Math.PI / 180,
                x = t.X - w.X,
                y = t.Y - w.Y;
            t.StopMoving();
            t.Whole = to;
            t.PartX = (float)(x * Math.Cos(angle) - y * Math.Sin(angle));
            t.PartY = (float)(x * Math.Sin(angle) + y * Math.Cos(angle));
            t.PartAngle = t.Angle - w.Angle;
        }

        // To find a thing takes some steps, and the parts of one stand beside each other.
        internal void GoAlong()
        {
            Thing w = null;
            int at = 0;
            float cos = 1,
                sin = 0;
            List<Thing> all = World.Things;
            foreach (Thing t in all)
            {
                if (t.Whole == 0 || t.IsGone)
                    continue;
                if (w == null || w.Id != t.Whole)
                {
                    at = 0;
                    for (int to = all.Count; at < to; )
                    {
                        int half = (at + to) / 2;
                        if (all[half].Id < t.Whole)
                            at = half + 1;
                        else
                            to = half;
                    }
                    w = at < all.Count && all[at].Id == t.Whole ? all[at] : null;
                    cos = w == null ? 1 : (float)Math.Cos(w.Angle * Math.PI / 180);
                    sin = w == null ? 0 : (float)Math.Sin(w.Angle * Math.PI / 180);
                }
                if (w == null || w.IsGone)
                {
                    t.IsGone = true;
                    continue;
                }
                float x = w.X + (t.PartX * cos - t.PartY * sin) * w.Scale,
                    y = w.Y + (t.PartX * sin + t.PartY * cos) * w.Scale;
                t.IsLeaving |= w.IsLeaving;
                t.HasChanged |= x != t.X || y != t.Y || w.Scale != t.Scale || w.Angle + t.PartAngle != t.Angle;
                t.X = x;
                t.Y = y;
                t.Scale = w.Scale;
                t.Angle = w.Angle + t.PartAngle;
            }
        }

        /// <summary>Takes a thing away. With seconds it gets smaller until it is gone, and no script finds it meanwhile.</summary>
        public void Remove(int thing, double seconds = 0)
        {
            if (!(Find(thing) is Thing t))
                return;
            t.IsLeaving = true;
            if (seconds <= 0)
                t.IsGone = true;
            else
                t.Scales = To(t.Scale, 0, seconds, Way.Smooth);
        }

        /// <summary>Writes a text, also onto a picture or a button.</summary>
        public void Label(int thing, string words)
        {
            if (!(Find(thing) is Thing t))
                return;
            t.Words = Short(words);
            t.Counts = null;
            t.HasChanged = true;
        }

        /// <summary>Lets a number run up or down to this value, with a text in front of it.</summary>
        public void Count(int thing, double value, double seconds = 0.4, string before = "")
        {
            if (!(Find(thing) is Thing t))
                return;
            t.Before = Short(before);
            t.Counts = To(t.Number, Number(value), seconds, Way.Smooth);
            if (t.Counts == null)
                t.Number = Number(value);
            Counted(t, 0);
        }

        /// <summary>Another colour. A picture of yours gets a touch of it.</summary>
        public void Paint(int thing, string color)
        {
            if (!(Find(thing) is Thing t))
                return;
            t.Color = Colors.Of(color);
            t.HasChanged = true;
        }

        /// <summary>What is above what, -30 to 30. Things begin at 0, texts and buttons at 3. From 10 on it is a window: it goes on when pace stops the game.</summary>
        public void Layer(int thing, int layer)
        {
            if (!(Find(thing) is Thing t))
                return;
            t.Layer = Math.Max(-30, Math.Min(30, layer));
            t.HasChanged = true;
        }

        /// <summary>Puts a thing into a group, for hits and near. Things of a group are the actors: they stay when the script changes, and all others go.</summary>
        public void Group(int thing, string name)
        {
            if (Find(thing) is Thing t)
                t.Group = Short(name);
        }

        // ---- move them. Told once

        /// <summary>Goes there in so many seconds. At its end arrived gets its number. 0 seconds: it is there at once.</summary>
        public void Move(int thing, double x, double y, double seconds = 0, Way way = Way.Smooth)
        {
            float toX = Number(x),
                toY = Number(y);
            if (!(Find(thing) is Thing t))
                return;
            t.StopMoving();
            t.HasChanged = true;
            if (seconds <= 0)
            {
                t.X = toX;
                t.Y = toY;
                return;
            }
            t.MoveX = To(t.X, toX, seconds, way);
            t.MoveY = To(t.Y, toY, seconds, way);
        }

        /// <summary>Gets larger or smaller. 1 is the size that it was made with.</summary>
        public void Scale(int thing, double factor, double seconds = 0, Way way = Way.Over)
        {
            if (!(Find(thing) is Thing t))
                return;
            t.HasChanged = true;
            t.Scales = To(t.Scale, Number(factor), seconds, way);
            if (seconds <= 0)
                t.Scale = Number(factor);
        }

        /// <summary>Turns to this angle in degrees, to the left. 0 is as it was made.</summary>
        public void Turn(int thing, double degrees, double seconds = 0)
        {
            if (!(Find(thing) is Thing t))
                return;
            t.HasChanged = true;
            t.Turns = To(t.Angle, Number(degrees), seconds, Way.Smooth);
            if (seconds <= 0)
                t.Angle = Number(degrees);
        }

        /// <summary>Goes along these points, [x, y, x, y], so far in each second. At the end arrived gets its number.</summary>
        public void Path(int thing, double[] points, double speed)
        {
            if (points.Length == 0 || points.Length % 2 != 0 || points.Length > 1000)
                throw new ArgumentException("a path has two numbers for each point, and up to 500 points");
            var path = new float[points.Length];
            for (int i = 0; i < path.Length; i++)
                path[i] = Number(points[i]);
            if (!(Find(thing) is Thing t))
                return;
            t.StopMoving();
            t.Path = path;
            t.PathAt = 0;
            t.Speed = Number(speed);
        }

        /// <summary>Runs after another thing, so far in each second. Things of one group that chase keep a little apart.</summary>
        public void Chase(int thing, int target, double speed)
        {
            if (!(Find(thing) is Thing t))
                return;
            t.StopMoving();
            t.Chases = target;
            t.Speed = Number(speed);
        }

        /// <summary>The player moves it with a finger anywhere on the screen, or with the arrow keys, so far in each second. It stays on the screen.</summary>
        public void Steer(int thing, double speed)
        {
            if (!(Find(thing) is Thing t))
                return;
            t.StopMoving();
            t.IsSteered = true;
            t.Speed = Number(speed);
        }

        /// <summary>The player can pull it with the finger. When it is let go, touch gets "drop" and its number.</summary>
        public void Drag(int thing, bool on = true)
        {
            if (Find(thing) is Thing t)
                t.CanDrag = on;
        }

        // ---- make it feel good

        /// <summary>The whole thing in one colour for a moment.</summary>
        public void Flash(int thing, string color = "white", double seconds = 0.1)
        {
            if (!(Find(thing) is Thing t))
                return;
            t.FlashColor = Colors.Of(color);
            t.FlashTime = Math.Min(Number(seconds), 5);
            t.HasChanged = true;
        }

        /// <summary>Sparks that fly apart.</summary>
        public void Burst(double x, double y, string color = "yellow", int count = 8)
        {
            float size = Math.Min(World.Width, World.Height) / 40;
            count = Math.Min(count, 40);
            for (int i = 0; i < count && World.Things.Count < MostThings; i++)
            {
                Thing t = New("circle", x, y, size, size, color);
                double angle = (i + Any()) * 2 * Math.PI / count,
                    speed = size * (8 + 12 * Any());
                t.SpeedX = (float)(Math.Cos(angle) * speed);
                t.SpeedY = (float)(Math.Sin(angle) * speed);
                t.Layer = 4;
                Leave(t, 0.35 + 0.2 * Any());
            }
        }

        /// <summary>A text that goes up and away, such as "+5".</summary>
        public void Rise(string words, double x, double y, string color = "white", double size = 0)
        {
            if (World.Things.Count >= MostThings)
                return;
            double high = size > 0 ? size : Math.Min(World.Width, World.Height) / 18;
            Thing t = New("", x, y, high, high, color);
            t.Words = Short(words);
            t.Layer = 8;
            t.MoveY = To(t.Y, t.Y + (float)high * 2, 0.8, Way.Smooth);
            t.MoveX = To(t.X, t.X, 0.8, Way.Smooth);
            t.IsOurs = t.IsLeaving = true;
            t.Fades = To(1, 0, 0.8, Way.Straight);
        }

        /// <summary>The whole screen shakes. 1 is a little.</summary>
        public void Shake(double strength = 1, double seconds = 0.25)
        {
            World.Shake = Math.Min(10, Number(strength));
            World.ShakeTime = Math.Min(2, Number(seconds));
        }

        /// <summary>A sound from one pitch to another, such as sound(400, 800, 0.1).</summary>
        public void Sound(double from, double to, double seconds = 0.1, Tone tone = Tone.Soft)
        {
            // More than some at once is only noise.
            if (sounds++ < MostSounds)
                Plays?.Invoke(
                    Math.Max(20, Math.Min(8000, Number(from))),
                    Math.Max(20, Math.Min(8000, Number(to))),
                    Math.Max(0.02f, Math.Min(2, Number(seconds))),
                    tone
                );
        }

        // ---- ask

        /// <summary>Where a thing is, [x, y], or an empty list when it is gone.</summary>
        public double[] Place(int thing)
        {
            return Find(thing) is Thing t ? new double[] { t.X, t.Y } : new double[0];
        }

        /// <summary>Where the finger is, [x, y], or an empty list when it is not on the screen.</summary>
        public double[] Finger()
        {
            return isDown ? new double[] { fingerX, fingerY } : new double[0];
        }

        /// <summary>All pairs of two groups that touch now, in one list: [first, second, first, second].</summary>
        public int[] Hits(string first, string second)
        {
            All(first, some);
            All(second, others);
            Look(first == second ? some.Count * (some.Count - 1) / 2 : some.Count * others.Count);
            found.Clear();
            for (int i = 0; i < some.Count; i++)
            for (int k = first == second ? i + 1 : 0; k < others.Count; k++)
            {
                Thing a = some[i],
                    b = others[k];
                float x = a.X - b.X,
                    y = a.Y - b.Y,
                    far = a.Radius + b.Radius;
                if (x * x + y * y >= far * far)
                    continue;
                found.Add(a.Id);
                found.Add(b.Id);
            }
            return found.ToArray();
        }

        /// <summary>The things of a group around a place, the nearest first.</summary>
        public int[] Near(double x, double y, double radius, string group)
        {
            All(group, some);
            Look(0);
            var far = new double[some.Count];
            var ids = new int[some.Count];
            int count = 0;
            foreach (Thing t in some)
            {
                double dx = t.X - x,
                    dy = t.Y - y,
                    d = dx * dx + dy * dy;
                if (d > radius * radius)
                    continue;
                // Into its place. Array.Sort with two arrays would be some KB of code of .NET.
                int at = count++;
                for (; at > 0 && far[at - 1] > d; at--)
                {
                    far[at] = far[at - 1];
                    ids[at] = ids[at - 1];
                }
                far[at] = d;
                ids[at] = t.Id;
            }
            Array.Resize(ref ids, count);
            return ids;
        }

        // ---- time, and what stays on the device

        /// <summary>How fast the game goes: 0 stops it, 0.3 is slow motion. Things from layer 10 on go on.</summary>
        public void Pace(double factor)
        {
            World.Pace = Math.Max(0, Math.Min(4, Number(factor)));
        }

        /// <summary>Keeps a text on the device, for this game only. All of them together have room for 100,000 letters.</summary>
        public void Save(string name, string text)
        {
            if (name.Length > MostOfName || text.Length > 10000)
                throw new ArgumentException("a name of 40 letters and a text of 10000 are the most");
            int letters =
                Kept.Letters + text.Length + (Kept.Texts.TryGetValue(name, out string old) ? -old.Length : name.Length);
            if (letters > MostKept)
                throw new InvalidOperationException(
                    "the texts that a game keeps have " + MostKept + " letters together at most: " + letters
                );
            Kept.Letters = letters;
            Kept.Texts[name] = text;
            Kept.HasChanged = true;
        }

        /// <summary>The text that was kept, or an empty one.</summary>
        public string Load(string name)
        {
            return Kept.Texts.TryGetValue(name, out string text) ? text : "";
        }

        // ---- the host's side

        readonly Random random = new Random();

        double Any()
        {
            return random.NextDouble();
        }

        static float Number(double value)
        {
            if (!(Math.Abs(value) <= 1e6))
                throw new ArgumentException("not a number that the stage can take: " + value);
            return (float)value;
        }

        static float Size(double value)
        {
            if (!(value > 0 && value <= 1e5))
                throw new ArgumentException("not a size: " + value);
            return (float)value;
        }

        static string Short(string words)
        {
            return words.Length > MostLetters ? words.Substring(0, MostLetters) : words;
        }

        static Tween To(float from, float to, double seconds, Way way)
        {
            return seconds <= 0
                ? null
                : new Tween
                {
                    From = from,
                    To = to,
                    Length = Number(seconds),
                    Way = way,
                };
        }

        Thing New(string look, double x, double y, double width, double height, string color)
        {
            if (World.Things.Count >= MostThings)
                throw new InvalidOperationException("there are " + MostThings + " things already: remove some");
            var t = new Thing
            {
                Look = look,
                X = Number(x),
                Y = Number(y),
                Width = Size(width),
                Height = Size(height),
                Color = Colors.Of(color),
            };
            World.Add(t);
            return t;
        }

        // One of ours goes by itself.
        void Leave(Thing t, double seconds)
        {
            t.IsOurs = t.IsLeaving = true;
            t.Scales = To(1, 0, seconds, Way.Straight);
        }

        internal Thing Find(int thing)
        {
            return World.Find(thing);
        }

        void All(string group, List<Thing> to)
        {
            to.Clear();
            if (group.Length > 0)
                foreach (Thing t in World.Things)
                    if (!t.IsLeaving && t.Group == group)
                        to.Add(t);
        }

        // To find a group is work too, also one that nobody has.
        void Look(int pairs)
        {
            if (World.Things.Count + pairs > MostLooks - looks)
                throw new InvalidOperationException(
                    "stage.hits and stage.near compare "
                        + MostLooks
                        + " things in a frame at most: make the groups smaller, or ask less often"
                );
            looks += World.Things.Count + pairs;
        }

        void Counted(Thing t, float seconds)
        {
            t.Number = t.Counts == null ? t.Number : t.Counts.Step(seconds);
            t.Words = t.Before + Math.Round(t.Number).ToString(System.Globalization.CultureInfo.InvariantCulture);
            t.HasChanged = true;
        }

        /// <summary>Things whose way ended, and the script has not heard of it yet.</summary>
        internal readonly List<int> Arrived = new List<int>();

        /// <summary>One frame: everything goes on by so many seconds.</summary>
        internal void Step(float seconds)
        {
            sounds = looks = 0;
            float game = seconds * World.Pace;
            if (World.ShakeTime > 0)
                World.ShakeTime -= seconds;
            List<Thing> all = World.Things;
            int left = 0;
            for (int i = 0; i < all.Count; i++)
            {
                Thing t = all[i];
                float time = t.Layer >= 10 ? seconds : game;
                if (time > 0 && !t.IsGone)
                    Step(t, time);
                // Also while a window has stopped the game: the player buys there.
                if (t.Counts != null)
                {
                    Counted(t, seconds);
                    if (t.Counts.IsDone)
                        t.Counts = null;
                }
                if (!t.IsGone)
                    all[left++] = t;
                else if (t.Body != null)
                    Bodies.Add(t.Body);
            }
            all.RemoveRange(left, all.Count - left);
            if (game > 0)
                KeepApart(game);
            Moves?.Invoke(game);
        }

        /// <summary>What StageView made for things that are gone.</summary>
        internal readonly List<object> Bodies = new List<object>(),
            Bodies3D = new List<object>();

        void Step(Thing t, float seconds)
        {
            if (t.FlashTime > 0)
            {
                t.FlashTime -= seconds;
                t.HasChanged |= t.FlashTime <= 0;
            }
            if (t.Scales != null)
            {
                t.Scale = t.Scales.Step(seconds);
                t.HasChanged = true;
                if (t.Scales.IsDone)
                {
                    t.Scales = null;
                    t.IsGone = t.IsLeaving;
                }
            }
            if (t.Turns != null)
            {
                t.Angle = t.Turns.Step(seconds);
                t.HasChanged = true;
                if (t.Turns.IsDone)
                    t.Turns = null;
            }
            if (t.Fades != null)
            {
                t.Alpha = t.Fades.Step(seconds);
                t.HasChanged = true;
                t.IsGone |= t.Fades.IsDone;
            }
            if (t.SpeedX != 0 || t.SpeedY != 0)
                Go(t, t.SpeedX * seconds, t.SpeedY * seconds);
            if (t.IsHeld)
                return;
            if (t.MoveX != null)
            {
                t.X = t.MoveX.Step(seconds);
                t.Y = t.MoveY.Step(seconds);
                t.HasChanged = true;
                if (t.MoveX.IsDone)
                    Ends(t);
            }
            else if (t.Path != null)
                Along(t, t.Speed * seconds);
            else if (t.Chases != 0 && Find(t.Chases) is Thing target)
            {
                float x = target.X - t.X,
                    y = target.Y - t.Y,
                    far = (float)Math.Sqrt(x * x + y * y),
                    step = Math.Min(t.Speed * seconds, far - (t.Radius + target.Radius) * 0.6f);
                if (step > 0)
                    Go(t, x / far * step, y / far * step);
            }
            else if (t.IsSteered && (StickX != 0 || StickY != 0))
            {
                float x = (World.Width - t.Width) / 2,
                    y = (World.Height - t.Height) / 2,
                    step = t.Speed * seconds;
                t.X = Math.Max(-x, Math.Min(x, t.X + StickX * step));
                t.Y = Math.Max(-y, Math.Min(y, t.Y + StickY * step));
                t.HasChanged = true;
            }
        }

        static void Go(Thing t, float x, float y)
        {
            t.X += x;
            t.Y += y;
            t.HasChanged = true;
        }

        void Ends(Thing t)
        {
            t.MoveX = t.MoveY = null;
            t.Path = null;
            if (!t.IsLeaving && Arrived.Count < MostThings)
                Arrived.Add(t.Id);
        }

        void Along(Thing t, float way)
        {
            while (way > 0)
            {
                float x = t.Path[t.PathAt] - t.X,
                    y = t.Path[t.PathAt + 1] - t.Y,
                    far = (float)Math.Sqrt(x * x + y * y);
                if (way < far)
                {
                    Go(t, x / far * way, y / far * way);
                    return;
                }
                Go(t, x, y);
                way -= far;
                t.PathAt += 2;
                if (t.PathAt < t.Path.Length)
                    continue;
                Ends(t);
                return;
            }
        }

        // Without this all who chase the same one would stand on one place.
        void KeepApart(float seconds)
        {
            some.Clear();
            foreach (Thing t in World.Things)
                if (t.Chases != 0 && !t.IsLeaving && some.Count < 200)
                    some.Add(t);
            float part = Math.Min(0.5f, seconds * 6);
            for (int i = 0; i < some.Count; i++)
            for (int k = i + 1; k < some.Count; k++)
            {
                Thing a = some[i],
                    b = some[k];
                float x = b.X - a.X,
                    y = b.Y - a.Y,
                    wanted = a.Radius + b.Radius,
                    far = x * x + y * y;
                if (far >= wanted * wanted || a.Group != b.Group)
                    continue;
                far = (float)Math.Sqrt(far);
                float push = (wanted - far) * part / Math.Max(far, 0.01f);
                // Two on the very same place: one goes to the side.
                if (far < 0.01f)
                    x = 0.01f;
                Go(a, -x * push, -y * push);
                Go(b, x * push, y * push);
            }
        }

        // ---- the finger

        /// <summary>Where the stick points, or the arrow keys: up to 1 long.</summary>
        internal float StickX,
            StickY;

        /// <summary>What the script hears: "down", "up", "press" of a button, "drop" of a thing that was pulled.</summary>
        internal Action<string, float, float, int> Touched;
        int held, // the button or the thing under the finger
            ring,
            knob;
        float fromX,
            fromY,
            fingerX,
            fingerY;
        bool isDown;

        /// <summary>The finger, in each frame: whether it is on the screen, and where.</summary>
        internal void Finger(bool down, float x, float y)
        {
            Thing t = Find(held);
            fingerX = x;
            fingerY = y;
            if (down && !isDown)
            {
                isDown = true;
                t = Under(x, y, true);
                if (t != null && (t.IsButton || t.CanDrag))
                {
                    held = t.Id;
                    t.IsHeld = t.CanDrag;
                    t.Scales = To(t.Scale, t.CanDrag ? 1.2f : 0.92f, 0.08, Way.Smooth);
                    if (t.CanDrag)
                        t.StopMoving();
                    return;
                }
                fromX = x;
                fromY = y;
                bool isSteered = false;
                foreach (Thing one in World.Things)
                    isSteered |= one.IsSteered && !one.IsLeaving;
                if (World.Pace > 0 && isSteered)
                {
                    ring = Ours("ring", x, y, 0.2f);
                    knob = Ours("circle", x, y, 0.09f);
                }
                Touched?.Invoke("down", x, y, Under(x, y, false)?.Id ?? 0);
            }
            else if (down && t != null && t.IsHeld)
            {
                t.X = x;
                t.Y = y;
                t.HasChanged = true;
            }
            else if (down && ring != 0)
            {
                float far = Math.Min(World.Width, World.Height) * 0.08f,
                    dx = (x - fromX) / far,
                    dy = (y - fromY) / far,
                    length = Math.Max(1, (float)Math.Sqrt(dx * dx + dy * dy));
                StickX = dx / length;
                StickY = dy / length;
                Move(knob, fromX + StickX * far, fromY + StickY * far);
            }
            else if (!down && isDown)
            {
                isDown = false;
                held = 0;
                Remove(ring);
                Remove(knob);
                if (ring != 0)
                    StickX = StickY = 0;
                ring = knob = 0;
                if (t == null)
                {
                    Touched?.Invoke("up", x, y, 0);
                    return;
                }
                t.Scales = To(t.Scale, 1, 0.2, Way.Over);
                bool isDrop = t.IsHeld;
                t.IsHeld = false;
                t.HasChanged = true;
                if (isDrop || Under(x, y, true) == t)
                    Touched?.Invoke(isDrop ? "drop" : "press", x, y, t.Id);
            }
        }

        int Ours(string look, float x, float y, float part)
        {
            float size = Math.Min(World.Width, World.Height) * part;
            Thing t = New(look, x, y, size, size, "white");
            t.Alpha = 0.35f;
            t.Layer = 9;
            t.IsOurs = true;
            return t.Id;
        }

        // The uppermost thing there, but no text. For a press only a button, what can be pulled, and a box, which covers what is below it: a picture on a button lets the finger through.
        Thing Under(float x, float y, bool forPress)
        {
            Thing top = null;
            foreach (Thing t in World.Things)
                if (
                    !t.IsText
                    && !t.IsLeaving
                    && !t.IsOurs
                    && (!forPress || t.IsButton || t.CanDrag || t.Look == "box")
                    && Math.Abs(x - t.X) <= t.Width * t.Scale / 2
                    && Math.Abs(y - t.Y) <= t.Height * t.Scale / 2
                    && (top == null || t.Layer >= top.Layer)
                )
                    top = t;
            return top;
        }

        // ---- the screen as text, for who has no window

        /// <summary>All that is on the screen, as JSON. tools/live makes a picture of it.</summary>
        internal string Look()
        {
            var b = new StringBuilder("{\"width\":");
            b.Append(Json.Of(World.Width)).Append(",\"height\":").Append(Json.Of(World.Height));
            b.Append(",\"back\":\"").Append(Colors.Text(World.Back)).Append("\",\"pace\":").Append(Json.Of(World.Pace));
            b.Append(",\"things\":[");
            string comma = "";
            foreach (Thing t in World.Things)
            {
                if (t.IsGone)
                    continue;
                b.Append(comma).Append("{\"id\":").Append(t.Id).Append(",\"look\":").Append(Json.Of(t.Look));
                b.Append(",\"x\":").Append(Json.Of(t.X)).Append(",\"y\":").Append(Json.Of(t.Y));
                b.Append(",\"width\":").Append(Json.Of(t.Width * t.Scale));
                b.Append(",\"height\":").Append(Json.Of(t.Height * t.Scale));
                b.Append(",\"color\":\"").Append(Colors.Text(t.FlashTime > 0 ? t.FlashColor : t.Color)).Append('"');
                b.Append(",\"layer\":").Append(t.Layer);
                if (t.Words.Length > 0)
                    b.Append(",\"words\":").Append(Json.Of(t.Words));
                if (t.Group.Length > 0)
                    b.Append(",\"group\":").Append(Json.Of(t.Group));
                if (t.Angle != 0)
                    b.Append(",\"angle\":").Append(Json.Of(t.Angle));
                if (t.Alpha != 1)
                    b.Append(",\"alpha\":").Append(Json.Of(t.Alpha));
                if (t.Corners != null)
                    b.Append(",\"corners\":").Append(Json.Of(t.Corners)).Append(",\"scale\":").Append(Json.Of(t.Scale));
                if (t.Corners != null && t.Colors != null)
                    b.Append(",\"colors\":").Append(Json.Of(Array.ConvertAll(t.Colors, Colors.Text)));
                if (t.Corners != null && t.Colors != null)
                    b.Append(",\"alphas\":").Append(Json.Of(t.Alphas));
                if (t.IsButton)
                    b.Append(",\"button\":true");
                if (t.IsOurs)
                    b.Append(",\"spark\":true");
                b.Append('}');
                comma = ",";
            }
            b.Append("],\"pictures\":{");
            comma = "";
            foreach (KeyValuePair<string, string[]> one in World.Pictures)
            {
                b.Append(comma).Append(Json.Of(one.Key)).Append(':').Append(Json.Of(one.Value));
                comma = ",";
            }
            b.Append('}');
            if (World.Space.IsOn)
                Writes3D?.Invoke(b);
            return b.Append('}').ToString();
        }
    }
}
#endif
