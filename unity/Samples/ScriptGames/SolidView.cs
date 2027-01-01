#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS && WASM_SAMPLE_PHYSICS
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if !UNITY_6000_0_OR_NEWER
using PhysicsMaterial = UnityEngine.PhysicMaterial;
#endif

namespace PocketWasm.Samples.Games
{
    /// <summary>
    /// Shows a SolidWorld and lets it fall, with the physics of Unity. All of it is made in code: no scene, no prefab, no light.
    /// The bodies are in a physics scene of their own, so nothing of your game touches them, and the pace of the script does not change yours.
    /// </summary>
    sealed class SolidView
    {
        // A body for the physics and a picture beside it: the picture stands between the last two steps, so that it goes smoothly with 120 frames a second too.
        sealed class Body
        {
            public GameObject At,
                Picture;
            public Rigidbody Falls; // null: it stays where it is, or it is a part
            public Collider Form;
            public MeshRenderer Look,
                Shade;
            public Stuff Stuff;
            public int Whole;
            public bool IsFlash;
            public Vector3 Last;
            public Quaternion LastTurn;
        }

        // What a thing is made of, for Unity.
        sealed class Kind
        {
            public Material Look;
            public PhysicsMaterial Touch;
        }

        // A splinter.
        sealed class Bit
        {
            public float X,
                Y,
                Z,
                SpeedX,
                SpeedY,
                SpeedZ,
                Size,
                Left,
                Angle,
                Spin;
            public Color Color;
        }

        const int MostSteps = 3, // in a frame. A phone that is slower than that gets a slower game, and not a frame that is longer and longer
            MostBits = 160,
            QuietSteps = 30; // then all of it rests
        const float StepTime = 1 / 60f;

        readonly Stage stage;
        readonly SolidWorld world;
        readonly Camera camera;
        readonly GameObject root;
        readonly UnityEngine.SceneManagement.Scene scene;
        readonly PhysicsScene physics;
        readonly Shader solid = Resources.Load<Shader>("pocketwasm-solid");
        readonly Material shade = new Material(Resources.Load<Shader>("pocketwasm-shade"));
        readonly Dictionary<string, Mesh> forms = new Dictionary<string, Mesh>();
        readonly Dictionary<Stuff, Kind> kinds = new Dictionary<Stuff, Kind>();
        readonly MaterialPropertyBlock flash = new MaterialPropertyBlock(),
            none = new MaterialPropertyBlock();
        readonly List<Bit> bits = new List<Bit>();
        readonly Mesh bitsForm = new Mesh(),
            skyForm = new Mesh();
        readonly Transform sky;
        readonly MeshRenderer bitsLook;
        float time,
            pulled;
        int seed = 1,
            quiet; // steps in which nothing moved

        public SolidView(Stage stage, SolidWorld world, Camera camera, Material ofSprites)
        {
            this.stage = stage;
            this.world = world;
            this.camera = camera;
            scene = SceneManager.CreateScene(
                "Script Games " + Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D)
            );
            physics = scene.GetPhysicsScene();
            root = new GameObject("World");
            SceneManager.MoveGameObjectToScene(root, scene);
            bitsForm.MarkDynamic();
            bitsLook = Plain("Bits", bitsForm, ofSprites, -31000);
            // Behind all, in the colours of its corners. Sprites are drawn after what is solid, so it fills only what is left.
            skyForm.vertices = new[]
            {
                new Vector3(-1, -1, 0),
                new Vector3(1, -1, 0),
                new Vector3(-1, 0.1f, 0),
                new Vector3(1, 0.1f, 0),
                new Vector3(-1, 1, 0),
                new Vector3(1, 1, 0),
            };
            skyForm.triangles = new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 };
            sky = Plain("Sky", skyForm, ofSprites, -32000).transform;
            root.SetActive(false);
            world.Falls = Falls;
            world.Casts = Cast;
            world.Bursts = Burst;
        }

        MeshRenderer Plain(string name, Mesh form, Material material, int order)
        {
            var o = new GameObject(name);
            o.transform.SetParent(root.transform, false);
            o.AddComponent<MeshFilter>().sharedMesh = form;
            var look = o.AddComponent<MeshRenderer>();
            look.sharedMaterial = material;
            look.sortingOrder = order;
            return look;
        }

        // ---- bodies

        Body Made(Solid s)
        {
            Mesh form = FormOf(s);
            var b = new Body { At = new GameObject("Solid " + s.Id), Picture = new GameObject("Picture " + s.Id) };
            b.At.transform.SetParent(root.transform, false);
            b.Picture.transform.SetParent(root.transform, false);
            if (s.Form == SolidForm.Box)
            {
                var box = b.At.AddComponent<BoxCollider>();
                box.size = new Vector3(s.Wide, s.High, s.Deep);
                b.Form = box;
            }
            else if (s.Form == SolidForm.Ball)
            {
                var ball = b.At.AddComponent<SphereCollider>();
                ball.radius = s.Wide / 2;
                b.Form = ball;
            }
            else
            {
                var hull = b.At.AddComponent<MeshCollider>();
                hull.convex = true;
                hull.sharedMesh = form;
                b.Form = hull;
            }
            b.At.AddComponent<SolidTouch>().Made(world, s.Whole != 0 ? s.Whole : s.Id);
            b.Picture.AddComponent<MeshFilter>().sharedMesh = form;
            b.Look = b.Picture.AddComponent<MeshRenderer>();
            var below = new GameObject("Shade");
            below.transform.SetParent(b.Picture.transform, false);
            below.AddComponent<MeshFilter>().sharedMesh = form;
            b.Shade = below.AddComponent<MeshRenderer>();
            b.Shade.sharedMaterial = shade;
            return b;
        }

        // From the numbers of the script to the body: only what has changed.
        void Take(Solid s)
        {
            var b = (Body)s.Body;
            if (b == null)
                s.Body = b = Made(s);
            Stuff stuff = world.Space.Stuffs[s.Made];
            bool isNew = b.Stuff != stuff;
            if (isNew)
            {
                b.Stuff = stuff;
                Kind kind = KindOf(stuff);
                b.Form.sharedMaterial = kind.Touch;
                b.Look.sharedMaterial = kind.Look;
                b.Look.sortingOrder = stuff.Kind == StuffKind.Glass ? -31500 : 0;
            }
            if (s.Whole != 0)
            {
                if (b.Whole == s.Whole || !(world.Space.Find(s.Whole) is Solid w))
                    return;
                if (w.Body == null)
                    Take(w);
                b.Whole = s.Whole;
                b.At.GetComponent<SolidTouch>().Made(world, s.Whole);
                // At once: with a body of its own it would fall out of its whole.
                if (b.Falls != null)
                    UnityEngine.Object.DestroyImmediate(b.Falls);
                b.Falls = null;
                b.At.transform.SetParent(((Body)w.Body).At.transform, false);
                b.At.transform.localPosition = new Vector3(s.PartX, s.PartY, s.PartZ);
                b.At.transform.localRotation = To(s.PartTurn);
                return;
            }
            if (b.Falls == null && !s.IsFixed)
            {
                b.Falls = b.At.AddComponent<Rigidbody>();
                // More than Unity's own number: a tower of ten floors stands.
                b.Falls.solverIterations = 12;
                b.Falls.maxAngularVelocity = 30;
                if (s.Form == SolidForm.Ball)
                    b.Falls.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                isNew = true;
            }
            if (isNew && b.Falls != null)
                b.Falls.mass = Math.Max(0.001f, stuff.Weight * Room(s) * 100);
            if (s.HasMoved)
            {
                b.Last = new Vector3(s.X, s.Y, s.Z);
                b.LastTurn = To(s.Turn);
                b.At.transform.localPosition = b.Last;
                b.At.transform.localRotation = b.LastTurn;
                s.HasMoved = false;
            }
            if (!s.HasSpeed || b.Falls == null)
                return;
            s.HasSpeed = false;
#if UNITY_6000_0_OR_NEWER
            b.Falls.linearVelocity = new Vector3(s.SpeedX, s.SpeedY, s.SpeedZ);
#else
            b.Falls.velocity = new Vector3(s.SpeedX, s.SpeedY, s.SpeedZ);
#endif
            b.Falls.angularVelocity = new Vector3(s.SpinX, s.SpinY, s.SpinZ);
            if (s.IsAsleep && s.SpeedX == 0 && s.SpeedY == 0 && s.SpeedZ == 0)
                b.Falls.Sleep();
            else
                b.Falls.WakeUp();
            s.IsAsleep = false;
        }

        static Quaternion To(Turn t)
        {
            return new Quaternion(t.X, t.Y, t.Z, t.W);
        }

        // How many cubic metres, about.
        static float Room(Solid s)
        {
            return s.Wide
                * s.High
                * s.Deep
                * (
                    s.Form == SolidForm.Box ? 1
                    : s.Form == SolidForm.Ball || s.Form == SolidForm.Rock ? 0.52f
                    : s.Form == SolidForm.Cone ? 0.26f
                    : 0.78f
                );
        }

        void Falls(float seconds)
        {
            Space s = world.Space;
            bool isNew = stage.Bodies3D.Count > 0 || s.Pull != pulled;
            pulled = s.Pull;
            foreach (object old in stage.Bodies3D)
                End((Body)old);
            stage.Bodies3D.Clear();
            time += seconds;
            int steps = (int)(time / StepTime);
            time -= steps * StepTime;
            steps = Math.Min(steps, MostSteps);
            foreach (Solid one in s.Solids)
                if (!one.IsLeaving)
                {
                    var known = (Body)one.Body;
                    isNew |=
                        known == null
                        || known.Stuff != s.Stuffs[one.Made]
                        || one.Whole == 0 && (one.HasMoved || one.HasSpeed && !one.IsFixed);
                    Take(one);
                }
                else if (one.Body is Body b && b.Form.enabled)
                {
                    isNew = true;
                    // It gets smaller and holds up nothing any more.
                    b.Form.enabled = false;
                    if (b.Falls != null)
                        b.Falls.isKinematic = true;
                }
            Physics.SyncTransforms();
            // Unity wakes each body when the gravity changes, so none would ever sleep: what has not moved for half a second rests here, without a step, until the script does something.
            if (isNew)
                quiet = 0;
            if (quiet >= QuietSteps)
            {
                Fly(seconds, s.Pull);
                return;
            }
            // All physics scenes of Unity have one gravity. Yours comes back before anything else runs.
            Vector3 yours = Physics.gravity;
            Physics.gravity = new Vector3(0, -s.Pull, 0);
            for (int i = 0; i < steps; i++)
            {
                foreach (Solid one in s.Solids)
                    if (one.Body is Body b && b.Falls != null && !one.IsLeaving)
                    {
                        b.Last = b.At.transform.localPosition;
                        b.LastTurn = b.At.transform.localRotation;
                    }
                physics.Simulate(StepTime);
            }
            Physics.gravity = yours;
            if (steps > 0)
            {
                foreach (Solid one in s.Solids)
                    Read(one);
                quiet = IsQuiet(s) ? quiet + steps : 0;
                if (quiet >= QuietSteps)
                    foreach (Solid one in s.Solids)
                        one.IsAsleep = true;
            }
            Fly(seconds, s.Pull);
        }

        static bool IsQuiet(Space s)
        {
            foreach (Solid one in s.Solids)
                if (
                    one.Body is Body b
                    && b.Falls != null
                    && !one.IsLeaving
                    && (
                        one.SpeedX * one.SpeedX + one.SpeedY * one.SpeedY + one.SpeedZ * one.SpeedZ > 0.0025f
                        || one.SpinX * one.SpinX + one.SpinY * one.SpinY + one.SpinZ * one.SpinZ > 0.01f
                    )
                )
                    return false;
            return true;
        }

        // Back to the numbers that a script can ask for, and that a kept moment has.
        void Read(Solid s)
        {
            if (!(s.Body is Body b) || s.IsLeaving)
                return;
            if (s.Whole != 0)
            {
                if (world.Space.Find(s.Whole) is Solid w)
                {
                    s.X = s.PartX;
                    s.Y = s.PartY;
                    s.Z = s.PartZ;
                    w.Turn.Apply(ref s.X, ref s.Y, ref s.Z);
                    s.X += w.X;
                    s.Y += w.Y;
                    s.Z += w.Z;
                    s.Turn = w.Turn.Of(s.PartTurn);
                }
                return;
            }
            if (b.Falls == null || s.IsAsleep && b.Falls.IsSleeping())
                return;
            s.IsAsleep = b.Falls.IsSleeping();
            Vector3 v = b.At.transform.localPosition;
            s.X = v.x;
            s.Y = v.y;
            s.Z = v.z;
            Quaternion q = b.At.transform.localRotation;
            s.Turn = new Turn
            {
                X = q.x,
                Y = q.y,
                Z = q.z,
                W = q.w,
            };
#if UNITY_6000_0_OR_NEWER
            v = b.Falls.linearVelocity;
#else
            v = b.Falls.velocity;
#endif
            s.SpeedX = v.x;
            s.SpeedY = v.y;
            s.SpeedZ = v.z;
            v = b.Falls.angularVelocity;
            s.SpinX = v.x;
            s.SpinY = v.y;
            s.SpinZ = v.z;
        }

        void End(Body b)
        {
            if (b.At != null)
                UnityEngine.Object.Destroy(b.At);
            UnityEngine.Object.Destroy(b.Picture);
        }

        int Cast(float[] from, float[] along, float[] meets)
        {
            Physics.SyncTransforms();
            if (
                !physics.Raycast(
                    new Vector3(from[0], from[1], from[2]),
                    new Vector3(along[0], along[1], along[2]),
                    out RaycastHit hit,
                    1000
                )
            )
                return 0;
            meets[0] = hit.point.x;
            meets[1] = hit.point.y;
            meets[2] = hit.point.z;
            return hit.collider.GetComponent<SolidTouch>().Id;
        }

        // ---- the picture

        /// <summary>Shows all, and puts the camera and the stage in front of it. False: this script has no world.</summary>
        public bool Draw()
        {
            Space s = world.Space;
            root.SetActive(s.IsOn);
            if (!s.IsOn)
                return false;
            float part = Math.Min(1, time / StepTime);
            Table(s);
            foreach (Kind one in kinds.Values)
                one.Look.SetColor("_Low", Paint(s.Bottom));
            foreach (Solid one in s.Solids)
                if (!one.IsGone)
                    Show(one, part);
            float[] e = world.Eyes();
            float trembles =
                s.Far * 0.0016f * (stage.World.ShakeTime > 0 && stage.World.Pace > 0 ? stage.World.Shake : 0);
            Transform at = camera.transform;
            at.position = new Vector3(
                e[0] + (UnityEngine.Random.value - 0.5f) * trembles,
                e[1] + (UnityEngine.Random.value - 0.5f) * trembles,
                e[2]
            );
            at.rotation = Quaternion.Euler(s.Tilt, -s.Turn, 0);
            camera.orthographic = false;
            // The smaller side of the screen shows always the same.
            float high = SolidWorld.Lens * world.HalfHigh / Math.Min(world.HalfWide, world.HalfHigh);
            camera.fieldOfView = 2 * Mathf.Atan(high) * Mathf.Rad2Deg;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 400;
            Color top = Paint(s.Top),
                low = Paint(s.Bottom);
            skyForm.colors = new[] { low, low, low, low, top, top };
            const float away = 350;
            sky.position = new Vector3(
                at.position.x + e[3] * away,
                at.position.y + e[4] * away,
                at.position.z + e[5] * away
            );
            sky.rotation = at.rotation;
            float half = away * high * 1.05f;
            sky.localScale = new Vector3(half * world.HalfWide / world.HalfHigh, half, 1);
            return true;
        }

        void Show(Solid s, float part)
        {
            if (!(s.Body is Body b))
                return;
            Transform to = b.Picture.transform;
            if (s.Whole != 0 && world.Space.Solids.Find(w => w.Id == s.Whole)?.Body is Body whole)
            {
                // Beside the picture of its whole, and not beside the body.
                Quaternion turn = whole.Picture.transform.localRotation;
                to.localPosition =
                    whole.Picture.transform.localPosition + turn * new Vector3(s.PartX, s.PartY, s.PartZ);
                to.localRotation = turn * To(s.PartTurn);
            }
            else if (b.Falls != null && !s.IsLeaving)
            {
                to.localPosition = Vector3.Lerp(b.Last, b.At.transform.localPosition, part);
                to.localRotation = Quaternion.Slerp(b.LastTurn, b.At.transform.localRotation, part);
            }
            else if (!s.IsLeaving)
            {
                to.localPosition = b.At.transform.localPosition;
                to.localRotation = b.At.transform.localRotation;
            }
            to.localScale = new Vector3(s.Scale, s.Scale, s.Scale);
            // Glass and the table throw no shadow.
            b.Shade.enabled = b.Stuff != null && b.Stuff.Kind != StuffKind.Glass && !(s.IsFixed && s.Wide > 2);
            if (s.FlashTime > 0 == b.IsFlash)
                return;
            b.IsFlash = s.FlashTime > 0;
            Color color = Paint(s.FlashColor);
            color.a = 0.85f;
            flash.SetColor("_Flash", color);
            b.Look.SetPropertyBlock(b.IsFlash ? flash : none);
        }

        // Shadows fall on the largest thing that is fixed.
        void Table(Space s)
        {
            Solid table = null;
            foreach (Solid one in s.Solids)
                if (one.IsFixed && !one.IsGone && (table == null || one.Wide * one.Deep > table.Wide * table.Deep))
                    table = one;
            if (table == null)
                return;
            shade.SetVector("_Table", new Vector4(table.X, table.Z, table.Wide / 2, table.Deep / 2));
            shade.SetFloat("_High", table.Y + table.High / 2);
            shade.SetFloat("_Round", table.Form == SolidForm.Box ? 0 : 1);
        }

        static Color Paint(int color)
        {
            return new Color((color >> 16 & 255) / 255f, (color >> 8 & 255) / 255f, (color & 255) / 255f, 1);
        }

        Kind KindOf(Stuff stuff)
        {
            if (kinds.TryGetValue(stuff, out Kind kind))
                return kind;
            // A script that changes brings new ones each time.
            if (kinds.Count > 100)
                Forget();
            kind = new Kind { Look = new Material(solid), Touch = new PhysicsMaterial() };
            kind.Look.SetColor("_Color", Paint(stuff.Color));
            kind.Look.SetFloat("_Kind", (int)stuff.Kind);
            if (stuff.Kind == StuffKind.Glass)
            {
                kind.Look.SetFloat("_From", 5); // BlendMode.SrcAlpha
                kind.Look.SetFloat("_To", 10); // OneMinusSrcAlpha
                kind.Look.SetFloat("_Write", 0);
                kind.Look.renderQueue = 3000;
            }
            kind.Touch.bounciness = stuff.Bounce;
            kind.Touch.dynamicFriction = stuff.Grip * 0.9f;
            kind.Touch.staticFriction = stuff.Grip;
            return kinds[stuff] = kind;
        }

        // Those that are still on the screen are made anew with the next frame.
        void Forget()
        {
            foreach (Kind one in kinds.Values)
            {
                UnityEngine.Object.Destroy(one.Look);
                UnityEngine.Object.Destroy(one.Touch);
            }
            kinds.Clear();
            foreach (Solid s in world.Space.Solids)
                if (s.Body is Body b)
                    b.Stuff = null;
        }

        Mesh FormOf(Solid s)
        {
            string name = s.Form + " " + s.Wide + " " + s.High + " " + s.Deep;
            if (forms.TryGetValue(name, out Mesh mesh))
                return mesh;
            Form f = Form.Of(s.Form, s.Wide, s.High, s.Deep);
            if (s.Form == SolidForm.Ball)
                f.Smooth();
            int n = f.Count;
            Array.Resize(ref f.Sides, f.SideCount);
            Vector3[] places = new Vector3[n],
                outs = new Vector3[n];
            var grain = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                places[i] = new Vector3(f.Places[i * 3], f.Places[i * 3 + 1], f.Places[i * 3 + 2]);
                outs[i] = new Vector3(f.Outs[i * 3], f.Outs[i * 3 + 1], f.Outs[i * 3 + 2]);
                // The fibres of wood go along its longest side.
                Vector3 p = places[i];
                grain[i] =
                    s.High >= s.Wide && s.High >= s.Deep ? new Vector3(p.y, p.x + p.z * 0.7f, f.Dark[i])
                    : s.Wide >= s.Deep ? new Vector3(p.x, p.y + p.z * 0.7f, f.Dark[i])
                    : new Vector3(p.z, p.y + p.x * 0.7f, f.Dark[i]);
            }
            mesh = new Mesh
            {
                vertices = places,
                normals = outs,
                triangles = f.Sides,
            };
            mesh.SetUVs(0, grain);
            return forms[name] = mesh;
        }

        // ---- bits that fly

        float Any()
        {
            seed = seed * 1103515245 + 12345;
            return (seed >> 16 & 0x7fff) / 32768f;
        }

        void Burst(float[] at, int color, int count, float size)
        {
            for (int i = 0; i < count; i++)
            {
                if (bits.Count >= MostBits)
                    bits.RemoveAt(0);
                double angle = Any() * 2 * Math.PI;
                float fast = 1 + 3 * Any();
                Color c = Paint(color);
                float light = 0.75f + 0.35f * Any();
                bits.Add(
                    new Bit
                    {
                        X = at[0],
                        Y = at[1],
                        Z = at[2],
                        SpeedX = (float)Math.Cos(angle) * fast,
                        SpeedY = 1 + 4 * Any(),
                        SpeedZ = (float)Math.Sin(angle) * fast,
                        Size = size * (0.5f + Any()),
                        Left = 0.5f + 0.5f * Any(),
                        Spin = 10 * Any() - 5,
                        Color = new Color(
                            Math.Min(1, c.r * light),
                            Math.Min(1, c.g * light),
                            Math.Min(1, c.b * light),
                            1
                        ),
                    }
                );
            }
        }

        void Fly(float seconds, float pull)
        {
            bitsLook.enabled = bits.Count > 0;
            if (bits.Count == 0)
                return;
            float[] e = world.Eyes();
            int n = bits.Count;
            var places = new Vector3[n * 3];
            var colors = new Color[n * 3];
            var sides = new int[n * 3];
            for (int i = 0; i < n; i++)
            {
                Bit b = bits[i];
                b.SpeedY -= pull * seconds;
                b.X += b.SpeedX * seconds;
                b.Y += b.SpeedY * seconds;
                b.Z += b.SpeedZ * seconds;
                b.Angle += b.Spin * seconds;
                b.Left -= seconds;
                // A triangle that looks at the eye and turns.
                for (int k = 0; k < 3; k++)
                {
                    float size = b.Size * Math.Max(0, Math.Min(1, b.Left * 4)) * (k == 0 ? 0.7f : 0.5f),
                        right = (float)Math.Cos(b.Angle + k * 2.1) * size,
                        up = (float)Math.Sin(b.Angle + k * 2.1) * size;
                    places[i * 3 + k] = new Vector3(
                        b.X + e[6] * right + e[9] * up,
                        b.Y + e[7] * right + e[10] * up,
                        b.Z + e[8] * right + e[11] * up
                    );
                    colors[i * 3 + k] = b.Color;
                    sides[i * 3 + k] = i * 3 + k;
                }
            }
            bitsForm.Clear();
            bitsForm.vertices = places;
            bitsForm.colors = colors;
            bitsForm.triangles = sides;
            bits.RemoveAll(b => b.Left <= 0);
        }

        public void Destroy()
        {
            Forget();
            foreach (Mesh one in forms.Values)
                UnityEngine.Object.Destroy(one);
            UnityEngine.Object.Destroy(bitsForm);
            UnityEngine.Object.Destroy(skyForm);
            UnityEngine.Object.Destroy(shade);
            // Unity has taken it away already when another scene came in its place.
            if (root != null)
                UnityEngine.Object.Destroy(root);
            if (scene.isLoaded)
                SceneManager.UnloadSceneAsync(scene);
        }
    }

    // Unity tells an object that it was hit.
    sealed class SolidTouch : MonoBehaviour
    {
        SolidWorld world;

        public int Id { get; private set; }

        public void Made(SolidWorld world, int id)
        {
            this.world = world;
            Id = id;
        }

        void OnCollisionEnter(Collision c)
        {
            // Both hear of it, and one of them says it.
            if (!(c.collider.GetComponent<SolidTouch>() is SolidTouch other) || Id > other.Id)
                return;
            float mine = WeightOf(c.GetContact(0).thisCollider.attachedRigidbody),
                its = WeightOf(c.rigidbody);
            world.Knock(Id, other.Id, c.impulse.magnitude / Math.Min(mine, its));
        }

        static float WeightOf(Rigidbody body)
        {
            return body == null || body.isKinematic ? float.MaxValue : body.mass;
        }
    }
}
#endif
