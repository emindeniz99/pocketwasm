using System;
using System.IO;
using System.Text;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Samples
{
    /// <summary>
    /// Makes HTML of Markdown: 60 KB, md4w-small.wasm of the npm package md4w, which is md4c in Zig. It gives its text in parts to a function of C#.
    /// </summary>
    sealed class Markdown
    {
        // Spaces together, links from addresses, tables, struck text, lists of tasks. And no HTML from the text itself, which may come from a player.
        const int Flags = 0x1 | 0x2 | 0x4 | 0x100 | 0x200 | 0x800 | 0x20 | 0x40;

        readonly Instance wasm;
        readonly MemoryStream html = new MemoryStream();

        public Markdown(Module md4w, Limits limits = null)
        {
            wasm = new Instance(
                md4w,
                new Imports()
                    .Add("env", "emitChunk", "l:", c =>
                    {
                        Take(c.Long(0));
                        return 0;
                    })
                    // Only when it is asked to colour code, which Html does not do.
                    .Add("env", "emitCodeBlock", "ll:", c => 0),
                new Store(limits)
            );
        }

        public string Html(string markdown)
        {
            html.SetLength(0);
            byte[] text = Encoding.UTF8.GetBytes(markdown);
            // A place in memory: the address in the lower half, the length in the upper one.
            long at = wasm.Call("allocMem", text.Length);
            wasm.Memory.Write((int)at, text);
            Take(wasm.Call("render", at, Flags, Math.Max(512, text.Length * 3 / 2), 0, 0));
            return Encoding.UTF8.GetString(html.GetBuffer(), 0, (int)html.Length);
        }

        void Take(long part)
        {
            byte[] b = wasm.Memory.Read((int)part, (int)(part >> 32)).ToArray();
            html.Write(b, 0, b.Length);
        }

        /// <summary>The same in the tags that TextMeshPro and Unity's rich text know: bold, italic, struck, larger headings, points before the items of a list.</summary>
        public string RichText(string markdown)
        {
            string html = Html(markdown);
            // The links to its own headings, which only a web page needs.
            for (int at; (at = html.IndexOf(" <a class=\"anchor\"", StringComparison.Ordinal)) >= 0; )
                html = html.Remove(at, html.IndexOf("</a>", at, StringComparison.Ordinal) + 4 - at);
            var b = new StringBuilder(html);
            string[] change =
            {
                "<h1>",
                "<size=200%><b>",
                "</h1>",
                "</b></size>",
                "<h2>",
                "<size=150%><b>",
                "</h2>",
                "</b></size>",
                "<h3>",
                "<size=120%><b>",
                "</h3>",
                "</b></size>",
                "<strong>",
                "<b>",
                "</strong>",
                "</b>",
                "<em>",
                "<i>",
                "</em>",
                "</i>",
                "<del>",
                "<s>",
                "</del>",
                "</s>",
                "<p>",
                "",
                "</p>",
                "\n",
                "<ul>",
                "",
                "</ul>",
                "",
                "<li>",
                "• ",
                "</li>",
                "",
                "<br>",
                "",
                "&quot;",
                "\"",
            };
            for (int i = 0; i < change.Length; i += 2)
                b.Replace(change[i], change[i + 1]);
            return b.ToString();
        }
    }
}
