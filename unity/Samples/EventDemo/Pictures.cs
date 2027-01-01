#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PocketWasm.Samples.Events
{
    // All pictures of the sample, made in code. A small one is a text, a letter for each point. Your game has files, and gives them to windows as Windows.Pictures says.
    static class Pictures
    {
        /// <summary>The corners of the picture "round", in points.</summary>
        public const int Round = 60;

        // The plants of the garden board, a game of the sample Script games: board.lua.txt.
        const string Plants =
                @"
seed         sprout       tulip        sunflower    grapes       pumpkin      tree
............ ............ ..r..rr..r.. ....yyyy.... .....nn..... ......GG.... ...gggggg...
............ .gg......gg. ..rr.rr.rr.. ..yyyyyyyy.. ..gg.n.gggg. .....GG..... ..grrggggg..
............ .gggg..gggg. ..rrrrrrrr.. .yyyNnnNyyy. .gggGnGgggg. ..oooGGooo.. .ggrrggggrr.
.....nn..... .gggggggggg. ..rwrrrrrR.. .yyNnnnnNyy. ..vvvvvvvvg. .oooOooOooo. .gggggrrgrrG
....nnnn.... ..GggggggG.. ..rwrrrrrR.. yyynnNNnnyyy .vwvVvwvVvv. oowoOooOoooo ggggggrrgggG
...nwwnnN... ...GGggGG... ..rrrrrrRR.. yyynnNNnnyyy .vvvVvvvVvV. owooOooOoooO grrgggggggGG
...nwnnnN... .....GG..... ...rrrrRR... .yyNnnnnNyy. ..VVvvvvVV.. owooOooOoooO grrggrrgrrGG
...nnnnnN... .....GG..... ....RGGR.... .yyyNnnNyyy. ..vwvVvwvV.. ooooOooOoooO .gggGrrGrrG.
...nnnnNN... .....GG..... .gg..GG..gg. ..yyyyyyyy.. ...vvVvvV... ooooOooOoooO ..GG.nn.GG..
....nnNN.... ...nnnnnn... .ggg.GG.ggg. ....yGGy.... ....vwvV.... .oooOooOooO. .....nn.....
.....NN..... ..nnnnnnnn.. ..gggGGggg.. ..gg.GG.gg.. ....vvVV.... ..OOOooOOO.. ....nnnN....
............ ..NNNNNNNN.. ....GGGG.... ...ggGGgg... .....VV..... ............ ...nnnnNN...
",
            Signs =
                @"
coin         gift         wheel        tick         close        pointer
....yyyy.... ..rr....rr.. ....rrbb.... ..........w. ............ ............
..yyyyyyyy.. .r..r..r..r. ..rrrrbbbb.. .........www .ww......ww. .RRRRRRRRRR.
.yyywwyyyyY. .r...rr...r. .rrrrrbbbbb. ........www. .www....www. .RrrrrrrrrR.
.yywyyYYyyY. ..rrrrrrrr.. .rrrrrbbbbb. .......www.. ..www..www.. ..RrrrrrrR..
yywyyYyyYyYY yyyyyrryyyyy rrrrrrbbbbbb .w....www... ...wwwwww... ..RrrrrrrR..
yywyyYyyyyYY yyyyyrryyyyy rrrrrwwbbbbb www..www.... ....wwww.... ...RrrrrR...
yyyyyYyyyyYY oooooRRooooo gggggwwyyyyy .wwwwww..... ....wwww.... ...RrrrrR...
yyyyyYyyYyYY .ooooRRoooo. ggggggyyyyyy ..wwww...... ...wwwwww... ....RrrR....
.yyyyyYYyYY. .ooooRRoooo. .gggggyyyyy. ...ww....... ..www..www.. ....RrrR....
.yyyyyyyyYY. .ooooRRoooo. .gggggyyyyy. ............ .www....www. .....RR.....
..yyyyYYYY.. .ooooRRoooo. ..ggggyyyy.. ............ .ww......ww. .....RR.....
....YYYY.... .OOOORROOOO. ....ggyy.... ............ ............ ............
";

        // The colour of a letter. A capital one is darker, and a dot is a hole.
        const string Letters = "wkrgbyovpnsc";
        static readonly int[] colors =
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

        static readonly Dictionary<string, Sprite> made = new Dictionary<string, Sprite>();

        /// <summary>By its name, or null. Each is made once and stays.</summary>
        public static Sprite Of(string name)
        {
            // After a scene Unity has thrown away what nothing showed.
            if (made.TryGetValue(name, out Sprite sprite) && sprite != null)
                return sprite;
            if (name == "round")
                sprite = Shape(128, Round, (u, v) => Edge(Corner(u, v) * 64));
            else if (name == "disc")
                sprite = Shape(256, 0, (u, v) => Edge((Far(u, v) - 1) * 128));
            else if (name == "rays")
                sprite = Shape(
                    256,
                    0,
                    // Eight pairs of a light and a dark ray, which are gone at the edge.
                    (u, v) => Edge((float)Math.Sin(Math.Atan2(v, u) * 8) * Far(u, v) * 16) * Math.Max(0, 1 - Far(u, v))
                );
            else if (name == "fade")
                sprite = Shape(32, 0, (u, v) => (1 - v) / 2);
            else
                sprite = Drawn(Plants, name) ?? Drawn(Signs, name);
            // A script can ask for any name, and this stays as long as the app.
            if (sprite == null)
                return null;
            sprite.name = name;
            return made[name] = sprite;
        }

        // ---- small ones

        static Sprite Drawn(string all, string name)
        {
            string[] lines = all.Replace("\r", "").Trim().Split('\n');
            int at = lines[0].IndexOf(name + " ", StringComparison.Ordinal);
            if (at < 0 && lines[0].EndsWith(name, StringComparison.Ordinal))
                at = lines[0].Length - name.Length;
            if (at < 0 || at % 13 != 0)
                return null;
            var points = new Color32[12 * 12];
            for (int y = 0; y < 12; y++)
            for (int x = 0; x < 12; x++)
            {
                // Unity begins with the lowest row.
                char letter = lines[12 - y][at + x];
                if (letter == '.')
                    continue;
                int color = colors[Letters.IndexOf(char.ToLowerInvariant(letter))],
                    part = char.IsLower(letter) ? 8 : 5;
                points[y * 12 + x] = new Color32(
                    (byte)((color >> 16) * part / 8),
                    (byte)((color >> 8 & 255) * part / 8),
                    (byte)((color & 255) * part / 8),
                    255
                );
            }
            return Made(points, 12, FilterMode.Point, 0);
        }

        // ---- shapes in white, for a colour of the Image. alpha: of a point from -1 to 1

        static Sprite Shape(int size, int border, Func<float, float, float> alpha)
        {
            var points = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = alpha((x + 0.5f) * 2 / size - 1, (y + 0.5f) * 2 / size - 1);
                points[y * size + x] = new Color32(255, 255, 255, (byte)(Math.Max(0, Math.Min(1, a)) * 255));
            }
            return Made(points, size, FilterMode.Bilinear, border);
        }

        // Soft over one point. outside: how many points it is to the edge.
        static float Edge(float outside)
        {
            return 0.5f - outside;
        }

        static float Far(float u, float v)
        {
            return (float)Math.Sqrt(u * u + v * v);
        }

        static float Corner(float u, float v)
        {
            const float round = Round / 64f;
            return Far(Math.Max(0, Math.Abs(u) - 1 + round), Math.Max(0, Math.Abs(v) - 1 + round)) - round;
        }

        static Sprite Made(Color32[] points, int size, FilterMode filter, int border)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, filter != FilterMode.Point)
            {
                filterMode = filter,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(points);
            texture.Apply(true, true);
            return Sprite.Create(
                texture,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border)
            );
        }
    }
}
#endif
