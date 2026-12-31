// Runs plugins/components/join: a component from a server becomes one ordinary module on the device, so that a game can run it without the define WASM_COMPONENTS.
#if !WASM_NO_PAUSE && !WASM_NO_STACKS && !WASM_NO_LOADER
using System;
using System.Diagnostics;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Converted
{
    /// <summary>Makes a module of a component and the plugins that it needs. The next start takes the module that is there: see <see cref="Find"/>.</summary>
    public sealed class ComponentConverter
    {
        readonly byte[] tool;
        readonly byte[][] files;
        Instance one;
        Execution join;
        long steps;

        /// <summary>The module, when <see cref="Run"/> said that it is done. Give it to <see cref="Keep"/>, or to the constructor of <see cref="ComponentModule"/>, which checks it.</summary>
        public byte[] Result { get; private set; }

        /// <summary>The most steps for one component. The constructor sets it by the size of the files: real ones take 10 to 90 for each byte, and may take 500.</summary>
        public long MaxSteps = 20000000;

        /// <summary>For a game that knows the functions of the component and their types when it is built: the module looks like one that never was a component, and <see cref="ComponentInstance"/> does not take it. Use <see cref="Result"/> then.</summary>
        public bool IsKnown;

        /// <param name="tool">plugins/components/join/build.sh makes it.</param>
        /// <param name="files">The component, then the plugins that it may use, such as the one for WASI 0.2.</param>
        public ComponentConverter(byte[] tool, params byte[][] files)
        {
            this.tool = tool;
            this.files = files;
            foreach (byte[] file in files)
                MaxSteps += 500L * file.Length;
        }

        /// <summary>Goes on for about so many milliseconds, and says whether it is done.</summary>
        /// <exception cref="WasmTrap">The component is damaged, or needs what the tool does not know. The message says which.</exception>
        public bool Run(double milliseconds)
        {
            try
            {
                if (one == null)
                {
                    one = new Instance(new Module(tool), null, new Store(new Limits { Bytes = 512 << 20 }));
                    foreach (byte[] file in files)
                    {
                        int at = (int)one.Function("room").Call(file.Length);
                        one.Memory.Write(at, file);
                        one.Function("add").Call(at, file.Length);
                    }
                    join = one.Function("join").Begin(IsKnown ? 1 : 0);
                }
                if (Result != null)
                    return true;
                const int slice = 20000;
                var watch = Stopwatch.StartNew();
                while (!join.Run(slice))
                {
                    if ((steps += slice) > MaxSteps)
                        throw new WasmTrap(TrapKind.Limit, "the component takes too long to become a module");
                    if (watch.Elapsed.TotalMilliseconds >= milliseconds)
                        return false;
                }
                byte[] made = Two((int)join.Result).ToArray();
                // At its end, in a section that no engine reads, stands what it was made of.
                Result = new byte[made.Length + 16];
                made.CopyTo(Result, 0);
                new byte[] { 0, 14, 5, (byte)'m', (byte)'a', (byte)'d', (byte)'e', (byte)' ' }.CopyTo(
                    Result,
                    made.Length
                );
                BitConverter.GetBytes(Mark(tool, files)).CopyTo(Result, made.Length + 8);
                one = null;
                return true;
            }
            catch (WasmTrap e) when (one != null && e.Kind == TrapKind.Trap)
            {
                string why = System.Text.Encoding.UTF8.GetString(Two((int)one.Function("said").Call()));
                if (why.Length == 0)
                    throw;
                throw new WasmTrap(TrapKind.Unlinkable, "the component cannot become a module: " + why, e);
            }
        }

        // A place and a length that stand in the memory of the tool.
        ReadOnlySpan<byte> Two(int at)
        {
            return one.Memory.Read(one.Memory.ReadInt(at), one.Memory.ReadInt(at + 4));
        }

        // Of all that goes in, so that another component, plugin or tool makes a new module.
        static long Mark(byte[] tool, byte[][] files)
        {
            ulong h = 14695981039346656037;
            for (int i = -1; i < files.Length; i++)
            {
                byte[] all = i < 0 ? tool : files[i];
                foreach (byte b in all)
                    h = (h ^ b) * 1099511628211;
                h = (h ^ (ulong)all.Length) * 1099511628211;
            }
            return (long)h;
        }

        /// <summary>Checks the module and keeps it on the device for the next start, in the place of the one before with this name.</summary>
        public ComponentModule Keep(string folder, string name)
        {
            return new ComponentModule(new Loader(folder, null).Keep(name, 0, Result));
        }

        /// <summary>The module that was made of just these files, or null.</summary>
        public static ComponentModule Find(string folder, string name, byte[] tool, params byte[][] files)
        {
            long mark = Mark(tool, files);
            byte[] kept = null;
            var loader = new Loader(folder, (one, version, file) =>
            {
                kept = file;
                return file.Length > 16 && BitConverter.ToInt64(file, file.Length - 8) == mark;
            });
            Module module = loader.Find(name);
            return module == null ? null : new ComponentModule(module);
        }
    }
}
#endif
