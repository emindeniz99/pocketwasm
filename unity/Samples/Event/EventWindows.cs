#if WASM_SAMPLE_UI
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace PocketWasm.Samples
{
    /// <summary>The windows of the sample, made in code so that it needs no scene and no prefab: the player at the top, the offer with its picture and the time that is left, and a question.</summary>
    sealed class EventWindows
    {
        readonly MonoBehaviour owner;
        readonly Font font;
        readonly RectTransform canvas;
        readonly Text player;
        RectTransform offer,
            question;
        Text time;
        double end;
        readonly Queue<Action> waiting = new Queue<Action>();

        /// <summary>What happens when the player touches the offer.</summary>
        public Action Touched;

        /// <summary>The offer that is there, or null.</summary>
        public Offer Shown { get; private set; }

        public EventWindows(MonoBehaviour owner)
        {
            this.owner = owner;
#if UNITY_2022_3_OR_NEWER
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
            font = Resources.GetBuiltinResource<Font>("Arial.ttf"); // the same font, by its name in 2021.3
#endif
            var o = new GameObject("Event", typeof(RectTransform));
            canvas = (RectTransform)o.transform;
            o.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = o.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1000, 1000);
            // The shorter side of the screen counts, so that texts fit into their boxes on a phone that is held sideways too.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            o.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null)
            {
                var input = new GameObject("EventSystem");
                input.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                input.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                input.AddComponent<StandaloneInputModule>();
#endif
            }
            player = Write(canvas, "", 0.05f, 0.92f, 0.95f, 0.99f);
        }

        public void ShowPlayer(Player p)
        {
            player.text =
                p.name
                + ", level "
                + p.level
                + ", "
                + p.coins
                + " coins"
                + (p.things.Length > 0 ? ", " + string.Join(", ", p.things) : "");
        }

        public void Show(Offer one, double seconds)
        {
            Hide(Shown?.id);
            Shown = one;
            end = Time.realtimeSinceStartupAsDouble + seconds;
            offer = Box(canvas, 0.2f, 0.35f, 0.8f, 0.85f, new Color(0.15f, 0.2f, 0.35f));
            Write(offer, one.title, 0.05f, 0.82f, 0.95f, 0.98f);
            Write(offer, string.Join(", ", one.items.Select(i => i.count + " " + i.kind)), 0.05f, 0.28f, 0.95f, 0.4f);
            time = Write(offer, "", 0.05f, 0.18f, 0.95f, 0.28f);
            Press(offer, one.price + " coins", 0.25f, 0.03f, 0.75f, 0.17f, () => Touched());
            if (!string.IsNullOrEmpty(one.picture))
                owner.StartCoroutine(Load(one.picture, offer));
            owner.StartCoroutine(Count(offer));
        }

        public void Hide(string id)
        {
            if (Shown == null || Shown.id != id)
                return;
            UnityEngine.Object.Destroy(offer.gameObject);
            Shown = null;
            offer = null;
        }

        /// <summary>Asks the player. The answer is the place of the button, or null for the cross.</summary>
        public void Ask(string text, string[] buttons, Action<object> answer)
        {
            // One question at a time: the next one waits.
            if (question != null)
            {
                waiting.Enqueue(() => Ask(text, buttons, answer));
                return;
            }
            RectTransform here = question = Box(canvas, 0.1f, 0.3f, 0.9f, 0.7f, new Color(0.1f, 0.1f, 0.1f));
            Action<object> done = place =>
            {
                if (question != here)
                    return;
                UnityEngine.Object.Destroy(here.gameObject);
                question = null;
                answer(place);
                if (question == null && waiting.Count > 0)
                    waiting.Dequeue()();
            };
            Write(here, text, 0.05f, 0.4f, 0.9f, 0.95f);
            Press(here, "X", 0.9f, 0.85f, 0.98f, 0.98f, () => done(null));
            for (int i = 0; i < buttons.Length; i++)
            {
                int place = i;
                Press(here, buttons[i], (i + 0.1f) / buttons.Length, 0.08f, (i + 0.9f) / buttons.Length, 0.32f, () =>
                    done(place)
                );
            }
        }

        /// <summary>Takes all windows of the event away.</summary>
        public void Close()
        {
            Hide(Shown?.id);
            waiting.Clear();
            if (question != null)
                UnityEngine.Object.Destroy(question.gameObject);
            question = null;
        }

        /// <summary>The player at the top too.</summary>
        public void Destroy()
        {
            if (canvas != null)
                UnityEngine.Object.Destroy(canvas.gameObject);
        }

        IEnumerator Count(RectTransform mine)
        {
            // A destroyed window equals null, and so does the offer when there is none.
            while (mine != null && offer == mine)
            {
                var left = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling(end - Time.realtimeSinceStartupAsDouble)));
                string text = (int)left.TotalHours + left.ToString("':'mm':'ss");
                if (time.text != text)
                    time.text = text;
                yield return null;
            }
        }

        IEnumerator Load(string address, RectTransform mine)
        {
            using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(address))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("The picture did not load: " + request.error + ": " + address, owner);
                    yield break;
                }
                if (mine == null || offer != mine)
                    yield break; // the offer went while the picture came
                Place(mine, "Picture", 0.3f, 0.42f, 0.7f, 0.8f).gameObject.AddComponent<RawImage>().texture =
                    DownloadHandlerTexture.GetContent(request);
            }
        }

        // ---- parts of a window. The numbers are the left, lower, right and upper edge, from 0 to 1.

        static RectTransform Place(RectTransform parent, string name, float left, float low, float right, float high)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = new Vector2(left, low);
            r.anchorMax = new Vector2(right, high);
            r.offsetMin = r.offsetMax = new Vector2(0, 0);
            return r;
        }

        static RectTransform Box(RectTransform parent, float left, float low, float right, float high, Color color)
        {
            RectTransform r = Place(parent, "Window", left, low, right, high);
            r.gameObject.AddComponent<Image>().color = color;
            return r;
        }

        Text Write(RectTransform parent, string text, float left, float low, float right, float high)
        {
            var t = Place(parent, "Text", left, low, right, high).gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = t.resizeTextMaxSize = 32;
            t.resizeTextMinSize = 10;
            t.resizeTextForBestFit = true; // a long text gets smaller letters
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(1, 1, 1);
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        void Press(RectTransform parent, string text, float left, float low, float right, float high, Action does)
        {
            RectTransform r = Box(parent, left, low, right, high, new Color(0.2f, 0.5f, 0.3f));
            r.gameObject.AddComponent<Button>().onClick.AddListener(() => does());
            Write(r, text, 0, 0, 1, 1);
        }
    }
}
#endif
