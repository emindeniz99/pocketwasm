#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using UnityEngine;
using UnityEngine.UI;

namespace PocketWasm.Samples
{
    /// <summary>The two windows of the sample, made in code so that it needs no prefab: an offer, and a shop with a list. Tools > WebAssembly > Example Windows As Prefabs writes them into the project, to look at and to change.</summary>
    static class ExampleWindows
    {
        static readonly Color blue = new Color(0.13f, 0.18f, 0.32f),
            green = new Color(0.2f, 0.6f, 0.35f),
            gold = new Color(1, 0.8f, 0.25f);

        public static GameObject Offer()
        {
            WindowParts w = Window("offer", 900, 1100);
            Transform at = w.transform;
            Text(w, at, "title", 0, 420, 800, 120, 64);
            Box(w, at, "chest", 0, 90, 320, 320, gold);
            Text(w, at, "text", 0, -170, 800, 140, 40);
            Text(w, at, "time", 0, -280, 800, 60, 34);
            Button(w, at, "buy", 0, -410, 520, 130, green);
            Button(w, at, "close", 390, 490, 90, 90, gold);
            return w.gameObject;
        }

        public static GameObject Shop()
        {
            WindowParts w = Window("shop", 960, 1400);
            Transform at = w.transform;
            Text(w, at, "title", 0, 610, 800, 110, 60);
            Text(w, at, "gold", 0, 520, 800, 60, 40);
            Button(w, at, "close", 420, 640, 90, 90, gold);
            RectTransform list = Box(w, at, "offers", 0, -70, 880, 1080, new Color(0, 0, 0, 0.25f));
            var column = list.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 16;
            column.childForceExpandHeight = false;
            column.childControlHeight = false;
            // The first child with parts of its own is the row.
            RectTransform one = Place(list, "row", 0, 0, 880, 150);
            one.gameObject.AddComponent<Image>().color = blue;
            var row = one.gameObject.AddComponent<WindowParts>();
            Text(row, one, "name", -150, 0, 500, 100, 40);
            Button(row, one, "buy", 290, 0, 240, 100, green);
            return w.gameObject;
        }

        static WindowParts Window(string name, float width, float height)
        {
            RectTransform r = Place(null, name, 0, 0, width, height);
            r.gameObject.AddComponent<Image>().color = blue;
            // As a prefab it is not in the scene.
            r.gameObject.SetActive(false);
            return r.gameObject.AddComponent<WindowParts>();
        }

        // Measured from the middle.
        static RectTransform Place(Transform parent, string name, float x, float y, float width, float height)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(width, height);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }

        static void Add(WindowParts w, RectTransform r)
        {
            w.Parts.Add(new WindowParts.Part { Name = r.name, Object = r.gameObject });
        }

        static RectTransform Box(
            WindowParts w,
            Transform parent,
            string name,
            float x,
            float y,
            float width,
            float height,
            Color color
        )
        {
            RectTransform r = Place(parent, name, x, y, width, height);
            r.gameObject.AddComponent<Image>().color = color;
            Add(w, r);
            return r;
        }

        static void Text(
            WindowParts w,
            Transform parent,
            string name,
            float x,
            float y,
            float width,
            float height,
            int size
        )
        {
            RectTransform r = Place(parent, name, x, y, width, height);
            var t = r.gameObject.AddComponent<Text>();
#if UNITY_2022_3_OR_NEWER
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
            t.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); // the same font, by its name in 2021.3
#endif
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(1, 1, 1);
            t.raycastTarget = false;
            if (w != null)
                Add(w, r);
        }

        static void Button(
            WindowParts w,
            Transform parent,
            string name,
            float x,
            float y,
            float width,
            float height,
            Color color
        )
        {
            RectTransform r = Box(w, parent, name, x, y, width, height, color);
            r.gameObject.AddComponent<Button>();
            // No part of its own: a script writes the text of a button by the name of the button.
            Text(null, r, "Text", 0, 0, width, height, 38);
        }
    }
}
#endif
