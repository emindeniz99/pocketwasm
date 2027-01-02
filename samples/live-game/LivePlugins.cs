// The plugins of a game that is in the store: your server says which version runs, for how many players, or that none does. A version that fails twice on a phone is left alone there. Copy this file and LivePlan.cs into Assets. docs/live-game.md
#nullable disable
#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using PocketWasm;

// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]

namespace LiveGame
{
    public class LivePlugins : MonoBehaviour
    {
        [Tooltip(
            "The folder on your server that publish.mjs writes, https, with / at the end. docs/live-game.md says when an app wants a folder of its own"
        )]
        public string Address = "https://example.com/1/";

        [Tooltip("As in the component WebAssembly: only plugins that this key signed. Needs the tick Signed modules")]
        public string PublicKey = "";

        [Tooltip("Where reports go with POST, such as https://example.com/plugins/failed. Empty: none")]
        public string Reports = "";

        [Tooltip(
            "What else is true of this phone, in words of yours with a blank between them, such as slow or tester. Set them before the first plugin starts. The plan can have a version for these phones alone, as for app-2.1 and ios, which it knows by itself"
        )]
        public string Words = "";

        [Tooltip(
            "Functions whose values never go into a report, such as game.login. No text ever does, and no number above 999,999"
        )]
        public string[] Hidden = new string[0];

        [Tooltip(
            "live.json as it was when you built this app, for a first start without a network. The plugins still come from the server"
        )]
        public TextAsset ComesWith;

        sealed class One
        {
            public string Name;
            public Action<WasmBehaviour> Prepare;
            public Action Gone;
            public WasmBehaviour Plugin;
            public Line Line;
            public readonly List<int> Tried = new List<int>();
            public bool IsGone;
            public string Error;
            public LastCalls Calls;
            public int Frames; // since the error
        }

        readonly List<One> all = new List<One>();
        LivePlan live;
        bool hasStarted,
            isAsking;
        double asked;

        /// <summary>Your name for the player, which is the same on all their phones. It does not leave the phone. Null: one for this phone.</summary>
        protected virtual string Player
        {
            get { return null; }
        }

        LivePlan Live
        {
            get
            {
                if (live == null)
                {
                    live = new LivePlan(
                        key => PlayerPrefs.GetString("live." + key, null),
                        Keep,
                        JsonUtility.FromJson<Plan>,
                        Player
                    );
                    if (!live.IsThere && ComesWith != null)
                        live.Follow(ComesWith.text);
                }
                return live;
            }
        }

        static void Keep(string key, string text)
        {
            try
            {
                PlayerPrefs.SetString("live." + key, text);
                PlayerPrefs.Save();
            }
            // No room: the game goes on, and the next start knows less.
            catch (Exception e)
            {
                Debug.LogWarning("live." + key + ": " + e.Message);
            }
        }

        /// <summary>Says that the game has a place for this plugin. Call it once, in Start.</summary>
        /// <param name="prepare">Gets the component before it starts: give it all your functions here, its limits, and listen to Started. It comes again with a new component when a version fails, or wants a function that is not there.</param>
        /// <param name="gone">There is no plugin, or no more: the game does without it until the next start.</param>
        public void Use(string name, Action<WasmBehaviour> prepare, Action gone)
        {
            var one = new One
            {
                Name = name,
                Prepare = prepare,
                Gone = gone,
            };
            all.Add(one);
            if (hasStarted)
                Begin(one);
        }

        void Start()
        {
            hasStarted = true;
            Look();
            // With what this phone knows already. Nobody waits for the server but at the first start.
            foreach (One one in all.ToArray())
                Begin(one);
        }

        void OnApplicationPause(bool isPaused)
        {
            if (!isPaused && hasStarted)
                Look();
        }

        /// <summary>Asks the server for live.json. By itself at the start, when the player comes back, and every five minutes, or as often as the plan says.</summary>
        public void Look()
        {
            asked = Time.realtimeSinceStartupAsDouble;
            if (isAsking)
                return;
            isAsking = true;
            var file = new Small();
            var request = new UnityWebRequest(Address + "live.json", "GET", file, null)
            {
                timeout = 10,
                redirectLimit = 0,
            };
            UnityWebRequestAsyncOperation sent;
            try
            {
                sent = request.SendWebRequest();
            }
            // Unity refuses http:// in a build.
            catch (InvalidOperationException e)
            {
                Debug.LogWarning("live.json: " + e.Message);
                request.Dispose();
                isAsking = false;
                return;
            }
            sent.completed += done =>
            {
                bool isGood = request.result == UnityWebRequest.Result.Success;
                string why = request.error;
                request.Dispose();
                isAsking = false;
                // The scene can be gone.
                if (this == null)
                    return;
                if (!isGood)
                    Debug.LogWarning("live.json did not come, and what this phone knows goes on: " + why);
                else if (!Live.Follow(Encoding.UTF8.GetString(file.Bytes)))
                    Debug.LogWarning("live.json is no plan, and what this phone knows goes on");
                foreach (One one in all.ToArray())
                    if (one.IsGone)
                        continue;
                    else if (one.Plugin == null)
                        Begin(one);
                    // A newer version waits for the next start. Off, or taken back, is now.
                    else if (Live.Choose(one.Name, one.Tried) == null || !Live.Names(one.Name, one.Line.version))
                    {
                        Destroy(one.Plugin);
                        Begin(one);
                    }
            };
        }

        void Begin(One one)
        {
            one.Error = null;
            one.Frames = 0;
            one.Line = Live.Choose(one.Name, one.Tried);
            if (one.Line == null)
            {
                // The first start of all: the answer is on its way.
                if (Live.IsThere || !isAsking)
                    Leave(one);
                return;
            }
            var plugin = one.Plugin = gameObject.AddComponent<WasmBehaviour>();
            plugin.Source = WasmSource.Url;
            plugin.Place = Address + one.Line.file;
            plugin.PublicKey = PublicKey;
            plugin.SignedName = one.Name;
            plugin.LowestVersion = plugin.HighestVersion = one.Line.version;
            one.Calls = null;
            one.Prepare(plugin);
            // The plugin is newer than this app, and so may be what it needs.
            foreach (string limit in one.Line.limits ?? new string[0])
                Set(plugin, limit);
#if !WASM_NO_SERVICES && (!WASM_NO_HTTP && !WASM_NO_PAUSE || WASM_SOCKETS && !UNITY_WEBGL)
            if (one.Line.servers != null && one.Line.servers.Length > 0)
                plugin.Servers = Array.FindAll(one.Line.servers, x => x != "");
#endif
            if (Reports.Length > 0)
            {
                LastCalls calls = one.Calls = new LastCalls(Hidden);
                plugin.Imports.Each(
                    (names, function) =>
                    {
                        HostFunction noted = calls.Each(names, function);
                        // The component goes back to the version before by itself, and its calls are not those of the failure.
                        return c => plugin.Error == null ? noted(c) : function(c);
                    }
                );
            }
            // With a Make of your own the functions can come from there, so nobody knows here.
            string lacks = one.Line.Lacks(Known(), (from, name, type) =>
                plugin.Make != null || plugin.Imports.CanImport(from, name, type)
            );
            if (lacks == null)
                return;
            // Nothing went wrong: this version is for a newer app. No download, no report, and it does not count as failed.
            Debug.Log(
                one.Line.file
                    + " wants \""
                    + lacks
                    + "\", which this app does not have: the version before runs, or none"
            );
            one.Tried.Add(one.Line.version);
            // Destroyed only at the end of the frame, and its Start would load the file.
            plugin.enabled = false;
            Destroy(plugin);
            Begin(one);
        }

        // A limit of the plan, such as "MemoryMegabytes 8": a field of the component, or of its HttpRules or Sockets. publish.mjs has the same names. One never changes its meaning, and a later plan may have some that this app does not know.
        static void Set(WasmBehaviour to, string limit)
        {
            string[] words = limit.Split(' ');
            if (
                words.Length != 2
                || !double.TryParse(words[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
            )
                return;
            // Below 0: no limit.
            float some = number < 0 ? 1e12f : (float)number;
            int whole = number < 0 || number > int.MaxValue ? int.MaxValue : (int)number;
            switch (words[0])
            {
                case "MillionSteps":
                    to.MillionSteps = (float)number;
                    return;
                case "MillionStepsForLongWork":
                    to.MillionStepsForLongWork = (float)number;
                    return;
                case "MillisecondsPerFrame":
                    to.MillisecondsPerFrame = some;
                    return;
                // 0 is all of it in one frame.
                case "StartMillisecondsPerFrame":
                    to.StartMillisecondsPerFrame = number < 0 ? 0 : some;
                    return;
                case "MemoryMegabytes":
                    to.MemoryMegabytes = whole;
                    return;
                case "MaxDownloadMegabytes":
                    to.MaxDownloadMegabytes = some;
                    return;
                // 0 is no limit.
                case "TimeoutSeconds":
                    to.TimeoutSeconds = number < 0 ? 0 : whole;
                    return;
                case "Depth":
                    to.Depth = whole;
                    return;
                case "Registers":
                    to.Registers = whole;
                    return;
                case "LinesPerFrame":
                    to.LinesPerFrame = whole;
                    return;
#if !WASM_NO_SERVICES && !WASM_NO_FILES
                case "FolderMegabytes":
                    to.FolderMegabytes = whole;
                    return;
#endif
#if !WASM_NO_SERVICES && !WASM_NO_HTTP && !WASM_NO_PAUSE
                case "RequestsAtOnce":
                    to.HttpRules.RequestsAtOnce = whole;
                    return;
                case "RequestsInMinute":
                    to.HttpRules.RequestsInMinute = whole;
                    return;
                case "RequestSeconds":
                    to.HttpRules.Seconds = some;
                    return;
                case "BytesSent":
                    to.HttpRules.BytesSent = whole;
                    return;
                case "BytesReceived":
                    to.HttpRules.BytesReceived = whole;
                    return;
                case "BytesHeld":
                    to.HttpRules.BytesHeld = whole;
                    return;
                case "LettersInUrl":
                    to.HttpRules.LettersInUrl = whole;
                    return;
                case "BytesOfHeaders":
                    to.HttpRules.BytesOfHeaders = whole;
                    return;
#endif
#if !WASM_NO_SERVICES && WASM_SOCKETS && !UNITY_WEBGL
                case "MaxSockets":
                    to.Sockets.MaxSockets = whole;
                    return;
                case "MaxBuffer":
                    to.Sockets.MaxBuffer = whole;
                    return;
#endif
            }
            Debug.Log("this app does not know the limit " + limit);
        }

        // What a line of the plan can ask for beside functions. A word never changes its meaning, for plans of years name it.
        string Known()
        {
            return Module.Parts + " app-" + Application.version.Replace(' ', '-')
#if UNITY_IOS
                + " ios "
#elif UNITY_ANDROID
                + " android "
#elif UNITY_WEBGL
                + " web "
#else
                + " other "
#endif
                + Words;
        }

        static void Leave(One one)
        {
            one.Plugin = null;
            one.IsGone = true;
            one.Gone?.Invoke();
        }

        void Update()
        {
            if (Time.realtimeSinceStartupAsDouble >= asked + Live.LookAgainSeconds)
                Look();
            foreach (One one in all.ToArray())
                if (one.Plugin != null && one.Plugin.Error != null)
                {
                    one.Error = one.Error ?? one.Plugin.Error;
                    // The component goes back to the version before by itself, and notes when that one runs. Two frames later this takes over.
                    if (++one.Frames > 2)
                        // A file that did not come, or that is not the right one, is no fault of the version.
                        Broke(one, one.Error, !one.Error.Contains(": could not load it"));
                }
        }

        /// <summary>A call of your game into this plugin threw. The version before takes its place, or none.</summary>
        public void Failed(string name, Exception e)
        {
            One one = all.Find(x => x.Name == name);
            if (one?.Plugin == null)
                return;
            string text = ": " + e.GetType().Name + ": ";
            if (e is WasmTrap trap)
            {
                text = ": " + trap.Kind + ": " + trap.Message;
#if !WASM_NO_TRACES
                text += "\n" + trap.Calls;
#endif
            }
            Broke(one, text, true);
        }

        void Broke(One one, string error, bool hasRun)
        {
            int version = one.Line.version;
            one.Tried.Add(version);
            if (hasRun)
                Live.Failed(one.Name, version);
            Tell(one, version, error);
            Destroy(one.Plugin);
            one.Plugin = null;
            Begin(one);
        }

        [Serializable]
        sealed class Failure
        {
            public string name,
                report,
                last,
                app,
                phone;
            public int version;
        }

        void Tell(One one, int version, string error)
        {
            string name = one.Name;
            if (Reports.Length == 0 || !Live.MayReport(name, version, DateTime.UtcNow))
                return;
            var failure = new Failure
            {
                name = name,
                version = version,
                report = LivePlan.Report(error),
                last = one.Calls?.ToString(),
                app = Application.version,
                // The model and the system, which thousands have. Never deviceUniqueIdentifier or deviceName.
                phone = SystemInfo.deviceModel + ", " + SystemInfo.operatingSystem,
            };
            try
            {
                var request = new UnityWebRequest(
                    Reports,
                    "POST",
                    new Small(),
                    new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(failure)))
                )
                {
                    timeout = 10,
                    redirectLimit = 0,
                };
                request.SetRequestHeader("Content-Type", "application/json");
                request.SendWebRequest().completed += done => request.Dispose();
            }
            catch (InvalidOperationException e)
            {
                Debug.LogWarning("the report did not go: " + e.Message);
            }
        }

        // Ends an answer without an end.
        sealed class Small : DownloadHandlerScript
        {
            readonly MemoryStream all = new MemoryStream();

            public byte[] Bytes
            {
                get { return all.ToArray(); }
            }

            protected override bool ReceiveData(byte[] data, int length)
            {
                all.Write(data, 0, length);
                return all.Length <= 100000;
            }
        }
    }
}
#endif
