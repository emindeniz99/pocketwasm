#if WASM_SAMPLE_UI && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PocketWasm.Samples.Events
{
    // Objects of Unity UI, made in code so that this sample needs no scene and no file. In your game a designer makes them.
    static class Make
    {
        public static Color Paint(int color, float alpha = 1)
        {
            return new Color((color >> 16 & 255) / 255f, (color >> 8 & 255) / 255f, (color & 255) / 255f, alpha);
        }

        /// <summary>A place measured from the middle of its parent, or from another point of it: 0, 0 is the lower left corner and 1, 1 the upper right one.</summary>
        public static RectTransform Place(
            Transform parent,
            string name,
            float x,
            float y,
            float width,
            float height,
            float fromX = 0.5f,
            float fromY = 0.5f
        )
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(fromX, fromY);
            r.sizeDelta = new Vector2(width, height);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }

        /// <summary>As wide as its parent, and as high as a part of it.</summary>
        public static RectTransform Wide(Transform parent, string name, float fromY = 0, float toY = 1)
        {
            RectTransform r = Place(parent, name, 0, 0, 0, 0);
            r.anchorMin = new Vector2(0, fromY);
            r.anchorMax = new Vector2(1, toY);
            return r;
        }

        /// <summary>A picture by its name, in its own colours or painted. Without a name it is only the colour.</summary>
        public static Image Picture(RectTransform at, string picture, int color = 0xffffff, float alpha = 1)
        {
            var i = at.gameObject.AddComponent<Image>();
            if (picture.Length > 0)
                i.sprite = Pictures.Of(picture);
            i.color = Paint(color, alpha);
            // Only what a finger shall find stands in its way.
            i.raycastTarget = false;
            return i;
        }

        /// <summary>A box with round corners.</summary>
        public static Image Box(RectTransform at, int color, float round, float alpha = 1)
        {
            Image i = Picture(at, "round", color, alpha);
            i.type = Image.Type.Sliced;
            i.pixelsPerUnitMultiplier = Pictures.Round / round;
            return i;
        }

        /// <summary>One line. It gets smaller when it has no room.</summary>
        public static Text Words(RectTransform at, int size, int color, bool hasShadow = false)
        {
            var t = at.gameObject.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontStyle = FontStyle.Bold;
            t.fontSize = t.resizeTextMaxSize = size;
            t.resizeTextMinSize = 12;
            t.resizeTextForBestFit = true;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Paint(color);
            t.raycastTarget = false;
            // Unity's own font has no thick letters, and Bold makes them thicker by one point: enough for small ones only.
            at.gameObject.AddComponent<Thick>().By = Math.Max(0, size - 36) / 40f;
            if (!hasShadow)
                return t;
            var shadow = at.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Paint(0x3b1d08, 0.55f);
            shadow.effectDistance = new Vector2(0, -size / 14f);
            return t;
        }

        /// <summary>A button with a lower edge, and an empty text on it.</summary>
        public static Button Press(RectTransform at, int color, int edge, int size, float textX = 0)
        {
            Vector2 all = at.sizeDelta;
            Box(at, edge, 34).raycastTarget = true;
            Image face = Box(Place(at, "Face", 0, 7, all.x, all.y - 14), color, 34);
            Words(Place(at, "Text", textX, 7, all.x - 60 - Math.Abs(textX) * 2, size * 1.25f), size, 0xffffff, true);
            var b = at.gameObject.AddComponent<Button>();
            b.targetGraphic = face;
            return b;
        }

        /// <summary>Gives a window, or a row of a list, all objects below it whose names begin with a small letter, as the menu of the component does in the editor.</summary>
        public static WindowParts Parts(RectTransform window)
        {
            var parts = window.gameObject.AddComponent<WindowParts>();
            Add(parts.Parts, window);
            return parts;
        }

        static void Add(List<WindowParts.Part> parts, Transform below)
        {
            for (int i = 0; i < below.childCount; i++)
            {
                Transform child = below.GetChild(i);
                if (char.IsLower(child.name[0]))
                    parts.Add(new WindowParts.Part { Name = child.name, Object = child.gameObject });
                if (child.GetComponent<WindowParts>() == null)
                    Add(parts, child);
            }
        }
    }
}
#endif
