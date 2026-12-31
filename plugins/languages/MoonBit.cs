using System;
using System.Text;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Languages
{
    /// <summary>The one function that println of MoonBit wants with its target wasm-gc: spectest.print_char, a character of 16 bits. Its target wasm takes WASI instead.</summary>
    public static class MoonBit
    {
        /// <summary>Gives a module the function.</summary>
        /// <param name="print">Gets each line.</param>
        public static Imports AddTo(Imports imports, Action<string> print)
        {
            var line = new StringBuilder();
            return imports.Add("spectest", "print_char", "i:", c =>
            {
                if (c.Int(0) != '\n' && line.Length < 100000)
                {
                    line.Append((char)c.Int(0));
                    return 0;
                }
                string text = line.ToString();
                line.Clear();
                print(text);
                return 0;
            });
        }
    }
}
