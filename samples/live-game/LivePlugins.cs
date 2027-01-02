// The plugins of a game that is in the store, and its scripts and other texts: your server says which version runs, for how many players, or that none does. A version that fails twice on a phone is left alone there. Copy this file and LivePlan.cs into Assets. docs/live-game.md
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

            // Of a text: what the game does with it, whether the game has one, and the sum of the one that is on its way.
            public Action<string> Text;
            public bool HasText;
            public string Asks;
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
            Add(name, prepare, null, gone);
        }

        /// <summary>The same for a text of your server: a script for ScriptHost, or settings in JSON. Call it once, in Start.</summary>
        /// <param name="use">Gets the text. When it throws, this version has failed, as with <see cref="Failed"/>. It comes again with the text of another version, when one fails or your team takes it back: begin anew then.</param>
        /// <param name="gone">There is no text, or no more: the game does without it until the next start.</param>
        public void UseText(string name, Action<string> use, Action gone)
        {
            Add(name, null, use, gone);
        }

        void Add(string name, Action<WasmBehaviour> prepare, Action<string> use, Action gone)
        {
            var one = new One
            {
                Name = name,
                Prepare = prepare,
                Text = use,
                Gone = gone,
            };
            all.Add(one);
            if (hasStarted)
                Begin(one);
        }

        void Start()
        {
            Look();
            hasStarted = true;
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
            Get("live.json", 100000, 10, (file, why) =>
            {
                isAsking = false;
                if (file == null)
                    Debug.LogWarning("live.json did not come, and what this phone knows goes on: " + why);
                else if (!Live.Follow(Encoding.UTF8.GetString(file)))
                    Debug.LogWarning("live.json is no plan, and what this phone knows goes on");
                // Start does it by itself when nothing could be asked.
                if (!hasStarted)
                    return;
                foreach (One one in all.ToArray())
                    if (one.IsGone)
                        continue;
                    else if (one.Plugin == null && !one.HasText)
                        Begin(one);
                    // A newer version waits for the next start. Off, or taken back, is now.
                    else if (Live.Choose(one.Name, one.Tried) == null || !Live.Names(one.Name, one.Line.version))
                    {
                        if (one.Plugin != null)
                            Destroy(one.Plugin);
                        Begin(one);
                    }
            });
        }

        // Asks the server for a file with so many bytes at most. done gets them, or null and why not.
        void Get(string name, int most, int seconds, Action<byte[], string> done)
        {
            var file = new Small(most);
            var request = new UnityWebRequest(Address + name, "GET", file, null)
            {
                timeout = seconds,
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
                request.Dispose();
                done(null, e.Message);
                return;
            }
            sent.completed += x =>
            {
                bool isGood = request.result == UnityWebRequest.Result.Success;
                string why = request.error;
                request.Dispose();
                // The scene can be gone.
                if (this != null)
                    done(isGood ? file.Bytes : null, why);
            };
        }

        void Begin(One one)
        {
            one.Error = null;
            one.Frames = 0;
            one.HasText = false;
            one.Line = Live.Choose(one.Name, one.Tried);
            // Another text than the one that is on its way.
            if (one.Line?.sha256 != one.Asks)
                one.Asks = null;
            if (one.Line == null)
            {
                // The first start of all: the answer is on its way.
                if (Live.IsThere || !isAsking)
                    Leave(one);
                return;
            }
            if (one.Text != null)
            {
                string wants = one.Line.Lacks(Known(), (from, name, type) => false);
                if (wants == null)
                    Fetch(one);
                else
                    Pass(one, wants);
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
            // Destroyed only at the end of the frame, and its Start would load the file.
            plugin.enabled = false;
            Destroy(plugin);
            Pass(one, lacks);
        }

        // Nothing went wrong: this version is for a newer app. No download, no report, and it does not count as failed.
        void Pass(One one, string lacks)
        {
            Debug.Log(
                one.Line.file
                    + " wants \""
                    + lacks
                    + "\", which this app does not have: the version before runs, or none"
            );
            one.Tried.Add(one.Line.version);
            Begin(one);
        }

        string PlaceOf(One one)
        {
            return Path.Combine(Application.persistentDataPath, "live-" + one.Name + ".");
        }

        // The text from this phone or from the server. A file cut off, another one under this name, and one that somebody changed on the phone have another sum than the plan says.
        void Fetch(One one)
        {
            if (!IsSigned(one))
            {
                Lost(one, "the key of this app did not sign it, or the app lacks the tick Signed modules");
                return;
            }
            string trial = "trial." + one.Name;
            if (PlayerPrefs.GetString("live." + trial, null) == one.Line.version + "")
            {
                Keep(trial, "");
                string died = ": version " + one.Line.version + " ended the last time. The next start tries it again";
                Debug.LogError(one.Line.file + died);
                Broke(one, died, true);
                return;
            }
            byte[] kept = null;
            try
            {
                if (File.Exists(PlaceOf(one) + one.Line.version))
                    kept = File.ReadAllBytes(PlaceOf(one) + one.Line.version);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            if (kept != null && one.Line.Is(kept))
            {
                Give(one, kept);
                return;
            }
            string sum = one.Line.sha256;
            if (one.Asks == sum)
                return;
            one.Asks = sum;
            Get(one.Line.file, one.Line.bytes, 60, (file, why) =>
            {
                if (one.Asks != sum)
                    return;
                one.Asks = null;
                if (file == null)
                    Lost(one, why);
                else if (!one.Line.Is(file))
                    Lost(one, "its " + file.Length + " bytes are not the " + one.Line.bytes + " that live.json names");
                else
                {
                    // When the app ends in it, the next start finds this word.
                    Keep(trial, one.Line.version + "");
                    Give(one, file);
                    Keep(trial, "");
                    if (one.Error == null)
                        Store(one, file);
                }
            });
        }

        bool IsSigned(One one)
        {
            if (PublicKey.Length == 0)
                return true;
#if WASM_SIGNATURES
            try
            {
                byte[] said = Encoding.UTF8.GetBytes(one.Name + "/" + one.Line.version + " " + one.Line.sha256);
                return Ed25519.Check(
                    Convert.FromBase64String(PublicKey),
                    Convert.FromBase64String(one.Line.signature ?? ""),
                    said,
                    said.Length
                );
            }
            catch (FormatException) { }
#endif
            return false;
        }

        void Give(One one, byte[] file)
        {
            one.HasText = true;
            try
            {
                one.Text(Encoding.UTF8.GetString(file));
            }
            catch (Exception e)
            {
                Failed(one.Name, e);
            }
        }

        // For the starts without a network. What the plan does not name any more goes.
        void Store(One one, byte[] file)
        {
            try
            {
                foreach (string old in Directory.GetFiles(Application.persistentDataPath, "live-" + one.Name + ".*"))
                    if (
                        !int.TryParse(Path.GetExtension(old).TrimStart('.'), out int version)
                        || !Live.Names(one.Name, version)
                    )
                        File.Delete(old);
                File.WriteAllBytes(PlaceOf(one) + one.Line.version, file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning(one.Line.file + ": could not keep it, so the next start loads it again: " + e.Message);
            }
        }

        // It did not come, or it is not the right one. That is no fault of the version.
        void Lost(One one, string why)
        {
            string error = one.Line.file + ": could not load it: " + why;
            Debug.LogError(error);
            Broke(one, error, false);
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
                else if (one.HasText && one.Error != null)
                    Broke(one, one.Error, true);
        }

        /// <summary>A call of your game into this plugin or script threw. The version before takes its place, or none.</summary>
        public void Failed(string name, Exception e)
        {
            One one = all.Find(x => x.Name == name);
            if (one == null || one.Plugin == null && !one.HasText)
                return;
            string text = e.GetType().Name + ": ",
                calls = "";
#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
            if (e is ScriptError script)
            {
                // "prices:2:8: TypeError: ...": of that the kind goes into a report, and never the words behind it.
                string[] said = script.Message.Split(new[] { ": " }, 3, StringSplitOptions.None);
                bool isKind = said.Length == 3 && said[1].EndsWith("Error", StringComparison.Ordinal);
                text = (isKind ? said[1] : "Error") + ": ";
                // Lua writes a place behind a tab, and the others as a report has it.
                calls = "\n" + script.Calls.Replace("\n\t", "\n    at ");
            }
#endif
            // A script that was stopped has the reason in its error.
            if ((e as WasmTrap ?? e.InnerException as WasmTrap) is WasmTrap trap)
            {
                text = trap.Kind + ": " + trap.Message;
#if !WASM_NO_TRACES
                calls = "\n" + trap.Calls;
#endif
            }
            if (one.Plugin != null)
                Broke(one, ": " + text + calls, true);
            // In the next frame: a script may be in the middle of its work now.
            else if (one.Error == null)
            {
                Debug.LogError(one.Line.file + ": " + (calls == "" ? e.ToString() : e.Message + calls));
                one.Error = ": " + text + calls;
            }
        }

        void Broke(One one, string error, bool hasRun)
        {
            int version = one.Line.version;
            one.Tried.Add(version);
            if (hasRun)
                Live.Failed(one.Name, version);
            Tell(one, version, error);
            if (one.Plugin != null)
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
                    new Small(100000),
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

        // Ends an answer that is longer than it may be, or without an end.
        sealed class Small : DownloadHandlerScript
        {
            readonly MemoryStream all = new MemoryStream();
            readonly int most;

            public Small(int most)
            {
                this.most = most;
            }

            public byte[] Bytes
            {
                get { return all.ToArray(); }
            }

            protected override bool ReceiveData(byte[] data, int length)
            {
                all.Write(data, 0, length);
                return all.Length <= most;
            }
        }
    }
}
#endif
