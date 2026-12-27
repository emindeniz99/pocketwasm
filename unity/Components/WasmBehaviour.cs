#if !WASM_NO_BEHAVIOUR
using System;
using System.IO;
using UnityEngine;

namespace WasmCore
{
    /// <summary>Where a <see cref="WasmBehaviour"/> has its module from.</summary>
    public enum WasmSource
    {
        /// <summary>A .wasm file of the project.</summary>
        Asset,

        /// <summary>A file on the device.</summary>
        File,

        /// <summary>A server.</summary>
        Url,
    }

    /// <summary>
    /// Runs a WebAssembly module: loads it, starts it, calls one of its functions in each frame if you want, and shows what goes wrong in the Console with the name of the module.
    /// Give it functions of the game with <see cref="Imports"/> in an Awake: the module starts in Start.
    /// </summary>
    [AddComponentMenu("Scripts/WebAssembly")]
    public sealed class WasmBehaviour : MonoBehaviour
    {
        [Tooltip("Where the module comes from")]
        public WasmSource Source;

        [Tooltip("For Asset: a .wasm file of the project")]
        public WasmFile Asset;

        [Tooltip(
            "For File: a path, below Application.persistentDataPath if it does not begin at the root. For Url: the address"
        )]
        public string Place = "";

        [Tooltip(
            "For File and Url: 32 bytes as base64, which tools/sign.mjs prints. With it only modules are taken that this key signed. Needs the tick Signed modules"
        )]
        public string PublicKey = "";

        [Tooltip(
            "With a public key: the name that the module is signed for. A module of a server also stays on the device under this name, and the next start does not ask the server. Small letters, digits and -. Empty: it is not kept"
        )]
        public string SignedName = "";

        [Tooltip(
            "The lowest version to take. Raise it to get a newer module than the one on the device. Above 0 a file has to say its version, which tools/sign.mjs writes into it"
        )]
        public int LowestVersion;

        [Tooltip("For Url: a download that takes longer is an error. 0: no limit")]
        public int TimeoutSeconds = 60;

        [Tooltip("For Url: a file that is larger is an error")]
        public float MostMegabytes = 16;

        [Tooltip("A function to call when the module is there. Empty: none. _initialize is called by itself")]
        public string StartFunction = "";

        [Tooltip(
            "A function to call in each frame. Empty: none. It may take the seconds since the last frame, as float or double"
        )]
        public string FrameFunction = "";

        [Tooltip(
            "Millions of steps for the start and for each call, also for one of the frame function that goes on over many frames. A step is about one instruction"
        )]
        public float MillionSteps = 500;

        [Tooltip("Millions of steps for the function of each frame. A call that needs more goes on in the next frame")]
        public float MillionStepsPerFrame = 20;

        [Tooltip("The most memory that the module may use, with what the engine keeps of it")]
        public int Megabytes = 64;

        [Tooltip(
            "The most lines that the module may write into the Console in a frame, where a long one counts as one for each 200 letters. Then one line says how many were left out"
        )]
        public int LinesPerFrame = 100;

        readonly Limits limits = new Limits();
        readonly long[] seconds = new long[1],
            nothing = new long[0];
        Function frame;
        long[] frameArguments;
        bool isDouble;
        float passed; // since the last call for a frame began
#if !WASM_NO_PAUSE
        Execution running; // the call for a frame that is not done
        long left; // the steps that it may still take
#endif

        /// <summary>What the module may import. Add functions of the game before the first frame of this component.</summary>
        public Imports Imports { get; private set; } = new Imports();

        /// <summary>Makes the instance, in place of <c>new Instance(module, imports, store)</c>: for one that goes on from a saved state, with <c>Instance.Continue</c>. Then _initialize is not called.</summary>
        public Func<Module, Imports, Store, Instance> Make;

        /// <summary>Comes once, when the module has started.</summary>
        public event Action<WasmBehaviour> Started;

        /// <summary>The module that runs, or null: not loaded yet, or an error. Its limits are those of this component.</summary>
        public Instance Instance { get; private set; }

        /// <summary>What went wrong, as the Console shows it, or null. After an error in the function of a frame it is not called any more.</summary>
        public string Error { get; private set; }

        /// <summary>The name for the Console: that of the asset, or the last part of the place.</summary>
        public string ModuleName
        {
            get
            {
                if (Source == WasmSource.Asset)
                    return Asset != null ? Asset.name : "no file";
                string place = Place.Split('?')[0];
                return place.Substring(place.LastIndexOfAny(new[] { '/', '\\' }) + 1);
            }
        }

        /// <summary>Adds a component that runs a module of the project. It starts with the next frame, so you can set the rest before.</summary>
        public static WasmBehaviour Create(GameObject to, WasmFile file)
        {
            var b = to.AddComponent<WasmBehaviour>();
            b.Asset = file;
            return b;
        }

        /// <summary>Calls a function of the module: <c>b.Call("add", 2, 3)</c>. Floating point: <see cref="Bits"/>. An error is a <see cref="WasmTrap"/> for you, and is not in the Console.</summary>
        public long Call(string function, params long[] arguments)
        {
            if (Instance == null)
                throw new InvalidOperationException(Error ?? ModuleName + " is not loaded yet: use Started");
#if !WASM_NO_PAUSE
            // A long call for a frame can stand in the middle of its work, so it ends first. Up to Million Steps, all in this frame.
            if (running != null && !running.IsWaiting && !Instance.Store.AnyOrder)
                try
                {
                    GoOn(left);
                }
                catch (Exception e)
                {
                    EndFrames(e);
                }
#endif
            limits.Fuel = Steps(MillionSteps);
            return Instance.Call(function, arguments);
        }

        static long Steps(float millions)
        {
            return (long)(millions * 1e6);
        }

        void Start()
        {
            if (Source == WasmSource.Url)
            {
#if !WASM_NO_URL
                Download();
#else
                Fail(
                    "load it",
                    "modules from a server are not in this game: Project Settings > WebAssembly, tick \"Modules from a server\""
                );
#endif
                return;
            }
            try
            {
                if (Source == WasmSource.Asset)
                {
                    if (Asset == null)
                        throw new InvalidOperationException("the component has no file");
                    Begin(new Module(Asset.bytes, !Asset.isChecked));
                }
                else
                    Begin(Read(File.ReadAllBytes(Path.Combine(Application.persistentDataPath, Place))));
            }
            catch (Exception e)
            {
                Fail("load it", e);
            }
        }

        // A module from outside. A key without the part that checks it is an error: to take the module then would be worse than none.
        Module Read(byte[] file)
        {
            int version = Version(file);
            Check(version, file);
            // Without a key too: a server or a cache on the way may still have the file of before.
            if (Math.Max(version, 0) < LowestVersion)
                throw new InvalidOperationException(
                    version < 0
                        ? "Lowest Version is "
                            + LowestVersion
                            + ", and the file does not say its version: node tools/sign.mjs about NAME VERSION IN.wasm OUT.wasm"
                        : "it is version " + version + ", and Lowest Version is " + LowestVersion
                );
            return new Module(file, true, (long)Megabytes << 20);
        }

        bool Check(int version, byte[] file)
        {
            if (PublicKey.Length == 0)
                return true;
#if WASM_SIGNATURES
            return Signature.Of(Convert.FromBase64String(PublicKey))(SignedName, version, file);
#else
            throw new NotSupportedException(
                "signatures are not in this game: Project Settings > WebAssembly, tick \"Signed modules\""
            );
#endif
        }

        // The version that a file says it has, or -1. With a key it is at least the lowest that the game takes: then the check says why it does not take the file.
        int Version(byte[] file)
        {
#if !WASM_NO_LOADER
            int version = Loader.VersionOf(file, out string name);
            if (PublicKey.Length > 0)
                return Math.Max(version, LowestVersion);
            if (name != null && SignedName.Length > 0 && name != SignedName)
                throw new InvalidOperationException(
                    "the file says that it is \"" + name + "\" and not \"" + SignedName + "\""
                );
            return version;
#else
            // Nothing is kept, so no old file can stay.
            return LowestVersion;
#endif
        }

#if !WASM_NO_URL
#if !WASM_NO_LOADER
        // Null: the module has no name to be kept under. The validator has seen the file when it came. No folder of its own: the code of .NET that makes one weighs 4 KB.
        Loader Kept()
        {
            return SignedName.Length == 0
                ? null
                : new Loader(Application.persistentDataPath, (name, version, file) => Check(version, file));
        }
#endif

        // A kept file belongs to the server that it came from: a phone of the team may have had the build for the test server. The server is all before the third slash.
        string KeptName()
        {
            uint sum = 2166136261;
            for (int i = 0, slashes = 0; i < Place.Length && (slashes += Place[i] == '/' ? 1 : 0) < 3; i++)
                sum = (sum ^ Place[i]) * 16777619;
            return "wasm-" + SignedName + "-" + sum;
        }

        UnityEngine.Networking.UnityWebRequest download;
        long MostBytes
        {
            get { return (long)(MostMegabytes * 1e6f); }
        }

        // With a callback and not as a coroutine: with that, the stripping level Minimal keeps 23 KB of all kinds of lists of .NET.
        void Download()
        {
#if !WASM_NO_LOADER
            Module kept;
            try
            {
                kept = Kept()?.Find(KeptName(), LowestVersion);
            }
            catch (Exception e)
            {
                Fail("load it", e);
                return;
            }
            if (kept != null)
            {
                Begin(kept);
                return;
            }
#endif
            var request = download = UnityEngine.Networking.UnityWebRequest.Get(Place);
            request.timeout = TimeoutSeconds;
            // Another server is none that you chose.
            request.redirectLimit = 0;
            UnityEngine.Networking.UnityWebRequestAsyncOperation sent;
            try
            {
                sent = request.SendWebRequest();
            }
            catch (Exception e)
            {
                // Unity refuses some addresses here and not in the answer, such as one with http:// in a build.
                download = null;
                request.Dispose();
                Fail("load it", e.Message + ": " + Place);
                return;
            }
            sent.completed += done =>
            {
                using (request)
                {
                    download = null;
                    if (this == null)
                        return; // the object is gone
                    if ((long)request.downloadedBytes > MostBytes)
                    {
                        Fail(
                            "load it",
                            "it has more than "
                                + MostMegabytes
                                + " MB, the most that this component downloads: "
                                + Place
                        );
                        return;
                    }
                    if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
                    {
                        Fail("load it", request.error + ": " + Place);
                        return;
                    }
                    Module module;
                    try
                    {
                        byte[] file = request.downloadHandler.data;
                        module = Read(file);
#if !WASM_NO_LOADER
                        // No room or no rights on the device: it runs, and the next start loads it again.
                        try
                        {
                            Kept()?.Keep(KeptName(), Math.Max(Version(file), 0), file);
                        }
                        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                        {
                            Debug.LogWarning(
                                "WebAssembly: "
                                    + ModuleName
                                    + ": could not keep it on the device, so the next start loads it again: "
                                    + e.Message,
                                this
                            );
                        }
#endif
                    }
                    catch (Exception e)
                    {
                        Fail("load it", e);
                        return;
                    }
                    Begin(module);
                }
            };
        }
#endif

        internal Store NewStore()
        {
            return new Store(limits);
        }

        void Begin(Module module)
        {
            string doing = "start it";
#if !WASM_NO_TRACES
            module.Name = ModuleName;
#endif
            try
            {
                limits.Fuel = Steps(MillionSteps);
                limits.Bytes = (long)Megabytes << 20;
                Store store = NewStore();
#if !WASM_NO_WASI
                new Wasi { Arguments = new[] { ModuleName }, Write = Print }.AddTo(Imports, module);
#endif
#if WASM_LOWERED
                Lowered.AddTo(Imports);
#endif
                Instance made = Make != null ? Make(module, Imports, store) : new Instance(module, Imports, store);
                if (Make == null && made.Export("_initialize") is Function)
                    made.Call("_initialize");
                if (StartFunction.Length > 0)
                {
                    doing = "call " + StartFunction;
                    Function f = made.Function(StartFunction);
                    if (f.Signature[0] != ':')
                        throw new InvalidOperationException(
                            "it has the signature " + f.Signature + ". A start function takes nothing"
                        );
                    try
                    {
                        f.Call();
                    }
                    catch (WasmTrap e) when (e.Kind == TrapKind.Exit && e.Code == 0) { }
#if !WASM_NO_WASI
                    if (line.Length > 0)
                        EndLine(1);
#endif
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                else if (
                    Make == null
                    && Started == null
                    && FrameFunction != "_start"
                    && made.Export("_start") is Function
                )
                    Debug.LogWarning(
                        "WebAssembly: "
                            + ModuleName
                            + ": it is a program with a main, and nothing starts it. Write _start into Start Function",
                        this
                    );
#endif
                if (FrameFunction.Length > 0)
                {
                    doing = "call " + FrameFunction;
                    Function f = made.Function(FrameFunction);
                    string takes = f.Signature.Split(':')[0];
                    if (takes.Length > 0 && takes != "f" && takes != "d")
                        throw new InvalidOperationException(
                            "it has the signature "
                                + f.Signature
                                + ". A function for each frame takes nothing, or the seconds as float or double"
                        );
                    frameArguments = takes.Length == 0 ? nothing : seconds;
                    isDouble = takes == "d";
                    frame = f;
                }
                Instance = made;
            }
            catch (Exception e)
            {
                Fail(doing, e);
                return;
            }
            Started?.Invoke(this);
        }

        void Update()
        {
#if !WASM_NO_WASI
            EndFrame();
#endif
#if !WASM_NO_URL
            if (download != null && (long)download.downloadedBytes > MostBytes)
                download.Abort();
#endif
            if (frame == null)
                return;
            try
            {
#if !WASM_NO_PAUSE
                passed += Time.deltaTime;
                if (running == null)
                {
                    SetSeconds();
                    running = frame.Begin(frameArguments);
                    passed = 0;
                    left = Steps(Math.Max(MillionSteps, MillionStepsPerFrame));
                }
                // The rest of a long call goes on in the next frame.
                GoOn(Steps(MillionStepsPerFrame));
#else
                limits.Fuel = Steps(MillionStepsPerFrame);
                passed = Time.deltaTime;
                SetSeconds();
                frame.Call(frameArguments);
#endif
            }
            catch (Exception e)
            {
                EndFrames(e);
            }
        }

#if !WASM_NO_PAUSE
        void GoOn(long steps)
        {
            Execution one = running;
            // A function of the game that it calls may use Call.
            running = null;
            Store store = Instance.Store;
            store.Fuel = limits.Fuel = steps;
            if (one.Run(steps))
                return;
            running = one;
            // A call that waits takes none of them.
            if ((left -= steps - Math.Max(0, store.Fuel)) > 0)
                return;
            one.Stop();
            throw new WasmTrap(TrapKind.Limit, "out of fuel: one call took more than Million Steps. An endless loop?");
        }
#endif

        void EndFrames(Exception e)
        {
            frame = null;
#if !WASM_NO_PAUSE
            running = null;
#endif
            Fail("call " + FrameFunction + ", which is not called any more", e);
        }

        void SetSeconds()
        {
            seconds[0] = isDouble ? Bits.Of((double)passed) : Bits.Of(passed);
        }

        void Fail(string doing, Exception e)
        {
            // Of the engine only the message says something; of the game's own functions the place too.
            var trap = e as WasmTrap;
            Fail(
                doing,
                trap != null
                        ? trap.Kind
                            + ": "
                            + trap.Message
                            + (trap.Kind == TrapKind.Exit ? " with " + trap.Code : Hint(trap.Message))
                            + Calls(trap)
                    : e is IOException || e is InvalidOperationException || e is NotSupportedException ? e.Message
                    : e.ToString()
            );
        }

        static string Calls(WasmTrap trap)
        {
#if !WASM_NO_TRACES
            return trap.Kind == TrapKind.Exit || trap.Calls == "" ? "" : "\n" + trap.Calls.TrimEnd('\n');
#else
            return "";
#endif
        }

        void Fail(string doing, string why)
        {
#if !WASM_NO_WASI
            // The last words of a program that broke often have no end of a line.
            if (line.Length > 0)
                EndLine(1);
#endif
            Error = "WebAssembly: " + ModuleName + ": could not " + doing + ": " + why;
            Debug.LogError(Error, this);
        }

        /// <summary>What the message cannot know: the tick of the page Project Settings > WebAssembly, or the field of the component. Nothing in a finished game.</summary>
        internal static string Hint(string message)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
#if !WASM_LOWERED
            if (message.StartsWith("unknown import: lower.", StringComparison.Ordinal))
                return ". tools/lower translated it: it needs the tick \"Translated modules\" in Project Settings > WebAssembly";
#endif
            bool isOut = message.Contains("WASM_NO_");
#if WASM_NO_WASI
            isOut |= message.StartsWith("unknown import: wasi_snapshot_preview1", StringComparison.Ordinal);
#endif
            if (isOut)
                return ". Project Settings > WebAssembly has a tick for each part";
            if (message.StartsWith("unknown import: ", StringComparison.Ordinal))
                return ", in Awake: the module starts in Start";
            if (message.Contains("ComponentFile"))
#if WASM_COMPONENTS
                return ". This field takes modules: start a component in C#, with new ComponentFile(file.Bytes)";
#else
                return ". Project Settings > WebAssembly has the tick \"Component Model\"";
#endif
            if (message.Contains("Limits.Fuel"))
                return " Limits.Fuel is Million Steps of the component";
            if (message.Contains("Limits.Bytes"))
                return ". Limits.Bytes is Megabytes of the component";
#endif
            return "";
        }

#if !WASM_NO_WASI
        readonly System.Text.StringBuilder line = new System.Text.StringBuilder();
        readonly System.Text.Decoder decoder = System.Text.Encoding.UTF8.GetDecoder(); // a letter can stand in two pieces

        // What the program prints, a line at a time.
        void Print(int stream, byte[] bytes)
        {
            var text = new char[bytes.Length + 1];
            int length = decoder.GetChars(bytes, 0, bytes.Length, text, 0);
            for (int i = 0; i < length; i++)
            {
                if (text[i] != '\n')
                    line.Append(text[i]);
                if (text[i] == '\n' || line.Length == 10000)
                    EndLine(stream);
            }
        }

        int lines,
            more;

        void EndLine(int stream)
        {
            // Unity writes each line with its stack into a file. A module can make a million of them in a frame.
            if (lines >= LinesPerFrame)
                more++;
            else
            {
                lines += 1 + line.Length / 200;
                if (stream == 2)
                    Debug.LogWarning(ModuleName + ": " + line, this);
                else
                    Debug.Log(ModuleName + ": " + line, this);
            }
            line.Length = 0;
        }

        void EndFrame()
        {
            if (more > 0)
                Debug.LogWarning(
                    ModuleName
                        + ": "
                        + more
                        + " more lines in one frame are not shown. Lines Per Frame of the component is the limit",
                    this
                );
            lines = more = 0;
        }

        void OnDisable()
        {
            EndFrame();
        }
#endif
    }
}
#endif
