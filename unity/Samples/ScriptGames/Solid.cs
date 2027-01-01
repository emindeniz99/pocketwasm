#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;

namespace PocketWasm.Samples.Games
{
    /// <summary>The form of a solid thing.</summary>
    public enum SolidForm
    {
        Box,
        Ball,
        Post,
        Barrel,
        Cone,
        Rock,
    }

    /// <summary>How something looks that things are made of.</summary>
    public enum StuffKind
    {
        Plain,
        Wood,
        Stone,
        Glass,
        Metal,
    }

    // What a solid thing is made of.
    sealed class Stuff
    {
        // As a script writes them, for the screen as text.
        public static readonly string[] Kinds =  { "plain", "wood", "stone", "glass", "metal" },
            Forms =  { "box", "ball", "post", "barrel", "cone", "rock" };

        public int Color;
        public StuffKind Kind;
        public float Weight,
            Bounce,
            Grip;
    }

    // One thing in 3D. Only data: SolidView shows it and lets it fall.
    sealed class Solid
    {
        public int Id,
            Whole, // the thing that it is a part of, or 0
            FlashColor;
        public SolidForm Form;
        public string Made = "", // the name of what it is made of
            Group = "";
        public float X,
            Y,
            Z,
            Wide,
            High,
            Deep,
            FlashTime,
            Scale = 1;
        public Turn Turn = Turn.None,
            PartTurn = Turn.None; // of a part, as its whole sees it
        public float PartX,
            PartY,
            PartZ;

        // So far in each second, and so much of a turn, in radians.
        public float SpeedX,
            SpeedY,
            SpeedZ,
            SpinX,
            SpinY = 0,
            SpinZ;
        public bool IsFixed,
            IsLeaving,
            IsGone,
            IsAsleep,
            HasMoved = true, // the script put it somewhere else
            HasSpeed = true; // the script made it faster
        public Tween MoveX,
            MoveY,
            MoveZ,
            Scales;

        // What SolidView made for it.
        public object Body;

        public Solid Copy()
        {
            var s = (Solid)MemberwiseClone();
            s.MoveX = MoveX?.Copy();
            s.MoveY = MoveY?.Copy();
            s.MoveZ = MoveZ?.Copy();
            s.Scales = Scales?.Copy();
            s.Body = null;
            s.HasMoved = s.HasSpeed = true;
            return s;
        }
    }

    // How a thing is turned, as Unity counts it. A file without Unity cannot use Unity's.
    struct Turn
    {
        public float X,
            Y,
            Z,
            W;

        public static readonly Turn None = new Turn { W = 1 };

        /// <summary>In degrees around the axis that goes up, to the right as seen from above.</summary>
        public static Turn Around(float degrees)
        {
            double half = degrees * Math.PI / 360;
            return new Turn { Y = (float)Math.Sin(half), W = (float)Math.Cos(half) };
        }

        public Turn Back()
        {
            return new Turn
            {
                X = -X,
                Y = -Y,
                Z = -Z,
                W = W,
            };
        }

        /// <summary>First the other one, then this one.</summary>
        public Turn Of(Turn o)
        {
            return new Turn
            {
                X = W * o.X + X * o.W + Y * o.Z - Z * o.Y,
                Y = W * o.Y - X * o.Z + Y * o.W + Z * o.X,
                Z = W * o.Z + X * o.Y - Y * o.X + Z * o.W,
                W = W * o.W - X * o.X - Y * o.Y - Z * o.Z,
            };
        }

        public void Apply(ref float x, ref float y, ref float z)
        {
            float a = 2 * (Y * z - Z * y),
                b = 2 * (Z * x - X * z),
                c = 2 * (X * y - Y * x);
            float toX = x + W * a + Y * c - Z * b,
                toY = y + W * b + Z * a - X * c,
                toZ = z + W * c + X * b - Y * a;
            x = toX;
            y = toY;
            z = toZ;
        }
    }

    // All that is in 3D: a part of World, so that a game can go back to a moment.
    sealed class Space
    {
        public bool IsOn; // a script has said from where one looks
        public float Turn,
            Tilt = 20,
            Far = 20,
            High,
            Pull = 10; // gravity
        public Tween Turns,
            Tilts,
            Fars,
            Highs;
        public int Top = 0x8fc7e8,
            Bottom = 0xf3e9d8;
        public List<Solid> Solids = new List<Solid>();
        public Dictionary<string, Stuff> Stuffs = new Dictionary<string, Stuff>();

        // They stand in the order of their numbers, as World.Find has it.
        public Solid Find(int id)
        {
            int from = 0,
                to = Solids.Count;
            while (from < to)
            {
                int half = (from + to) / 2;
                if (Solids[half].Id < id)
                    from = half + 1;
                else
                    to = half;
            }
            return from < Solids.Count && Solids[from].Id == id && !Solids[from].IsLeaving && !Solids[from].IsGone
                ? Solids[from]
                : null;
        }

        /// <param name="actors">Only the things that are in a group, and their parts.</param>
        public Space Copy(bool actors)
        {
            var s = (Space)MemberwiseClone();
            s.Turns = Turns?.Copy();
            s.Tilts = Tilts?.Copy();
            s.Fars = Fars?.Copy();
            s.Highs = Highs?.Copy();
            s.Stuffs = new Dictionary<string, Stuff>(Stuffs);
            s.Solids = new List<Solid>(Solids.Count);
            foreach (Solid one in Solids)
                if (
                    !one.IsGone
                    && !one.IsLeaving
                    && !(actors && (one.Whole == 0 ? one : Find(one.Whole))?.Group.Length == 0)
                )
                    s.Solids.Add(one.Copy());
            return s;
        }
    }
}
#endif
