#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using UnityEngine;
using UnityEngine.UI;

namespace PocketWasm.Samples.Events
{
    /// <summary>The three windows that the app has from its first day, with nothing in them: a large picture with a price, seven days, and a wheel. In your game they are prefabs of a designer, and later ones come from your server.</summary>
    static class GardenWindows
    {
        const int Wood = 0x8a5a3b,
            Paper = 0xfff4d6,
            Ink = 0x5b2c0c,
            Green = 0x46b45e,
            DarkGreen = 0x2c7d41,
            Red = 0xe5484d;
        static readonly int[] slices = { 0xe5484d, 0xf7853b, 0xe3ad0c, 0x3fae5a, 0x3b82f6, 0x8b5cf6 };

        /// <summary>title, rays, picture, count, text, time, buy, close.</summary>
        public static GameObject Offer()
        {
            RectTransform at = Window("offer", 940);
            RectTransform light = Make.Place(at, "Light", 0, 165, 800, 540);
            Make.Box(light, 0xffc44d, 44);
            // The rays are higher than the field, and end at its edge.
            light.gameObject.AddComponent<RectMask2D>();
            Make.Picture(Make.Place(light, "rays", 0, 0, 760, 760), "rays", 0xffffff, 0.85f);
            Make.Picture(Make.Place(at, "picture", 0, 175, 340, 340), "gift");
            Make.Picture(Make.Place(at, "Badge", 250, 10, 170, 170), "disc", Red);
            Make.Words(Make.Place(at, "count", 250, 10, 140, 80), 64, 0xffffff, true);
            Make.Words(Make.Place(at, "text", 0, -162, 800, 66), 48, Ink);
            Make.Box(Make.Place(at, "Clock", 0, -257, 420, 84), Ink, 42);
            Make.Words(Make.Place(at, "time", 0, -257, 380, 66), 48, 0xffe9a8);
            RectTransform buy = Make.Place(at, "buy", 0, -410, 560, 160);
            Make.Press(buy, Green, DarkGreen, 76, 55);
            Make.Picture(Make.Place(buy, "Coin", -180, 7, 100, 100), "coin");
            Ribbon(at, 1000);
            return Done(at);
        }

        /// <summary>title, text, a list days with day, picture, count, today and tick, take, close.</summary>
        public static GameObject Days()
        {
            RectTransform at = Window("days", 1000);
            Make.Words(Make.Place(at, "text", 0, 395, 860, 60), 42, Ink);
            RectTransform list = Make.Place(at, "days", 0, 30, 920, 640);
            // The script copies this one, and moves each copy to its place.
            RectTransform one = Make.Place(list, "Day", 0, 0, 214, 304);
            Make.Box(one, 0xe9bd7a, 34);
            Make.Box(Make.Place(one, "today", 0, 0, 214, 304), Green, 34);
            Make.Box(Make.Place(one, "Inside", 0, 0, 194, 284), 0xfffdf5, 26);
            Make.Words(Make.Place(one, "day", 0, 106, 180, 46), 36, Ink);
            Make.Picture(Make.Place(one, "picture", 0, 8, 132, 132), "gift");
            Make.Words(Make.Place(one, "count", 0, -104, 180, 58), 46, Ink);
            RectTransform tick = Make.Place(one, "tick", 0, 0, 214, 304);
            Make.Box(tick, Wood, 34, 0.45f);
            Make.Picture(Make.Place(tick, "Disc", 0, 0, 130, 130), "disc", Green);
            Make.Picture(Make.Place(tick, "Tick", 4, -8, 88, 88), "tick");
            Make.Parts(one);
            Make.Press(Make.Place(at, "take", 0, -430, 700, 140), Green, DarkGreen, 56);
            Ribbon(at, 1040);
            return Done(at);
        }

        /// <summary>title, disc, slice1 to slice6 and prize1 to prize6 on it, chance1 to chance6 and won1 to won6 below it, spin, close.</summary>
        public static GameObject Wheel()
        {
            RectTransform at = Window("wheel", 1000);
            Make.Picture(Make.Place(at, "Rim", 0, 140, 604, 604), "disc", Ink);
            RectTransform disc = Make.Place(at, "disc", 0, 140, 560, 560);
            for (int i = 0; i < slices.Length; i++)
            {
                // A piece of a circle from the top to the right. The script says how large it is and turns it to its place.
                Image slice = Make.Picture(Make.Place(disc, "slice" + (i + 1), 0, 0, 560, 560), "disc", slices[i]);
                slice.type = Image.Type.Filled;
                slice.fillMethod = Image.FillMethod.Radial360;
                slice.fillOrigin = (int)Image.Origin360.Top;
                slice.fillClockwise = true;
            }
            for (int i = 0; i < slices.Length; i++)
                Make.Picture(Make.Place(disc, "prize" + (i + 1), 0, 0, 120, 120), "gift");
            Make.Picture(Make.Place(at, "Hub", 0, 140, 120, 120), "disc", Ink);
            Make.Picture(Make.Place(at, "Hub", 0, 140, 88, 88), "disc", Paper);
            Make.Picture(Make.Place(at, "Pointer", 0, 410, 100, 100), "pointer");
            for (int i = 0; i < slices.Length; i++)
            {
                RectTransform chance = Make.Place(at, "won" + (i + 1), (i % 3 - 1) * 304, i < 3 ? -224 : -320, 288, 86);
                Make.Box(chance, slices[i], 30);
                Make.Picture(Make.Place(chance, "sign" + (i + 1), -98, 0, 64, 64), "gift");
                Make.Words(Make.Place(chance, "chance" + (i + 1), 36, 0, 196, 56), 42, 0xffffff, true);
            }
            RectTransform spin = Make.Place(at, "spin", 0, -448, 560, 130);
            Make.Press(spin, Green, DarkGreen, 60, -40);
            Make.Picture(Make.Place(spin, "Coin", 190, 7, 84, 84), "coin");
            Ribbon(at, 1040);
            return Done(at);
        }

        static RectTransform Window(string name, float width)
        {
            RectTransform at = Make.Place(null, name, 0, 0, width, 1110);
            // As a prefab it is not in the scene.
            at.gameObject.SetActive(false);
            Make.Box(at, Wood, 76);
            Make.Box(Make.Place(at, "Paper", 0, 0, width - 44, 1066), Paper, 56);
            return at;
        }

        // Over the upper edge, with the title and the cross.
        static void Ribbon(RectTransform at, float width)
        {
            RectTransform ribbon = Make.Place(at, "Ribbon", 0, 516, width, 132);
            Make.Box(ribbon, 0xb3373b, 40);
            Make.Box(Make.Place(ribbon, "Face", 0, 6, width, 120), Red, 40);
            Make.Words(Make.Place(at, "title", 0, 522, width - 300, 84), 64, 0xffffff, true);
            RectTransform close = Make.Place(at, "close", width / 2 - 70, 522, 96, 96);
            Make.Press(close, 0xc23b40, 0x8f2a2e, 20);
            Make.Picture(Make.Place(close, "Cross", 0, 7, 46, 46), "close");
        }

        static GameObject Done(RectTransform at)
        {
            Make.Parts(at);
            return at.gameObject;
        }
    }
}
#endif
