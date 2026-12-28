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
            WasSaved = false;
            NotSaved = null;
            Instance instance = null;
            try
            {
                TwoPlaces.Find(path, (found, mark, state) =>
                {
                    if (found != version)
                        return false;
                    Instance.State had;
                    try
                    {
                        instance = Instance.Continue(state, module, imports, store(), out had);
                    }
                    // The second: another call of the store waits, or the module shares something with others today, and no state is possible.
                    catch (Exception e) when (e is WasmTrap || e is InvalidOperationException)
                    {
                        return false;
                    }
                    try
                    {
                        again?.Invoke(instance);
                        return true;
                    }
                    catch (WasmTrap)
                    {
                        instance.Leave(had);
                        instance = null;
                        return false;
                    }
                });
            }
            // The device has no memory to read the file. While again runs there is an instance, and an exception of the game passes to it.
            catch (OutOfMemoryException) when (instance == null) { }
            if (WasSaved = instance != null)
                return instance;
            instance = new Instance(module, imports, store());
            first(instance);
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
            return instance;
        }
    }
}
#endif
