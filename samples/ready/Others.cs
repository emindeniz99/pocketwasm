using System;
using System.Collections.Generic;
using System.Text;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Samples
{
    /// <summary>One call for each of three more programs, by hand: how it goes with a module that nobody wrote a class for.</summary>
    static class Others
    {
        /// <summary>
        /// Where a pattern is in a text, as bytes of its UTF-8, first the whole and then each group; null when it is not there. 473 KB, onig.wasm of vscode-oniguruma.
        /// .NET has a Regex of its own. This one looks for many patterns at one time and stops at its fuel, whatever pattern a player writes.
        /// </summary>
        public static int[] Find(Module onig, string pattern, string text, Limits limits = null)
        {
            // It tells embind its constants when it starts. One of them is the address of a syntax.
            int syntax = 0;
            Imports imports = Emscripten
                .AddTo(new Imports { MissingFunctionsTrap = true })
                .Add("env", "_embind_register_constant", "iid:", c =>
                {
                    if (Emscripten.Text(c.Memory, c.Int(0)) == "ONIG_SYNTAX_DEFAULT")
                        syntax = (int)Bits.Double(c.Long(2));
                    return 0;
                });
            var wasm = new Instance(onig, imports, new Store(limits));
            wasm.Call("__wasm_call_ctors");
            Func<byte[], int> put = bytes =>
            {
                int at = (int)wasm.Call("omalloc", Math.Max(1, bytes.Length));
                wasm.Memory.Write(at, bytes);
                return at;
            };
            byte[] p = Encoding.UTF8.GetBytes(pattern),
                t = Encoding.UTF8.GetBytes(text);
            // A list of patterns with one in it: their addresses and their lengths.
            int all = put(new byte[8]);
            wasm.Memory.WriteInt(all, put(p));
            wasm.Memory.WriteInt(all + 4, p.Length);
            // 256: groups without a name count too.
            int scanner = (int)wasm.Call("createOnigScanner", all, all + 4, 1, 256, syntax);
            if (scanner == 0)
                throw new FormatException("a pattern that Oniguruma does not know");
            int found = (int)wasm.Call("findNextOnigScannerMatch", scanner, 1, put(t), t.Length, 0, 0);
            if (found == 0)
                return null;
            var r = new int[wasm.Memory.ReadInt(found + 4) * 2];
            for (int i = 0; i < r.Length; i++)
                r[i] = wasm.Memory.ReadInt(found + 8 + i * 4);
            return r;
        }

        /// <summary>
        /// Lets a box fall for some steps, and gives its height and its angle. 161 KB, Box2D.wasm of box2d-wasm 7.0.0.
        /// Its names are single letters: "names.py Box2D.js" says that Ia is b2World_b2World_1 and so on. No import is called on the way but the one for more memory.
        /// </summary>
        public static float[] Fall(Module box2D, int steps)
        {
            var wasm = new Instance(
                box2D,
                new Imports { MissingFunctionsTrap = true }.Add("a", "c", "i:i", c =>
                    Emscripten.Grow(c.Memory, (uint)c.Int(0)) ? 1 : 0
                ),
                new Store()
            );
            wasm.Call("p");
            Func<float, float, long> vector = (x, y) => wasm.Call("Jc", Bits.Of(x), Bits.Of(y));
            long world = wasm.Call("Ia", vector(0, -10));
            Func<float, float, float, bool, long> box = (y, halfWidth, halfHeight, moves) =>
            {
                long definition = wasm.Call("pe"),
                    shape = wasm.Call("Em");
                // 2: a body that forces move.
                wasm.Call("re", definition, moves ? 2 : 0);
                wasm.Call("te", definition, vector(0, y));
                wasm.Call("Gm", shape, Bits.Of(halfWidth), Bits.Of(halfHeight));
                long body = wasm.Call("Na", world, definition);
                wasm.Call("pd", body, shape, Bits.Of(moves ? 1f : 0f));
                return body;
            };
            box(-10, 50, 10, false);
            long falls = box(4, 1, 1, true);
            for (int i = 0; i < steps; i++)
                wasm.Call("Ra", world, Bits.Of(1f / 60), 8, 3);
            return new[] { Bits.Float(wasm.Call("Wc", wasm.Call("td", falls))), Bits.Float(wasm.Call("ud", falls)) };
        }

        /// <summary>
        /// The pixels of a WebP picture, four bytes each from the top left, which Texture2D.LoadRawTextureData takes for RGBA32 (Unity counts rows from below). 138 KB, webp_dec.wasm of @jsquash/webp.
        /// It makes an object of JavaScript, new ImageData(new Uint8ClampedArray(pixels), width, height), and these few functions take the numbers out of it.
        /// </summary>
        public static byte[] Pixels(Module webp, byte[] file, out int width, out int height, Limits limits = null)
        {
            int decode = 0,
                what = 0,
                w = 0,
                h = 0;
            byte[] pixels = null;
            // names.py says what the letters are. The numbers of all objects are 5: nobody asks which is which.
            var imports = new Imports { MissingFunctionsTrap = true }
                .Add("a", "c", null, c =>
                {
                    // _embind_register_function: the name, three things about its types, and the two numbers that call it.
                    if (Emscripten.Text(c.Memory, c.Int(0)) != "decode")
                        return 0;
                    decode = c.Int(4);
                    what = c.Int(5);
                    return 0;
                })
                .Add("a", "e", "i:i", c => 5)
                .Add("a", "h", "iiii:i", c =>
                {
                    // _emval_new: the object to make, how many arguments, their types, the arguments with 8 bytes each.
                    int of = c.Int(3);
                    if (c.Int(1) == 1)
                        pixels = c.Memory.Read(c.Memory.ReadInt(of + 4), c.Memory.ReadInt(of)).ToArray();
                    else
                    {
                        w = c.Memory.ReadInt(of + 8);
                        h = c.Memory.ReadInt(of + 16);
                    }
                    return 5;
                })
                .Add("a", "p", "i:i", c => Emscripten.Grow(c.Memory, (uint)c.Int(0)) ? 1 : 0)
                .Add("a", "q", null, Emscripten.Copy);
            // Types, and counts of who has an object.
            foreach (string one in "o l r k b a g f m d i".Split(' '))
                imports.Add("a", one, null, c => 0);
            var wasm = new Instance(webp, imports, new Store(limits));
            wasm.Call("t");
            // A std::string for embind: its length, then its bytes.
            int text = (int)wasm.Call("u", file.Length + 5);
            wasm.Memory.WriteInt(text, file.Length);
            wasm.Memory.Write(text + 4, file);
            ((Table)wasm.Export("y"))[decode].Call(what, text);
            width = w;
            height = h;
            // 2 is null: the bytes are no picture.
            return pixels ?? throw new FormatException("this is no WebP picture");
        }
    }
}
