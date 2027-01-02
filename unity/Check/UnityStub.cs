// The types of UnityEngine and UnityEditor that the package uses, from the 2022.3 Scripting API. This is no engine: Scene calls the messages of the components, and Resources asks the importer.
// TRIAL: for the app of ../Trial, whose StandIn.cs has a loop with real time, files and a network.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x,
            y;

        public Vector2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }
    }

    public struct Color
    {
        public float r,
            g,
            b,
            a;

        public Color(float r, float g, float b, float a = 1)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = a;
        }
    }

    public partial struct Vector3
    {
        public float x,
            y,
            z;

        public Vector3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static Vector3 operator +(Vector3 a, Vector3 b)
        {
            return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        }
    }

    public partial struct Quaternion
    {
        public float x,
            y,
            z,
            w;

        public Quaternion(float x, float y, float z, float w)
        {
            this.x = x;
            this.y = y;
            this.z = z;
            this.w = w;
        }

        public static Quaternion identity
        {
            get { return new Quaternion(0, 0, 0, 1); }
        }

        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            float a = 2 * (q.y * v.z - q.z * v.y),
                b = 2 * (q.z * v.x - q.x * v.z),
                c = 2 * (q.x * v.y - q.y * v.x);
            return new Vector3(
                v.x + q.w * a + q.y * c - q.z * b,
                v.y + q.w * b + q.z * a - q.x * c,
                v.z + q.w * c + q.x * b - q.y * a
            );
        }
    }

    public partial class Object
    {
        // What was destroyed is null, as in Unity.
        bool isGone;

        // How often two were compared, for tests that count the work of a frame.
        public static long Compared;

        public static bool operator ==(Object a, Object b)
        {
            Compared++;
            return ReferenceEquals(a, b)
                || (ReferenceEquals(a, null) || a.isGone) && (ReferenceEquals(b, null) || b.isGone);
        }

        public static bool operator !=(Object a, Object b)
        {
            return !(a == b);
        }

        public override bool Equals(object other)
        {
            return ReferenceEquals(this, other);
        }

        public override int GetHashCode()
        {
            return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
        }

        string called = "";

        // A component has the name of its object.
        Object Named
        {
            get { return this is Component c && !ReferenceEquals(c.home, null) ? c.home : this; }
        }

        public string name
        {
            get
            {
                OnMain();
                return Named.called;
            }
            set { Named.called = value; }
        }

        // Unity throws this for nearly all that another thread asks.
        static readonly int main = Environment.CurrentManagedThreadId;

        public static void OnMain()
        {
            if (Environment.CurrentManagedThreadId != main)
                throw new InvalidOperationException("can only be called from the main thread");
        }

        public static void Destroy(Object o)
        {
            if (o is Component c)
                End(c);
            if (o is GameObject g)
            {
                if (!g.isGone && g.transform.parent != null)
                    g.transform.parent.Children.Remove(g.transform);
                foreach (GameObject one in Scene.Made.FindAll(x => x.transform.IsIn(g.transform)))
                {
                    foreach (Component x in Scene.All.FindAll(x => x.home == one))
                        End(x);
                    Scene.Made.Remove(one);
                    one.transform.isGone = one.isGone = true;
                }
            }
            o.isGone = true;
        }

        static void End(Component c)
        {
            Scene.Send(c, "OnDisable");
            Scene.Send(c, "OnDestroy");
            Scene.All.Remove(c);
            c.isGone = true;
        }

        // Whatever a destroyed object is asked for is this exception, though it equals null.
        protected void Alive()
        {
            if (isGone)
                throw new MissingReferenceException(
                    "The object of type '"
                        + GetType().Name
                        + "' has been destroyed but you are still trying to access it."
                );
        }
    }

    public class MissingReferenceException : Exception
    {
        public MissingReferenceException(string message)
            : base(message) { }
    }

    // Only so that the two samples of the open door compile. test/OpenDoor has a UnityEngine that does something.
    public enum FindObjectsInactive
    {
        Exclude,
        Include,
    }

    public partial class Object
    {
        public static void DontDestroyOnLoad(Object o) { }

        public static Object FindFirstObjectByType(Type type, FindObjectsInactive inactive)
        {
            return Scene.All.Find(type.IsInstanceOfType);
        }
    }

#if !TRIAL
    public partial class Object
    {
        // A copy with all below it. What a part of it says of another part says it of the copy, and nobody listens to the copy.
        public static T Instantiate<T>(T original, Transform parent, bool worldPositionStays)
            where T : Object
        {
            original.Alive();
            var map = new Dictionary<Object, Object>();
            GameObject from = original as GameObject ?? (original as Component).gameObject,
                to = Twin(from, map);
            to.name = from.name + "(Clone)";
            to.transform.SetParent(parent, worldPositionStays);
            foreach (KeyValuePair<Object, Object> one in map)
                if (one.Key is Component)
                    Fields(one.Key, one.Value, map);
            foreach (Object one in map.Values)
                if (one is Component c && !(c is Transform) && c.home.activeSelf)
                {
                    Scene.Send(c, "Awake");
                    Scene.Send(c, "OnEnable");
                }
            return (T)map[original];
        }

        static GameObject Twin(GameObject from, Dictionary<Object, Object> map)
        {
            var to = new GameObject(from.name, from.transform.GetType());
            map[from] = to;
            map[from.transform] = to.transform;
            to.SetActive(from.activeSelf);
            foreach (Component c in Scene.All.FindAll(c => c.home == from))
            {
                var made = (Component)Activator.CreateInstance(c.GetType(), true);
                made.home = to;
                Scene.All.Add(made);
                map[c] = made;
            }
            foreach (Transform child in from.transform.Children)
                Twin(child.home, map).transform.SetParent(to.transform, false);
            return to;
        }

        static void Fields(object from, object to, Dictionary<Object, Object> map)
        {
            for (Type t = from.GetType(); t != typeof(Component) && t != typeof(object); t = t.BaseType)
                foreach (
                    FieldInfo f in t.GetFields(
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly
                    )
                )
                    if (f.DeclaringType != typeof(Transform) || f.FieldType == typeof(Vector3))
                        if (!f.FieldType.Name.StartsWith("UnityEvent", StringComparison.Ordinal))
                            f.SetValue(to, Twin(f.GetValue(from), map));
        }

        static object Twin(object value, Dictionary<Object, Object> map)
        {
            if (value is Object o)
                return map.TryGetValue(o, out Object twin) ? twin : o;
            if (value is IList list && value.GetType().IsGenericType)
            {
                var made = (IList)Activator.CreateInstance(value.GetType());
                foreach (object one in list)
                    made.Add(Twin(one, map));
                return made;
            }
            if (
                value == null
                || !value.GetType().IsClass
                || value.GetType().GetCustomAttribute<SerializableAttribute>() == null
                || value is string
            )
                return value;
            object copy = Activator.CreateInstance(value.GetType());
            Fields(value, copy, map);
            return copy;
        }

        public static void DestroyImmediate(Object o)
        {
            Destroy(o);
        }
    }
#endif

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>()
            where T : ScriptableObject, new()
        {
            return new T();
        }
    }

    public class Component : Object
    {
        public T GetComponent<T>()
            where T : Component
        {
            return (T)Scene.All.Find(c => c is T && c.home == home);
        }

        public Component GetComponent(Type type)
        {
            return Scene.All.Find(c => type.IsInstanceOfType(c) && c.home == home);
        }

        public T[] GetComponentsInChildren<T>(bool includeInactive)
            where T : Component
        {
            return gameObject.GetComponentsInChildren<T>(includeInactive);
        }

        internal GameObject home;
        public GameObject gameObject
        {
            get
            {
                Alive();
                return home;
            }
        }
        public Transform transform
        {
            get { return gameObject.transform; }
        }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
    }

    public class Transform : Component
    {
        public virtual Vector3 position { get; set; }
        public virtual Vector3 localPosition { get; set; }
        public Vector3 localScale { get; set; } = new Vector3(1, 1, 1);
        public Vector3 localEulerAngles { get; set; }
        public Quaternion localRotation { get; set; } = Quaternion.identity;
        public Quaternion rotation { get; set; } = Quaternion.identity;
        public Transform parent { get; private set; }

        internal readonly List<Transform> Children = new List<Transform>();

        public int childCount
        {
            get { return Children.Count; }
        }

        public Transform GetChild(int index)
        {
            return Children[index];
        }

        public void SetAsLastSibling()
        {
            SetParent(parent, false);
        }

        public void SetParent(Transform parent, bool worldPositionStays)
        {
            Alive();
            if (!ReferenceEquals(this.parent, null))
                this.parent.Children.Remove(this);
            this.parent = parent;
            if (!ReferenceEquals(parent, null))
                parent.Children.Add(this);
        }

        // Without turns.
        public Vector3 InverseTransformPoint(Vector3 position)
        {
            Vector3 p = parent == null ? position : parent.InverseTransformPoint(position);
            return new Vector3(
                (p.x - localPosition.x) / localScale.x,
                (p.y - localPosition.y) / localScale.y,
                (p.z - localPosition.z) / localScale.z
            );
        }

        public Transform Find(string path)
        {
            return null;
        }

        public bool IsIn(Transform t)
        {
            return this == t || parent != null && parent.IsIn(t);
        }
    }

    // With the middle as the pivot, and without turns.
    public class RectTransform : Transform
    {
        Vector2 at;
        public Vector2 anchorMin { get; set; }
        public Vector2 anchorMax { get; set; }
        public Vector2 sizeDelta { get; set; }

        // Measured from the anchors.
        public Vector2 anchoredPosition
        {
            get
            {
                Alive();
                return at;
            }
            set
            {
                Alive();
                at = value;
            }
        }
        public Vector2 offsetMin
        {
            get { return new Vector2(at.x - sizeDelta.x / 2, at.y - sizeDelta.y / 2); }
            set
            {
                Vector2 max = offsetMax;
                Between(value, max);
            }
        }
        public Vector2 offsetMax
        {
            get { return new Vector2(at.x + sizeDelta.x / 2, at.y + sizeDelta.y / 2); }
            set { Between(offsetMin, value); }
        }

        void Between(Vector2 min, Vector2 max)
        {
            at = new Vector2((min.x + max.x) / 2, (min.y + max.y) / 2);
            sizeDelta = new Vector2(max.x - min.x, max.y - min.y);
        }

        Vector2 Around
        {
            get
            {
                Rect r = parent is RectTransform p && p != null ? p.rect : default;
                return new Vector2(r.width, r.height);
            }
        }
        public Rect rect
        {
            get
            {
                Vector2 around = Around;
                float w = around.x * (anchorMax.x - anchorMin.x) + sizeDelta.x,
                    h = around.y * (anchorMax.y - anchorMin.y) + sizeDelta.y;
                return new Rect(-w / 2, -h / 2, w, h);
            }
        }

        // Where the anchors are, from the middle of the parent.
        Vector2 Anchor
        {
            get
            {
                Vector2 around = Around;
                return new Vector2(
                    around.x * ((anchorMin.x + anchorMax.x) / 2 - 0.5f),
                    around.y * ((anchorMin.y + anchorMax.y) / 2 - 0.5f)
                );
            }
        }
        public override Vector3 localPosition
        {
            get { return new Vector3(Anchor.x + at.x, Anchor.y + at.y, 0); }
            set { at = new Vector2(value.x - Anchor.x, value.y - Anchor.y); }
        }
        public override Vector3 position
        {
            get
            {
                Vector3 p = localPosition;
                for (Transform t = parent; t != null; t = t.parent)
                    p = new Vector3(
                        t.localPosition.x + p.x * t.localScale.x,
                        t.localPosition.y + p.y * t.localScale.y,
                        0
                    );
                return p;
            }
            set { localPosition = parent == null ? value : parent.InverseTransformPoint(value); }
        }
    }

    public class Texture : Object { }

    public partial class Mesh : Object
    {
        public Vector3[] vertices { get; set; }
        public Vector2[] uv { get; set; }
        public Color[] colors { get; set; }
        public int[] triangles { get; set; }

        public void Clear()
        {
            vertices = null;
            uv = null;
            colors = null;
            triangles = null;
        }

        public void MarkDynamic() { }

        // As Unity: a side of corners that are not there, or a colour for some of them only, is an error in the log and no picture.
        public void RecalculateBounds()
        {
            if (
                triangles.Length == 0
                || triangles.Any(i => i < 0 || i >= vertices.Length)
                || colors.Length != vertices.Length
                || uv != null && uv.Length != vertices.Length
            )
                throw new InvalidOperationException("no form");
        }
    }

    public class Shader : Object { }

    public partial class Material : Object
    {
        public Shader shader;
        public Texture mainTexture { get; set; }

        public Material(Material source) { }

        public Material(Shader shader)
        {
            this.shader = shader;
        }
    }

    public class MeshFilter : Component
    {
        public Mesh sharedMesh { get; set; }
    }

    public partial class MeshRenderer : Component
    {
        public Material material { get; set; }
        public Material sharedMaterial { get; set; }
        public int sortingOrder { get; set; }
    }

    public class TextAsset : Object
    {
        public string text;

        public TextAsset() { }

        public TextAsset(string text)
        {
            this.text = text;
        }
    }

    public partial class Texture2D : Texture { }

    public struct CharacterInfo
    {
        public int advance;
    }

    public class Font : Object
    {
        public Material material = new Material((Shader)null);

        public void RequestCharactersInTexture(string characters, int size) { }

        // Each letter is half as wide as high.
        public bool GetCharacterInfo(char ch, out CharacterInfo info, int size)
        {
            info = new CharacterInfo { advance = size / 2 };
            return true;
        }
    }

    public enum FontStyle
    {
        Normal,
        Bold,
    }

    public enum TextAnchor
    {
        UpperLeft,
        UpperCenter,
        UpperRight,
        MiddleLeft,
        MiddleCenter,
    }

    public enum RenderMode
    {
        ScreenSpaceOverlay,
    }

    public class Canvas : Behaviour
    {
        public RenderMode renderMode { get; set; }
        public int sortingOrder { get; set; }
        public float scaleFactor { get; set; } = 1;
    }

    public class Coroutine { }

    public class AsyncOperation
    {
        public event Action<AsyncOperation> completed;

        internal void End()
        {
            completed?.Invoke(this);
        }
    }

#if !TRIAL
    public class MonoBehaviour : Behaviour
    {
        public bool HasStarted;

        public Coroutine StartCoroutine(IEnumerator routine)
        {
            Scene.Routines.Add(routine);
            return null;
        }
    }

    public sealed class WaitForSecondsRealtime
    {
        internal readonly double End;

        public WaitForSecondsRealtime(float seconds)
        {
            End = Scene.Clock + seconds;
        }
    }
#endif

    public class GameObject : Object
    {
        public Transform transform { get; }
        public bool activeSelf { get; private set; } = true;
        public bool activeInHierarchy
        {
            get { return activeSelf && (transform.parent == null || transform.parent.gameObject.activeInHierarchy); }
        }

        public void SetActive(bool value)
        {
            Alive();
            activeSelf = value;
        }

        public T GetComponent<T>()
            where T : Component
        {
            Alive();
            return (T)Scene.All.Find(c => c is T && c.home == this);
        }

        public T GetComponentInChildren<T>(bool includeInactive)
            where T : Component
        {
            return GetComponentsInChildren<T>(includeInactive).FirstOrDefault();
        }

        // From the front to the back of the tree, as Unity does.
        public T[] GetComponentsInChildren<T>(bool includeInactive)
            where T : Component
        {
            Alive();
            var found = new List<T>();
            if (includeInactive || activeSelf)
            {
                found.AddRange(Scene.All.Where(c => c is T && c.home == this).Cast<T>());
                foreach (Transform child in transform.Children)
                    found.AddRange(child.home.GetComponentsInChildren<T>(includeInactive));
            }
            return found.ToArray();
        }

        public GameObject()
            : this("") { }

        public GameObject(string name, params Type[] components)
        {
            this.name = name;
            transform = components.Contains(typeof(RectTransform)) ? new RectTransform() : new Transform();
            transform.home = this;
            Scene.Made.Add(this);
        }

        public T AddComponent<T>()
            where T : Component, new()
        {
            return AddComponent<T>(null);
        }

        // Not in Unity: fields, as the Inspector fills them before Awake.
        public T AddComponent<T>(Action<T> fields)
            where T : Component, new()
        {
            var c = new T { home = this };
            fields?.Invoke(c);
            Scene.All.Add(c);
            Scene.Send(c, "Awake");
            Scene.Send(c, "OnEnable");
            return c;
        }

        public static GameObject Find(string path)
        {
            return Scene.Made.Find(g => g.name == path);
        }

        public static GameObject CreatePrimitive(PrimitiveType type)
        {
            return new GameObject(type.ToString());
        }
    }

    public enum PrimitiveType
    {
        Sphere,
        Capsule,
        Cylinder,
        Cube,
    }

#if !TRIAL
    // What the sample Script Games shows a game with.
    public struct Rect
    {
        public float xMin => x;
        public float yMax => y + height;
        public float x,
            y,
            width,
            height;

        public Rect(float x, float y, float width, float height)
        {
            this.x = x;
            this.y = y;
            this.width = width;
            this.height = height;
        }
    }

    public struct Vector4
    {
        public float x,
            y,
            z,
            w;

        public Vector4(float x, float y, float z, float w)
        {
            this.x = x;
            this.y = y;
            this.z = z;
            this.w = w;
        }
    }

    public struct Color32
    {
        public byte r,
            g,
            b,
            a;

        public Color32(byte r, byte g, byte b, byte a)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = a;
        }
    }

    public static partial class Mathf
    {
        public static float Min(float a, float b)
        {
            return Math.Min(a, b);
        }

        public static int RoundToInt(float f)
        {
            return (int)Math.Round(f);
        }
    }

    public enum FilterMode
    {
        Point,
        Bilinear,
    }

    public enum TextureWrapMode
    {
        Repeat,
        Clamp,
    }

    public enum TextureFormat
    {
        RGBA32 = 4,
    }

    public partial class Texture2D
    {
        public readonly int width,
            height;
        public Color32[] Points; // not in Unity: what was given
        public FilterMode filterMode { get; set; }
        public TextureWrapMode wrapMode { get; set; }

        public Texture2D() { }

        public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain)
        {
            this.width = width;
            this.height = height;
        }

        public void SetPixels32(Color32[] colors)
        {
            if (colors.Length != width * height)
                throw new ArgumentException("SetPixels32: as many as the texture has");
            Points = colors;
        }

        public void Apply(bool updateMipmaps, bool makeNoLongerReadable) { }
    }

    public enum SpriteMeshType
    {
        FullRect,
        Tight,
    }

    public class CanvasGroup : Behaviour
    {
        public float alpha { get; set; } = 1;
    }

    public class AnimationClip : Object
    {
        public float length;
    }

    public class Animation : Behaviour
    {
        public List<AnimationClip> Clips = new List<AnimationClip>(); // not in Unity
        public string Played = ""; // not in Unity

        public AnimationClip GetClip(string name)
        {
            return Clips.Find(c => c.name == name);
        }

        public void Stop() { }

        public bool Play(string animation)
        {
            Played += animation + " ";
            return true;
        }
    }

    public struct AnimatorStateInfo
    {
        internal string Name;
        public float normalizedTime { get; internal set; }

        public bool IsName(string name)
        {
            return Name == name;
        }
    }

    public class Animator : Behaviour
    {
        public string State = "Idle",
            States = ""; // not in Unity: each clip takes a second
        string next;
        double began;

        public static int StringToHash(string name)
        {
            return name.GetHashCode();
        }

        public bool HasState(int layerIndex, int stateID)
        {
            return States.Split(' ').Any(s => s.GetHashCode() == stateID);
        }

        // As Unity: the state is another one only after the next frame.
        public void Play(string stateName, int layer, float normalizedTime)
        {
            next = stateName;
            began = Scene.Clock;
        }

        public AnimatorStateInfo GetCurrentAnimatorStateInfo(int layerIndex)
        {
            if (next != null && Scene.Clock > began)
            {
                State = next;
                next = null;
            }
            return new AnimatorStateInfo { Name = State, normalizedTime = (float)(Scene.Clock - began) };
        }
    }

    public static class Caching
    {
        public static readonly List<string> Cleared = new List<string>(); // not in Unity

        public static bool ClearAllCachedVersions(string assetBundleName)
        {
            Cleared.Add(assetBundleName);
            return true;
        }
    }

    public class AssetBundleRequest : AsyncOperation
    {
        public Object[] allAssets { get; internal set; }
    }

    public class AssetBundle : Object
    {
        // Not in Unity: what is in a file, by the text that stands for it.
        public static readonly Dictionary<string, Object[]> Files = new Dictionary<string, Object[]>();
        public static readonly List<string> Open = new List<string>();
        string file;

        // null: it is none, or it is open already.
        internal static AssetBundle Read(string file)
        {
            if (!Files.ContainsKey(file) || Open.Contains(file))
                return null;
            Open.Add(file);
            return new AssetBundle { file = file };
        }

        public T LoadAsset<T>(string name)
            where T : Object
        {
            Alive();
            return (T)Files[file].FirstOrDefault(o => o is T && o.name == name);
        }

        public AssetBundleRequest LoadAllAssetsAsync<T>()
        {
            Alive();
            var asked = new AssetBundleRequest { allAssets = Files[file].Where(o => o is T).ToArray() };
            Scene.Loading.Add(asked);
            return asked;
        }

        public void Unload(bool unloadAllLoadedObjects)
        {
            Alive();
            Open.Remove(file);
            Destroy(this);
        }
    }

    public class Sprite : Object
    {
        public Texture2D texture { get; private set; }
        public Vector4 border { get; private set; }

        public static Sprite Create(
            Texture2D texture,
            Rect rect,
            Vector2 pivot,
            float pixelsPerUnit,
            uint extrude,
            SpriteMeshType meshType,
            Vector4 border
        )
        {
            return new Sprite { texture = texture, border = border };
        }
    }

    public enum SpriteDrawMode
    {
        Simple,
        Sliced,
    }

    public class SpriteRenderer : Component
    {
        public Sprite sprite { get; set; }
        public Color color { get; set; }
        public Material sharedMaterial { get; set; } = new Material((Shader)null);
        public int sortingOrder { get; set; }
        public SpriteDrawMode drawMode { get; set; }
        public Vector2 size { get; set; }
    }

    public enum TextAlignment
    {
        Left,
        Center,
        Right,
    }

    public class TextMesh : Component
    {
        public string text { get; set; } = "";
        public Font font { get; set; }
        public int fontSize { get; set; }
        public float characterSize { get; set; }
        public TextAnchor anchor { get; set; }
        public TextAlignment alignment { get; set; }
        public Color color { get; set; }
    }

    public enum CameraClearFlags
    {
        Skybox,
        SolidColor,
    }

    public partial class Camera : Behaviour
    {
        public static Camera main
        {
            get { return null; }
        }
        public bool orthographic { get; set; }
        public float orthographicSize { get; set; }
        public CameraClearFlags clearFlags { get; set; }
        public Color backgroundColor { get; set; }
    }

    public static class Screen
    {
        public static int width = 540,
            height = 960;
        public static Resolution currentResolution;
        public static Rect safeArea => new Rect(0, 0, width, height);
    }

    public enum KeyCode
    {
        UpArrow = 273,
        DownArrow,
        RightArrow,
        LeftArrow,
        Escape = 27,
    }

    public static class Input
    {
        public static Vector2 mousePosition;
        public static bool IsDown; // not in Unity
        public static readonly HashSet<KeyCode> Keys = new HashSet<KeyCode>(); // not in Unity

        public static bool GetMouseButton(int button)
        {
            return IsDown;
        }

        public static bool GetKeyDown(KeyCode key)
        {
            return Keys.Contains(key);
        }

        public static bool GetKey(KeyCode key)
        {
            return Keys.Contains(key);
        }
    }

    public class AudioListener : Behaviour { }

    public class AudioClip : Object
    {
        float[] wave;

        public static AudioClip Create(string name, int lengthSamples, int channels, int frequency, bool stream)
        {
            return new AudioClip { name = name, wave = new float[lengthSamples] };
        }

        public bool SetData(float[] data, int offsetSamples)
        {
            data.CopyTo(wave, offsetSamples);
            return true;
        }
    }

    public class AudioSource : Behaviour
    {
        public static int Played; // not in Unity

        public void PlayOneShot(AudioClip clip, float volumeScale)
        {
            Played++;
        }
    }

    public enum RuntimePlatform
    {
        OSXEditor = 0,
        WindowsEditor = 7,
        IPhonePlayer = 8,
        Android = 11,
        LinuxPlayer = 13,
        WebGLPlayer = 17,
    }

    public static class QualitySettings
    {
        public static int vSyncCount = 1;
    }

#if UNITY_2022_3_OR_NEWER
    public struct RefreshRate
    {
        public double value;
    }

    public struct Resolution
    {
        public RefreshRate refreshRateRatio;
    }
#else
    public struct Resolution
    {
        public int refreshRate;
    }
#endif

    public static partial class Application
    {
        public static RuntimePlatform platform = RuntimePlatform.LinuxPlayer;
        public static string absoluteURL = "";
        public static int targetFrameRate = -1;
    }

    public static class Time
    {
        public static float Step = 0.25f; // not in Unity: how long a frame is
        public static float deltaTime
        {
            get { return Step; }
        }
        public static float unscaledDeltaTime
        {
            get { return Step; }
        }
        public static double realtimeSinceStartupAsDouble
        {
            get { return Scene.Clock; }
        }
    }
#endif

    public static partial class Application
    {
        public static string persistentDataPath
        {
            get
            {
                Object.OnMain();
                return Path.GetFullPath("persistent");
            }
        }
        public static string temporaryCachePath
        {
            get
            {
                Object.OnMain();
                return Path.GetFullPath("cache");
            }
        }
        public static string version = "2.1";

        public delegate void LowMemoryCallback();
        public static event LowMemoryCallback lowMemory;

        // Not in Unity: the phone says it.
        public static void RunShort()
        {
            lowMemory?.Invoke();
        }

#if !TRIAL
        public static SystemLanguage systemLanguage = SystemLanguage.Turkish;
#endif
        public static NetworkReachability internetReachability = NetworkReachability.ReachableViaCarrierDataNetwork;

        public static void OpenURL(string url)
        {
            Debug.Log("opens " + url);
        }
    }

#if !TRIAL
    public enum SystemLanguage
    {
        English,
        Turkish,
    }
#endif

    public enum NetworkReachability
    {
        NotReachable,
        ReachableViaCarrierDataNetwork,
        ReachableViaLocalAreaNetwork,
    }

    public static class Handheld
    {
        public static void Vibrate()
        {
            Debug.Log("vibrates");
        }
    }

#if !TRIAL
    public static class GUIUtility
    {
        public static string systemCopyBuffer { get; set; }
    }
#endif

    public static class SystemInfo
    {
        public static string deviceModel = "motorola moto g play",
            operatingSystem = "Android OS 14";
        public static float batteryLevel = 0.5f;
    }

    public static class PlayerPrefs
    {
        public static readonly Dictionary<string, string> All = new Dictionary<string, string>();
        public static bool IsFull;

        public static string GetString(string key, string without)
        {
            return All.TryGetValue(key, out string text) ? text : without;
        }

        public static void SetString(string key, string text)
        {
            if (IsFull)
                throw new Exception("Could not store preference value");
            All[key] = text;
        }

        // What an app that is ended finds at its next start: the others are in memory alone until Save, or until Unity says goodbye to the app.
        public static Dictionary<string, string> OnDisk = new Dictionary<string, string>();
        public static int Saves;

        public static void Save()
        {
            OnDisk = new Dictionary<string, string>(All);
            Saves++;
        }
    }

    public static class Random
    {
        public static float value
        {
            get { return 0.99f; }
        }
    }

    public static partial class Debug
    {
        public static readonly List<string> Lines = new List<string>();

        public static void Log(object message)
        {
            Lines.Add(message + "");
        }

        public static void Log(object message, Object context)
        {
            Lines.Add(message + "");
#if TRIAL
            Application.Hear(message + "", LogType.Log);
#endif
        }

        public static void LogWarning(object message, Object context = null)
        {
            Lines.Add("Warning: " + message);
        }

        public static void LogError(object message, Object context = null)
        {
            Lines.Add("Error: " + message);
        }

        public static void LogException(Exception e, Object context)
        {
            Lines.Add("Exception: " + e.Message);
        }
    }

#if !TRIAL
    public static class Resources
    {
        public static readonly Dictionary<string, Object> Given = new Dictionary<string, Object>(); // not in Unity: prefabs, pictures and texts

        public static T GetBuiltinResource<T>(string path)
            where T : Object, new()
        {
#if UNITY_2022_3_OR_NEWER
            const string font = "LegacyRuntime.ttf";
#else
            const string font = "Arial.ttf";
#endif
            return path == font || path == "Cube.fbx" ? new T() : throw new ArgumentException(path);
        }

        public static T Load<T>(string path)
            where T : Object
        {
            if (Given.TryGetValue(path, out Object given) && given is T)
                return (T)given;
            if (typeof(T) == typeof(GameObject) || typeof(T) == typeof(Sprite) || typeof(T).Name == "TMP_Settings")
                return null;
            if (typeof(T) == typeof(Shader))
                return Directory.GetFiles("Assets", path + ".shader", SearchOption.AllDirectories).Length > 0
                    ? (T)(Object)new Shader { name = path }
                    : null;
            if (typeof(T) == typeof(TextAsset))
                return (T)(Object)new TextAsset { text = File.ReadAllText(Path.Combine("Assets", path + ".txt")) };
            string file = Directory
                .GetFiles("Assets", path + ".*", SearchOption.AllDirectories)
                .First(f => !f.EndsWith(".meta") && !f.EndsWith(".txt"));
            return (T)(Object)Scene.Import(file);
        }
    }
#endif

    [AttributeUsage(AttributeTargets.Class)]
    public class AddComponentMenu : Attribute
    {
        public AddComponentMenu(string menuName) { }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public class RequireComponent : Attribute
    {
        public RequireComponent(Type type) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public class TextAreaAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Field)]
    public class SerializeField : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public class ContextMenu : Attribute
    {
        public ContextMenu(string itemName) { }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public class HideInInspector : Attribute { }

    public class HeaderAttribute : Attribute
    {
        public HeaderAttribute(string header) { }
    }

    public class TooltipAttribute : Attribute
    {
        public TooltipAttribute(string tooltip) { }
    }

    public struct Hash128
    {
        string text;

        public static Hash128 Compute(string data)
        {
            return new Hash128 { text = data };
        }

        public override string ToString()
        {
            return text;
        }
    }

    // Fields of classes, as Unity does it: numbers, texts, and arrays of these and of classes.
    public static class JsonUtility
    {
        public static string ToJson(object o)
        {
            if (o is string s)
                return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";
            if (o == null)
                return "\"\"";
            if (o is bool)
                return o.Equals(true) ? "true" : "false";
            if (o is Array all)
                return "[" + string.Join(",", all.Cast<object>().Select(ToJson)) + "]";
            if (o.GetType().IsPrimitive)
                return Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture);
            return "{"
                + string.Join(",", o.GetType().GetFields().Select(f => "\"" + f.Name + "\":" + ToJson(f.GetValue(o))))
                + "}";
        }

        public static T FromJson<T>(string json)
        {
            int p = 0;
            object r;
            try
            {
                r = Read(json, ref p, typeof(T));
                Space(json, ref p);
            }
            catch (Exception e) when (e is IndexOutOfRangeException || e is FormatException)
            {
                throw new ArgumentException("JSON parse error");
            }
            if (p != json.Length)
                throw new ArgumentException("JSON parse error");
            return (T)r;
        }

        static void Space(string s, ref int p)
        {
            while (p < s.Length && s[p] <= ' ')
                p++;
        }

        static object Read(string s, ref int p, Type type)
        {
            Space(s, ref p);
            if (p >= s.Length)
                throw new ArgumentException("JSON parse error");
            object r = null;
            if (s[p] == '{' || s[p] == '[')
            {
                bool isObject = s[p++] == '{';
                if (isObject && type != null)
                    r = Activator.CreateInstance(type);
                var items = new List<object>();
                for (Space(s, ref p); s[p] != '}' && s[p] != ']'; Space(s, ref p))
                {
                    if (s[p] == ',')
                    {
                        p++;
                        continue;
                    }
                    if (!isObject)
                    {
                        items.Add(Read(s, ref p, type?.GetElementType()));
                        continue;
                    }
                    string name = (string)Read(s, ref p, typeof(string));
                    Space(s, ref p);
                    p++;
                    FieldInfo f = type?.GetField(name);
                    object value = Read(s, ref p, f?.FieldType);
                    f?.SetValue(r, value);
                }
                p++;
                if (isObject || type == null)
                    return r;
                Array all = Array.CreateInstance(type.GetElementType(), items.Count);
                for (int i = 0; i < items.Count; i++)
                    all.SetValue(items[i], i);
                return all;
            }
            if (s[p] == '"')
            {
                var text = new System.Text.StringBuilder();
                for (p++; s[p] != '"'; p++)
                    text.Append(
                        s[p] != '\\' ? s[p]
                        : s[++p] == 'n' ? '\n'
                        : s[p]
                    );
                p++;
                return text.ToString();
            }
            if (string.CompareOrdinal(s, p, "null", 0, 4) == 0)
            {
                p += 4;
                return type == typeof(string) ? "" : null;
            }
            if (string.CompareOrdinal(s, p, "true", 0, 4) == 0)
            {
                p += 4;
                return true;
            }
            if (string.CompareOrdinal(s, p, "false", 0, 5) == 0)
            {
                p += 5;
                return false;
            }
            int from = p;
            while (p < s.Length && ",]} ".IndexOf(s[p]) < 0)
                p++;
            return type == null
                ? null
                : Convert.ChangeType(
                    double.Parse(s.Substring(from, p - from), System.Globalization.CultureInfo.InvariantCulture),
                    type
                );
        }
    }

    public class GUILayoutOption { }

    public class GUIStyle { }

    public static partial class GUILayout
    {
        public static string Press; // the button that the next look at the page presses

        public static GUILayoutOption ExpandWidth(bool expand)
        {
            return null;
        }

        public static bool Button(string text, params GUILayoutOption[] options)
        {
            Draw(text);
            return !UnityEditor.EditorGUI.IsDisabled && text == Press;
        }

        static partial void Draw(string button);
    }

#if !TRIAL
    // What Unity's loop does with the components.
    public static class Scene
    {
        public static readonly List<Component> All = new List<Component>();
        public static readonly List<GameObject> Made = new List<GameObject>();
        public static readonly List<IEnumerator> Routines = new List<IEnumerator>();
        public static Func<string, Object> Import;
#if !TRIAL
        static readonly Dictionary<IEnumerator, double> Waits = new Dictionary<IEnumerator, double>();
#endif
        public static double Clock = 100;
        public static readonly List<AsyncOperation> Loading = new List<AsyncOperation>();

        public static void Send(Component c, string message)
        {
            MethodInfo m = c.GetType()
                .GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (m != null && m.Invoke(c, null) is IEnumerator routine)
                Routines.Add(routine);
        }

        // The app comes back to the front, or goes to the back.
        public static void Return(bool isPaused = false)
        {
            foreach (MonoBehaviour b in All.OfType<MonoBehaviour>().ToArray())
                b.GetType()
                    .GetMethod("OnApplicationPause", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.Invoke(b, new object[] { isPaused });
        }

        public static void Frame()
        {
            Clock += Time.deltaTime;
            foreach (AsyncOperation one in Loading.ToArray())
                if (!(one is Networking.UnityWebRequestAsyncOperation web) || web.Of.Next())
                {
                    Loading.Remove(one);
                    one.End();
                }
            foreach (Component c in All.ToArray())
            {
                if (!(c is MonoBehaviour b) || !b.enabled)
                    continue;
                if (!b.HasStarted)
                {
                    b.HasStarted = true;
                    Send(b, "Start");
                }
                if (!All.Contains(c))
                    continue;
                Send(b, "Update");
            }
            foreach (IEnumerator r in Routines.ToArray())
                if (!GoesOn(r))
                    Routines.Remove(r);
        }

        // One step of a coroutine, or none while it waits. False: it is at its end.
        static bool GoesOn(IEnumerator r)
        {
#if !TRIAL
            // Before the first step there is no Current.
            if (Waits.TryGetValue(r, out double end) && Clock < end)
                return true;
            Waits.Remove(r);
#endif
            if (
                r.Current is AsyncOperation one && Loading.Contains(one)
                || r.Current is IEnumerator inner && GoesOn(inner)
            )
                return true;
            if (!r.MoveNext())
                return false;
#if !TRIAL
            if (r.Current is WaitForSecondsRealtime wait)
                Waits[r] = wait.End;
#endif
            return true;
        }

        public static void Clear()
        {
            All.Clear();
            Made.Clear();
            Routines.Clear();
            Loading.Clear();
            Debug.Lines.Clear();
        }
    }
}

namespace UnityEngine.Networking
{
    public class UnityWebRequestAsyncOperation : AsyncOperation
    {
        internal UnityWebRequest Of;
    }

    public class DownloadHandlerScript : DownloadHandler
    {
        public DownloadHandlerScript() { }

        public DownloadHandlerScript(byte[] buffer) { }

        protected virtual bool ReceiveData(byte[] data, int length)
        {
            return true;
        }

        internal override bool Take(byte[] all, int at, int length)
        {
            byte[] part = new byte[length];
            Array.Copy(all, at, part, 0, Math.Min(length, all.Length - at));
            return ReceiveData(part, length);
        }
    }

    public class DownloadHandler
    {
        byte[] whole;
        public byte[] data
        {
            get { return GetData(); }
            internal set { whole = value; }
        }

        protected virtual byte[] GetData()
        {
            return whole;
        }

        internal virtual bool Take(byte[] all, int at, int length)
        {
            whole = all;
            return true;
        }

        public string text
        {
            get { return System.Text.Encoding.UTF8.GetString(data); }
        }
    }

    public static class UnityWebRequestTexture
    {
        public static UnityWebRequest GetTexture(string uri)
        {
            return UnityWebRequest.Get(uri);
        }
    }

    public static class DownloadHandlerTexture
    {
        public static Texture2D GetContent(UnityWebRequest www)
        {
            return new Texture2D { name = www.downloadHandler.data.Length + "" };
        }
    }

    public static class UnityWebRequestAssetBundle
    {
        public static uint LastVersion; // not in Unity

        public static UnityWebRequest GetAssetBundle(string uri, uint version, uint crc)
        {
            LastVersion = version;
            return UnityWebRequest.Get(uri);
        }
    }

    public static class DownloadHandlerAssetBundle
    {
        public static AssetBundle GetContent(UnityWebRequest www)
        {
            AssetBundle file = AssetBundle.Read(www.downloadHandler.text);
            // As a phone does it: no success any more, and still no error.
            if (file == null)
                www.result = UnityWebRequest.Result.DataProcessingError;
            return file;
        }
    }

    public class DownloadHandlerBuffer : DownloadHandler { }

    public class UploadHandlerRaw
    {
        internal readonly byte[] Data;

        public UploadHandlerRaw(byte[] data)
        {
            Data = data;
        }
    }

    public class UnityWebRequest : IDisposable
    {
        public static readonly Dictionary<string, byte[]> Server = new Dictionary<string, byte[]>();
        public static readonly Dictionary<string, string> Headers = new Dictionary<string, string>();
        public static int Asked;

        public string GetResponseHeader(string name)
        {
            return (outside == null ? Headers : outside.Result.headers).TryGetValue(name, out string value)
                ? value
                : null;
        }

        public enum Result
        {
            InProgress,
            Success,
            ConnectionError,
            ProtocolError,
            DataProcessingError,
        }

        // Not in Unity: a real server in place of the dictionary, which gives the status and the bytes and fills the headers. The project then has the setting that allows http.
        public static Func<
            UnityWebRequest,
            System.Threading.Tasks.Task<(int status, byte[] body, Dictionary<string, string> headers)>
        > Outside;
        System.Threading.Tasks.Task<(int status, byte[] body, Dictionary<string, string> headers)> outside;
        public string method { get; private set; } = "GET";
        public string Url
        {
            get { return url; }
        }
        public byte[] Body
        {
            get { return uploadHandler?.Data; }
        }
        public List<string> Asks
        {
            get { return headers; }
        }

        bool NextOutside()
        {
            if (!outside.IsCompleted && !isAborted)
                return false;
            if (isAborted || outside.IsFaulted)
            {
                result = Result.ConnectionError;
                error = isAborted ? "Request aborted" : "Cannot connect to destination host";
                return true;
            }
            result = outside.Result.status >= 400 ? Result.ProtocolError : Result.Success;
            error = outside.Result.status >= 400 ? "HTTP/1.1 " + outside.Result.status : null;
            downloadHandler.Take(outside.Result.body, 0, outside.Result.body.Length);
            return true;
        }

        string url;
        public Result result { get; internal set; }
        public string error { get; private set; }
        public int timeout { get; set; }
        public int redirectLimit { get; set; } = 32;
        public static int LastRedirects;
        public ulong downloadedBytes { get; private set; }
        public static bool Slow; // the answer comes a megabyte in each frame
        public static int LastTimeout;
        public static bool IsDown; // no server answers
        public static bool IsSilent; // the connection stands, and nothing comes
        public static Queue<byte[]> Live; // an answer that stays open: what comes in the next frame. Without it, it ends, and with IsDown it breaks off
        Queue<byte[]> live;
        bool hasHead;
        public static readonly List<string> Sent = new List<string>(); // what was sent with POST
        public UploadHandlerRaw uploadHandler { get; set; }
        byte[] rest;

        public static readonly List<string> Cookies = new List<string>(); // whose cookies were forgotten
        readonly List<string> headers = new List<string>();
        public static string LastHeaders;

        public void SetRequestHeader(string name, string value)
        {
            if (value.Contains("("))
                throw new InvalidOperationException("Header value contains invalid characters");
            headers.Add(name + ": " + value);
        }

        public static void ClearCookieCache(Uri domain)
        {
            Cookies.Add(domain.Host);
        }

        public Dictionary<string, string> GetResponseHeaders()
        {
            return Headers.Count == 0 ? null : Headers;
        }

        public static int Code; // in place of the usual one

        public long responseCode
        {
            get
            {
                return Code != 0 ? Code
                    : hasHead ? 200
                    : outside != null ? (outside.IsCompletedSuccessfully ? outside.Result.status : 0)
                    : result == Result.Success ? 200
                    : result == Result.ProtocolError ? 404
                    : 0;
            }
        }

        bool isAborted;

        public static int Aborted;

        public void Abort()
        {
            if (isDisposed)
                throw new ArgumentNullException("_unity_self");
            Aborted++;
            isAborted = true;
        }

        internal bool Next()
        {
            if (outside != null)
                return NextOutside();
            if (isAborted)
            {
                result = Result.ConnectionError;
                error = "Request aborted";
                return true;
            }
            if (IsSilent)
                return false;
            if (live != null)
            {
                hasHead = true;
                bool isFull = false;
                while (live.Count > 0 && !isFull)
                {
                    byte[] part = live.Dequeue();
                    isFull = !downloadHandler.Take(part, 0, part.Length);
                }
                if (Live == live && !IsDown && !isFull)
                    return false;
                result = IsDown || isFull ? Result.ConnectionError : Result.Success;
                return true;
            }
            if (result == Result.ProtocolError || result == Result.ConnectionError)
                return true;
            if (rest == null)
            {
                result = Result.Success;
                return true;
            } // an empty answer
            int more = Math.Min(Slow ? 1000000 : int.MaxValue, rest.Length - (int)downloadedBytes);
            if (!downloadHandler.Take(rest, (int)downloadedBytes, more))
            {
                result = Result.DataProcessingError;
                error = "the handler took no more";
                return true;
            }
            downloadedBytes += (ulong)more;
            if (downloadedBytes < (ulong)rest.Length)
                return false;
            result = Result.Success;
            return true;
        }

        public DownloadHandler downloadHandler { get; set; } = new DownloadHandler();

        public UnityWebRequest() { }

        public UnityWebRequest(string url, string method)
        {
            // Unity's C# reads it here, and throws for what .NET takes for no address.
            this.url = new Uri(url).OriginalString;
            this.method = method;
        }

        public UnityWebRequest(string url, string method, DownloadHandler downloadHandler, object uploadHandler)
        {
            this.url = url;
            this.downloadHandler = downloadHandler;
            this.uploadHandler = uploadHandler as UploadHandlerRaw;
        }

        public static UnityWebRequest Get(string uri)
        {
            return new UnityWebRequest { url = uri };
        }

        public UnityWebRequestAsyncOperation SendWebRequest()
        {
            if (Outside != null)
            {
                outside = Outside(this);
                var to = new UnityWebRequestAsyncOperation { Of = this };
                Scene.Loading.Add(to);
                return to;
            }
            // As Unity does where "Allow downloads over HTTP" says no.
            if (url.StartsWith("http://", StringComparison.Ordinal))
                throw new InvalidOperationException("Insecure connection not allowed");
            Asked++;
            live = Live;
            LastTimeout = timeout;
            LastRedirects = redirectLimit;
            LastHeaders = string.Join(", ", headers);
            if (uploadHandler != null && !IsDown)
                Sent.Add(System.Text.Encoding.UTF8.GetString(uploadHandler.Data));
            if (IsDown)
            {
                result = Result.ConnectionError;
                error = "Cannot connect to destination host";
            }
            else if (Server.TryGetValue(url, out byte[] file))
                rest = file;
            else
            {
                result = Result.ProtocolError;
                error = "HTTP/1.1 404 Not Found";
            }
            var operation = new UnityWebRequestAsyncOperation { Of = this };
            Scene.Loading.Add(operation);
            return operation;
        }

        bool isDisposed;

        public void Dispose()
        {
            isDisposed = true;
        }
    }
}
#else
}
#endif

namespace UnityEngine.EventSystems
{
    public class EventSystem : MonoBehaviour
    {
        public static EventSystem current
        {
            get { return (EventSystem)Scene.All.Find(c => c is EventSystem); }
        }
    }

    public class StandaloneInputModule : MonoBehaviour { }
}

namespace UnityEngine.Events
{
    public class UnityEvent
    {
        Action all;

        public void AddListener(Action call)
        {
            all += call;
        }

        public void Invoke()
        {
            all?.Invoke();
        }
    }

    public class UnityEvent<T>
    {
        Action<T> all;

        public void AddListener(Action<T> call)
        {
            all += call;
        }

        public void Invoke(T value)
        {
            all?.Invoke(value);
        }
    }
}

namespace UnityEngine.UI
{
    public class CanvasScaler : MonoBehaviour
    {
        public enum ScaleMode
        {
            ConstantPixelSize,
            ScaleWithScreenSize,
        }

        public enum ScreenMatchMode
        {
            MatchWidthOrHeight,
            Expand,
            Shrink,
        }

        public ScreenMatchMode screenMatchMode { get; set; }
        public ScaleMode uiScaleMode { get; set; }
        public Vector2 referenceResolution { get; set; }
    }

    public class GraphicRaycaster : MonoBehaviour { }

    public class Graphic : MonoBehaviour
    {
        public Color color { get; set; } = new Color(1, 1, 1);
        public bool raycastTarget { get; set; } = true;
        public Canvas canvas { get; }

        public void SetAllDirty() { }
    }

    public class Image : Graphic
    {
        public enum Type
        {
            Simple,
            Sliced,
            Tiled,
            Filled,
        }

        public enum FillMethod
        {
            Horizontal,
            Vertical,
            Radial90,
            Radial180,
            Radial360,
        }

        public enum Origin360
        {
            Bottom,
            Right,
            Top,
            Left,
        }

#if !TRIAL
        public Sprite sprite { get; set; }
#endif
        public Type type { get; set; }
        public float pixelsPerUnitMultiplier { get; set; } = 1;
        public FillMethod fillMethod { get; set; } = FillMethod.Radial360;
        public int fillOrigin { get; set; }
        public bool fillClockwise { get; set; } = true;
        public float fillAmount { get; set; } = 1;
    }

    public class RawImage : Graphic
    {
        public Texture texture { get; set; }
    }

    public class Text : Graphic
    {
        string value;
        public string text
        {
            get
            {
                Alive();
                return value;
            }
            set
            {
                Alive();
                this.value = value;
            }
        }
        public bool resizeTextForBestFit { get; set; }
        public int resizeTextMinSize { get; set; }
        public int resizeTextMaxSize { get; set; }
        public Font font { get; set; }
        public int fontSize { get; set; } = 14;
        public FontStyle fontStyle { get; set; }
        public TextAnchor alignment { get; set; }
    }

    public struct UIVertex
    {
        public Vector3 position;
    }

    public class VertexHelper
    {
        public void GetUIVertexStream(List<UIVertex> stream) { }

        public void AddUIVertexTriangleStream(List<UIVertex> stream) { }

        public void Clear() { }
    }

    public abstract class BaseMeshEffect : MonoBehaviour
    {
        protected Graphic graphic { get; }

        public abstract void ModifyMesh(VertexHelper mesh);
    }

    public class RectMask2D : MonoBehaviour { }

    public class Shadow : MonoBehaviour
    {
        public Color effectColor { get; set; }
        public Vector2 effectDistance { get; set; }
    }

    public class Selectable : MonoBehaviour
    {
        public Graphic targetGraphic { get; set; }
        public bool interactable { get; set; } = true;
    }

    public class Button : Selectable
    {
        public Events.UnityEvent onClick { get; } = new Events.UnityEvent();
    }

#if !TRIAL
    public class VerticalLayoutGroup : MonoBehaviour
    {
        public float spacing { get; set; }
        public bool childForceExpandHeight { get; set; }
        public bool childControlHeight { get; set; }
    }

    public class Toggle : Selectable
    {
        public Events.UnityEvent<bool> onValueChanged { get; } = new Events.UnityEvent<bool>();
        public bool isOn { get; private set; }

        public void SetIsOnWithoutNotify(bool value)
        {
            isOn = value;
        }
    }

    public class Slider : Selectable
    {
        public Events.UnityEvent<float> onValueChanged { get; } = new Events.UnityEvent<float>();
        public float value { get; private set; }

        public void SetValueWithoutNotify(float input)
        {
            value = input;
        }
    }

    public class InputField : Selectable
    {
        public Events.UnityEvent<string> onEndEdit { get; } = new Events.UnityEvent<string>();
        public string text { get; set; } = "";
    }
#endif
}

#if !TRIAL
namespace TMPro
{
    public class TMP_Text : UnityEngine.UI.Graphic
    {
        public string text { get; set; }
    }

    public class TextMeshProUGUI : TMP_Text { }

    public class TMP_Settings : UnityEngine.ScriptableObject { }

    public class TMP_InputField : UnityEngine.UI.Selectable
    {
        public UnityEngine.Events.UnityEvent<string> onEndEdit { get; } = new UnityEngine.Events.UnityEvent<string>();
        public string text { get; set; } = "";
    }
}
#endif

namespace UnityEditor
{
    public class InitializeOnLoadMethodAttribute : Attribute { }

    public class MenuItem : Attribute
    {
        public MenuItem(string itemName) { }
    }

#if !TRIAL
    public static class Undo
    {
        public static void RecordObject(UnityEngine.Object objectToUndo, string name) { }
    }

    public static class Selection
    {
        public static UnityEngine.Object[] objects = new UnityEngine.Object[0];
    }

    public static class PrefabUtility
    {
        public static readonly List<string> Saved = new List<string>();

        public static UnityEngine.GameObject SaveAsPrefabAsset(UnityEngine.GameObject instanceRoot, string assetPath)
        {
            Saved.Add(assetPath);
            return instanceRoot;
        }
    }

    public enum BuildTarget
    {
        StandaloneOSX = 2,
        iOS = 9,
        Android = 13,
        StandaloneWindows64 = 19,
        WebGL = 20,
        StandaloneLinux64 = 24,
    }

    [Flags]
    public enum BuildAssetBundleOptions
    {
        None = 0,
        ChunkBasedCompression = 256,
        StrictMode = 512,
    }

    public struct AssetBundleBuild
    {
        public string assetBundleName;
        public string[] assetNames;
    }

    public class AssetBundleManifest : UnityEngine.Object { }

    public static class BuildPipeline
    {
        public static readonly List<string> Built = new List<string>();

        public static bool IsBuildTargetSupported(BuildTargetGroup buildTargetGroup, BuildTarget target)
        {
            return target != BuildTarget.iOS;
        }

        public static AssetBundleManifest BuildAssetBundles(
            string outputPath,
            AssetBundleBuild[] builds,
            BuildAssetBundleOptions assetBundleOptions,
            BuildTarget targetPlatform
        )
        {
            foreach (AssetBundleBuild one in builds)
            {
                Built.Add(targetPlatform + " " + outputPath + "/" + one.assetBundleName);
                File.WriteAllBytes(outputPath + "/" + one.assetBundleName, new byte[12345]);
            }
            return new AssetBundleManifest();
        }
    }
#endif

    public static class EditorUtility
    {
#if !TRIAL
        public static void SetDirty(UnityEngine.Object target) { }

        public static UnityEngine.Object[] CollectDependencies(UnityEngine.Object[] roots)
        {
            return ((UnityEngine.GameObject)roots[0]).GetComponentsInChildren<UnityEngine.Component>(true);
        }
#endif

        public static string Folder = ""; // what the user chooses

        public static string From; // where the panel for it began

        public static string SaveFolderPanel(string title, string folder, string defaultName)
        {
            From = folder;
            return Folder;
        }
    }

    public class CustomEditor : Attribute
    {
        public CustomEditor(Type inspectedType) { }
    }

    public class CanEditMultipleObjects : Attribute { }

    public class SerializedProperty
    {
        public bool hasMultipleDifferentValues;
        public int enumValueIndex { get; set; }
    }

    public class SerializedObject
    {
        readonly UnityEngine.Object of;

        public SerializedObject(UnityEngine.Object obj)
        {
            of = obj;
        }

        public Type TypeOf
        {
            get { return of.GetType(); }
        }

        public void Update() { }

        public bool ApplyModifiedProperties()
        {
            return false;
        }

        public SerializedProperty FindProperty(string propertyPath)
        {
            return new SerializedProperty { enumValueIndex = (int)of.GetType().GetField(propertyPath).GetValue(of) };
        }
    }

    public class Editor : UnityEngine.Object
    {
        public UnityEngine.Object target { get; set; }
        public SerializedObject serializedObject
        {
            get { return new SerializedObject(target); }
        }

        // The fields that the last Inspector showed.
        public static List<string> Drawn = new List<string>();

        protected static void DrawPropertiesExcluding(SerializedObject obj, params string[] propertyToExclude)
        {
            Drawn.Clear();
            foreach (var f in obj.TypeOf.GetFields())
                Drawn.Add(f.Name);
            foreach (string one in propertyToExclude)
                if (!Drawn.Remove(one))
                    throw new Exception("no field " + one);
        }

        public virtual void OnInspectorGUI() { }
    }

    public class AssetImporter
    {
        sealed class OfAnotherPackage : AssetImporters.ScriptedImporter
        {
            public override void OnImportAsset(AssetImporters.AssetImportContext ctx) { }
        }

        // A file that no importer takes has one all the same, Unity's own.
        public static AssetImporter GetAtPath(string path)
        {
            return AssetDatabase.Defaults.ContainsKey(Path.GetExtension(path))
                ? new OfAnotherPackage()
                : new AssetImporter();
        }
    }

    public static class AssetDatabase
    {
        public static readonly Dictionary<string, string> Known = new Dictionary<string, string>();

        // What the settings of the project had on the disk, and whether the file of the ticks was there before them.
        public static string Saved = "";

        public static void SaveAssets()
        {
            Saved = PlayerSettings.Defines.Count + " " + File.Exists("ProjectSettings/WebAssembly.txt");
        }

#if !TRIAL
        public static T LoadAssetAtPath<T>(string path)
            where T : UnityEngine.Object
        {
            if (UnityEngine.Resources.Given.TryGetValue(path, out UnityEngine.Object given))
                return given as T;
            // No importer here takes a script in JavaScript or Lua.
            return File.Exists(path) && !path.EndsWith(".js") ? (T)UnityEngine.Scene.Import(path) : null;
        }

        public static string GetAssetPath(UnityEngine.Object assetObject)
        {
            return assetObject.name;
        }
#endif

        // Who imports a file: what its .meta says, and by its end.
        public static readonly Dictionary<string, Type> Overrides = new Dictionary<string, Type>(),
            Defaults = new Dictionary<string, Type>();
        public static int Chosen;

        public static Type GetImporterOverride(string path)
        {
            return Overrides.TryGetValue(path, out Type one) ? one : null;
        }

#if UNITY_2022_3_OR_NEWER
        public static Type GetDefaultImporter(string path)
        {
            return Defaults.TryGetValue(Path.GetExtension(path), out Type one) ? one : null;
        }
#endif

        // Unity imports the file again, and says so.
        public static void SetImporterOverride<T>(string path)
            where T : AssetImporters.ScriptedImporter
        {
            Chosen++;
            Overrides[path] = typeof(T);
            AssetPostprocessor.Changed(path);
        }

        public static void ClearImporterOverride(string path)
        {
            Overrides.Remove(path);
            AssetPostprocessor.Changed(path);
        }

        public static void StartAssetEditing() { }

        public static void StopAssetEditing() { }

        public static bool IsValidFolder(string path)
        {
            return Directory.Exists(path);
        }

        public static string[] GetAllAssetPaths()
        {
            return Directory
                .GetFiles("Assets", "*", SearchOption.AllDirectories)
                .Select(f => f.Replace('\\', '/'))
                .ToArray();
        }

        // One of the processes that only import.
        public static bool IsWorker;

        public static bool IsAssetImportWorkerProcess()
        {
            return IsWorker;
        }

        public static int Refreshed;

        public static void Refresh()
        {
            Refreshed++;
        }

        public static void RegisterCustomDependency(string dependency, UnityEngine.Hash128 hashOfValue)
        {
            Known[dependency] = hashOfValue + "";
        }
    }

    public class AssetPostprocessor
    {
        /// <summary>As Unity says it after an import, to each class that extends this one.</summary>
        public static void Changed(params string[] imported)
        {
            Say(imported, new string[0]);
        }

        public static void Moved(string to)
        {
            Say(new[] { to }, new[] { to });
        }

        static void Say(string[] imported, string[] moved)
        {
            foreach (Type one in typeof(AssetPostprocessor).Assembly.GetTypes())
                if (one.IsSubclassOf(typeof(AssetPostprocessor)))
                    one.GetMethod(
                            "OnPostprocessAllAssets",
                            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic
                        )
                        .Invoke(null, new object[] { imported, new string[0], moved, moved });
        }
    }

    /// <summary>What the editor keeps until it ends.</summary>
    public static class SessionState
    {
        public static readonly Dictionary<string, bool> Kept = new Dictionary<string, bool>();

        public static bool GetBool(string key, bool defaultValue)
        {
            return Kept.TryGetValue(key, out bool value) ? value : defaultValue;
        }

        public static void SetBool(string key, bool value)
        {
            Kept[key] = value;
        }
    }

    public static class EditorApplication
    {
        public delegate void CallbackFunction();
        public static CallbackFunction delayCall;
    }

    public enum SettingsScope
    {
        User,
        Project,
    }

    public class SettingsProviderAttribute : Attribute { }

    public class SettingsProvider
    {
        public SettingsProvider(string path, SettingsScope scopes, IEnumerable<string> keywords = null)
        {
            settingsPath = path;
        }

        public string settingsPath { get; }
        public Action<string> guiHandler { get; set; }
    }

    public enum BuildTargetGroup
    {
        Standalone = 1,
        iOS = 4,
        Android = 7,
        WebGL = 13,
    }

    public static class EditorUserBuildSettings
    {
        public static BuildTargetGroup selectedBuildTargetGroup
        {
            get { return BuildTargetGroup.Android; }
        }
    }

    public enum ManagedStrippingLevel
    {
        Disabled,
        Low,
        Medium,
        High,
        Minimal,
    }

    public static class PlayerSettings
    {
        public static readonly Dictionary<string, string[]> Defines = new Dictionary<string, string[]>();
        public static ManagedStrippingLevel Stripping = ManagedStrippingLevel.Minimal;

        public static ManagedStrippingLevel GetManagedStrippingLevel(Build.NamedBuildTarget buildTarget)
        {
            return Stripping;
        }

        public static void GetScriptingDefineSymbols(Build.NamedBuildTarget buildTarget, out string[] defines)
        {
            if (!Defines.TryGetValue(buildTarget.TargetName, out defines))
                defines = new string[0];
        }

        public static void SetScriptingDefineSymbols(Build.NamedBuildTarget buildTarget, string[] defines)
        {
            Defines[buildTarget.TargetName] = defines;
        }
    }

    public static class EditorStyles
    {
        public static UnityEngine.GUIStyle wordWrappedMiniLabel
        {
            get { return null; }
        }
        public static UnityEngine.GUIStyle wordWrappedLabel
        {
            get { return null; }
        }
    }

    public static class EditorGUILayout
    {
        public static readonly List<string> Shown = new List<string>();
        public static string Click; // the tick that the next look at the page changes

        public static bool ToggleLeft(string label, bool value, params UnityEngine.GUILayoutOption[] options)
        {
            Shown.Add((value ? "[x] " : "[ ] ") + label);
            return Click != null && label.StartsWith(Click, StringComparison.Ordinal) ? !value : value;
        }

        public static void LabelField(
            string label,
            UnityEngine.GUIStyle style,
            params UnityEngine.GUILayoutOption[] options
        )
        {
            Shown.Add(label);
        }

        public static void Space() { }

        public static int Choose = -1; // what the next look at the page chooses
        public static string ChooseIn = ""; // in the list whose label begins so

        public static int Popup(
            string label,
            int selectedIndex,
            string[] displayedOptions,
            params UnityEngine.GUILayoutOption[] options
        )
        {
            bool isThis = Choose >= 0 && label.StartsWith(ChooseIn, StringComparison.Ordinal);
            int now = isThis ? Choose : selectedIndex;
            if (isThis)
                Choose = -1;
            Shown.Add(label + ": " + displayedOptions[now]);
            return now;
        }
    }

    public static class EditorGUI
    {
        public static int indentLevel { get; set; }
        public static bool IsDisabled;

        public struct DisabledScope : IDisposable
        {
            public DisabledScope(bool disabled)
            {
                IsDisabled = disabled;
            }

            public void Dispose()
            {
                IsDisabled = false;
            }
        }
    }
}

namespace UnityEditor.Build
{
    public struct NamedBuildTarget
    {
        public static readonly NamedBuildTarget Standalone = new NamedBuildTarget { TargetName = "Standalone" },
            Server = new NamedBuildTarget { TargetName = "Server" },
            iOS = new NamedBuildTarget { TargetName = "iPhone" },
            Android = new NamedBuildTarget { TargetName = "Android" },
            WebGL = new NamedBuildTarget { TargetName = "WebGL" };
        public string TargetName { get; private set; }

        public static NamedBuildTarget FromBuildTargetGroup(BuildTargetGroup group)
        {
            return new NamedBuildTarget { TargetName = group.ToString() };
        }
    }
}

namespace UnityEditor.PackageManager
{
    public class PackageInfo
    {
        public static string Path; // where the package lies

        public string resolvedPath
        {
            get { return Path; }
        }

        public static PackageInfo FindForAssembly(System.Reflection.Assembly assembly)
        {
            return new PackageInfo();
        }
    }
}

namespace UnityEditor.AssetImporters
{
    public class ScriptedImporterAttribute : Attribute
    {
        public ScriptedImporterAttribute(int version, string ext) { }

        public ScriptedImporterAttribute(int version, string[] exts, string[] overrideExts) { }
    }

    public abstract class ScriptedImporter : AssetImporter
    {
        public abstract void OnImportAsset(AssetImportContext ctx);
    }

    public class AssetImportContext
    {
        public string assetPath { get; }
        public UnityEngine.Object mainObject { get; private set; }

        public AssetImportContext(string path)
        {
            assetPath = path;
        }

        public void AddObjectToAsset(string identifier, UnityEngine.Object obj) { }

        public void SetMainObject(UnityEngine.Object obj)
        {
            mainObject = obj;
            obj.name = Path.GetFileNameWithoutExtension(assetPath);
        }

        public void DependsOnCustomDependency(string dependency)
        {
            if (!AssetDatabase.Known.ContainsKey(dependency))
                throw new InvalidOperationException("nobody registered " + dependency);
        }

        public void LogImportError(string msg, UnityEngine.Object obj = null)
        {
            UnityEngine.Debug.Lines.Add("Import error: " + msg);
        }
    }
}

namespace UnityEngine.SceneManagement
{
    public partial struct Scene
    {
        public GameObject[] GetRootGameObjects()
        {
            return new GameObject[0];
        }
    }

    public static partial class SceneManager
    {
        public static int sceneCount
        {
            get { return 0; }
        }

        public static Scene GetSceneAt(int index)
        {
            return new Scene();
        }
    }
}
