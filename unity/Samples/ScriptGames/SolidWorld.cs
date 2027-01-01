#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;

namespace PocketWasm.Samples.Games
{
    /// <summary>
    /// What a script can do in 3D, as "world": solid things that fall, roll and knock each other over, and from where one looks at them. Unity does the physics and the picture, and the script has the rules.
    /// x goes to the right, y up and z away from who looks first. Sizes are metres. "stage" lies in front of it all: texts, buttons, the finger and sounds. Its shake and pace count here too.
    /// It knows nothing of Unity: SolidView shows it.
    /// </summary>
    [Guest("world")]
    public sealed partial class SolidWorld
    {
        const int MostSolids = 200,
            MostStuffs = 50,
            MostKnocks = 100;

        /// <summary>Half of what the smaller side of the screen sees, one metre away.</summary>
        internal const float Lens = 0.3f;

        static readonly string[] forms = { "box", "ball", "post", "barrel", "cone", "rock" };

        readonly Stage stage;

        internal SolidWorld(Stage stage)
        {
            this.stage = stage;
            stage.Moves = Step;
            stage.Set3D = knocks.Clear;
            stage.Writes3D = Write;
        }

        internal Space Space
        {
            get { return stage.World.Space; }
        }

        // ---- who shows it

        /// <summary>Lets all go on by so many seconds.</summary>
        internal Action<float> Falls = null;

        internal delegate int Cast(float[] from, float[] along, float[] meets);

        /// <summary>The thing that a ray meets first, or 0, and where.</summary>
        internal Cast Casts = null;

        /// <summary>Bits that fly: place, colour, how many, how large.</summary>
        internal Action<float[], int, int, float> Bursts = null;

        /// <summary>How much the screen shows from its middle, as the stage counts.</summary>
        internal float HalfWide = 50,
            HalfHigh = 50;

        readonly List<double> knocks = new List<double>();

        internal void Knock(int one, int other, float hard)
        {
            if (knocks.Count >= MostKnocks * 3)
                return;
            knocks.Add(one);
            knocks.Add(other);
            knocks.Add(hard);
        }

        void Step(float seconds)
        {
            Space s = Space;
            Look(ref s.Turns, ref s.Turn, seconds);
            Look(ref s.Tilts, ref s.Tilt, seconds);
            Look(ref s.Fars, ref s.Far, seconds);
            Look(ref s.Highs, ref s.High, seconds);
            foreach (Solid one in s.Solids)
            {
                one.FlashTime -= seconds;
                if (one.Scales != null)
                {
                    one.Scale = one.Scales.Step(seconds);
                    one.IsGone |= one.Scales.IsDone;
                }
                if (one.MoveX == null)
                    continue;
                one.X = one.MoveX.Step(seconds);
                one.Y = one.MoveY.Step(seconds);
                one.Z = one.MoveZ.Step(seconds);
                if (one.MoveX.IsDone)
                    one.MoveX = one.MoveY = one.MoveZ = null;
            }
            if (seconds > 0)
                Falls?.Invoke(seconds);
            int left = 0;
            foreach (Solid one in s.Solids)
            {
                // So far away nobody sees it, and it would fall for ever.
                one.IsGone |= !(Math.Abs(one.X) + Math.Abs(one.Y) + Math.Abs(one.Z) < 1000);
                if (one.IsGone && one.Body != null)
                    stage.Bodies3D.Add(one.Body);
                left += one.IsGone ? 0 : 1;
            }
            if (left < s.Solids.Count)
                s.Solids.RemoveAll(one => one.IsGone);
        }

        static void Look(ref Tween way, ref float value, float seconds)
        {
            if (way == null)
                return;
            value = way.Step(seconds);
            if (way.IsDone)
                way = null;
        }

        // ---- what scripts call

        static float Number(double value)
        {
            if (!(Math.Abs(value) <= 1000))
                throw new ArgumentException("not a number that the world can take, -1000 to 1000: " + value);
            return (float)value;
        }

        static float Size(double value)
        {
            if (!(value >= 0.02 && value <= 200))
                throw new ArgumentException("not a size, 0.02 to 200 metres: " + value);
            return (float)value;
        }

        /// <summary>From where one looks: turned so many degrees around the middle, so many degrees from above, so far away, and at a middle of this height. The first call puts the world on the screen, behind all things of the stage.</summary>
        public void Look(
            double turn,
            double tilt,
            double far,
            double high = 0,
            double seconds = 0,
            Way way = Way.Smooth
        )
        {
            Space s = Space;
            s.IsOn = true;
            s.Turns = To(ref s.Turn, Number(turn), seconds, way);
            s.Tilts = To(ref s.Tilt, Math.Max(-89, Math.Min(89, Number(tilt))), seconds, way);
            s.Fars = To(ref s.Far, Size(far), seconds, way);
            s.Highs = To(ref s.High, Number(high), seconds, way);
        }

        static Tween To(ref float value, float to, double seconds, Way way)
        {
            if (seconds > 0)
                return new Tween
                {
                    From = value,
                    To = to,
                    Length = Number(seconds),
                    Way = way,
                };
            value = to;
            return null;
        }

        /// <summary>The colours behind all, above and below.</summary>
        public void Sky(string top, string bottom)
        {
            Space.Top = Colors.Of(top);
            Space.Bottom = Colors.Of(bottom);
        }

        /// <summary>Something that things are made of. kind: plain, wood, stone, glass or metal. weight: of a cubic metre, and wood has 1. bounce: 0 to 1. grip: 0 is ice. The same name again changes all things that are made of it.</summary>
        public void Material(
            string name,
            string color,
            string kind = "plain",
            double weight = 1,
            double bounce = 0,
            double grip = 0.6
        )
        {
            int at = Array.IndexOf(Stuff.Kinds, kind);
            if (at < 0)
                throw new ArgumentException("no kind \"" + kind + "\": one of " + string.Join(", ", Stuff.Kinds));
            if (!(weight >= 0.01 && weight <= 100 && bounce >= 0 && bounce <= 1 && grip >= 0 && grip <= 1))
                throw new ArgumentException("weight is 0.01 to 100, bounce 0 to 1 and grip 0 to 1");
            if (name.Length > 40 || Space.Stuffs.Count >= MostStuffs && !Space.Stuffs.ContainsKey(name))
                throw new ArgumentException("a game has " + MostStuffs + " materials at most, with up to 40 letters");
            Space.Stuffs[name] = new Stuff
            {
                Color = Colors.Of(color),
                Kind = at,
                Weight = (float)weight,
                Bounce = (float)bounce,
                Grip = (float)grip,
            };
        }

        /// <summary>Adds a solid thing and gives its number. form: box, ball, post, barrel, cone or rock. x, y, z is its middle. turn: in degrees around the axis that goes up. isFixed: it stays where it is, whatever hits it.</summary>
        public int Add(
            string form,
            double x,
            double y,
            double z,
            double wide,
            double high,
            double deep,
            string material,
            double turn = 0,
            bool isFixed = false
        )
        {
            if (Falls == null)
                throw new InvalidOperationException(
                    "this project has no physics: add Physics in the Package Manager, under Unity's own packages"
                );
            if (Array.IndexOf(forms, form) < 0)
                throw new ArgumentException("no form \"" + form + "\": one of " + string.Join(", ", forms));
            if (!Space.Stuffs.ContainsKey(material))
                throw new ArgumentException("no material \"" + material + "\": call world.material first");
            // What a script took away in this frame is still in the list.
            int others = 0;
            foreach (Solid one in Space.Solids)
                others += one.IsGone ? 0 : 1;
            if (others >= MostSolids)
                throw new InvalidOperationException("there are " + MostSolids + " solid things already: remove some");
            var s = new Solid
            {
                // No thing of the stage has the same number.
                Id = ++stage.World.Last,
                Form = form,
                X = Number(x),
                Y = Number(y),
                Z = Number(z),
                Wide = Size(wide),
                High = Size(high),
                Deep = Size(deep),
                Made = material,
                Turn = Turn.Around(Number(turn)),
                IsFixed = isFixed,
            };
            Space.Solids.Add(s);
            return s.Id;
        }

        /// <summary>Makes a thing a part of another one, as it lies now: a tree and its pot. Both go together from then on, and the number of the other one is that of both.</summary>
        public void Join(int part, int whole)
        {
            if (!(Space.Find(part) is Solid p) || !(Space.Find(whole) is Solid w) || p == w)
                return;
            if (p.Whole != 0 || w.Whole != 0 || Space.Solids.Exists(s => s.Whole == part))
                throw new InvalidOperationException("a part has one whole, and no parts of its own");
            Turn back = w.Turn.Back();
            p.Whole = whole;
            p.PartX = p.X - w.X;
            p.PartY = p.Y - w.Y;
            p.PartZ = p.Z - w.Z;
            back.Apply(ref p.PartX, ref p.PartY, ref p.PartZ);
            p.PartTurn = back.Of(p.Turn);
            p.HasMoved = w.HasMoved = true;
        }

        /// <summary>Takes a thing away with its parts. With seconds it gets smaller until it is gone, and no script finds it meanwhile.</summary>
        public void Remove(int thing, double seconds = 0)
        {
            if (Space.Find(thing) == null)
                return;
            foreach (Solid s in Space.Solids)
                if (s.Id == thing || s.Whole == thing)
                {
                    s.IsLeaving = true;
                    s.IsGone = seconds <= 0;
                    s.Scales = To(ref s.Scale, 0, seconds, Way.Straight);
                }
        }

        /// <summary>Puts a thing into a group. Things of a group stay when the script changes, and all others go.</summary>
        public void Group(int thing, string name)
        {
            if (Space.Find(thing) is Solid s)
                s.Group = name.Length > 40 ? name.Substring(0, 40) : name;
        }

        /// <summary>Goes there in so many seconds. One that is fixed pushes away what stands in its way.</summary>
        public void Move(int thing, double x, double y, double z, double seconds = 0, Way way = Way.Smooth)
        {
            float toX = Number(x),
                toY = Number(y),
                toZ = Number(z);
            if (!(Space.Find(thing) is Solid s) || s.Whole != 0)
                return;
            s.MoveX = To(ref s.X, toX, seconds, way);
            s.MoveY = To(ref s.Y, toY, seconds, way);
            s.MoveZ = To(ref s.Z, toZ, seconds, way);
            s.HasMoved |= seconds <= 0;
        }

        /// <summary>Makes a thing faster by so many metres in a second.</summary>
        public void Push(int thing, double x, double y, double z)
        {
            float moreX = Number(x),
                moreY = Number(y),
                moreZ = Number(z);
            if (!(Space.Find(thing) is Solid s) || s.IsFixed)
                return;
            s.SpeedX += moreX;
            s.SpeedY += moreY;
            s.SpeedZ += moreZ;
            s.HasSpeed = true;
            s.IsAsleep = false;
        }

        /// <summary>Pushes all things around a place away from it: the near ones by power metres in a second, those at the end of far by nothing, and heavy ones by less.</summary>
        public void Blast(double x, double y, double z, double far, double power)
        {
            float most = Size(far),
                hard = Number(power),
                atX = Number(x),
                atY = Number(y),
                atZ = Number(z);
            foreach (Solid s in Space.Solids)
            {
                float toX = s.X - atX,
                    toY = s.Y - atY,
                    toZ = s.Z - atZ,
                    away = (float)Math.Sqrt(toX * toX + toY * toY + toZ * toZ);
                if (s.IsFixed || s.Whole != 0 || s.IsLeaving || away >= most)
                    continue;
                float part = hard * (1 - away / most) / (float)Math.Sqrt(Space.Stuffs[s.Made].Weight);
                away = Math.Max(away, 0.01f);
                s.SpeedX += toX / away * part;
                // Up a little: what lies on the floor flies too.
                s.SpeedY += (toY / away + 0.3f) * part;
                s.SpeedZ += toZ / away * part;
                s.SpinX += toZ / away * part;
                s.SpinZ -= toX / away * part;
                s.HasSpeed = true;
                s.IsAsleep = false;
            }
        }

        /// <summary>How much faster things fall with each second. First 10, as on earth. Below 0 they fall up.</summary>
        public void Gravity(double down)
        {
            if (Space.Pull == Number(down))
                return;
            Space.Pull = Number(down);
            // Who sleeps would not hear of it.
            foreach (Solid s in Space.Solids)
            {
                s.HasSpeed = true;
                s.IsAsleep = false;
            }
        }

        /// <summary>The whole thing in one colour for a moment.</summary>
        public void Flash(int thing, string color = "white", double seconds = 0.1)
        {
            int to = Colors.Of(color);
            if (Space.Find(thing) == null)
                return;
            foreach (Solid s in Space.Solids)
                if (s.Id == thing || s.Whole == thing)
                {
                    s.FlashColor = to;
                    s.FlashTime = Math.Min(Number(seconds), 5);
                }
        }

        /// <summary>Bits that fly apart and fall: splinters, dust, pieces of glass. 60 at most in one call.</summary>
        public void Burst(double x, double y, double z, string color = "white", int count = 12, double size = 0.15)
        {
            Bursts?.Invoke(
                new[] { Number(x), Number(y), Number(z) },
                Colors.Of(color),
                Math.Max(0, Math.Min(60, count)),
                Size(size)
            );
        }

        // ---- ask

        /// <summary>Where a thing is, [x, y, z], or an empty list when it is gone.</summary>
        public double[] Place(int thing)
        {
            return Space.Find(thing) is Solid s ? new double[] { s.X, s.Y, s.Z } : new double[0];
        }

        /// <summary>All things whose middle is below this height, without those that are fixed.</summary>
        public int[] Below(double high)
        {
            var found = new List<int>();
            foreach (Solid s in Space.Solids)
                if (!s.IsFixed && !s.IsLeaving && !s.IsGone && s.Whole == 0 && s.Y < high)
                    found.Add(s.Id);
            return found.ToArray();
        }

        /// <summary>Who hit whom since you asked last, in one list: [one, other, how hard, one, other, how hard]. How hard is by how many metres in a second the lighter one got faster or slower. Only those of least and more, 100 at most.</summary>
        public double[] Knocks(double least = 1)
        {
            int n = 0;
            for (int i = 0; i < knocks.Count; i += 3)
                n += knocks[i + 2] >= least ? 3 : 0;
            var some = new double[n];
            n = 0;
            for (int i = 0; i < knocks.Count; i += 3)
                if (knocks[i + 2] >= least)
                    for (int k = 0; k < 3; k++)
                        some[n++] = knocks[i + k];
            knocks.Clear();
            return some;
        }

        /// <summary>True when all things have come to rest.</summary>
        public bool Still()
        {
            foreach (Solid s in Space.Solids)
                if (!s.IsFixed && !s.IsLeaving && !s.IsGone && s.Whole == 0 && !s.IsAsleep)
                    return false;
            return true;
        }

        /// <summary>What lies under this place of the screen, as the stage counts: [thing, x, y, z] with the point that one sees there. For the sky thing is 0, and the point is as far away as the middle of the world.</summary>
        public double[] Under(double x, double y)
        {
            if (Casts == null || !(Math.Abs(x) < 1e6) || !(Math.Abs(y) < 1e6))
                return new double[0];
            float[] e = Eyes(),
                along = new float[3],
                meets = new float[3];
            float part = Lens / Math.Min(HalfWide, HalfHigh),
                right = (float)x * part,
                up = (float)y * part;
            for (int i = 0; i < 3; i++)
                along[i] = e[3 + i] + e[6 + i] * right + e[9 + i] * up;
            int thing = Casts(new[] { e[0], e[1], e[2] }, along, meets);
            for (int i = 0; thing == 0 && i < 3; i++)
                meets[i] = e[i] + along[i] * Space.Far;
            return new double[] { thing, meets[0], meets[1], meets[2] };
        }

        /// <summary>Where a place of the world is on the screen, [x, y] as the stage counts, or an empty list when it is behind who looks.</summary>
        public double[] Seen(double x, double y, double z)
        {
            float[] e = Eyes();
            double toX = Number(x) - e[0],
                toY = Number(y) - e[1],
                toZ = Number(z) - e[2],
                far = toX * e[3] + toY * e[4] + toZ * e[5],
                part = Math.Min(HalfWide, HalfHigh) / Lens / far;
            return far < 0.1
                ? new double[0]
                : new[]
                {
                    (toX * e[6] + toY * e[7] + toZ * e[8]) * part,
                    (toX * e[9] + toY * e[10] + toZ * e[11]) * part,
                };
        }

        /// <summary>Where the eye is that looks at the world, [x, y, z].</summary>
        public double[] Eye()
        {
            float[] e = Eyes();
            return new double[] { e[0], e[1], e[2] };
        }

        /// <summary>The place of the eye, and its directions ahead, to the right and up.</summary>
        internal float[] Eyes()
        {
            Space s = Space;
            double turn = s.Turn * Math.PI / 180,
                tilt = s.Tilt * Math.PI / 180;
            float sin = (float)Math.Sin(turn),
                cos = (float)Math.Cos(turn),
                up = (float)Math.Sin(tilt),
                level = (float)Math.Cos(tilt);
            return new[]
            {
                sin * level * s.Far,
                up * s.Far + s.High,
                -cos * level * s.Far,
                -sin * level,
                -up,
                cos * level,
                cos,
                0,
                sin,
                -sin * up,
                level,
                cos * up,
            };
        }

        // ---- as text

        void Write(System.Text.StringBuilder b)
        {
            Space s = Space;
            b.Append(",\"world\":{\"look\":").Append(Json.Of(new[] { s.Turn, s.Tilt, s.Far, s.High }));
            b.Append(",\"sky\":[\"").Append(Colors.Text(s.Top)).Append("\",\"").Append(Colors.Text(s.Bottom));
            b.Append("\"],\"solids\":[");
            string comma = "";
            foreach (Solid one in s.Solids)
            {
                if (one.IsGone)
                    continue;
                Stuff stuff = s.Stuffs[one.Made];
                b.Append(comma).Append("{\"id\":").Append(one.Id).Append(",\"form\":").Append(Json.Of(one.Form));
                b.Append(",\"at\":").Append(Json.Of(new[] { one.X, one.Y, one.Z }));
                b.Append(",\"size\":").Append(Json.Of(new[] { one.Wide, one.High, one.Deep }));
                // Four digits: with two a long board would stand beside its place.
                b.Append(",\"turn\":[").Append(Four(one.Turn.X)).Append(',').Append(Four(one.Turn.Y)).Append(',');
                b.Append(Four(one.Turn.Z)).Append(',').Append(Four(one.Turn.W)).Append(']');
                b.Append(",\"material\":").Append(Json.Of(one.Made)).Append(",\"kind\":\"");
                b.Append(Stuff.Kinds[stuff.Kind]).Append("\",\"color\":\"");
                b.Append(Colors.Text(one.FlashTime > 0 ? one.FlashColor : stuff.Color)).Append('"');
                if (one.Group.Length > 0)
                    b.Append(",\"group\":").Append(Json.Of(one.Group));
                if (one.Scale != 1)
                    b.Append(",\"scale\":").Append(Json.Of(one.Scale));
                if (one.Whole != 0)
                    b.Append(",\"whole\":").Append(one.Whole);
                if (one.IsFixed)
                    b.Append(",\"fixed\":true");
                b.Append('}');
                comma = ",";
            }
            b.Append("]}");
        }

        static string Four(float value)
        {
            return value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
#endif
