#if !WASM_NO_BEHAVIOUR
using System;
using UnityEngine;

namespace WasmCore
{
    /// <summary>
    /// For a <see cref="WasmBehaviour"/> on the same object whose module has much to do at its start, such as a script engine with a library of the game: the first start does it and saves the state on the device,
    /// and the next ones go on from there. A file that is damaged, or of another module or version, is not used and is written again.
    /// Without the tick Saved starts each start is a first one.
    /// </summary>
    [AddComponentMenu("Scripts/WebAssembly Saved Start")]
    [RequireComponent(typeof(WasmBehaviour))]
    public sealed class WasmSavedStart : MonoBehaviour
    {
        [Tooltip(
            "The name of the file. Empty: the name of the module. Two components that do something else at the first start need two names"
        )]
        public string FileName = "";

        [Tooltip(
            "Raise it when what the first start does has changed, such as a library or the functions of the game. A changed module needs no new number"
        )]
        public int Version = 1;

        [Tooltip("Functions of the module to call at the first start, after _initialize")]
        public string[] Functions = new string[0];

        /// <summary>What else to do at the first start, such as to load a library. Set it before the first frame of this component. What belongs to every start, such as the time or random numbers, comes in <see cref="WasmBehaviour.Started"/>.</summary>
        public Action<Instance> First;

        /// <summary>What looks at a module that goes on from the file, before anybody else has it. For scripts: ScriptHost.Use. A <see cref="WasmTrap"/> of it says that the state is of no use, and the module starts from its beginning.</summary>
        public Action<Instance> Again;

        /// <summary>Whether the module went on from the file.</summary>
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        public bool WasSaved { get; private set; }
#else
        public bool WasSaved
        {
            get { return false; }
        }
#endif

        void Awake()
        {
            var behaviour = GetComponent<WasmBehaviour>();
            behaviour.Make = Make;
#if (WASM_NO_SNAPSHOTS || WASM_NO_SAVED_START) && (UNITY_EDITOR || DEVELOPMENT_BUILD)
            Debug.LogWarning(
                "WebAssembly: "
                    + behaviour.ModuleName
                    + ": saved starts are not in this game, so it begins from the front each time. Project Settings > WebAssembly has the tick \"Saved starts\"",
                this
            );
#endif
        }

        Instance Make(Module module, Imports imports, Store store)
        {
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
            var behaviour = GetComponent<WasmBehaviour>();
            // The device may delete what is there when it needs room, and no backup has it. No folder of its own: the code of .NET that makes one weighs 4 KB.
            var saved = new SavedStart(
                Application.temporaryCachePath
                    + "/wasm-"
                    + (FileName.Length > 0 ? FileName : behaviour.ModuleName)
                    // Unity copies no delegate, so a copy of a template has no First. Its start is another one, and has a file of its own.
                    + (First != null ? ".first" : ".state"),
                Version
            );
            Instance instance = saved.Start(
                module,
                imports,
                () =>
                {
                    Store s = store ?? behaviour.NewStore();
                    store = null;
                    return s;
                },
                Begin,
                Again
            );
            WasSaved = saved.WasSaved;
            if (saved.NotSaved != null)
                Debug.LogWarning(
                    "WebAssembly: "
                        + behaviour.ModuleName
                        + ": could not save its start, so the next one takes as long: "
                        + saved.NotSaved.Message,
                    this
                );
#else
            var instance = new Instance(module, imports, store);
            Begin(instance);
#endif
            return instance;
        }

        void Begin(Instance instance)
        {
            if (instance.Export("_initialize") is Function)
                instance.Call("_initialize");
            foreach (string name in Functions)
                instance.Call(name);
            First?.Invoke(instance);
        }
    }
}
#endif
