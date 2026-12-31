using System;
using System.Text;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Samples
{
    /// <summary>One sign of a font at its place. The numbers are in units of the font: <see cref="Shaper.UnitsPerEm"/> of them are its size.</summary>
    struct Glyph
    {
        /// <summary>Its number in the font, not a letter.</summary>
        public int Index;

        /// <summary>The byte of the UTF-8 text that it belongs to.</summary>
        public int From;

        /// <summary>How far the next sign is.</summary>
        public int Advance;

        public int X,
            Y;
    }

    /// <summary>
    /// Finds the signs for a text and their places, with ligatures, kerning, the joined letters of Arabic and text from right to left: 444 KB, harfbuzz.wasm of the npm package harfbuzzjs.
    /// Its exports are the functions of HarfBuzz in C, with their names, so HarfBuzz's own manual says how to call the others.
    /// </summary>
    sealed class Shaper
    {
        readonly Instance wasm;
        readonly int font,
            room;

        public readonly int UnitsPerEm;

        /// <param name="ttf">A file .ttf or .otf.</param>
        public Shaper(Module harfbuzz, byte[] ttf, Limits limits = null)
        {
            wasm = new Instance(
                harfbuzz,
                Emscripten.AddTo(new Imports { MissingFunctionsTrap = true }),
                new Store(limits)
            );
            wasm.Call("__wasm_call_ctors");
            int at = (int)wasm.Call("malloc", ttf.Length);
            wasm.Memory.Write(at, ttf);
            // 2: it may write there. Nothing frees the bytes, because the font lives as long as this.
            long blob = wasm.Call("hb_blob_create", at, ttf.Length, 2, 0, 0),
                face = wasm.Call("hb_face_create", blob, 0);
            UnitsPerEm = (int)wasm.Call("hb_face_get_upem", face);
            font = (int)wasm.Call("hb_font_create", face);
            room = (int)wasm.Call("malloc", 4);
        }

        public Glyph[] Shape(string text)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(text);
            int at = (int)wasm.Call("malloc", Math.Max(1, utf8.Length)),
                buffer = (int)wasm.Call("hb_buffer_create");
            wasm.Memory.Write(at, utf8);
            wasm.Call("hb_buffer_add_utf8", buffer, at, utf8.Length, 0, utf8.Length);
            // Whether it goes from right to left, and which script it is.
            wasm.Call("hb_buffer_guess_segment_properties", buffer);
            wasm.Call("hb_shape", font, buffer, 0, 0);

            int info = (int)wasm.Call("hb_buffer_get_glyph_infos", buffer, room),
                count = wasm.Memory.ReadInt(room),
                place = (int)wasm.Call("hb_buffer_get_glyph_positions", buffer, room);
            var all = new Glyph[count];
            for (int i = 0; i < count; i++, info += 20, place += 20)
            {
                all[i].Index = wasm.Memory.ReadInt(info);
                all[i].From = wasm.Memory.ReadInt(info + 8);
                all[i].Advance = wasm.Memory.ReadInt(place);
                all[i].X = wasm.Memory.ReadInt(place + 8);
                all[i].Y = wasm.Memory.ReadInt(place + 12);
            }
            wasm.Call("hb_buffer_destroy", buffer);
            wasm.Call("free", at);
            return all;
        }
    }
}
