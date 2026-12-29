#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
using System;

namespace WasmCore
{
    /// <summary>For a module that has much to do at its start, such as a script engine with the game's own library: the first start does it and saves the state in a file, and the next ones go on from there.</summary>
    /// <remarks>
    /// A file that is cut off, damaged, of another version or of another module is not used: the module starts from its beginning and saves again. So it does when there is too little room for the state, while another call of the store waits, or when the game gives the module other numbers than on that day.
    /// What is in the file is the memory of the module, so whoever changes it changes what the module does, as somebody does who changes the module. It still cannot leave its memory or its limits.
    /// Take only files that this device wrote, and save no secrets. Random numbers that the module drew before stay the same at each start.
    /// </remarks>
    public sealed class SavedStart
    {
        readonly string path;
        readonly int version;

        /// <summary>Whether the last start went on from the file.</summary>
        public bool WasSaved { get; private set; }

        /// <summary>Why the last start could not save the state, such as for a full disk or because there was no memory to write it, or null. The module runs all the same.</summary>
        public Exception NotSaved { get; private set; }

        /// <param name="path">A folder that is there and a name, without an ending: the file is path.0 or path.1.</param>
        /// <param name="version">Another number starts from the beginning. Raise it when the functions of C# or anything else that the start uses changes; a changed module needs no other number. <see cref="VersionOf"/> makes one of a text.</param>
        public SavedStart(string path, int version)
        {
            Fail.IfNull(path, nameof(path));
            this.path = path;
            this.version = version;
        }

        /// <summary>A version for what the start uses, such as the text of a library: another text is another number, and nobody has to raise one.</summary>
        public static int VersionOf(string text)
        {
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
            return Reader.Sum(bytes, bytes.Length);
        }

        /// <summary>An instance that has started.</summary>
        /// <param name="store">Makes the store for it. It is called twice when a file turns out to be wrong.</param>
        /// <param name="first">What to do at the first start, after the start function of the module: call its functions, load a library. An exception of it passes to you, and nothing is saved.</param>
        /// <param name="again">What to do when the state came from the file. A <see cref="WasmTrap"/> of it says that the state is of no use, and the module starts from its beginning. For scripts: ScriptHost.Use.</param>
        public Instance Start(
            Module module,
            Imports imports,
            Func<Store> store,
            Action<Instance> first,
            Action<Instance> again = null
        )
        {
            Instance instance = Continue(module, imports, store, again);
            if (instance != null)
                return instance;
            instance = new Instance(module, imports, store());
            first(instance);
            Keep(instance);
            return instance;
        }

        // What Prepare has made and with which imports, and what it took from the game.
        Instance ready;
        Imports given;
        Instance.State had;

        /// <summary>Does ahead what <see cref="Start"/> and <see cref="Continue"/> do with the file, which then have next to nothing to do. It can run on another thread, for no function of the module or of the game runs in it. Until it is done nobody else may use this object, the imports and the store. What it has made is for the next start, when that has the same module and the same imports, and goes otherwise.</summary>
        public void Prepare(Module module, Imports imports, Func<Store> store)
        {
            ready = null;
            given = imports;
            Find(module, imports, store, null);
        }

        /// <summary>The first half of <see cref="Start"/>: an instance that goes on from the file, or null when there is none of use. Then start one yourself, also over many frames, and call <see cref="Keep"/> when it is done.</summary>
        public Instance Continue(Module module, Imports imports, Func<Store> store, Action<Instance> again = null)
        {
            WasSaved = false;
            NotSaved = null;
            Instance instance = ready;
            ready = null;
            // Of another module or for other imports it is not what is asked for.
            if (instance == null || instance.Module != module || given != imports)
            {
                Find(module, imports, store, again);
                instance = ready;
                ready = null;
            }
            // One of Prepare that again refuses is not read a second time.
            else if (!Goes(instance, again))
                instance = null;
            had = null;
            WasSaved = instance != null;
            return instance;
        }

        void Find(Module module, Imports imports, Func<Store> store, Action<Instance> again)
        {
            Instance instance = null;
            try
            {
                TwoPlaces.Find(path, (found, mark, state) =>
                {
                    if (found != version)
                        return false;
                    instance = null;
                    try
                    {
                        instance = Instance.Continue(state, module, imports, store(), out had);
                    }
                    // The second: another call of the store waits, or the module shares something with others today, and no state is possible.
                    catch (Exception e) when (e is WasmTrap || e is InvalidOperationException)
                    {
                        return false;
                    }
                    if (!Goes(instance, again))
                    {
                        instance = null;
                        return false;
                    }
                    ready = instance;
                    return true;
                });
            }
            // The device has no memory to read the file. While again runs there is an instance, and an exception of the game passes to it.
            catch (OutOfMemoryException) when (instance == null) { }
        }

        bool Goes(Instance instance, Action<Instance> again)
        {
            try
            {
                again?.Invoke(instance);
                return true;
            }
            catch (WasmTrap)
            {
                instance.Leave(had);
                return false;
            }
        }

        /// <summary>The second half of <see cref="Start"/>: saves the state of an instance that has started, for the next start. <see cref="NotSaved"/> says when it could not.</summary>
        public void Keep(Instance instance)
        {
            Fail.IfNull(instance, nameof(instance));
            NotSaved = null;
            // None of the files there is of use, so whichever goes is no loss.
            try
            {
                TwoPlaces.Write(path, version, 0, instance.Save(), (found, mark, state) => false);
            }
            catch (Exception e)
                when (KeptFile.IsOfFiles(e) || e is InvalidOperationException || e is OutOfMemoryException)
            {
                NotSaved = e;
            }
        }
    }
}
#endif
