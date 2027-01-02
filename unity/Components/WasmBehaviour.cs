#if !WASM_NO_BEHAVIOUR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PocketWasm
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
    /// Runs a WebAssembly module: loads it, starts it, calls one of its functions in each frame if you want, and shows what goes wrong in the Console with the name of the module. One that exports app_event hears when the app goes to the background and what else happens to it: docs/doors.md.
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

        [Tooltip(
            "The highest version to take, or 0 for any. With 1 here and in Lowest Version a team goes back from version 3 to 1"
        )]
        public int HighestVersion;

        [Tooltip(
            "For Url: a download that takes longer is an error, and so is one of which nothing comes in the first 30 seconds, or in 30 after the app was in the background. 0: no limit"
        )]
        public int TimeoutSeconds = 300;

        [Tooltip("For Url: a file that is larger is an error")]
        public float MaxDownloadMegabytes = 64;

#if !WASM_NO_SERVICES && (!WASM_NO_HTTP && !WASM_NO_PAUSE && !WASM_NO_URL || WASM_SOCKETS && !UNITY_WEBGL)
        [Tooltip(
            "The servers that the module may ask by itself, over wasi:http or with a connection of its own. *: any, over https or a connection. http://*: any over http without TLS. Or each written out: api.example.com. Empty: none. Only from a call with Begin or the function for each frame, which can wait"
        )]
        public string[] Servers = { "*" };
#endif

        [Tooltip("A function to call when the module is there. Empty: none. _initialize is called by itself")]
        public string StartFunction = "";

        [Tooltip(
            "A function to call in each frame. Empty: none. It may take the seconds since the last frame, as float or double"
        )]
        public string FrameFunction = "";

        [Tooltip(
            "Millions of steps for each call, and for one of the function for each frame, also when that goes on over many frames. The game waits for a call, and an endless loop holds it until these steps are over: 20 are some 0.3 seconds on a cheap phone. A step is about one instruction. -1: no limit, and then an endless loop hangs the game for ever"
        )]
        public float MillionSteps = 20;

        [Tooltip(
            "Millions of steps for what may take long: the start, what the game does in Started, such as to read scripts, and each call with Begin, which goes on over many frames and holds nobody up. -1: no limit"
        )]
        public float MillionStepsForLongWork = 500;

        /// <summary>For <see cref="MillionSteps"/> and <see cref="MillionStepsForLongWork"/>: as many as it takes. An endless loop then hangs the game, and the editor too.</summary>
        public const float NoLimit = -1;

        [Tooltip(
            "The time that the function of each frame may take in a frame, and all calls with Begin of this component together. What needs more goes on in the next frame. 0: each call runs to its end in one frame, and the game waits for it"
        )]
        public float MillisecondsPerFrame = 2;

        [Tooltip(
            "The time that the start may take in each frame. A module of a file or a server is then read and checked on another thread, and _initialize and Start Function go on over many frames, so that nothing stands still. Started comes when all is done. 0: all in one frame. In WebGL there is no other thread, and the module is read in one frame"
        )]
        public float StartMillisecondsPerFrame;

        [Tooltip("The most memory that the module may use, with what the engine keeps of it")]
        public int MemoryMegabytes = 64;

        [Tooltip(
            "How deep functions of the module may call each other, 12 bytes each. They count against Memory Megabytes when there are so many"
        )]
        public int Depth = 1 << 13;

        [Tooltip(
            "How many variables and values between all running functions may have together, 8 bytes each. They count against Memory Megabytes when there are so many. A program that goes into itself very deep needs more of both"
        )]
        public int Registers = 1 << 17;

        [Tooltip(
            "The most lines that the module may write into the Console in a frame, where a long one counts as one for each 200 letters. Then one line says how many were left out"
        )]
        public int LinesPerFrame = 100;

#if !WASM_NO_JOIN
        [Tooltip(
            "Whether the module may make WebAssembly while it runs and join it to itself, such as a language that translates its programs on the phone. What it makes is checked as any other module, can use what this one can, and counts against the same memory and steps. Set it before the first start"
        )]
        public bool Joins = true;
#endif

#if !WASM_NO_SERVICES && !WASM_NO_FILES
        [Tooltip(
            "The file system for a plugin that opens files: files.wasm of the package, folder Files. Empty: one from a server can bring its own, and publish.mjs of samples/live-game puts it in"
        )]
        public WasmFile Files;

        [Tooltip(
            "The name of the folder that the plugin sees as its own, and nothing beside it. It has to stay the same for all its versions. Small letters, digits and -. Empty: Signed Name, or the name of the file up to its first point"
        )]
        public string FolderName = "";

        [Tooltip("How much the plugin may keep in its folder. 0: it has none, and hears that there is no such file")]
        public int FolderMegabytes = 64;
#endif

        readonly Limits limits = new Limits();
        readonly long[] seconds = new long[1],
            nothing = new long[0];
        Function frame;
        long[] frameArguments;
        bool isDouble;
        float passed; // since the last call for a frame began
#if !WASM_NO_PAUSE
        Execution running; // the call for a frame that is not done
#endif

        /// <summary>What the module may import. Add functions of the game before the first frame of this component.</summary>
        public Imports Imports
        {
            get { return imports; }
        }
        readonly Imports imports;
#if !WASM_NO_SERVICES
        // What a program wants of any game, so that one can come from a server later: alone.mjs of the repository makes it ask for nothing else.
        readonly Services services;

#if !WASM_NO_HTTP && !WASM_NO_PAUSE && !WASM_NO_URL
        /// <summary>How much the module may ask of <see cref="Servers"/>: requests in a minute, bytes and seconds. Its Hosts are taken from there.</summary>
        public readonly HttpRules HttpRules = new HttpRules();

        /// <summary>The requests of the module. To add a key that it must not see, set <c>Before</c> of the component UnityHttp, which is beside this one when a module has started that can ask.</summary>
        public readonly WasiHttp Http;
        UnityHttp net;
#endif
#if WASM_SOCKETS && !UNITY_WEBGL
        /// <summary>The connections of the module, to those of <see cref="Servers"/>. They end with the module.</summary>
        public readonly Sockets Sockets = new Sockets();
#endif
#endif

        public WasmBehaviour()
        {
            imports = new Imports();
#if !WASM_NO_SERVICES
            // First, so that functions of the game under the same names take their place.
            services = new Services
            {
                Write = Print,
#if !WASM_NO_FILES
                // The plugin may try it in each frame.
                Refused = why =>
                {
                    if (HasLine(why.Length))
                        Warn(why);
                },
#endif
            };
            services.AddTo(imports);
#if !WASM_NO_HTTP && !WASM_NO_PAUSE && !WASM_NO_URL
            Http = new WasiHttp(HttpRules, (q, answer) => Net().Send(q, answer));
            Http.AddTo(imports);
#endif
#if WASM_SOCKETS && !UNITY_WEBGL
            Sockets.AddTo(imports);
#endif
#endif
        }

#if !WASM_NO_SERVICES && !WASM_NO_FILES
        // For a module that can open files, when it brings a file system or the game has one. On the device they are three files beside the kept modules.
        void GiveFolder(Module module)
        {
            // What nobody closed: a version that did not start.
            SaveFiles(true);
            // A name that each device takes, and that is the same with small letters and with large ones.
            char[] name = (
                FolderName.Length > 0 ? FolderName
                : SignedName.Length > 0 ? SignedName
                : ModuleName.Split('.')[0]
            ).ToCharArray();
            for (int i = 0; i < name.Length; i++)
                if (name[i] >= 'A' && name[i] <= 'Z')
                    name[i] += (char)32;
                else if (!(name[i] >= 'a' && name[i] <= 'z' || name[i] >= '0' && name[i] <= '9'))
                    name[i] = '-';
            services.Label = "-" + new string(name);
            services.MaxBytes = (long)FolderMegabytes << 20;
            services.Folder = null;
            services.Files = null;
            bool opens = Make != null;
            string[] names = module.ImportNames;
            for (int i = 0; i < names.Length; i += 2)
                opens |= names[i] == "app" && names[i + 1] == "open";
            if (!opens || FolderMegabytes <= 0)
                return;
            byte[] its = module.Section("files.wasm");
            if (its == null && Files == null)
                return;
            services.Files = its != null ? new Module(its) : Files.Module;
            services.Folder = Application.persistentDataPath;
        }

        // What the plugin wrote and did not close is on the disk then. isOver: and nobody has the files any more.
        void SaveFiles(bool isOver)
        {
            try
            {
                if (isOver)
                    services.Close();
                else
                    services.Flush();
            }
            catch (Exception e)
            {
                Warn("what it wrote is not on the disk: " + e.Message);
            }
        }

        /// <summary>Deletes all that the plugin of this component keeps, such as for a player who wants a fresh start. It goes on with an empty folder, and what it had open is closed. Gives whether all is gone. Does it not run now? Delete the files yourself: files-shop.0, .1 and .2 in Application.persistentDataPath, for a folder with the name shop.</summary>
        public bool DeleteFiles()
        {
            return services.Delete();
        }
#endif

#if !WASM_NO_SERVICES && !WASM_NO_HTTP && !WASM_NO_PAUSE && !WASM_NO_URL
        UnityHttp Net()
        {
            if (net == null)
                net = gameObject.AddComponent<UnityHttp>();
            return net;
        }
#endif

        /// <summary>Makes the instance, in place of <c>new Instance(module, imports, store)</c>: for one that goes on from a saved state, with <c>Instance.FromState</c>. Then _initialize is not called.</summary>
        public Func<Module, Imports, Store, Instance> Make;

        /// <summary>What else belongs to the start and can go on over many frames, such as <c>(x, milliseconds) => scripts.StartFor(x, milliseconds, library)</c>: called in each frame until it says true, behind _initialize and before Start Function. With Start Milliseconds Per Frame at 0 it gets the time for all in one frame. A module that goes on from a saved start has it behind it.</summary>
        public Func<Instance, double, bool> StartStep;

#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        // Of WasmSavedStart: whether the module goes on from the file, and what saves it when the first start is done.
        internal bool IsKept;
        internal Action<Instance> Keep;

        // What Make can do before on another thread: WasmSavedStart.
        internal Func<Module, Imports, Store, Action> Ahead;
#endif

        /// <summary>Comes when the module has started, and at once for who listens later: a module of the project starts in Start, which can be before a Start of yours. Once, but for a module of a server whose first frame fails: then the version before starts in its place, and it comes again.</summary>
        public event Action<WasmBehaviour> Started
        {
            add
            {
                started += value;
                if (Instance != null)
                    TellStarted(value);
            }
            remove { started -= value; }
        }
        Action<WasmBehaviour> started;

        // While the game hears of it in Started: there scripts are read, which can take more steps than any later call.
        bool isTelling;

        void TellStarted(Action<WasmBehaviour> who)
        {
            isTelling = true;
            limits.Fuel = Most;
            who?.Invoke(this);
            // After an error of the game Update does this.
            isTelling = false;
            limits.Fuel = Most;
        }

        // What a call may take now. A game that calls the instance itself has it too.
        long Most
        {
            get { return Steps(starting != null || isTelling ? MillionStepsForLongWork : MillionSteps); }
        }

        /// <summary>The module that runs, or null: not loaded yet, or an error. Its limits are those of this component.</summary>
        public Instance Instance
        {
            get { return instance; }
        }
        Instance instance;

        /// <summary>What went wrong, as the Console shows it, or null. After an error in the function of a frame it is not called any more. Also there when a new version did not start and the one before runs in its place: then <see cref="Instance"/> is not null.</summary>
        public string Error
        {
            get { return failure; }
        }

        [NonSerialized]
        string failure;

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
            Loaded();
            // Up to Million Steps, all in this frame.
            FinishFrame(double.MaxValue);
            limits.Fuel = Most;
            return Instance.Call(function, arguments);
        }

#if !WASM_NO_PAUSE
        sealed class Begun
        {
            public Execution Call;
            public string Function;
            public Action<Execution, Exception> Done;
        }

        readonly List<Begun> begun = new List<Begun>();

        /// <summary>Calls a function of the module that takes more than one frame: <c>b.Begin("solve", (call, error) => Show(call.Result), 42)</c>. This component runs it beside the function for each frame, up to Milliseconds Per Frame, so it goes on when the window that began it closes.
        /// done comes once: with the call that has its results and null, or with what went wrong, which the Console has too. When this component goes, it comes with an error. While the call stands in the middle of its work, nothing else enters the module.</summary>
        public void Begin(string function, Action<Execution, Exception> done, params long[] arguments)
        {
            begun.Add(
                new Begun
                {
                    Call = Loaded().Begin(function, arguments),
                    Function = function,
                    Done = done,
                }
            );
        }

        // gone: why no one goes on any more, or null.
        void GoOnBegun(string gone)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            // The function for a frame waits for its turn: then no other one begins in front of it.
            bool isHeld = running != null && running.Steps == 0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Most often the coroutine of a window that has closed.
            held = isHeld && !begun.Exists(x => x.Call.Steps > 0) ? held + Math.Min(Time.unscaledDeltaTime, 0.3f) : 0; // the first frame after an hour asleep has all of it
            if (held > 5)
            {
                held = float.MinValue;
                Warn(
                    FrameFunction
                        + " is not called, because a call that another script began stands in the middle of its work for 5 seconds. Use Begin of this component, which goes on when the object of the script ends"
                );
            }
#endif
            // What a listener begins waits for the next frame. One that destroys this component empties the list.
            for (int count = begun.Count, i = 0; count > 0 && i < begun.Count; count--)
            {
                Begun one = begun[i++];
                Execution call = one.Call;
                Exception error = null;
                try
                {
                    if (gone != null)
                    {
                        error = new InvalidOperationException(gone);
                        // An error when it runs now, and asked the game for this end.
                        call.Stop();
                    }
                    else
                    {
                        double left = TimePerFrame - watch.Elapsed.TotalMilliseconds;
                        if (isHeld && call.Steps == 0 || left < 0 || !GoOn(call, left, true))
                            continue;
                    }
                }
                catch (Exception e) when (gone == null)
                {
                    error = e;
                    Fail("call " + one.Function, e);
                }
                catch (InvalidOperationException) { }
                limits.Fuel = Most;
                // The module may have asked the game to load it anew, or to let it go. Then this one has heard of its end already.
                if (!begun.Remove(one))
                    return;
                i--;
                try
                {
                    one.Done?.Invoke(call, error);
                }
                catch (Exception e)
                {
                    // Often a window that is gone. The other calls and the end of this component do not hang on it.
                    Debug.LogException(e, this);
                }
            }
            limits.Fuel = Most;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        float held;
#endif

        static WasmTrap TooLong(bool isLong)
        {
            return new WasmTrap(
                TrapKind.Limit,
                isLong
                    ? "out of fuel: one call took more than Million Steps For Long Work of the component. Look for an endless loop, and raise the number if there is none."
                    : "out of fuel: one call took more than Million Steps of the component. Look for an endless loop, and raise the number if there is none."
            );
        }

        double TimePerFrame
        {
            get { return MillisecondsPerFrame > 0 ? MillisecondsPerFrame : double.MaxValue; }
        }

        // Whether the call is done, or gone with its module: that may have asked the game to load it anew.
        bool GoOn(Execution call, double milliseconds, bool isLong)
        {
            Store store = Instance.Store;
            long most = limits.Fuel = Steps(isLong ? MillionStepsForLongWork : MillionSteps),
                begin = System.Diagnostics.Stopwatch.GetTimestamp();
            do
            {
                // Some hundredths of a millisecond each, as in RunFor.
                if (call.Run(20000) || Instance?.Store != store)
                    return true;
                if (call.Steps >= most)
                {
                    call.Stop();
                    throw TooLong(isLong);
                }
            } while (
                !call.IsWaiting
                && (System.Diagnostics.Stopwatch.GetTimestamp() - begin)
                    * 1000.0
                    / System.Diagnostics.Stopwatch.Frequency
                    < milliseconds
            );
            return false;
        }
#endif

        Instance Loaded()
        {
            return Instance
                ?? throw new InvalidOperationException(Error ?? ModuleName + " is not loaded yet: use Started");
        }

        static long Steps(float millions)
        {
            return millions < 0 || millions > 9e12f ? long.MaxValue : (long)(millions * 1e6);
        }

        void Start()
        {
            Application.lowMemory += TellMemory;
            if (Error == null && Instance == null && starting == null && away == null
#if !WASM_NO_URL
                && download == null
#endif
            )
                Load();
        }

#if UNITY_EDITOR
        // With "Recompile And Continue Playing" Unity makes all C# objects anew and puts back only what it can save. Also private fields, but for those that say no.
        bool hasLoaded;

        [NonSerialized]
        bool isSame;

        void OnEnable()
        {
            if (hasLoaded && !isSame)
                Warn("the code was compiled while the game played, and the module is gone: press Play again");
            isSame = true;
        }
#endif

        /// <summary>Starts from the front, also after an error: loads the module, asks the server if it is not on the device, and starts it. What runs now ends. The component calls it by itself in its Start, and when the app comes back to the front after a download that failed.</summary>
        public void Load()
        {
#if UNITY_EDITOR
            hasLoaded = isSame = true;
#endif
            End("is loaded anew");
            frame = null;
#if !WASM_NO_PAUSE
            running = null;
#endif
            instance = null;
            failure = null;
            try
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
                Func<Module> read;
                if (Source == WasmSource.Asset)
                {
                    WasmFile asset = Asset;
                    if (asset == null)
                        throw new InvalidOperationException("the component has no file");
#if WASM_BROWSER
                    // A Make can ask for the browser's engine, which is then that of all instances of the module.
                    if (Make != null)
                        read = () => new Module(asset.bytes, !asset.isChecked);
                    else
#endif
                    read = () => asset.Module;
                }
                else
                {
                    string file = Path.Combine(Application.persistentDataPath, Place);
                    read = () => Read(File.ReadAllBytes(file));
                }
                Module module = null;
                Send("load it", () => module = read(), () => Begin(module));
            }
            catch (Exception e)
            {
                LoadFailed(e);
            }
        }

        void LoadFailed(Exception e)
        {
            // The module runs then, and the mistake is in what the game does with it, such as in a script.
            Fail(Instance != null ? "end what the game does in Started" : "load it", e);
        }

        // A module from outside. A key without the part that checks it is an error: to take the module then would be worse than none.
        Module Read(byte[] file)
        {
            int version = Version(file);
            Check(version, file);
            if (version > Highest)
                throw new InvalidOperationException(
                    "it is version " + version + ", and Highest Version is " + HighestVersion
                );
            // Without a key too: a server or a cache on the way may still have the file of before.
            if (Math.Max(version, 0) < LowestVersion)
                throw new InvalidOperationException(
                    version < 0
                        ? "Lowest Version is "
                            + LowestVersion
                            + ", and the file does not say its version: node tools/sign.mjs about NAME VERSION IN.wasm OUT.wasm"
                        : "it is version " + version + ", and Lowest Version is " + LowestVersion
                );
            return new Module(file, true, (long)MemoryMegabytes << 20);
        }

        int Highest
        {
            get { return HighestVersion == 0 ? int.MaxValue : HighestVersion; }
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

        void OnApplicationPause(bool isPaused)
        {
            if (isPaused)
            {
#if !WASM_NO_URL && !WASM_NO_LOADER
                // From here on the player or the phone may end the app, which is no fault of a version on trial.
                if (trial >= 0)
                    Mark(trial, false);
#endif
                isAway = true;
                Tell(GoesAway);
#if !WASM_NO_SERVICES && !WASM_NO_FILES
                SaveFiles(false);
#endif
                return;
            }
            // Unity says this once at the start too.
            if (isAway)
                Tell(ComesBack);
            isAway = false;
#if !WASM_NO_URL
            // The network of a phone is often gone while the app sleeps, and the time limit counts on.
            isBack = download != null;
            if (isBack)
                Waits();
            if (isCut)
                Load();
#endif
        }

#if !WASM_NO_URL
#if !WASM_NO_LOADER
        // Null: the module has no name to be kept under. The validator has seen the file when it came. No folder of its own: the code of .NET that makes one weighs 4 KB.
        Loader Kept()
        {
            return SignedName.Length == 0 ? null : new Loader(Application.persistentDataPath, (name, version, file) =>
                {
                    found = version;
                    return Check(version, file);
                });
        }

        // A version is on trial from its start to the end of its first frame. For that time there is an empty file, its mark. So when the game itself ends in between, the next start finds the mark and does without this version once.
        // The marks that this run of the game made: another component may have the same module on trial now. The only static field that changes, for it is about the process and not about a store.
        static string marks = "";
        int found, // the version that the loader looked at last
            trial = -1,
            failed = -1,
            failedBefore = -1,
            tries;
        byte[] fresh; // came from the server and is kept after the trial

        string MarkOf(int version)
        {
            return Application.persistentDataPath + "/trial-" + version + KeptName();
        }

        // Without room or rights on the device it goes without.
        void Mark(int version, bool isOn)
        {
            try
            {
                if (isOn)
                    File.Create(MarkOf(version)).Dispose();
                else
                    File.Delete(MarkOf(version));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        void Try(Module module, int version)
        {
            trial = version;
            tries++;
            string mark = MarkOf(version);
            bool isMine = marks.Contains(mark);
            // The server may give one that has just failed.
            if (version == failed || version == failedBefore || !isMine && File.Exists(mark))
            {
                Fail("start it", "version " + version + " ended the last time. The next start tries it again");
                EndTrial(false);
                return;
            }
            if (!isMine)
                marks += mark;
            Mark(version, true);
            Begin(module);
        }

        // In one start: the wanted one, the one before, and what the server has when none of these runs. An app that was updated may refuse all that its device has.
        void EndTrial(bool isGood)
        {
            int version = trial;
            byte[] file = fresh;
            if (version < 0)
                return;
            trial = -1;
            fresh = null;
            // It may be below Lowest Version, for it ran until now.
            Module old = isGood || tries > 1 ? null : Kept().Find(KeptName(), 0, version - 1);
            if (old == null)
            {
                Mark(version, false);
                Mark(failed, false);
            }
            if (!isGood)
            {
#if !WASM_NO_PAUSE
                GoOnBegun(Error);
#endif
                instance = null;
                failedBefore = failed;
                failed = version;
                if (old != null)
                {
                    Warn("version " + version + " did not start, so version " + found + " runs");
                    Try(old, found);
                }
                else if (file == null)
                    Ask();
            }
            else if (file != null)
                // No room or no rights on the device: it runs, and the next start loads it again.
                try
                {
                    // After a kept one that did not start, what the server gives is right, also with a lower number.
                    Kept().Keep(KeptName(), version, file, tries > 1 ? version : Highest);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Warn("could not keep it on the device, so the next start loads it again: " + e.Message);
                }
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

        // A network that swallows all, such as that of a hotel, is not worth the time that a large file may take.
        const int SecondsToAnswer = 30;
        double askedAt; // or when the app came back. 0: it was given up
        ulong cameBefore;
        bool isCut, // the last download failed
            isBack; // the app came back to the front while it ran

        // Counts for itself: Update of the component does not come while its object is off.
        internal sealed class Receiver : UnityEngine.Networking.DownloadHandlerScript
        {
            public long Most;
            readonly MemoryStream file = new MemoryStream();

            public bool IsFull
            {
                get { return file.Length > Most; }
            }

            public bool IsEmpty
            {
                get { return file.Length == 0; }
            }

            // What came since the last time.
            public byte[] Take()
            {
                byte[] r = file.ToArray();
                file.SetLength(0);
                return r;
            }

            // False ends the download.
            protected override bool ReceiveData(byte[] data, int length)
            {
                file.Write(data, 0, length);
                return !IsFull;
            }

            protected override byte[] GetData()
            {
                return file.ToArray();
            }
        }

        // With a callback and not as a coroutine: with that, the stripping level Minimal keeps 23 KB of all kinds of lists of .NET.
        void Download()
        {
#if !WASM_NO_LOADER
            if (SignedName.Length > 0)
            {
                Loader from = Kept();
                string name = KeptName();
                Module kept = null;
                Send("load it", () => kept = from.Find(name, LowestVersion, Highest), () => Found(kept));
            }
            else
#endif
                Ask();
        }

#if !WASM_NO_LOADER
        void Found(Module kept)
        {
            if (kept == null)
            {
                Ask();
                return;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log(
                "WebAssembly: "
                    + ModuleName
                    + ": takes version "
                    + found
                    + ", which this device kept, and does not ask the server. A higher Lowest Version makes it ask",
                this
            );
#endif
            Try(kept, found);
        }
#endif

        // From now on the next byte has its time.
        void Waits()
        {
            askedAt = Time.realtimeSinceStartupAsDouble;
            cameBefore = download.downloadedBytes;
        }

        void Ask()
        {
            isCut = isBack = false;
            var file = new Receiver { Most = (long)(MaxDownloadMegabytes * 1e6f) };
            var request = download = new UnityEngine.Networking.UnityWebRequest(Place, "GET", file, null);
            request.timeout = TimeoutSeconds;
            Waits();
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
                    Came(request, file);
            };
        }

        // The answer of the server. Not inside of the using above, where clang makes more code of it.
        void Came(UnityEngine.Networking.UnityWebRequest request, Receiver file)
        {
            if (download != request)
                return; // the object is gone, or another one runs
            download = null;
            if (file.IsFull)
            {
                Fail(
                    "load it",
                    "it has more than " + MaxDownloadMegabytes + " MB, the most that this component downloads: " + Place
                );
                return;
            }
            if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                isCut = true;
                if (isBack)
                    Ask();
                else
                    Fail(
                        "load it",
                        (askedAt == 0 ? "nothing came in " + SecondsToAnswer + " seconds" : request.error)
                            + ": "
                            + Place
                    );
                return;
            }
            Module module = null;
            byte[] bytes = file.data;
            Send("load it from " + Place, () => module = Read(bytes), () => Came(module, bytes));
        }

        void Came(Module module, byte[] bytes)
        {
#if !WASM_NO_LOADER
            if (SignedName.Length > 0)
            {
                fresh = bytes;
                Try(module, Math.Max(Version(bytes), 0));
                return;
            }
#endif
            Begin(module);
        }
#endif

        void OnDestroy()
        {
            Application.lowMemory -= TellMemory;
            End("is gone");
        }

        void End(string why)
        {
            Tell(Ends);
            away = null;
            Starting one = starting;
            starting = null;
#if !WASM_NO_PAUSE
            try
            {
                one?.Call?.Stop();
            }
            // It runs now, and asked the game for this end.
            catch (InvalidOperationException) { }
            GoOnBegun(ModuleName + " " + why);
#endif
#if !WASM_NO_SERVICES && !WASM_NO_FILES
            SaveFiles(true);
#endif
#if !WASM_NO_SERVICES && !WASM_NO_HTTP && !WASM_NO_PAUSE && !WASM_NO_URL
            Http.Clear();
#endif
#if !WASM_NO_SERVICES && WASM_SOCKETS && !UNITY_WEBGL
            Sockets.Clear();
#endif
#if !WASM_NO_URL
            var request = download;
            download = null;
            request?.Abort();
            isCut = isBack = false;
#if !WASM_NO_LOADER
            // In the middle of a trial, such as with its scene. That says nothing about the version.
            if (trial >= 0)
                Mark(trial, false);
            trial = failed = failedBefore = -1;
            tries = 0;
            fresh = null;
#endif
#endif
        }

        internal Store NewStore()
        {
            return new Store(limits);
        }

        // What another thread does now, and what comes after it.
        sealed class Sent
        {
            public string Doing;
            public Action Work,
                Then;
            public Exception Error;
            public volatile bool IsDone;
        }

        Sent away;

        // Work asks Unity for nothing.
        void Send(string doing, Action work, Action then)
        {
            var one = away = new Sent
            {
                Doing = doing,
                Work = work,
                Then = then,
            };
#if !UNITY_WEBGL || UNITY_EDITOR
            if (StartMillisecondsPerFrame > 0)
            {
                System.Threading.ThreadPool.QueueUserWorkItem(Do, one);
                return;
            }
#endif
            Do(one);
            Receive();
        }

        static void Do(object of)
        {
            var one = (Sent)of;
            try
            {
                one.Work();
            }
            catch (Exception e)
            {
                one.Error = e;
            }
            one.IsDone = true;
        }

        void Receive()
        {
            Sent one = away;
            away = null;
            if (one.Error != null)
                Fail(one.Doing, one.Error);
            else
                one.Then();
        }

        // A module on the way to its first frame.
        sealed class Starting
        {
            public Module Module;
            public string Doing = "start it";
            public Store Store;
            public Instance Made;
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
            public bool IsReady; // Ahead has done what it can
#endif
            public bool IsInitialized,
                HasStarted, // Starts is done
                Rests; // until the next frame, for Unity calls Start and Update in the same one
#if !WASM_NO_PAUSE
            public Execution Call;
#endif
        }

        Starting starting;

        void Begin(Module module)
        {
#if !WASM_NO_TRACES
            module.Name = ModuleName;
#endif
            starting = new Starting { Module = module };
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
            IsKept = false;
            Keep = null;
#endif
            GoOnStart();
        }

        void GoOnStart()
        {
            Starting one = starting;
            try
            {
                if (!Launch(one))
                    return;
            }
            // Another one is there, or none is wanted.
            catch (Exception) when (starting != one)
            {
                return;
            }
            catch (Exception e)
            {
                starting = null;
                Refuse(one.Module, one.Doing, e);
                return;
            }
            starting = null;
            TellStarted(started);
        }

        void Refuse(Module module, string doing, Exception e)
        {
            Fail(doing, e);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (e is WasmTrap && e.Message.Contains("ExportNames"))
            {
                string names = string.Join(", ", module.ExportNames);
                Warn("it exports " + (names.Length > 500 ? names.Substring(0, 500) + " ..." : names));
            }
#if !WASM_NO_WASI || !WASM_NO_SERVICES
            // The library of its language has said "No such file or directory", also of a file that it wanted to make.
            if (
                Make == null
#if !WASM_NO_SERVICES && !WASM_NO_FILES
                && services.Files == null
#endif
                && e is WasmTrap { Kind: TrapKind.Exit }
                && (
                    Array.IndexOf(module.ImportNames, "path_open") >= 0
                    || Array.IndexOf(module.ImportNames, "app") >= 0 && Array.IndexOf(module.ImportNames, "open") >= 0
                )
            )
                Warn(
                    "did it want a file? It has no file system. settings.md of the package, Files of a program, says how to give it one"
                );
#endif
#endif
#if !WASM_NO_URL && !WASM_NO_LOADER
            EndTrial(false);
#endif
        }

        // What GoOnStart does, and whether it is done. Not inside of its try, where clang makes more code of it.
        bool Launch(Starting one)
        {
            if (one.Store == null)
                Prepare(one);
            Module module = one.Module;
            if (one.Made == null)
            {
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
                if (Ahead != null && StartMillisecondsPerFrame > 0 && !one.IsReady)
                {
                    one.IsReady = true;
                    Send(one.Doing, Ahead(module, Imports, one.Store), GoOnStart);
                    // In WebGL all of it is done by now.
                    return false;
                }
#endif
                one.Made = Make != null ? Make(module, Imports, one.Store) : new Instance(module, Imports, one.Store);
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
                one.HasStarted = IsKept;
#endif
                // That was enough for this frame: it makes the memory of the module.
                if (StartMillisecondsPerFrame > 0)
                {
                    one.Rests = true;
                    return false;
                }
            }
            Instance made = one.Made;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            if (!one.IsInitialized)
            {
                if (Make == null && made.Export("_initialize") is Function f && !Goes(one, f, watch))
                    return false;
                one.IsInitialized = true;
            }
            if (!one.HasStarted)
            {
                if (
                    StartStep != null
                    && !StartStep(made, StartMillisecondsPerFrame > 0 ? Left(watch) : double.MaxValue)
                )
                    return false;
                one.HasStarted = true;
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
                Keep?.Invoke(made);
#endif
            }
            if (StartFunction.Length > 0)
            {
                one.Doing = "call " + StartFunction;
                Function f = made.Function(StartFunction);
                if (f.Signature[0] != ':')
                    throw new InvalidOperationException(
                        "it has the signature " + f.Signature + ". A start function takes nothing"
                    );
                try
                {
                    if (!Goes(one, f, watch))
                        return false;
                }
                catch (WasmTrap e) when (e.Kind == TrapKind.Exit && e.Code == 0) { }
#if !WASM_NO_WASI || !WASM_NO_SERVICES
                if (line.Length > 0)
                    EndLine(1);
#endif
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            else if (Make == null && started == null && FrameFunction != "_start" && made.Export("_start") is Function)
                Warn("it is a program with a main, and nothing starts it. Write _start into Start Function");
#endif
            // It asked the game to load it anew, or to let it go.
            if (starting != one)
                return false;
            if (FrameFunction.Length > 0)
            {
                one.Doing = "call " + FrameFunction;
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
            instance = made;
            errorBefore = failure;
#if UNITY_EDITOR
            called = FrameFunction;
#endif
            return true;
        }

        double Left(System.Diagnostics.Stopwatch watch)
        {
            return Math.Max(0, StartMillisecondsPerFrame - watch.Elapsed.TotalMilliseconds);
        }

        // A function of the start, and whether it is done.
        bool Goes(Starting one, Function f, System.Diagnostics.Stopwatch watch)
        {
#if !WASM_NO_PAUSE
            if (StartMillisecondsPerFrame > 0)
            {
                one.Call = one.Call ?? f.Begin();
                limits.Fuel = Most;
                if (!one.Call.RunFor(Left(watch)))
                {
                    if (one.Call.Steps < Most)
                        return false;
                    one.Call.Stop();
                    throw TooLong(true);
                }
                one.Call = null;
                return true;
            }
#endif
            f.Call();
            return true;
        }

        // The store of a module that starts, and what the module may use.
        void Prepare(Starting next)
        {
            Module module = next.Module;
            limits.Fuel = Most;
            limits.Bytes = (long)MemoryMegabytes << 20;
            limits.Depth = Depth;
            limits.Registers = Registers;
            Store store = NewStore();
#if !WASM_NO_WASI
            new Wasi { Arguments = new[] { ModuleName }, Write = Print }.AddTo(Imports, module);
#endif
#if !WASM_NO_SERVICES
            services.Arguments = new[] { ModuleName };
#if !WASM_NO_FILES
            GiveFolder(module);
#endif
#if !WASM_NO_HTTP && !WASM_NO_PAUSE && !WASM_NO_URL
            Http.Clear();
            HttpRules.Hosts = Servers;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // The Inspector makes an empty line whenever somebody adds one.
            foreach (string one in Servers)
                if (!HttpRules.IsServer(one))
                {
                    Warn(
                        "a line of Servers is no server and allows nothing: \""
                            + one
                            + "\". Write api.example.com, or api.example.com:8443, or * for any"
                    );
                    break;
                }
#endif
            Http.Refused = Refuse;
            // Before Started, where a game gives it a key. A module that comes another way, with Make, gets it at its first request.
            foreach (string one in next.Module.ImportNames)
                if (one == "http")
                    Net();
#endif
#if WASM_SOCKETS && !UNITY_WEBGL
            Sockets.Clear();
            Sockets.Hosts = Servers;
            Sockets.Refused = Refuse;
#endif
#endif
#if !WASM_NO_STACKS
            // For a plugin that brings tasks. A game that is out cannot be told later that a module wants them.
            new Stacks(store).AddTo(Imports);
#endif
#if !WASM_NO_JOIN
            // For a language of a later day that translates its programs on the phone. A new one for each store: it forgets what the last one joined.
            if (Joins)
                new Joiner { Imports = Imports }.AddTo(Imports);
#endif
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            Lowered.AddTo(Imports);
#endif
            next.Store = store;
        }

#if UNITY_EDITOR
        string called; // the Frame Function that this module began with
#endif

        void Update()
        {
#if UNITY_EDITOR
            // Once, and not for each letter that somebody writes there.
            if (called != null && Instance != null && called != FrameFunction)
            {
                called = null;
                Warn("Frame Function has changed and counts from the next Load(), or press Play again");
            }
#endif
#if !WASM_NO_WASI || !WASM_NO_SERVICES
            EndFrame();
#endif
#if !WASM_NO_SERVICES && !WASM_NO_HTTP && !WASM_NO_PAUSE && !WASM_NO_URL
            Http.Update();
#endif
#if !WASM_NO_SERVICES && WASM_SOCKETS && !UNITY_WEBGL
            Sockets.Update();
#endif
#if !WASM_NO_URL && (!UNITY_WEBGL || UNITY_EDITOR)
            // Not in WebGL, where nobody has tried when the first byte is told.
            if (
                download != null
                && download.downloadedBytes == cameBefore
                && TimeoutSeconds > 0
                && askedAt > 0
                && Time.realtimeSinceStartupAsDouble > askedAt + SecondsToAnswer
            )
            {
                askedAt = 0;
                download.Abort();
            }
#endif
            // Somebody may have written another number.
            isTelling = false;
            limits.Fuel = Most;
            if (away != null || starting != null)
                GoOnLoad();
            if (untold != 0)
                Tell(untold);
            if (frame != null)
                CallFrame();
#if !WASM_NO_URL && !WASM_NO_LOADER
            else if (Instance != null)
                EndTrial(true);
#endif
#if !WASM_NO_PAUSE
            if (begun.Count > 0 || running != null)
                GoOnBegun(null);
#endif
        }

        void GoOnLoad()
        {
            try
            {
                if (away == null && !starting.Rests)
                    GoOnStart();
                else if (away != null && away.IsDone)
                    Receive();
            }
            catch (Exception e)
            {
                LoadFailed(e);
            }
            if (starting != null)
                starting.Rests = false;
        }

        void CallFrame()
        {
            // When its function has the game load another one, what comes behind that is not about the other one.
            Instance now = Instance;
            try
            {
#if !WASM_NO_PAUSE
                passed += Time.deltaTime;
                if (running == null)
                {
                    SetSeconds();
                    running = frame.Begin(frameArguments);
                    passed = 0;
                }
                // The rest of a long call goes on in the next frame.
                GoOnFrame(TimePerFrame);
#else
                passed = Time.deltaTime;
                SetSeconds();
                frame.Call(frameArguments);
#endif
#if !WASM_NO_URL && !WASM_NO_LOADER
#if !WASM_NO_PAUSE
                if (running == null)
#endif
                    if (Instance == now)
                        EndTrial(true);
#endif
            }
            catch (Exception e) when (Instance == now)
            {
                EndFrames(e);
            }
        }

#if !WASM_NO_PAUSE
        void GoOnFrame(double milliseconds)
        {
            Execution one = running;
            // A function of the game that it calls may use Call.
            running = null;
            if (!GoOn(one, milliseconds, false))
                running = one;
        }
#endif

        // A long call for a frame can stand in the middle of its work, so it ends first.
        void FinishFrame(double milliseconds)
        {
#if !WASM_NO_PAUSE
            if (running != null && !running.IsWaiting && !Instance.Store.AnyOrder)
                try
                {
                    GoOnFrame(milliseconds);
                }
                catch (Exception e)
                {
                    EndFrames(e);
                }
#endif
        }

        // What happens to the app, as docs/doors.md has it for all plugins. The numbers stay for the life of an app, and a new one comes behind them.
        const int GoesAway = 1,
            ComesBack = 2,
            MemoryIsShort = 3,
            Ends = 4;

        // Half a second on a cheap phone. The system gives an app that it puts to sleep a few.
        const long StepsToTell = 20000000;

        bool isAway;
        int untold; // ComesBack or MemoryIsShort, which wait until no call stands in the middle of its work
        string errorBefore; // that of a version that did not start, whose place this one took

        // The function of the module that hears it, or null: most have none. In a component no name has a _.
        // After an error of its own a module is not asked any more, for nobody knows what it would save. And one that runs now asked the game for its own end.
        Function Hears()
        {
            Instance to = Instance;
            return
                to != null
                && ReferenceEquals(Error, errorBefore)
                && !to.Store.IsBusy
                && (to.Export("app_event") ?? to.Export("app-event")) is Function f
                && f.Signature == "i:"
                ? f
                : null;
        }

        void Tell(int what)
        {
            untold = 0;
            Function f = Hears();
            // Later is too late for these two.
            bool isNow = what == GoesAway || what == Ends;
            if (f != null && isNow)
            {
                FinishFrame(100);
                f = Hears();
            }
            if (f == null)
                return;
#if !WASM_NO_PAUSE
            // A call stands in the middle, such as one of Begin: it may stand in its malloc.
            if (f.Begin(what).IsWaiting)
            {
                if (!isNow)
                    untold = what;
                return;
            }
#endif
            // A game that calls the instance itself has the limit of before.
            long had = limits.Fuel;
            limits.Fuel = Math.Min(Steps(MillionSteps), StepsToTell);
            try
            {
                f.Call(what);
            }
            catch (Exception e)
            {
                Fail("call app_event, which is not called any more", e);
            }
            limits.Fuel = had;
        }

        void TellMemory()
        {
            // That it is back counts more.
            if (untold != ComesBack)
                Tell(MemoryIsShort);
        }

        void EndFrames(Exception e)
        {
            frame = null;
#if !WASM_NO_PAUSE
            running = null;
#endif
            Fail("call " + FrameFunction + ", which is not called any more", e);
#if !WASM_NO_URL && !WASM_NO_LOADER
            EndTrial(false);
#endif
        }

        void SetSeconds()
        {
            seconds[0] = isDouble ? Bits.Of((double)passed) : Bits.Of(passed);
        }

        void Fail(string doing, Exception e)
        {
            // Of the engine only the message says something; of the game's own functions the place too.
            string why;
            if (e is WasmTrap trap)
            {
                why = trap.Kind + ": " + trap.Message;
                if (trap.Kind == TrapKind.Exit)
                    why += " with " + trap.Code;
                else
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    why += Hint(trap.Message);
#endif
#if !WASM_NO_TRACES
                    if (trap.Calls != "")
                        why += "\n" + trap.Calls.TrimEnd('\n');
#endif
                }
            }
#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
            // The calls in the script say more than those in C#.
            else if (e is ScriptError script)
                why = script.Message + "\n" + script.Calls.TrimEnd('\n');
#endif
            else
                why =
                    e is IOException || e is InvalidOperationException || e is NotSupportedException
                        ? e.Message
                        : e.ToString();
            Fail(doing, why);
        }

        void Fail(string doing, string why)
        {
#if !WASM_NO_WASI || !WASM_NO_SERVICES
            // The last words of a program that broke often have no end of a line.
            if (line.Length > 0)
                EndLine(1);
#endif
            failure = "WebAssembly: " + ModuleName + ": could not " + doing;
            failure += ": " + why;
            Debug.LogError(Error, this);
        }

        void Warn(string text)
        {
            Debug.LogWarning("WebAssembly: " + ModuleName + ": " + text, this);
        }

#if !WASM_NO_SERVICES && (!WASM_NO_HTTP && !WASM_NO_PAUSE && !WASM_NO_URL || WASM_SOCKETS && !UNITY_WEBGL)
        void Refuse(string why)
        {
            if (HasLine(why.Length))
                Warn("the module may not send this: " + Listed(why));
        }

        // Where the list stands that a server is not on.
        static string Listed(string why)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (why.StartsWith("the server ", StringComparison.Ordinal))
                why +=
                    ". Servers of the component does not have it: write its name there, or "
                    + (why.Contains(" http://") ? "http://* for any without TLS" : "* for any");
#endif
            return why;
        }
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>What the message cannot know: the tick of the page Project Settings > WebAssembly, or the field of the component.</summary>
        internal static string Hint(string message)
        {
#if WASM_NO_LOWERED || WASM_NO_PIECES
            if (message.StartsWith("unknown import: lower.", StringComparison.Ordinal))
                return ". tools/lower translated it: it needs the tick \"Translated modules\" in Project Settings > WebAssembly";
#endif
#if WASM_NO_WASI
            if (message.StartsWith("unknown import: wasi_snapshot_preview1", StringComparison.Ordinal))
                return ". plugins/languages/alone of the repository puts it into the program, or Project Settings > WebAssembly has the tick \"WASI\"";
#endif
            if (message.Contains("WASM_NO_"))
                return ". Project Settings > WebAssembly has a tick for each part";
            if (message.StartsWith("unknown import: guest", StringComparison.Ordinal))
#if WASM_GUESTS
                return ". Call AddTo in Awake: the module starts in Start";
#else
                return ". It wants a class of the game: Project Settings > WebAssembly has the tick \"One class for all guests\"";
#endif
            if (message.StartsWith("unknown import: ", StringComparison.Ordinal))
                return ", in Awake: the module starts in Start. Or is the module for a newer version of the game?";
            if (message.StartsWith("incompatible import", StringComparison.Ordinal))
                return ". Is the module for another version of the game?";
            if (message.Contains("ComponentFile"))
#if WASM_COMPONENTS
                return ". This field takes modules: start a component in C#, with new ComponentFile(file.Bytes)";
#else
                return ". Project Settings > WebAssembly has the tick \"Component Model\", or make a module of it when you publish it: docs/publish-component.md";
#endif
            if (message.Contains("Limits.Fuel"))
                return " At the start and for Begin that is Million Steps For Long Work";
            if (message == "call stack exhausted")
                return ". Look for a function that calls itself without an end. If there is none, raise Depth and Registers of the component";
            if (message.Contains("Limits.Bytes"))
                return ". Limits.Bytes is Memory Megabytes of the component";
            return "";
        }
#endif

#if !WASM_NO_WASI || !WASM_NO_SERVICES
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
            if (HasLine(line.Length))
                if (stream == 2)
                    Debug.LogWarning(ModuleName + ": " + line.ToString(), this);
                else
                    Debug.Log(ModuleName + ": " + line.ToString(), this);
            line.Length = 0;
        }

        // Whether this frame has room for one more. Unity writes each line with its stack into a file, and a module can make a million of them in a frame.
        bool HasLine(int length)
        {
            if (lines >= LinesPerFrame)
            {
                more++;
                return false;
            }
            lines += 1 + length / 200;
            return true;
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
