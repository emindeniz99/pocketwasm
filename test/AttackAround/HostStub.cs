// What samples/scripts/host needs of UnityEngine, from the 2022.3 Scripting API. No engine: a test moves the coroutines, plays the server and counts what is made and destroyed.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
#if MONO
using System.Web.Script.Serialization;
#elif !IL2CPP
using System.Text.Json;
#endif

namespace UnityEngine
{
    public class Object
    {
        public static int Alive;
        public string name = "";
        bool gone;

        public static void Destroy(Object o, float after = 0)
        {
            if (o is Texture2D && !o.gone)
                Alive--;
            o.gone = true;
        }

        public static T Instantiate<T>(T one, Transform parent)
            where T : Object
        {
            return one is GameObject from
                ? (T)(Object)new GameObject { name = from.name, Animator = from.Animator }
                : one;
        }

        // As Unity: what is destroyed equals null.
        public static bool operator ==(Object a, Object b)
        {
            bool x = a is null || a.gone,
                y = b is null || b.gone;
            return x || y ? x && y : ReferenceEquals(a, b);
        }

        public static bool operator !=(Object a, Object b)
        {
            return !(a == b);
        }

        public override bool Equals(object o)
        {
            return ReferenceEquals(this, o);
        }

        public override int GetHashCode()
        {
            return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
        }
    }

    public class ScriptableObject : Object { }

    public class Component : Object
    {
        public GameObject gameObject = new GameObject();
        public Transform transform;
    }

    public class Transform : Component
    {
        public Vector3 position;

        public void SetParent(Transform to, bool stays) { }
    }

    public class Animator : Component
    {
        public string Plays;

        public void Play(string name)
        {
            Plays = name;
        }
    }

    public class GameObject : Object
    {
        public readonly List<Component> Has = new List<Component>();
        public Animator Animator;
        Transform place;
        public Transform transform
        {
            get { return place ?? (place = new Transform()); }
        }

        public T GetComponentInChildren<T>()
            where T : Component
        {
            return Animator as T;
        }

        public T AddComponent<T>()
            where T : Component, new()
        {
            var one = new T();
            Has.Add(one);
            return one;
        }
    }

    public class Coroutine { }

    // Whoever tests steps the coroutine when the time is over.
    public sealed class WaitForSecondsRealtime
    {
        public WaitForSecondsRealtime(float seconds) { }
    }

    public class MonoBehaviour : Component
    {
        public readonly List<IEnumerator> Running = new List<IEnumerator>();

        public Coroutine StartCoroutine(IEnumerator one)
        {
            if (one.MoveNext())
                Running.Add(one);
            return new Coroutine();
        }

        /// <summary>All that waits goes on by one step.</summary>
        public void Step()
        {
            foreach (IEnumerator one in Running.ToArray())
                if (!one.MoveNext())
                {
                    Running.Remove(one);
                    (one as IDisposable)?.Dispose();
                }
        }
    }

    public class Texture : Object { }

    public class Texture2D : Texture
    {
        public Texture2D(int width, int height)
        {
            Alive++;
        }

        public bool LoadImage(byte[] file, bool noLongerReadable)
        {
            return true;
        }
    }

    public class TextAsset : Object
    {
        public string text = "";
    }

    public class AudioClip : Object { }

    public class AudioSource : Component
    {
        public void PlayOneShot(AudioClip clip) { }
    }

    public static class Resources
    {
        public static T Load<T>(string path)
            where T : Object
        {
            if (path != "files")
                return Things.TryGetValue(path, out Object one) ? one as T : null;
            object file = new WasmCore.WasmFile();
            typeof(WasmCore.WasmFile)
                .GetField("bytes", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(file, System.IO.File.ReadAllBytes(FilesWasm()));
            return (T)file;
        }

        static string FilesWasm([System.Runtime.CompilerServices.CallerFilePath] string here = "")
        {
            return Environment.GetEnvironmentVariable("FILES_WASM")
                ?? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(here), "../../plugins/files/files.wasm");
        }

        public static readonly Dictionary<string, Object> Things = new Dictionary<string, Object>();
    }

    public static class Application
    {
        public static string persistentDataPath = ".",
            version = "1.0";
        public static SystemLanguage systemLanguage = SystemLanguage.Turkish;
        public static RuntimePlatform platform = RuntimePlatform.Android;
    }

    public static class Debug
    {
        public static int Lines;

        public static void Log(object o)
        {
            Lines++;
        }

        public static void LogWarning(object o)
        {
            Lines++;
        }
    }

    public static class Time
    {
        public static float unscaledDeltaTime = 0.016f,
            deltaTime = 0.016f,
            realtimeSinceStartup;
    }

    public static class Screen
    {
        public static int width = 1080,
            height = 1920;
    }

    public static class Mathf
    {
        public static float Max(float a, float b)
        {
            return Math.Max(a, b);
        }
    }

    public struct Vector3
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

        public static Vector3 Lerp(Vector3 a, Vector3 b, float t)
        {
            return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
        }
    }

    public struct Rect
    {
        public float x,
            y,
            width,
            height;

        public Rect(float x, float y, float w, float h)
        {
            this.x = x;
            this.y = y;
            width = w;
            height = h;
        }
    }

    public struct Vector2 { }

    public struct Matrix4x4
    {
        public static Matrix4x4 Scale(Vector3 v)
        {
            return default;
        }
    }

    public class HeaderAttribute : Attribute
    {
        public HeaderAttribute(string header) { }
    }

    public class TooltipAttribute : Attribute
    {
        public TooltipAttribute(string text) { }
    }

    public enum RuntimeInitializeLoadType
    {
        AfterSceneLoad,
        BeforeSceneLoad,
        AfterAssembliesLoaded,
        BeforeSplashScreen,
        SubsystemRegistration,
    }

    [AttributeUsage(AttributeTargets.Method)]
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute(
            RuntimeInitializeLoadType type = RuntimeInitializeLoadType.AfterSceneLoad
        ) { }
    }

    public class SerializeField : Attribute { }

    public class HideInInspector : Attribute { }

    public static class GUI
    {
        public static Matrix4x4 matrix;

        public static void Box(Rect r, string text)
        {
            GUILayout.Drawn.Add("box " + r.width);
        }
    }

    public enum SystemLanguage
    {
        English,
        Turkish,
        Unknown,
    }

    public enum RuntimePlatform
    {
        IPhonePlayer,
        Android,
        WebGLPlayer,
        LinuxPlayer,
    }

    public static class GUIUtility
    {
        public static string systemCopyBuffer;
    }

    public static class GUILayoutUtility
    {
        public static Rect GetRect(float w, float h)
        {
            return new Rect(0, 0, 100, h);
        }
    }

    public class GUILayoutOption { }

    public static class GUILayout
    {
        public static readonly List<string> Drawn = new List<string>();
        public static string Touched;

        public static void BeginArea(Rect r)
        {
            Drawn.Clear();
        }

        public static void EndArea() { }

        public static void Label(string text, params GUILayoutOption[] o)
        {
            Drawn.Add(text);
        }

        public static void Label(Texture picture, params GUILayoutOption[] o)
        {
            Drawn.Add("picture");
        }

        public static void Box(string text, params GUILayoutOption[] o)
        {
            Drawn.Add(text);
        }

        public static bool Button(string text, params GUILayoutOption[] o)
        {
            Drawn.Add(text);
            return text == Touched;
        }

        public static void BeginVertical(params GUILayoutOption[] o) { }

        public static void EndVertical() { }

        public static void BeginHorizontal(params GUILayoutOption[] o) { }

        public static void EndHorizontal() { }

        public static Vector2 BeginScrollView(Vector2 at, params GUILayoutOption[] o)
        {
            return at;
        }

        public static void EndScrollView() { }

        public static int Tab = -1;

        public static int Toolbar(int open, string[] names, params GUILayoutOption[] o)
        {
            Drawn.Add(string.Join("/", names));
            return Tab < 0 ? open : Tab;
        }

        public static string Typed;

        public static string TextField(string text, int most, params GUILayoutOption[] o)
        {
            Drawn.Add("field " + text);
            return Typed ?? text;
        }

        public static GUILayoutOption MaxWidth(float w)
        {
            return null;
        }

        public static GUILayoutOption MaxHeight(float h)
        {
            return null;
        }

        public static GUILayoutOption MinHeight(float h)
        {
            return null;
        }
    }

    public static class JsonUtility
    {
#if MONO
        // The class library of Mono has no System.Text.Json.
        public static T FromJson<T>(string json)
        {
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<T>(json);
        }

        public static string ToJson(object value)
        {
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(value);
        }
#elif IL2CPP
        // Small, for the classes of the sample: objects with public fields, lists of them, texts, numbers and yes or no.
        public static T FromJson<T>(string json)
        {
            int at = 0;
            return (T)Read(json, ref at, typeof(T));
        }

        static object Read(string s, ref int at, Type type)
        {
            while (s[at] <= ' ')
                at++;
            if (s[at] == '"')
            {
                var text = new System.Text.StringBuilder();
                for (at++; s[at] != '"'; at++)
                    if (s[at] != '\\')
                        text.Append(s[at]);
                    else if (s[++at] == 'u')
                    {
                        text.Append((char)Convert.ToInt32(s.Substring(at + 1, 4), 16));
                        at += 4;
                    }
                    else
                        text.Append("nrt".IndexOf(s[at]) < 0 ? s[at] : "\n\r\t"["nrt".IndexOf(s[at])]);
                at++;
                return text.ToString();
            }
            if (s[at] == '{' || s[at] == '[')
            {
                char end = s[at++] == '{' ? '}' : ']';
                bool list = type != null && type.IsGenericType;
                object made =
                    type == null || type.IsArray ? new List<object>()
                    : type == typeof(string) ? null
                    : Activator.CreateInstance(type);
                Type item =
                    list ? type.GetGenericArguments()[0]
                    : type != null && type.IsArray ? type.GetElementType()
                    : null;
                while (true)
                {
                    while (s[at] <= ' ' || s[at] == ',')
                        at++;
                    if (s[at] == end)
                        break;
                    if (end == ']')
                    {
                        ((System.Collections.IList)made).Add(Read(s, ref at, item));
                        continue;
                    }
                    string name = (string)Read(s, ref at, typeof(string));
                    while (s[at] <= ' ' || s[at] == ':')
                        at++;
                    System.Reflection.FieldInfo field = type?.GetField(name);
                    object value = Read(s, ref at, field?.FieldType);
                    if (field != null)
                        field.SetValue(made, value);
                }
                at++;
                if (type == null || !type.IsArray)
                    return made;
                var from = (List<object>)made;
                Array array = Array.CreateInstance(item, from.Count);
                for (int i = 0; i < from.Count; i++)
                    array.SetValue(from[i], i);
                return array;
            }
            int start = at;
            while (at < s.Length && ",]} \n\r\t".IndexOf(s[at]) < 0)
                at++;
            string word = s.Substring(start, at - start);
            return word == "null" || type == null ? null
                : word == "true" || word == "false" ? word == "true"
                : type.IsEnum ? Enum.ToObject(type, int.Parse(word))
                : Convert.ChangeType(word, type, System.Globalization.CultureInfo.InvariantCulture);
        }

        public static string ToJson(object v)
        {
            if (v == null)
                return "null";
            if (v is string text)
                return "\""
                    + string.Concat(
                        text.Select(c =>
                            c < 32 || c == '"' || c == '\\' || c > 126 ? "\\u" + ((int)c).ToString("x4") : c + ""
                        )
                    )
                    + "\"";
            if (v is bool yes)
                return yes ? "true" : "false";
            if (v is System.Collections.IEnumerable list)
                return "[" + string.Join(",", list.Cast<object>().Select(ToJson)) + "]";
            if (v is IFormattable number && v.GetType().IsPrimitive)
                return number.ToString(
                    v is float || v is double ? "R" : null,
                    System.Globalization.CultureInfo.InvariantCulture
                );
            return "{"
                + string.Join(
                    ",",
                    v.GetType()
                        .GetFields()
                        .Where(f => !f.IsStatic)
                        .Select(f => "\"" + f.Name + "\":" + ToJson(f.GetValue(v)))
                )
                + "}";
        }
#else
        static readonly JsonSerializerOptions fields = new JsonSerializerOptions { IncludeFields = true };

        public static T FromJson<T>(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<T>(json, fields);
            }
            // What Unity throws for a text that is no JSON.
            catch (JsonException e)
            {
                throw new ArgumentException(e.Message);
            }
        }

        public static string ToJson(object value)
        {
            return JsonSerializer.Serialize(value, value.GetType(), fields);
        }
#endif
    }
}

namespace UnityEngine.Networking
{
    public class DownloadHandler : IDisposable
    {
        public void Dispose() { }

        internal virtual bool Take(byte[] all)
        {
            return true;
        }
    }

    public class DownloadHandlerScript : DownloadHandler
    {
        readonly byte[] part;

        public DownloadHandlerScript(byte[] part)
        {
            this.part = part;
        }

        protected virtual bool ReceiveData(byte[] data, int length)
        {
            return true;
        }

        internal override bool Take(byte[] all)
        {
            for (int at = 0; at < all.Length; at += part.Length)
            {
                int n = Math.Min(part.Length, all.Length - at);
                Array.Copy(all, at, part, 0, n);
                if (!ReceiveData(part, n))
                    return false;
            }
            return true;
        }
    }

    public class UploadHandlerRaw : IDisposable
    {
        internal readonly byte[] Data;

        public UploadHandlerRaw(byte[] data)
        {
            Data = data;
        }

        public void Dispose() { }
    }

    public class UnityWebRequestAsyncOperation { }

    public class UnityWebRequest : IDisposable
    {
        public enum Result
        {
            InProgress,
            Success,
            ConnectionError,
            ProtocolError,
            DataProcessingError,
        }

        /// <summary>The server: an address to its answer.</summary>
        public static Func<string, byte[]> Server = url => new byte[0];
        public static readonly List<string> Asked = new List<string>();

        /// <summary>Hears what is sent.</summary>
        public static Action<string, byte[]> Posted;
        readonly string url;
        public DownloadHandler downloadHandler = new DownloadHandler();
        public UploadHandlerRaw uploadHandler;
        public int timeout,
            redirectLimit = 32;
        public long responseCode;
        public Result result;

        public UnityWebRequest(string url, string method)
        {
            this.url = url;
        }

        public static UnityWebRequest Get(string url)
        {
            return new UnityWebRequest(url, "GET");
        }

        public void SetRequestHeader(string name, string value) { }

        /// <summary>What the server says beside its answer, such as Date.</summary>
        public static readonly Dictionary<string, string> Headers = new Dictionary<string, string>();
        public static int LastTimeout,
            LastRedirects;

        public string GetResponseHeader(string name)
        {
            return Headers.TryGetValue(name, out string value) ? value : null;
        }

        public UnityWebRequestAsyncOperation SendWebRequest()
        {
            Asked.Add(url);
            if (uploadHandler != null)
                Posted?.Invoke(url, uploadHandler.Data);
            LastTimeout = timeout;
            LastRedirects = redirectLimit;
            byte[] got = Server(url);
            responseCode = got == null ? 0 : 200;
            result =
                got == null ? Result.ConnectionError
                : downloadHandler.Take(got) ? Result.Success
                : Result.ConnectionError;
            return new UnityWebRequestAsyncOperation();
        }

        public void Dispose() { }
    }
}
