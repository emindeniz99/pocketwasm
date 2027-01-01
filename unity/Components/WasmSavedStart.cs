#if !WASM_NO_BEHAVIOUR
using System;
using UnityEngine;

namespace PocketWasm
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
            "The name of the file. Empty: the name of the module. Two components that do something else at the first start need two names, and so do two modules with the same last part of their address"
        )]
        public string FileName = "";

        [Tooltip(
            "Raise it when what the first start does has changed, such as a library or the functions of the game. A changed module needs no new number"
        )]
        public int Version = 1;

        [Tooltip("Functions of the module to call at the first start, after _initialize")]
        public string[] Functions = new string[0];

        /// <summary>What else to do at the first start, such as to load a library. All in one frame: <see cref="WasmBehaviour.StartStep"/> takes many, and then the state is saved when that is done. Set it before the first frame of this component. What belongs to every start, such as the time or random numbers, comes in <see cref="WasmBehaviour.Started"/>.</summary>
        public Action<Instance> First;

        /// <summary>What looks at a module that goes on from the file, before anybody else has it. For scripts: ScriptHost.StartRestored. A <see cref="WasmTrap"/> of it says that the state is of no use, and the module starts from its beginning.</summary>
        public Action<Instance> Restored;

        /// <summary>Whether the module went on from the file.</summary>
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        public bool WasRestored { get; private set; }
#else
        public bool WasRestored
        {
            get { return false; }
        }
#endif

        void Awake()
        {
            var behaviour = GetComponent<WasmBehaviour>();
            behaviour.Make = Make;
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
            behaviour.Ahead = Ahead;
#endif
#if (WASM_NO_SNAPSHOTS || WASM_NO_SAVED_START) && (UNITY_EDITOR || DEVELOPMENT_BUILD)
            Debug.LogWarning(
                "WebAssembly: "
                    + behaviour.ModuleName
                    + ": saved starts are not in this game, so it begins from the front each time. Project Settings > WebAssembly has the tick \"Saved starts\"",
                this
            );
#endif
        }

#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        SavedStart saved;

        // Set from Ahead to Make: a store that a file of no use has filled goes to nobody else.
        Func<Store> stores;
        Imports ahead;
        Store of; // the store of the load that they are for

        // What can be done on another thread, as an action that asks Unity for nothing. It has imports of its own, for the game may load another module while the thread still looks at them.
        Action Ahead(Module module, Imports imports, Store store)
        {
            Open(store);
            SavedStart one = saved;
            Func<Store> its = stores;
            Imports copy = ahead = new Imports(imports);
            return () => one.Preload(module, copy, its);
        }

        void Open(Store store)
        {
            var behaviour = GetComponent<WasmBehaviour>();
            of = store;
            ahead = null;
            stores = () =>
            {
                Store s = store ?? behaviour.NewStore();
                store = null;
                return s;
            };
            // The device may delete what is there when it needs room, and no backup has it. No folder of its own: the code of .NET that makes one weighs 4 KB.
            saved = new SavedStart(
                Application.temporaryCachePath
                    + "/wasm-"
                    + (FileName.Length > 0 ? FileName : behaviour.ModuleName)
                    // Unity copies no delegate, so a copy of a template has no First. Its start is another one, and has a file of its own.
                    + (First != null || behaviour.StartStep != null ? ".first" : ".state"),
                Version
            );
        }

        void Save(Instance instance)
        {
            saved.Save(instance);
            if (saved.SaveError != null)
                Debug.LogWarning(
                    "WebAssembly: "
                        + GetComponent<WasmBehaviour>().ModuleName
                        + ": could not save its start, so the next one takes as long: "
                        + saved.SaveError.Message,
                    this
                );
        }
#endif

        Instance Make(Module module, Imports imports, Store store)
        {
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
            // Or what is there is of a load that another one took the place of.
            if (stores == null || of != store)
                Open(store);
            Func<Store> its = stores;
            stores = null;
            Instance instance = saved.Restore(module, ahead ?? imports, its, Restored);
            ahead = null;
            var behaviour = GetComponent<WasmBehaviour>();
            behaviour.IsKept = WasRestored = instance != null;
            if (WasRestored)
                return instance;
            instance = new Instance(module, imports, its());
            Begin(instance);
            // What it does over many frames comes first.
            if (behaviour.StartStep == null)
                Save(instance);
            else
                behaviour.Keep = Save;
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
