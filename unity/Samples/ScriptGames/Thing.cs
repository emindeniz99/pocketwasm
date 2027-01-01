#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;

namespace PocketWasm.Samples.Games
{
    // One thing on the screen: a picture, a text or both. Only data: StageView shows it.
    sealed class Thing
    {
        public int Id,
            Rank, // among those of its layer, 1 to MostRanks
            Layer,
            Color,
            FlashColor,
            Chases,
            Whole; // the thing with which it goes along, or 0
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
            SpeedY,
            PartX, // where it is on the thing with which it goes
            PartY,
            PartAngle;
        public bool IsButton,
            CanDrag,
            IsHeld, // by the finger
            IsSteered,
            IsOurs, // a spark, the stick: no script knows it
            IsLeaving, // it goes, and no script finds it any more
            IsGone,
            HasChanged = true;
        public float[] Path, // x, y, x, y
            Corners, // the same around its place, in the place of a picture
            Alphas; // of each corner, with its colour in Colors. Null: all have that of the thing
        public int[] Colors;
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
            t.Corners = (float[])Corners?.Clone();
            t.Colors = (int[])Colors?.Clone();
            t.Alphas = (float[])Alphas?.Clone();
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
        public Space Space = new Space(); // what is in 3D
        public int Back = 0x1b2030,
            Last, // the number of the newest thing
            lastRank;

        /// <summary>Unity has 16 bits for what is above what, and 61 layers share them.</summary>
        public const int MostRanks = 498;

        public List<Thing> Things = new List<Thing>();
        public Dictionary<string, string[]> Pictures = new Dictionary<string, string[]>();

        public void Add(Thing t)
        {
            t.Id = ++Last;
            t.Rank = ++lastRank;
            Things.Add(t);
            if (lastRank < MostRanks)
                return;
            // Those that are left move together, or a new text would lie below an old button.
            int n = 0;
            foreach (Thing one in Things)
                if (!one.IsGone && !one.IsOurs)
                {
                    one.Rank = Math.Min(++n, MostRanks);
                    one.HasChanged = true;
                }
            // With more of them than that the newest ones lie in any order.
            lastRank = Math.Min(n, MostRanks - 100);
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
            w.Space = Space.Copy(actors);
            foreach (Thing t in Things)
            {
                // Sparks are not worth it.
                if (t.IsGone || t.IsOurs || t.IsLeaving)
                    continue;
                if (actors && (t.Whole == 0 ? t : Find(t.Whole))?.Group.Length == 0)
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

        /// <summary>The same with two digits more for how much one sees of it: "#ffffff80" is half a white.</summary>
        public static int Of(string color, out float alpha)
        {
            alpha = 1;
            if (color == null || color.Length != 9)
                return Of(color);
            alpha = (Of("#0000" + color.Substring(7)) & 255) / 255f;
            return Of(color.Substring(0, 7));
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
