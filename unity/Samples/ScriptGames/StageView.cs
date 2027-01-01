#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PocketWasm.Samples.Games
{
    /// <summary>Shows a Stage with what each project of Unity has: sprites and pictures that are made in code, texts, a camera and sounds. It needs no scene, no prefab and no package.</summary>
    sealed class StageView
    {
        // What stands for a thing: an object with its place, one below it with the picture, and one with the text.
        sealed class Body
        {
            public GameObject At;
            public SpriteRenderer Picture;
            public GameObject WordsAt;
            public TextMesh Words;
            public MeshRenderer WordsLook,
                FormLook; // of a thing with corners of its own
            public Mesh Form;
            public Vector3[] Places; // of its corners
            public Color[] Paints;
            public string Text = "";
            public float TextWidth;
        }

        // A picture, and the same in white for a flash.
        sealed class Look
        {
            public string[] Rows;
            public Sprite Plain,
                White;
            public float High = 1; // where the sprite is 1 wide
        }

        const int Points = 128, // of a shape, each way
            Letters = 64; // the size of the font: the texts on the screen are scaled

        readonly Stage stage;
        readonly SolidWorld world;
        readonly GameObject root;
        readonly Camera camera;
        readonly AudioSource speaker;
        readonly Font font;
        readonly Dictionary<string, Look> looks = new Dictionary<string, Look>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly List<object> free = new List<object>();
        readonly List<Mesh> forms = new List<Mesh>();
        Material ofSand;
        Texture2D grains;
        readonly Body message,
            speed;
        float messageTime;
#if WASM_SAMPLE_PHYSICS
        readonly SolidView solids;
#endif

        public StageView(Stage stage, SolidWorld world)
        {
            this.stage = stage;
            this.world = world;
            root = new GameObject("Stage");
            camera = Camera.main;
            if (camera == null)
            {
                var o = new GameObject("Camera");
                camera = o.AddComponent<Camera>();
                o.AddComponent<AudioListener>();
            }
            camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true;
            camera.orthographicSize = 5;
            camera.clearFlags = CameraClearFlags.SolidColor;
            speaker = root.AddComponent<AudioSource>();
#if UNITY_2022_3_OR_NEWER
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
            font = Resources.GetBuiltinResource<Font>("Arial.ttf"); // the same font, by its name in 2021.3
#endif
            stage.Plays = Play;
            message = NewBody();
            speed = NewBody();
#if WASM_SAMPLE_PHYSICS
            solids = new SolidView(stage, world, camera, message.Picture.sharedMaterial);
#endif
            Measure();
        }

        // How much the script sees of the screen: the world needs it to know what lies under a finger.
        void Measure()
        {
            float pixels = Unit() * Screen.height / 10;
            world.HalfWide = Screen.width / 2f / pixels;
            world.HalfHigh = Screen.height / 2f / pixels;
        }

        // How large 1 of the script is on the screen, where the camera sees 10 from below to above.
        float Unit()
        {
            World w = stage.World;
            return Math.Min(10 / w.Height, 10 * Screen.width / (float)Screen.height / w.Width);
        }

        /// <summary>A place on the screen, in pixels, as the script knows it.</summary>
        public void Place(float x, float y, out float toX, out float toY)
        {
            float pixels = Unit() * Screen.height / 10;
            toX = (x - Screen.width / 2f) / pixels;
            toY = (y - Screen.height / 2f) / pixels;
        }

        /// <summary>A line of the host above all, for some seconds: what is wrong with a script.</summary>
        public void Say(string text)
        {
            // TextMesh does not break lines.
            var lines = new System.Text.StringBuilder();
            int length = 0;
            foreach (string word in text.Split(' '))
            {
                if (length + word.Length > 44 && length > 0)
                {
                    lines.Append('\n');
                    length = 0;
                }
                lines.Append(word).Append(' ');
                length += word.Length + 1;
            }
            message.Text = lines.ToString();
            messageTime = 7;
        }

        public void Hush()
        {
            messageTime = 0;
        }

        /// <summary>The line in the upper left corner, or an empty one. Games have their buttons at the lower edge.</summary>
        public void Speed(string text)
        {
            World w = stage.World;
            float size = Math.Min(w.Width, w.Height) / 36;
            speed.Picture.gameObject.SetActive(false);
            Write(speed, text, size, 0, Paint(0xffffff, 0.55f), 31000);
            speed.At.transform.localScale = new Vector3(1, 1, 1);
            // The corner of the screen, which can show more than the world has, and beside the camera of a phone.
            Rect safe = Screen.safeArea;
            Place(safe.xMin, safe.yMax, out float x, out float y);
            speed.At.transform.localPosition = new Vector3(x + size * (speed.TextWidth / 2 + 0.5f), y - size, 0);
        }

        public void Draw(float seconds)
        {
            World w = stage.World;
            float unit = Unit();
            Measure();
            var random = w.ShakeTime > 0 && w.Pace > 0 ? w.Shake * 0.05f : 0;
            root.transform.localScale = new Vector3(unit, unit, 1);
            root.transform.localPosition = new Vector3(
                (UnityEngine.Random.value - 0.5f) * random,
                (UnityEngine.Random.value - 0.5f) * random,
                0
            );
            camera.backgroundColor = Paint(w.Back, 1);
            bool has3D = false;
#if WASM_SAMPLE_PHYSICS
            has3D = solids.Draw();
#endif
            root.transform.localRotation = Quaternion.identity;
            if (has3D)
                InFront();
            else if (!camera.orthographic)
            {
                camera.orthographic = true;
                camera.transform.position = new Vector3(0, 0, -10);
                camera.transform.rotation = Quaternion.identity;
            }
            foreach (object one in stage.Bodies)
            {
                var body = (Body)one;
                body.At.SetActive(false);
                free.Add(body);
            }
            stage.Bodies.Clear();
            foreach (Thing t in w.Things)
                if (t.HasChanged && !t.IsGone)
                    Show(t);
            messageTime -= seconds;
            message.At.SetActive(messageTime > 0);
            if (messageTime > 0)
                ShowMessage(w);
        }

        // One camera for both, for with the Universal Render Pipeline a second one would hide the first: all of the stage stands on a plane a metre away from the eye.
        void InFront()
        {
            Transform at = root.transform,
                eye = camera.transform;
            float part = SolidWorld.Lens / Math.Min(world.HalfWide, world.HalfHigh);
            at.localScale = new Vector3(part, part, 1);
            at.localPosition = eye.position + eye.rotation * new Vector3(0, 0, 1);
            at.localRotation = eye.rotation;
        }

        void ShowMessage(World w)
        {
            float size = w.Width / 30,
                high = size * 1.4f * message.Text.Split('\n').Length + size;
            Transform at = message.At.transform;
            at.localPosition = new Vector3(0, w.Height / 2 - high / 2 - size, 0);
            at.localScale = new Vector3(1, 1, 1);
            Fill(message, "box", w.Width * 0.94f, high, Paint(0x7f1d1d, 0.95f), 32000, false);
            Write(message, message.Text, size, 0, Paint(0xffffff, 1), 32001);
        }

        void Show(Thing t)
        {
            t.HasChanged = false;
            var body = (Body)t.Body;
            if (body == null)
            {
                if (free.Count == 0)
                    body = NewBody();
                else
                {
                    body = (Body)free[free.Count - 1];
                    free.RemoveAt(free.Count - 1);
                }
                t.Body = body;
                body.At.SetActive(true);
            }
            Transform at = body.At.transform;
            at.localPosition = new Vector3(t.X, t.Y, 0);
            at.localScale = new Vector3(t.Scale, t.Scale, 1);
            at.localEulerAngles = new Vector3(0, 0, t.Angle);
            // Things of one layer stand in the order in which they were made, and what the finger pulls is above them.
            int order = t.Layer * 1000 + (t.IsHeld ? World.MostRanks + 1 : t.Rank) * 2;
            bool isFlash = t.FlashTime > 0;
            Color color = Paint(isFlash ? t.FlashColor : t.Color, t.Alpha);
            bool hasPicture = !t.IsText && t.Corners == null && t.Look != "sand";
            body.Picture.gameObject.SetActive(hasPicture);
            if (!hasPicture && !t.IsText)
                Lay(body, t, color, order);
            else if (body.Form != null)
                body.FormLook.gameObject.SetActive(false);
            if (hasPicture)
                Fill(body, t.Look, t.Width, t.Height, color, order, isFlash);
            // On a picture a text is as large as there is room.
            Write(
                body,
                t.Words,
                t.IsText ? t.Height : Math.Min(t.Height * 0.45f, t.Width * 0.45f),
                t.IsText ? 0 : t.Width * 0.88f,
                t.IsText ? color : Paint(0xffffff, t.Alpha),
                order + 1
            );
        }

        void Fill(Body body, string name, float width, float height, Color color, int order, bool isFlash)
        {
            Look look = LookOf(name);
            SpriteRenderer picture = body.Picture;
            picture.sprite = isFlash ? look.White : look.Plain;
            picture.color = color;
            picture.sortingOrder = order;
            if (name == "box")
            {
                // The corners stay round when the box is long, and small when it is large.
                float small = Math.Min(Math.Min(width, height), Math.Min(stage.World.Width, stage.World.Height) / 5);
                picture.drawMode = SpriteDrawMode.Sliced;
                picture.size = new Vector2(width / small, height / small);
                picture.transform.localScale = new Vector3(small, small, 1);
                return;
            }
            picture.drawMode = SpriteDrawMode.Simple;
            picture.transform.localScale = new Vector3(width, height / look.High, 1);
        }

        // A form of corners, as a fan from the first one.
        void Lay(Body body, Thing t, Color color, int order)
        {
            float w = t.Width / 2,
                h = t.Height / 2;
            float[] corners = t.Corners ?? new[] { -w, -h, w, -h, w, h, -w, h };
            int n = corners.Length / 2;
            if (body.Form == null)
            {
                var o = new GameObject("Form");
                o.transform.SetParent(body.At.transform, false);
                body.Form = new Mesh();
                body.Form.MarkDynamic();
                forms.Add(body.Form);
                o.AddComponent<MeshFilter>().sharedMesh = body.Form;
                body.FormLook = o.AddComponent<MeshRenderer>();
            }
            body.FormLook.gameObject.SetActive(true);
            body.FormLook.sortingOrder = order;
            // The material of sprites: each project has it, and it takes the colours of the corners.
            body.FormLook.sharedMaterial = t.Look == "sand" ? Sand(body) : body.Picture.sharedMaterial;
            if (body.Places == null || body.Places.Length != n)
            {
                body.Places = new Vector3[n];
                body.Paints = new Color[n];
                var sides = new int[(n - 2) * 3];
                for (int i = 0; i < n - 2; i++)
                {
                    sides[i * 3 + 1] = i + 1;
                    sides[i * 3 + 2] = i + 2;
                }
                body.Form.Clear();
                body.Form.vertices = body.Places;
                body.Form.triangles = sides;
            }
            bool isFlash = t.FlashTime > 0;
            for (int i = 0; i < n; i++)
            {
                body.Places[i] = new Vector3(corners[i * 2], corners[i * 2 + 1], 0);
                body.Paints[i] = isFlash || t.Colors == null ? color : Paint(t.Colors[i], t.Alphas[i] * t.Alpha);
            }
            body.Form.vertices = body.Places;
            body.Form.colors = body.Paints;
            if (t.Look == "sand")
            {
                // 64 grains on a tenth of the screen, whatever the form is.
                float part = 10 / Math.Min(stage.World.Width, stage.World.Height);
                var at = new Vector2[n];
                for (int i = 0; i < n; i++)
                    at[i] = new Vector2(corners[i * 2] * part, corners[i * 2 + 1] * part);
                body.Form.uv = at;
            }
            body.Form.RecalculateBounds();
        }

        // Grains: each a little lighter or darker than the colour of the thing.
        Material Sand(Body body)
        {
            if (ofSand != null)
                return ofSand;
            const int size = 64;
            var points = new Color32[size * size];
            uint next = 7;
            for (int i = 0; i < points.Length; i++)
            {
                next = next * 1664525 + 1013904223;
                int light = 255 - (int)(next >> 26);
                // One of some is a dark one.
                light = (next >> 8 & 31) == 0 ? light * 3 / 4 : light;
                points[i] = new Color32((byte)light, (byte)light, (byte)light, 255);
            }
            grains = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
            };
            grains.SetPixels32(points);
            grains.Apply(true, true);
            return ofSand = new Material(body.Picture.sharedMaterial) { mainTexture = grains };
        }

        void Write(Body body, string text, float size, float most, Color color, int order)
        {
            if (text.Length == 0)
            {
                if (body.Words != null)
                    body.WordsAt.SetActive(false);
                body.Text = "";
                return;
            }
            if (body.Words == null)
            {
                body.WordsAt = new GameObject("Words");
                body.WordsAt.transform.SetParent(body.At.transform, false);
                body.WordsLook = body.WordsAt.AddComponent<MeshRenderer>();
                body.Words = body.WordsAt.AddComponent<TextMesh>();
                body.Words.font = font;
                body.WordsLook.sharedMaterial = font.material;
                body.Words.fontSize = Letters;
                // A letter of the size 10 is 1 high.
                body.Words.characterSize = 10f / Letters;
                body.Words.anchor = TextAnchor.MiddleCenter;
                body.Words.alignment = TextAlignment.Center;
            }
            body.WordsAt.SetActive(true);
            if (body.Words.text != text)
            {
                body.Words.text = text;
                body.TextWidth = WidthOf(text);
            }
            if (most > 0 && body.TextWidth * size > most)
                size = most / body.TextWidth;
            body.WordsAt.transform.localScale = new Vector3(size, size, 1);
            body.Words.color = color;
            body.WordsLook.sortingOrder = order;
        }

        // How wide a text is, where the size of the letters is 1.
        float WidthOf(string text)
        {
            font.RequestCharactersInTexture(text, Letters);
            float widest = 0,
                width = 0;
            foreach (char letter in text)
                if (letter == '\n')
                    width = 0;
                else if (font.GetCharacterInfo(letter, out CharacterInfo info, Letters))
                    widest = Math.Max(widest, width += (float)info.advance / Letters);
            return widest;
        }

        Body NewBody()
        {
            var body = new Body { At = new GameObject("Thing") };
            body.At.transform.SetParent(root.transform, false);
            var picture = new GameObject("Picture");
            picture.transform.SetParent(body.At.transform, false);
            body.Picture = picture.AddComponent<SpriteRenderer>();
            return body;
        }

        static Color Paint(int color, float alpha)
        {
            return new Color((color >> 16 & 255) / 255f, (color >> 8 & 255) / 255f, (color & 255) / 255f, alpha);
        }

        // ---- pictures

        Look LookOf(string name)
        {
            // A picture of the script comes before a shape of the same name.
            stage.World.Pictures.TryGetValue(name, out string[] rows);
            if (looks.TryGetValue(name, out Look look) && look.Rows == rows)
                return look;
            if (look != null)
                Forget(look);
            look = looks[name] = new Look { Rows = rows };
            if (rows == null)
                look.Plain = look.White = Shape(name);
            else
            {
                look.High = (float)rows.Length / rows[0].Length;
                look.Plain = Drawn(rows, false);
                look.White = Drawn(rows, true);
            }
            return look;
        }

        static void Forget(Look look)
        {
            foreach (Sprite one in new[] { look.Plain, look.White })
            {
                if (one == null)
                    continue;
                UnityEngine.Object.Destroy(one.texture);
                UnityEngine.Object.Destroy(one);
            }
        }

        static Sprite Drawn(string[] rows, bool isWhite)
        {
            int width = rows[0].Length,
                height = rows.Length;
            var points = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                // Unity begins with the lowest row.
                int color = Colors.OfLetter(rows[height - 1 - y][x]);
                if (color < 0)
                    continue;
                if (isWhite)
                    color = 0xffffff;
                points[y * width + x] = new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255);
            }
            return Made(points, width, height, FilterMode.Point, 0);
        }

        static Sprite Shape(string name)
        {
            var points = new Color32[Points * Points];
            for (int y = 0; y < Points; y++)
            for (int x = 0; x < Points; x++)
            {
                // From -1 to 1, and how far outside of the shape that is.
                float u = (x + 0.5f) * 2 / Points - 1,
                    v = (y + 0.5f) * 2 / Points - 1,
                    alpha = name == "glow" ? Glow(u, v) : 0.5f - Outside(name, Math.Abs(u), v) * Points / 2;
                points[y * Points + x] = new Color32(255, 255, 255, (byte)(Math.Max(0, Math.Min(1, alpha)) * 255));
            }
            return Made(points, Points, Points, FilterMode.Bilinear, name == "box" ? Points / 4 : 0);
        }

        static float Glow(float u, float v)
        {
            float left = Math.Max(0, 1 - (float)Math.Sqrt(u * u + v * v));
            return left * left;
        }

        // Left and right are the same.
        static float Outside(string name, float u, float v)
        {
            const float edge = 0.98f;
            float far = (float)Math.Sqrt(u * u + v * v);
            switch (name)
            {
                case "box":
                    float x = Math.Max(0, u - edge + 0.45f),
                        y = Math.Max(0, Math.Abs(v) - edge + 0.45f);
                    return (float)Math.Sqrt(x * x + y * y) - 0.45f;
                case "ring":
                    return Math.Abs(far - 0.82f) - 0.16f;
                case "triangle":
                    return Math.Max(-edge - v, (u * 2 + v - edge) / 2.236f);
                case "diamond":
                    return (u + Math.Abs(v) - edge) / 1.414f;
                case "star":
                    // Turned so that the next point of the star lies to the right.
                    double angle = Math.Atan2(u, v),
                        part = Math.PI * 2 / 5;
                    angle = Math.Abs(angle - Math.Round(angle / part) * part);
                    float a = far * (float)Math.Cos(angle),
                        b = far * (float)Math.Sin(angle);
                    // The line from the point, 0.98, to the inner corner, 0.45 at half of the angle.
                    const float cornerX = 0.364f,
                        cornerY = 0.2645f;
                    float lineX = cornerX - edge,
                        lineY = cornerY;
                    return ((a - edge) * lineY - b * lineX) / (float)Math.Sqrt(lineX * lineX + lineY * lineY);
                default:
                    return far - edge;
            }
        }

        static Sprite Made(Color32[] points, int width, int height, FilterMode filter, int border)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, filter != FilterMode.Point)
            {
                filterMode = filter,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(points);
            texture.Apply(true, true);
            // 1 wide.
            return Sprite.Create(
                texture,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                width,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border)
            );
        }

        // ---- sounds

        void Play(float from, float to, float seconds, Tone tone)
        {
            string name = tone + " " + from + " " + to + " " + seconds;
            if (!clips.TryGetValue(name, out AudioClip clip))
            {
                if (clips.Count > 100)
                    ForgetSounds();
                const int rate = 22050;
                float[] wave = Wave(from, to, seconds, tone, rate);
                clip = AudioClip.Create(name, wave.Length, 1, rate, false);
                clip.SetData(wave, 0);
                clips.Add(name, clip);
            }
            speaker.PlayOneShot(clip, 0.5f);
        }

        void ForgetSounds()
        {
            foreach (KeyValuePair<string, AudioClip> one in clips)
                UnityEngine.Object.Destroy(one.Value);
            clips.Clear();
        }

        internal static float[] Wave(float from, float to, float seconds, Tone tone, int rate)
        {
            var wave = new float[(int)(seconds * rate)];
            double turn = 0;
            float noise = 0;
            uint next = 1;
            for (int i = 0; i < wave.Length; i++)
            {
                float t = (float)i / wave.Length;
                double before = turn;
                turn += from * Math.Pow(to / from, t) / rate;
                double part = turn - Math.Floor(turn);
                if (Math.Floor(turn) != Math.Floor(before))
                {
                    next = next * 1664525 + 1013904223;
                    noise = (next >> 16) / 32768f - 1;
                }
                float value =
                    tone == Tone.Soft ? (float)Math.Sin(part * 2 * Math.PI)
                    : tone == Tone.Square ? (part < 0.5 ? 0.6f : -0.6f)
                    : tone == Tone.Saw ? (float)part * 1.4f - 0.7f
                    : noise;
                // Begins without a click, and gets quieter to its end.
                wave[i] = value * Math.Min(1, i / 100f) * (1 - t) * (1 - t);
            }
            return wave;
        }

        public void Destroy()
        {
            foreach (KeyValuePair<string, Look> one in looks)
                Forget(one.Value);
            ForgetSounds();
            foreach (Mesh one in forms)
                UnityEngine.Object.Destroy(one);
            if (ofSand != null)
            {
                UnityEngine.Object.Destroy(ofSand);
                UnityEngine.Object.Destroy(grains);
            }
#if WASM_SAMPLE_PHYSICS
            solids.Destroy();
#endif
            if (root != null)
                UnityEngine.Object.Destroy(root);
        }
    }
}
#endif
