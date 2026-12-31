#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;

namespace PocketWasm.Samples.Games
{
    /// <summary>How something gets from one value to the next.</summary>
    public enum Way
    {
        /// <summary>Begins fast and ends softly.</summary>
        Smooth,

        /// <summary>The same speed all the time.</summary>
        Straight,

        /// <summary>A little too far, and back.</summary>
        Over,

        /// <summary>Falls, and jumps up again a few times.</summary>
        Bounce,
    }

    // A number on its way to another one.
    sealed class Tween
    {
        public float From,
            To,
            Length,
            Time;
        public Way Way;

        public bool IsDone
        {
            get { return Time >= Length; }
        }

        public float Step(float seconds)
        {
            Time += seconds;
            if (IsDone)
                return To;
            float t = Time / Length,
                left = 1 - t;
            if (Way == Way.Smooth)
                t = 1 - left * left * left;
            else if (Way == Way.Over)
                t = 1 - left * left * (2.7f * left - 1.7f);
            else if (Way == Way.Bounce)
                t = Bounce(t);
            return From + (To - From) * t;
        }

        static float Bounce(float t)
        {
            if (t < 0.3636f)
                return 7.5625f * t * t;
            float middle = t < 0.7273f ? 0.5455f
                : t < 0.9091f ? 0.8182f
                : 0.9545f,
                floor = t < 0.7273f ? 0.75f
                : t < 0.9091f ? 0.9375f
                : 0.9844f;
            t -= middle;
            return 7.5625f * t * t + floor;
        }

        public Tween Copy()
        {
            return (Tween)MemberwiseClone();
        }
    }

    // One thing on the screen: a picture, a text or both. Only data: StageView shows it.
    sealed class Thing
    {
        public int Id,
            Layer,
            Color,
            FlashColor,
            Chases;
        public string Look = "", // the name of a picture. A text has none
            Words = "",
            Group = "",
            Before = "";
        public float X,
            Y,
            Width,
            Height,
            Scale = 1,
            Angle,
            Alpha = 1,
            Number, // what the text counts
            FlashTime,
            Speed, // of chasing, steering and a path
            SpeedX, // of a spark
            SpeedY;
        public bool IsButton,
            CanDrag,
            IsHeld, // by the finger
            IsSteered,
            IsOurs, // a spark, the stick: no script knows it
            IsLeaving, // it goes, and no script finds it any more
            IsGone,
            HasChanged = true;
        public float[] Path; // x, y, x, y
        public int PathAt;
        public Tween MoveX,
            MoveY,
            Scales,
            Turns,
            Fades,
            Counts;

        // What StageView made for it.
        public object Body;

        public float Radius
        {
            get { return (Width + Height) * 0.225f * Scale; }
        }

        public bool IsText
        {
            get { return Look.Length == 0; }
        }

        public void StopMoving()
        {
            MoveX = MoveY = null;
            Path = null;
            Chases = 0;
            IsSteered = false;
        }

        public Thing Copy()
        {
            var t = (Thing)MemberwiseClone();
            t.MoveX = MoveX?.Copy();
            t.MoveY = MoveY?.Copy();
            t.Scales = Scales?.Copy();
            t.Turns = Turns?.Copy();
            t.Fades = Fades?.Copy();
            t.Counts = Counts?.Copy();
            t.Body = null;
            t.HasChanged = true;
            return t;
        }
    }

    // All that a script can change on the screen. A copy of it is a moment to which the game can go back.
    sealed class World
    {
        public float Width = 100,
            Height = 100,
            Pace = 1,
            Shake,
            ShakeTime;
        public int Back = 0x1b2030,
            Last; // the number of the newest thing
        public List<Thing> Things = new List<Thing>();
        public Dictionary<string, string[]> Pictures = new Dictionary<string, string[]>();

        public void Add(Thing t)
        {
            t.Id = ++Last;
            Things.Add(t);
        }

        /// <summary>The thing with this number, or null when it is gone or on its way out.</summary>
        // They stand in the order of their numbers. A Dictionary of int would be 20 KB of machine code more.
        public Thing Find(int id)
        {
            int from = 0,
                to = Things.Count;
            while (from < to)
            {
                int half = (from + to) / 2;
                if (Things[half].Id < id)
                    from = half + 1;
                else
                    to = half;
            }
            return from < Things.Count && Things[from].Id == id && !Things[from].IsLeaving && !Things[from].IsGone
                ? Things[from]
                : null;
        }

        /// <param name="actors">Only the things that are in a group.</param>
        public World Copy(bool actors = false)
        {
            var w = (World)MemberwiseClone();
            w.Things = new List<Thing>(Things.Count);
            w.Pictures = new Dictionary<string, string[]>(Pictures);
            foreach (Thing t in Things)
            {
                // Sparks are not worth it.
                if (t.IsGone || t.IsOurs || t.IsLeaving || actors && t.Group.Length == 0)
                    continue;
                Thing copy = t.Copy();
                copy.IsHeld = false;
                w.Things.Add(copy);
            }
            return w;
        }
    }

    // The colours that have a name, and the letters for them in a picture.
    static class Colors
    {
        static readonly string[] names =
        {
            "white",
            "black",
            "red",
            "green",
            "blue",
            "yellow",
            "orange",
            "violet",
            "pink",
            "brown",
            "gray",
            "cyan",
        };
        static readonly int[] values =
        {
            0xffffff,
            0x1a1c2c,
            0xe5484d,
            0x4cc26b,
            0x3b82f6,
            0xffd23f,
            0xf7853b,
            0x8b5cf6,
            0xf472b6,
            0x8a5a3b,
            0x94a3b8,
            0x38d6e8,
        };
        const string letters = "wkrgbyovpnsc";

        /// <summary>"red" or "#e5484d".</summary>
        public static int Of(string color)
        {
            int at = Array.IndexOf(names, color);
            if (at >= 0)
                return values[at];
            int value = 0;
            if (color != null && color.Length == 7 && color[0] == '#')
                for (int i = 1; ; i++)
                {
                    if (i == 7)
                        return value;
                    int digit = "0123456789abcdef".IndexOf(char.ToLowerInvariant(color[i]));
                    if (digit < 0)
                        break;
                    value = value << 4 | digit;
                }
            throw new ArgumentException(
                "no colour \"" + color + "\": one of " + string.Join(", ", names) + ", or \"#ff8800\""
            );
        }

        /// <summary>Of a letter in a picture, or -1 for a hole. A capital letter is the darker one.</summary>
        public static int OfLetter(char letter)
        {
            if (letter == '.' || letter == ' ')
                return -1;
            char small = char.ToLowerInvariant(letter);
            int at = letters.IndexOf(small);
            if (at < 0)
                throw new ArgumentException(
                    "no colour has the letter "
                        + letter
                        + ": "
                        + letters
                        + ", capital letters are darker, a dot is a hole"
                );
            int c = values[at];
            return small == letter ? c : (c >> 16) * 5 / 8 << 16 | (c >> 8 & 255) * 5 / 8 << 8 | (c & 255) * 5 / 8;
        }

        public static string Text(int color)
        {
            return "#" + color.ToString("x6");
        }
    }
}
#endif
