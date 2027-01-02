#if !WASM_NO_LOADER
using System;

namespace PocketWasm
{
    /// <summary>Whether a game takes a file. It gets the name and the version that the game asked for, and the bytes. Instead of false it may throw a <see cref="WasmTrap"/> that says why not.</summary>
    public delegate bool FileCheck(string name, int version, byte[] file);

    /// <summary>Keeps downloaded modules in a folder. It does not download, because each game has its own way to do that. The two newest good files of a name stay: when the last one does not start, the one before is still there.</summary>
    public sealed class Loader
    {
        readonly string folder;
        readonly FileCheck check;

        /// <summary>Whether the validator checks a module that the game took. It does so once: a file that <see cref="Keep"/> checked is only compared with its sum by <see cref="Find"/>, and whoever can write into the folder can say so of another file, which a check with a signature finds. False: not at all, for modules that the machine that built them has checked.</summary>
        public bool Validate = true;

        /// <param name="folder">Where the files are, such as Application.persistentDataPath. It has to be there.</param>
        /// <param name="check">Says which files the game takes, each time that one is read. <c>Signature.Of(key)</c> is one. Null: every file, for modules that come over HTTPS from a server that you trust.</param>
        public Loader(string folder, FileCheck check)
        {
            Fail.IfNull(folder, nameof(folder));
            this.folder = folder;
            this.check = check;
        }

        string Path(string name)
        {
            foreach (char c in name)
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-'))
                    Fail.Argument("a name has small letters, digits and -");
            // Windows takes con.0 for the keyboard, whatever the folder is.
            if (
                " con prn aux nul ".Contains(" " + name + " ")
                || name.Length == 4
                    && (
                        name.StartsWith("com", StringComparison.Ordinal)
                        || name.StartsWith("lpt", StringComparison.Ordinal)
                    )
                    && char.IsDigit(name[3])
            )
                Fail.Argument("Windows keeps this name for a device");
            return folder + "/" + name;
        }

        // A sum of the validator's code. tools/forms.py writes it, and nobody has to remember a number.
        const int Validator = 0xF13FBA;

        // The parts that this app has or lacks.
        const int Parts = 0
#if WASM_NO_SIMD
            + 1
#endif
#if WASM_NO_RELAXED_SIMD
            + 2
#endif
#if WASM_NO_EXCEPTIONS
            + 4
#endif
#if WASM_NO_TAIL_CALLS
            + 8
#endif
#if WASM_NO_FUNCTION_REFERENCES
            + 16
#endif
#if WASM_NO_GC
            + 32
#endif
#if WASM_NO_MEMORIES
            + 64
#endif
#if WASM_PROPOSALS
            + 128
#endif
#if WASM_ATOMICS
            + 256
#endif
#if WASM_SWITCHING
            + 512
#endif
        ;

        // The mark of a file that this validator took, in an app with these parts. Another one checks it again: a module that needs a part which is gone would end in the middle of the game.
        internal const int Checked = unchecked((Validator + Parts * 40503) << 8);

        /// <summary>The version and the name that a file says it has, or -1 and null. <c>tools/sign.mjs</c> writes them, with a signature or without. Without one anybody can: see <c>Signature</c>.</summary>
        public static int VersionOf(byte[] file, out string name)
        {
            name = null;
            try
            {
                var r = new Reader(file, Ints.Min(8, file.Length), file.Length);
                while (r.P < file.Length)
                {
                    r.End = file.Length;
                    int id = r.Byte(),
                        end = r.Count() + r.P;
                    // Nobody has looked at the signature yet. A name that goes on behind its section would cost the rest of the file, once for each section.
                    r.End = end;
                    if (id == 0 && r.Name() == "about")
                    {
                        string says = r.Name();
                        int version = r.U();
                        name = says;
                        return version;
                    }
                    r.P = end;
                }
            }
            catch (WasmTrap) { }
            return -1;
        }

        /// <summary>Asks the game about a file and reads the module in it. The module reads its functions out of the array later, so do not change the array.</summary>
        /// <exception cref="WasmTrap">The game does not take it, or it is no module.</exception>
        public Module Read(string name, int version, byte[] file)
        {
            return Read(name, version, file, Validate);
        }

        Module Read(string name, int version, byte[] file, bool validate)
        {
            if (check != null && !check(name, version, file))
                Fail.Malformed("the game does not take this file");
            var module = new Module(file, validate);
#if !WASM_NO_TRACES
            module.Name = name + " " + version;
#endif
            return module;
        }

        /// <summary>The newest module of this name from the folder, or null when there is none, or none from this version on that the game takes. Then download it and give it to <see cref="Keep"/>.
        /// A file that cannot be read now, because another program has it, counts as none.</summary>
        /// <param name="last">The highest version to take. With <c>Find("shop", 3, 3)</c> a team can go back from version 4 to 3.</param>
        public Module Find(string name, int version = 0, int last = int.MaxValue)
        {
            Module module = null;
            TwoPlaces.Find(Path(name), (found, mark, file) =>
            {
                if (found < version || found > last)
                    return false;
                try
                {
                    module = Read(name, found, file, Validate && mark != Checked);
                    return true;
                }
                catch (WasmTrap)
                {
                    return false;
                }
            });
            return module;
        }

        /// <summary>Reads the module in a file that was downloaded and keeps the file for the next start. Call it when the module has started, which you read with <see cref="Read(string, int, byte[])"/>: of the older ones only the newest stays, so two bad versions in a row would push the last good one out. When a newer one is there that the game takes, nothing is written: the slower of two downloads may be the older one. Neither is a file that is there already. Another file under a version that is there takes the place of that one and of the one before, so give each file a version of its own. The module reads its functions out of the array later, so do not change the array.
        /// An exception of the file system, an IOException or UnauthorizedAccessException such as for a full disk, passes to you; then use <see cref="Read"/>.</summary>
        /// <param name="last">As for <see cref="Find"/>: a kept file above it does not count as newer and goes.</param>
        public Module Keep(string name, int version, byte[] file, int last = int.MaxValue)
        {
            Module module = Read(name, version, file);
            int checkedNow = 0;
#if !WASM_NO_VALIDATOR
            if (Validate)
                checkedNow = Checked;
#endif
            TwoPlaces.Write(
                Path(name),
                version,
                checkedNow,
                file,
                (found, mark, old) =>
                {
                    try
                    {
                        return check == null || check(name, found, old);
                    }
                    catch (WasmTrap)
                    {
                        return false;
                    }
                },
                last,
                true
            );
            return module;
        }
    }
}
#endif
