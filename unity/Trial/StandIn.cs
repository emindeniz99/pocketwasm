// In the place of Unity, for check.sh: with Check/UnityStub.cs all that the app uses. A loop with real time, coroutines, what OnGUI writes as text, and UnityWebRequest over sockets.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

static class StandIn
{
    // PROJECT: the folder that make.sh wrote. Runs until the report is at its end; the app may end it before.
    static int Main(string[] a)
    {
        UnityEngine.SystemInfo.deviceModel = RuntimeInformation.ProcessArchitecture.ToString();
        UnityEngine.SystemInfo.operatingSystem = "Linux";
        // For test.sh: a phone that is none.
        string unity = Environment.GetEnvironmentVariable("STANDIN_UNITY");
        if (unity != null)
        {
            UnityEngine.Application.unityVersion = unity;
            string system = Environment.GetEnvironmentVariable("STANDIN_SYSTEM");
            UnityEngine.SystemInfo.operatingSystem = system;
            UnityEngine.Application.platform = system.StartsWith("Android", StringComparison.Ordinal)
                ? UnityEngine.RuntimePlatform.Android
                : UnityEngine.RuntimePlatform.IPhonePlayer;
        }
        UnityEngine.Resources.Project = a[0];
        typeof(WasmTrial.Trial).GetMethod("Begin", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        string state = Path.Combine(UnityEngine.Application.persistentDataPath, "trial/state.txt");
        for (int i = 0; ; i++)
        {
            UnityEngine.Scene.Frame();
            System.Threading.Thread.Sleep(1);
            if (i % 100 == 0 && File.Exists(state) && File.ReadAllText(state).EndsWith("\nend\n"))
                return 0;
        }
    }
}

namespace UnityEngine
{
    public partial class Object
    {
        public static void Destroy(Object o, float seconds) { }

        public static T Instantiate<T>(T one, Transform parent)
            where T : Object
        {
            return one;
        }
    }

    public class MonoBehaviour : Behaviour
    {
        internal bool HasStarted;

        public Coroutine StartCoroutine(IEnumerator routine)
        {
            var r = new Running { Of = this, Steps = routine };
            // As far as its first yield at once, as in Unity.
            if (r.Next())
                Scene.Routines.Add(r);
            return r;
        }
    }

    sealed class Running : Coroutine
    {
        public MonoBehaviour Of;
        public IEnumerator Steps;
        public bool IsDone;
        Running inner;

        public bool Next()
        {
            if (inner != null && !inner.IsDone)
                return true;
            if (Steps.Current is Networking.UnityWebRequestAsyncOperation web && !web.IsDone)
                return true;
            try
            {
                IsDone = !Steps.MoveNext();
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("an exception in a coroutine: " + e);
                IsDone = true;
            }
            if (IsDone)
                return false;
            inner = Steps.Current as Running;
            if (Steps.Current is IEnumerator more)
                inner = (Running)Of.StartCoroutine(more);
            return true;
        }
    }

    public sealed class WaitForEndOfFrame { }

    public sealed class WaitForSecondsRealtime : IEnumerator
    {
        readonly float end;

        public WaitForSecondsRealtime(float seconds)
        {
            end = Time.realtimeSinceStartup + seconds;
        }

        public object Current
        {
            get { return null; }
        }

        public bool MoveNext()
        {
            return Time.realtimeSinceStartup < end;
        }

        public void Reset() { }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public class DefaultExecutionOrder : Attribute
    {
        public readonly int Order;

        public DefaultExecutionOrder(int order)
        {
            Order = order;
        }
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

    public static class Scene
    {
        public static readonly List<Component> All = new List<Component>();
        public static readonly List<GameObject> Made = new List<GameObject>();
        internal static readonly List<Running> Routines = new List<Running>();
        internal static readonly List<Networking.UnityWebRequest> Loading = new List<Networking.UnityWebRequest>();

        internal static object Send(Component c, string message)
        {
            return c.GetType()
                .GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                ?.Invoke(c, null);
        }

        static int Order(Component c)
        {
            return c.GetType().GetCustomAttribute<DefaultExecutionOrder>()?.Order ?? 0;
        }

        internal static void Frame()
        {
            Time.Next();
            foreach (Networking.UnityWebRequest one in Loading.ToArray())
                if (one.Next())
                {
                    Loading.Remove(one);
                    one.Operation.End();
                }
            var all = new List<MonoBehaviour>();
            foreach (Component c in All)
                if (c is MonoBehaviour b && b.enabled)
                    all.Add(b);
            all.Sort((a, b) => Order(a).CompareTo(Order(b)));
            foreach (MonoBehaviour b in all)
            {
                if (b == null)
                    continue;
                if (!b.HasStarted)
                {
                    b.HasStarted = true;
                    if (Send(b, "Start") is IEnumerator routine)
                        b.StartCoroutine(routine);
                }
                Send(b, "Update");
            }
            GUILayout.Drawn.Clear();
            foreach (MonoBehaviour b in all)
                if (b != null)
                    Send(b, "OnGUI");
            foreach (Running r in Routines.ToArray())
                if (r.Of == null || !r.Next())
                    Routines.Remove(r);
        }
    }

    public static class Time
    {
        static readonly Stopwatch watch = Stopwatch.StartNew();
        static double last;
        public static float unscaledDeltaTime { get; private set; }
        public static float deltaTime
        {
            get { return unscaledDeltaTime; }
        }
        public static float realtimeSinceStartup
        {
            get { return (float)watch.Elapsed.TotalSeconds; }
        }
        public static double realtimeSinceStartupAsDouble
        {
            get { return watch.Elapsed.TotalSeconds; }
        }

        internal static void Next()
        {
            double now = watch.Elapsed.TotalSeconds;
            unscaledDeltaTime = (float)(now - last);
            last = now;
        }
    }

    public enum LogType
    {
        Log,
        Warning,
    }

    public enum StackTraceLogType
    {
        None,
    }

    public static partial class Application
    {
        public static int targetFrameRate;
        public static bool runInBackground;
        public static SystemLanguage systemLanguage = SystemLanguage.English;
        public static RuntimePlatform platform = RuntimePlatform.LinuxPlayer;
        public static string buildGUID
        {
            get { return "stand-in"; }
        }
        public static string unityVersion = "stand-in";
        public static string streamingAssetsPath
        {
            get { return Path.Combine(Resources.Project, "Assets/StreamingAssets"); }
        }

        public delegate void LogCallback(string text, string stackTrace, LogType type);

        public static event LogCallback logMessageReceivedThreaded;

        internal static void Warn(string text)
        {
            Hear(text, LogType.Warning);
        }

        internal static void Hear(string text, LogType type)
        {
            logMessageReceivedThreaded?.Invoke(text, "", type);
        }

        public static void SetStackTraceLogType(LogType type, StackTraceLogType what) { }
    }

    public static class SleepTimeout
    {
        public const int NeverSleep = -1;
    }

    public static class Screen
    {
        public static int sleepTimeout;
        public static int width
        {
            get { return 720; }
        }
        public static int height
        {
            get { return 1600; }
        }
    }

    public static class Mathf
    {
        public static float Max(float a, float b)
        {
            return Math.Max(a, b);
        }
    }

    public struct Rect
    {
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

    public struct Matrix4x4
    {
        public static Matrix4x4 Scale(Vector3 by)
        {
            return default;
        }
    }

    public static class GUI
    {
        public static Matrix4x4 matrix;

        public static void Box(Rect place, string text) { }
    }

    public enum SystemLanguage
    {
        English,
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
        public static Rect GetRect(float width, float height)
        {
            return new Rect(0, 0, width, height);
        }
    }

    public static partial class GUILayout
    {
        internal static readonly List<string> Drawn = new List<string>();

        public static void BeginArea(Rect area) { }

        public static void BeginVertical(params GUILayoutOption[] o) { }

        public static void EndVertical() { }

        public static void BeginHorizontal(params GUILayoutOption[] o) { }

        public static void EndHorizontal() { }

        public static Vector2 BeginScrollView(Vector2 at, params GUILayoutOption[] o)
        {
            return at;
        }

        public static void EndScrollView() { }

        public static int Toolbar(int open, string[] names, params GUILayoutOption[] o)
        {
            return open;
        }

        public static string TextField(string text, int most, params GUILayoutOption[] o)
        {
            return text;
        }

        public static GUILayoutOption MaxWidth(float w)
        {
            return null;
        }

        public static void EndArea() { }

        public static GUILayoutOption MaxHeight(float most)
        {
            return null;
        }

        public static GUILayoutOption MinHeight(float least)
        {
            return null;
        }

        public static void Label(string text, params GUILayoutOption[] options)
        {
            Drawn.Add(text);
        }

        public static void Label(Texture picture, params GUILayoutOption[] options)
        {
            Drawn.Add("(" + picture.name + ")");
        }

        public static void Box(string text, params GUILayoutOption[] options)
        {
            Drawn.Add("[ " + text + " ]");
        }

        static partial void Draw(string button)
        {
            Drawn.Add("< " + button + " >");
        }
    }

    public static class ScreenCapture
    {
        public static Texture2D CaptureScreenshotAsTexture()
        {
            return new Texture2D(0, 0) { Text = string.Join("\n", GUILayout.Drawn) };
        }
    }

    public partial class Texture2D
    {
        internal string Text = "";

        public Texture2D(int width, int height) { }

        public bool LoadImage(byte[] file, bool markNonReadable)
        {
            return true;
        }

        public byte[] EncodeToPNG()
        {
            return Encoding.UTF8.GetBytes(Text);
        }
    }

    public class AudioClip : Object { }

    public class AudioSource : Behaviour
    {
        public void PlayOneShot(AudioClip clip) { }
    }

    public static partial class Debug
    {
        public static void LogWarning(object message)
        {
            Application.Warn(message + "");
        }
    }

    public static class Resources
    {
        public static string Project;

        public static T Load<T>(string path)
            where T : Object
        {
            string at = Path.Combine(Project, "Assets/Resources", path);
            object r = null;
            if (typeof(T) == typeof(TextAsset) && File.Exists(at + ".json"))
                r = new TextAsset { text = File.ReadAllText(at + ".json") };
            else if (typeof(T) == typeof(Texture2D) && File.Exists(at + ".png"))
                r = new Texture2D(0, 0) { name = path };
            else if (typeof(T) == typeof(PocketWasm.WasmFile) && File.Exists(at + ".wasm"))
            {
                r = new PocketWasm.WasmFile();
                typeof(PocketWasm.WasmFile)
                    .GetField("bytes", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(r, File.ReadAllBytes(at + ".wasm"));
            }
            return (T)r;
        }
    }
}

namespace UnityEngine.Diagnostics
{
    public enum ForcedCrashCategory
    {
        Abort,
    }

    public static class Utils
    {
        [DllImport("libc")]
        static extern int raise(int signal);

        public static void ForceCrash(ForcedCrashCategory category)
        {
            raise(9);
        }
    }
}

namespace UnityEngine.Networking
{
    public class UnityWebRequestAsyncOperation : AsyncOperation
    {
        internal bool IsDone;
    }

    public class DownloadHandler : IDisposable
    {
        byte[] whole;
        public byte[] data
        {
            get { return GetData(); }
        }

        protected virtual byte[] GetData()
        {
            return whole;
        }

        internal virtual bool Take(byte[] more)
        {
            int had = whole?.Length ?? 0;
            Array.Resize(ref whole, had + more.Length);
            Buffer.BlockCopy(more, 0, whole, had, more.Length);
            return true;
        }

        public void Dispose() { }
    }

    public class DownloadHandlerBuffer : DownloadHandler { }

    public class DownloadHandlerFile : DownloadHandler
    {
        public DownloadHandlerFile(string path) { }
    }

    public class DownloadHandlerScript : DownloadHandler
    {
        // Without an array of its own Unity makes one.
        readonly byte[] part = new byte[65536];

        public DownloadHandlerScript() { }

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
                Buffer.BlockCopy(all, at, part, 0, n);
                if (!ReceiveData(part, n))
                    return false;
            }
            return true;
        }
    }

    public class UploadHandlerRaw
    {
        internal readonly byte[] Bytes;

        public UploadHandlerRaw(byte[] bytes)
        {
            Bytes = bytes;
        }
    }

    public class CertificateHandler
    {
        protected virtual bool ValidateCertificate(byte[] data)
        {
            return false;
        }

        internal bool Takes(byte[] data)
        {
            return ValidateCertificate(data);
        }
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

        static string cookie;

        public static void ClearCookieCache(Uri uri)
        {
            cookie = null;
        }

        readonly Uri uri;
        readonly string method;
        readonly List<string> headers = new List<string>();
        readonly Dictionary<string, string> answered = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal UnityWebRequestAsyncOperation Operation { get; private set; }
        float end;
        volatile string failed;
        volatile int status;
        volatile bool isOver;
        volatile TcpClient client;
        readonly Queue<byte[]> came = new Queue<byte[]>();

        public DownloadHandler downloadHandler;
        public UploadHandlerRaw uploadHandler;
        public CertificateHandler certificateHandler;
        public int timeout,
            redirectLimit;
        public Result result { get; private set; }
        public long responseCode { get; private set; } = -1;
        public string error { get; private set; }

        public ulong downloadedBytes { get; private set; }

        public UnityWebRequest(string url, string method)
        {
            uri = new Uri(url);
            this.method = method;
        }

        public UnityWebRequest(
            string url,
            string method,
            DownloadHandler downloadHandler,
            UploadHandlerRaw uploadHandler
        )
            : this(url, method)
        {
            this.downloadHandler = downloadHandler;
            this.uploadHandler = uploadHandler;
        }

        public void Abort()
        {
            failed = "Request aborted";
            client?.Close();
        }

        public static UnityWebRequest Get(string url)
        {
            return new UnityWebRequest(url, "GET") { downloadHandler = new DownloadHandlerBuffer() };
        }

        // The documentation says that both have at least one letter. Unity's list of bugs has the other one.
        public void SetRequestHeader(string name, string value)
        {
            if (name.Length == 0 || value.Length == 0)
                throw new ArgumentException("Cannot set a request header with a null or empty value");
            if (value.Split('(').Length != value.Split(')').Length)
                throw new InvalidOperationException("Header value contains invalid characters");
            headers.Add(name + ": " + value);
        }

        public UnityWebRequestAsyncOperation SendWebRequest()
        {
            end = timeout > 0 ? Time.realtimeSinceStartup + timeout : float.MaxValue;
            var text = new StringBuilder(
                method + " " + uri.PathAndQuery + " HTTP/1.1\r\nHost: " + uri.Authority + "\r\nUser-Agent: StandIn\r\n"
            );
            foreach (string one in headers)
                text.Append(one).Append("\r\n");
            if (cookie != null)
                text.Append("Cookie: ").Append(cookie).Append("\r\n");
            byte[] body = uploadHandler?.Bytes ?? new byte[0],
                head = Encoding
                    .GetEncoding(28591)
                    .GetBytes(text + (uploadHandler != null ? "Content-Length: " + body.Length + "\r\n" : "") + "\r\n");
            new System.Threading.Thread(() =>
            {
                try
                {
                    using (client = new TcpClient(uri.Host, uri.Port))
                    using (Stream s = Open(client))
                    {
                        s.Write(head, 0, head.Length);
                        s.Write(body, 0, body.Length);
                        Read(s);
                    }
                }
                catch (Exception e)
                {
                    failed = failed ?? e.Message;
                }
                isOver = true;
            })
            {
                IsBackground = true,
            }.Start();
            Scene.Loading.Add(this);
            return Operation = new UnityWebRequestAsyncOperation();
        }

        // With TLS on .NET only: il2cpp has the C# of it, and the other half lies in Unity's player.
        Stream Open(TcpClient to)
        {
            if (uri.Scheme != "https")
                return to.GetStream();
            var r = new System.Net.Security.SslStream(to.GetStream(), false, (sender, one, chain, errors) =>
                certificateHandler.Takes(one.GetRawCertData())
            );
            r.AuthenticateAsClient(uri.Host);
            return r;
        }

        static string Line(Stream s)
        {
            var r = new StringBuilder();
            for (int b; (b = s.ReadByte()) != '\n'; )
                if (b < 0)
                    throw new IOException("the server broke off");
                else if (b != '\r')
                    r.Append((char)b);
            return r.ToString();
        }

        void Read(Stream s)
        {
            int code = int.Parse(Line(s).Split(' ')[1]);
            for (string line; (line = Line(s)).Length > 0; )
                answered[line.Substring(0, line.IndexOf(':'))] = line.Substring(line.IndexOf(':') + 2);
            status = code;
            if (answered.ContainsKey("Transfer-Encoding"))
                for (int n; (n = Convert.ToInt32(Line(s), 16)) > 0; Line(s))
                    Read(s, n);
            else
                Read(s, int.Parse(answered["Content-Length"]));
        }

        void Read(Stream s, int length)
        {
            var part = new byte[65536];
            for (int n; length > 0; length -= n)
            {
                if ((n = s.Read(part, 0, Math.Min(length, part.Length))) <= 0)
                    throw new IOException("the server broke off");
                lock (came)
                    came.Enqueue(new ReadOnlySpan<byte>(part, 0, n).ToArray());
            }
        }

        internal bool Next()
        {
            bool isEnd = isOver || failed != null || Time.realtimeSinceStartup >= end;
            if (responseCode < 0 && status != 0)
            {
                responseCode = status;
                if (answered.TryGetValue("Set-Cookie", out string set))
                    cookie = set.Split(';')[0];
            }
            // As the documentation has it: "the request will halt with a system error".
            bool isMoved = responseCode / 100 == 3 && redirectLimit == 0;
            for (; !isMoved; )
            {
                byte[] part;
                lock (came)
                    part = came.Count > 0 ? came.Dequeue() : null;
                if (part == null)
                    break;
                downloadedBytes += (ulong)part.Length;
                if (downloadHandler.Take(part))
                    continue;
                Abort();
                failed = "Curl error 23: Failure writing output to destination";
                isEnd = true;
                break;
            }
            if (!isEnd)
                return false;
            Operation.IsDone = true;
            error = isMoved ? "Redirect limit exceeded" : failed ?? (isOver ? null : "Request timeout");
            result =
                error != null ? Result.ConnectionError
                : responseCode >= 400 ? Result.ProtocolError
                : Result.Success;
            return true;
        }

        public string GetResponseHeader(string name)
        {
            return answered.TryGetValue(name, out string value) ? value : null;
        }

        public Dictionary<string, string> GetResponseHeaders()
        {
            return answered;
        }

        public void Dispose() { }
    }
}
