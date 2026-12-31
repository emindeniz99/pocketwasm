// Unity's classes for SceneLife.cs, as strict as Unity where unity/Check/UnityStub.cs is kinder:
// Destroy waits for the end of the frame. An object that is switched off gets OnDisable and loses its coroutines for good. Awake and Start wait until it is on, and what never woke gets no OnDestroy.
// A copy has the fields that Unity saves and nothing else. An exception in a message is a red line, and the game goes on. A frame has a third of a second at most, whatever the clock says.
// After a compile while the game plays, only what Unity saves is left, and neither Awake nor Start comes again.
// From the manual and the Scripting API of 2022.3. A real editor decides: SceneLife.cs runs there too.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace UnityEngine
{
    public class Object
    {
        internal bool IsGone;
        public string name { get; set; } = "";

        public static bool operator ==(Object a, Object b)
        {
            return ReferenceEquals(a, b)
                || (ReferenceEquals(a, null) || a.IsGone) && (ReferenceEquals(b, null) || b.IsGone);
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

        public static void Destroy(Object o)
        {
            if (o != null)
                Engine.Doomed.Add(o);
        }

        public static void DestroyImmediate(Object o)
        {
            if (o != null)
                Engine.End(o);
        }

        public static void DontDestroyOnLoad(Object o)
        {
            ((o as Component)?.gameObject ?? (GameObject)o).Scene = Engine.Always;
        }

        public static GameObject Instantiate(GameObject from)
        {
            var to = new GameObject(from.name + "(Clone)") { IsOn = false };
            foreach (Component c in from.All.ToArray())
            {
                var copy = (Component)Activator.CreateInstance(c.GetType());
                copy.Home = to;
                Engine.CopySaved(c, copy, false);
                to.All.Add(copy);
            }
            // A field that names a part of the object names the same part of the copy.
            foreach (Component c in to.All)
            foreach (FieldInfo f in Engine.Saved(c.GetType(), false))
                if (f.GetValue(c) is Component part && part.Home == from)
                    f.SetValue(c, to.All[from.All.IndexOf(part)]);
            if (from.IsOn)
                to.SetActive(true);
            return to;
        }
    }

    public class MissingReferenceException : Exception
    {
        public MissingReferenceException(string message)
            : base(message) { }
    }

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
        internal GameObject Home;
        public GameObject gameObject
        {
            get { return IsGone ? throw new MissingReferenceException(GetType().Name + " has been destroyed") : Home; }
        }

        public T GetComponent<T>()
            where T : Component
        {
            return gameObject.GetComponent<T>();
        }
    }

    public class Coroutine
    {
        // The last one runs: a routine that yields another one waits for its end.
        internal readonly Stack<IEnumerator> Routines = new Stack<IEnumerator>();
        internal MonoBehaviour Owner;
        internal AsyncOperation Waits;
    }

    public class MonoBehaviour : Component
    {
        internal bool Woke,
            Started,
            Shown;
        bool on = true;

        public bool enabled
        {
            get { return on; }
            set
            {
                on = value;
                Engine.Look(this);
            }
        }

        public Coroutine StartCoroutine(IEnumerator routine)
        {
            if (!gameObject.IsOn)
            {
                Debug.Lines.Add("Error: Coroutine couldn't be started because the game object is inactive!");
                return null;
            }
            var c = new Coroutine { Owner = this };
            c.Routines.Push(routine);
            Engine.Routines.Add(c);
            // It runs up to its first yield at once.
            Engine.Step(c);
            return c;
        }
    }

    public class GameObject : Object
    {
        internal readonly List<Component> All = new List<Component>();
        internal bool IsOn = true;
        internal SceneManagement.Scene Scene = SceneManagement.SceneManager.GetActiveScene();

        public GameObject(string name = "")
        {
            this.name = name;
            Engine.Objects.Add(this);
        }

        public bool activeInHierarchy
        {
            get { return IsOn; }
        }

        public T AddComponent<T>()
            where T : Component, new()
        {
            foreach (RequireComponent need in typeof(T).GetCustomAttributes(typeof(RequireComponent), true))
                if (!All.Any(need.Type.IsInstanceOfType))
                    throw new InvalidOperationException("add " + need.Type.Name + " first: this stand-in does not");
            var c = new T { Home = this };
            All.Add(c);
            if (c is MonoBehaviour b)
                Engine.Look(b);
            return c;
        }

        public T GetComponent<T>()
            where T : Component
        {
            return (T)All.Find(c => c is T);
        }

        public void SetActive(bool on)
        {
            IsOn = on;
            if (!on)
                Engine.Routines.RemoveAll(r => ReferenceEquals(r.Owner.Home, this));
            // All wake before one is enabled only within a scene that loads. Here one after the other, in their order.
            foreach (Component c in All.ToArray())
                if (c is MonoBehaviour b)
                    Engine.Look(b);
        }
    }

    public class AsyncOperation
    {
        public event Action<AsyncOperation> completed;
        public bool isDone { get; private set; }

        internal void End()
        {
            isDone = true;
            Engine.Guard(() => completed?.Invoke(this));
        }
    }

    public static class Time
    {
        internal static double Clock = 100;
        public static float maximumDeltaTime = 1 / 3f;
        public static float timeScale = 1;
        public static float deltaTime { get; internal set; } = 0.02f;
        public static float unscaledDeltaTime { get; internal set; } = 0.02f;
        public static double realtimeSinceStartupAsDouble
        {
            get { return Clock; }
        }
    }

    public static class Application
    {
        public delegate void LowMemoryCallback();
        public static event LowMemoryCallback lowMemory
        {
            add { }
            remove { }
        }

        public static string persistentDataPath
        {
            get { return Path.GetFullPath("persistent"); }
        }
        public static string temporaryCachePath
        {
            get { return Path.GetFullPath("cache"); }
        }
    }

    public static class Debug
    {
        internal static readonly List<string> Lines = new List<string>();

        public static void Log(object message, Object context = null)
        {
            Lines.Add(message + "");
        }

        public static void LogWarning(object message, Object context = null)
        {
            Lines.Add("Warning: " + message);
        }

        public static void LogError(object message, Object context = null)
        {
            Lines.Add("Error: " + message);
        }

        public static void LogException(Exception e, Object context = null)
        {
            Lines.Add("Error: " + e);
        }
    }

    public class AddComponentMenu : Attribute
    {
        public AddComponentMenu(string menuName) { }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class RequireComponent : Attribute
    {
        internal readonly Type Type;

        public RequireComponent(Type type)
        {
            Type = type;
        }
    }

    public class SerializeField : Attribute { }

    public class HideInInspector : Attribute { }

    public class TooltipAttribute : Attribute
    {
        public TooltipAttribute(string tooltip) { }
    }

    /// <summary>The loop of the game.</summary>
    static class Engine
    {
        internal static readonly SceneManagement.Scene Always = new SceneManagement.Scene
        {
            Name = "DontDestroyOnLoad",
        };
        internal static readonly List<GameObject> Objects = new List<GameObject>();
        internal static readonly List<Coroutine> Routines = new List<Coroutine>();
        internal static readonly List<Object> Doomed = new List<Object>();
        internal static readonly List<AsyncOperation> Open = new List<AsyncOperation>();

        internal static void Guard(Action act)
        {
            try
            {
                act();
            }
            catch (Exception e)
            {
                e = e is TargetInvocationException t ? t.InnerException : e;
                Debug.Lines.Add("Exception: " + e.GetType().Name + ": " + e.Message);
            }
        }

        static void Send(MonoBehaviour b, string message)
        {
            MethodInfo m = null;
            for (Type t = b.GetType(); t != typeof(MonoBehaviour) && m == null; t = t.BaseType)
                m = t.GetMethod(
                    message,
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly
                );
            if (m != null)
                Guard(() =>
                {
                    if (m.Invoke(b, null) is IEnumerator routine)
                        b.StartCoroutine(routine);
                });
        }

        // Wakes it, or says that it was switched on or off.
        internal static void Look(MonoBehaviour b)
        {
            if (b.IsGone)
                return;
            if (b.Home.IsOn && !b.Woke)
            {
                b.Woke = true;
                Send(b, "Awake");
            }
            bool shown = b.Woke && b.Home.IsOn && b.enabled;
            if (shown == b.Shown)
                return;
            b.Shown = shown;
            Send(b, shown ? "OnEnable" : "OnDisable");
        }

        internal static void End(Object o)
        {
            if (o.IsGone)
                return;
            if (o is GameObject g)
            {
                foreach (Component c in g.All.ToArray())
                    End(c);
                Objects.Remove(g);
            }
            if (o is MonoBehaviour b)
            {
                if (b.Shown)
                {
                    b.Shown = false;
                    Send(b, "OnDisable");
                }
                if (b.Woke)
                    Send(b, "OnDestroy");
                Routines.RemoveAll(r => ReferenceEquals(r.Owner, b));
            }
            if (o is Component part)
                part.Home.All.Remove(part);
            o.IsGone = true;
        }

        internal static void Step(Coroutine c)
        {
            if (c.Waits != null && !c.Waits.isDone)
                return;
            c.Waits = null;
            while (true)
            {
                bool goes = false,
                    isWrong = true;
                Guard(() =>
                {
                    goes = c.Routines.Peek().MoveNext();
                    isWrong = false;
                });
                object now = goes ? c.Routines.Peek().Current : null;
                if (now is IEnumerator inner)
                {
                    c.Routines.Push(inner);
                    continue;
                }
                c.Waits = now as AsyncOperation;
                if (goes)
                    return;
                c.Routines.Pop();
                if (isWrong || c.Routines.Count == 0)
                {
                    Routines.Remove(c);
                    return;
                }
            }
        }

        /// <summary>One frame. passed: what the clock says.</summary>
        // The app goes to the back, and comes to the front again.
        // answers: what ended meanwhile is told before the app hears that it is back, and not in the frame after that. Which of the two Unity does is not known.
        internal static void Sleep(double seconds, bool answers = false)
        {
            foreach (bool isPaused in new[] { true, false })
            {
                if (answers && !isPaused)
                    Answers();
                foreach (MonoBehaviour b in Objects.SelectMany(o => o.All).OfType<MonoBehaviour>().ToArray())
                    b.GetType()
                        .GetMethod("OnApplicationPause", BindingFlags.Instance | BindingFlags.NonPublic)
                        ?.Invoke(b, new object[] { isPaused });
                Time.Clock += isPaused ? seconds : 0;
            }
            Frame();
        }

        static void Answers()
        {
            foreach (AsyncOperation one in Open.ToArray())
                if (!(one is Networking.UnityWebRequestAsyncOperation web) || web.webRequest.Next())
                {
                    Open.Remove(one);
                    one.End();
                }
        }

        internal static void Frame(double passed = 0.02)
        {
            Time.Clock += passed;
            Time.unscaledDeltaTime = (float)passed;
            Time.deltaTime = (float)Math.Min(passed, Time.maximumDeltaTime) * Time.timeScale;
            Answers();
            MonoBehaviour[] all() => Objects.SelectMany(o => o.All).OfType<MonoBehaviour>().ToArray();
            foreach (MonoBehaviour b in all())
                if (b.Shown && !b.Started && !b.IsGone)
                {
                    b.Started = true;
                    Send(b, "Start");
                }
            foreach (MonoBehaviour b in all())
                if (b.Shown && b.Started && !b.IsGone)
                    Send(b, "Update");
            foreach (Coroutine c in Routines.ToArray())
                if (Routines.Contains(c))
                    Step(c);
            foreach (Object o in Doomed.ToArray())
                End(o);
            Doomed.Clear();
        }

        /// <summary>Stop in the editor, or the end of the app.</summary>
        internal static void Quit()
        {
            foreach (GameObject o in Objects.ToArray())
                End(o);
            Routines.Clear();
        }

        /// <summary>The fields that Unity saves. reload: for a compile while the game plays, where private ones are saved too.</summary>
        internal static IEnumerable<FieldInfo> Saved(Type type, bool reload)
        {
            for (Type t = type; t != null && t != typeof(MonoBehaviour) && t != typeof(object); t = t.BaseType)
                foreach (
                    FieldInfo f in t.GetFields(
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly
                    )
                )
                {
                    Type of = f.FieldType.IsArray ? f.FieldType.GetElementType() : f.FieldType;
                    if (
                        !f.IsInitOnly
                        && !f.Name.StartsWith("<")
                        && !f.IsDefined(typeof(NonSerializedAttribute))
                        && (f.IsPublic || reload || f.IsDefined(typeof(SerializeField)))
                        && (of.IsPrimitive || of.IsEnum || of == typeof(string) || typeof(Object).IsAssignableFrom(of))
                    )
                        yield return f;
                }
        }

        internal static void CopySaved(Component from, Component to, bool reload)
        {
            foreach (FieldInfo f in Saved(from.GetType(), reload))
                f.SetValue(to, f.GetValue(from) is Array a ? a.Clone() : f.GetValue(from));
        }

        /// <summary>A compile while the game plays: all of C# is made anew, and Unity puts back what it saved. The objects are the same for Unity, so the new ones stand in the place of the old.</summary>
        internal static void Compile()
        {
            foreach (GameObject o in Objects)
                for (int i = 0; i < o.All.Count; i++)
                    if (o.All[i] is MonoBehaviour b)
                    {
                        if (b.Shown)
                            Send(b, "OnDisable");
                        var next = (MonoBehaviour)Activator.CreateInstance(b.GetType());
                        next.Home = o;
                        CopySaved(b, next, true);
                        next.Woke = b.Woke;
                        next.Started = b.Started;
                        o.All[i] = next;
                    }
            Routines.Clear();
            foreach (GameObject o in Objects)
            foreach (MonoBehaviour b in o.All.OfType<MonoBehaviour>().ToArray())
                Look(b);
        }
    }
}

namespace UnityEngine.SceneManagement
{
    public sealed class Scene
    {
        internal string Name;
    }

    public static class SceneManager
    {
        static Scene active = new Scene { Name = "first" };

        public static Scene GetActiveScene()
        {
            return active;
        }

        public static bool SetActiveScene(Scene scene)
        {
            active = scene;
            return true;
        }

        public static Scene CreateScene(string name)
        {
            return new Scene { Name = name };
        }

        public static AsyncOperation UnloadSceneAsync(Scene scene)
        {
            foreach (GameObject o in Engine.Objects.FindAll(o => ReferenceEquals(o.Scene, scene)))
                Engine.End(o);
            var r = new AsyncOperation();
            Engine.Open.Add(r);
            return r;
        }
    }
}

namespace UnityEngine.Networking
{
    public class UnityWebRequestAsyncOperation : AsyncOperation
    {
        public UnityWebRequest webRequest { get; internal set; }
    }

    public class DownloadHandlerScript : DownloadHandler
    {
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
    }

    public class UploadHandlerRaw
    {
        public UploadHandlerRaw(byte[] data) { }
    }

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

        // The server: a file, how many bytes come in a frame, whether it never ends, and whether there is a network.
        internal static byte[] File = new byte[0];
        internal static int Each = int.MaxValue,
            Running,
            Asked;
        internal static bool IsEndless,
            IsOffline;
        internal static long Came;

        public Result result { get; private set; }
        public string error { get; private set; }
        public int timeout { get; set; }
        public int redirectLimit { get; set; }
        public ulong downloadedBytes { get; private set; }
        public DownloadHandler downloadHandler { get; set; }
        public UploadHandlerRaw uploadHandler { get; set; }

        // What UnityHttp needs beside that. No test here sends a request of a plugin: unity/check.sh does.
        public long responseCode
        {
            get { return result == Result.Success ? 200 : 0; }
        }

        public UnityWebRequest(string url, string method) { }

        public void SetRequestHeader(string name, string value) { }

        public System.Collections.Generic.Dictionary<string, string> GetResponseHeaders()
        {
            return null;
        }

        public static void ClearCookieCache(Uri domain) { }

        public UnityWebRequest(string url, string method, DownloadHandler downloadHandler, object uploadHandler)
        {
            this.downloadHandler = downloadHandler;
        }

        double began;
        bool isAborted;

        public UnityWebRequestAsyncOperation SendWebRequest()
        {
            Asked++;
            Running++;
            began = Time.Clock;
            var r = new UnityWebRequestAsyncOperation { webRequest = this };
            Engine.Open.Add(r);
            return r;
        }

        public void Abort()
        {
            isAborted = true;
        }

        internal bool Next()
        {
            // The time limit counts by the clock, also while the app sleeps.
            string why =
                isAborted ? "Request aborted"
                : IsOffline ? "Cannot resolve destination host"
                : timeout > 0 && Time.Clock - began > timeout ? "Request timeout"
                : null;
            if (why == null)
            {
                long more = Math.Min(Each, IsEndless ? long.MaxValue : File.Length - (long)downloadedBytes);
                bool isTaken = downloadHandler.Take(File, IsEndless ? 0 : (int)downloadedBytes, (int)more);
                downloadedBytes += (ulong)more;
                Came += more;
                if (!isTaken)
                    why = "Failed to receive data";
                else if (IsEndless || downloadedBytes < (ulong)File.Length)
                    return false;
            }
            error = why;
            result = why == null ? Result.Success : Result.ConnectionError;
            Running--;
            return true;
        }

        public void Dispose() { }
    }
}
