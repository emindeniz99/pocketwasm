// Six ready programs from npm and what a game would do with them, and one call for each of three more: ready.dll ZSTD MARKDOWN HARFBUZZ FONT RAPIER YOGA ONIGURUMA BOX2D WEBP RECAST. What they have to give came from their own JavaScript in Node (expected.mjs). Ends with 1 when something is wrong.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;
using PocketWasm.Samples;

static class Program
{
    static int right,
        wrong;

    static void Is(string what, string got, string want)
    {
        if (got == want)
        {
            right++;
            return;
        }
        wrong++;
        Console.WriteLine("WRONG " + what + "\n  got  " + got + "\n  want " + want);
    }

    static string End(Action what)
    {
        try
        {
            what();
            return "nothing";
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var works = new Action<Module>[]
        {
            Unpack,
            Write,
            m => Shape(m, File.ReadAllBytes(a[3])),
            Fall,
            Place,
            Find,
            Box,
            Picture,
            Walk,
        };
        string[] files = { a[0], a[1], a[2], a[4], a[5], a[6], a[7], a[8], a[9] };
        for (int i = 0; i < works.Length; i++)
        {
            byte[] bytes = File.ReadAllBytes(files[i]);
            var watch = Stopwatch.StartNew();
            var module = new Module(bytes);
            double read = watch.Elapsed.TotalMilliseconds;
            works[i](module);
            Console.WriteLine(
                Path.GetFileName(files[i]).PadRight(28)
                    + (bytes.Length / 1000 + " KB").PadLeft(9)
                    + ", read in "
                    + read.ToString("0.0")
                    + " ms, all its calls "
                    + (watch.Elapsed.TotalMilliseconds - read).ToString("0.0")
                    + " ms"
            );
        }
        Console.WriteLine("ready: " + right + " right, " + wrong + " wrong");
        return wrong > 0 ? 1 : 0;
    }

    static void Unpack(Module module)
    {
        var zstd = new Zstd(module);
        // "arrow N, " for N below 1,000, packed by Node.
        string text = Encoding.UTF8.GetString(zstd.Unpack(Convert.FromBase64String(Expected.Packed)));
        var want = new StringBuilder();
        for (int i = 0; i < 1000; i++)
            want.Append("arrow ").Append(i).Append(", ");
        Is("zstd", text, want.ToString());
        byte[] damaged = Convert.FromBase64String(Expected.Packed);
        damaged[0]++;
        Is("other bytes", End(() => zstd.Unpack(damaged)), "FormatException");
        Is(
            "and it goes on",
            zstd.Unpack(Convert.FromBase64String(Expected.Packed)).Length.ToString(),
            want.Length.ToString()
        );
    }

    static void Write(Module module)
    {
        var markdown = new Markdown(module);
        Is("Markdown", markdown.Html(Expected.Markdown), Expected.Html);
        Is("no HTML of a player", markdown.Html("<b onclick=x>hi</b>"), "<p>&lt;b onclick=x&gt;hi&lt;/b&gt;</p>\n");
        Is(
            "for TextMeshPro",
            markdown.RichText("## Größe\n**bold** and *not*"),
            "<size=150%><b>Größe</b></size>\n<b>bold</b> and <i>not</i>\n\n"
        );
        Is(
            "a long text",
            markdown.Html(new StringBuilder().Insert(0, "word ", 20000).ToString()).Length.ToString(),
            "100007"
        );
    }

    static void Shape(Module module, byte[] font)
    {
        var shaper = new Shaper(module, font);
        Is("units", shaper.UnitsPerEm.ToString(), "2048");
        for (int i = 0; i < Expected.Texts.Length; i++)
        {
            var b = new StringBuilder();
            foreach (Glyph g in shaper.Shape(Expected.Texts[i]))
                b.Append(g.Index)
                    .Append('=')
                    .Append(g.From)
                    .Append('+')
                    .Append(g.Advance)
                    .Append(g.X != 0 || g.Y != 0 ? "@" + g.X + "," + g.Y : "")
                    .Append('|');
            Is(Expected.Texts[i], b.ToString().TrimEnd('|'), Expected.Glyphs[i]);
        }
    }

    // A wall of 20 boxes and a ball that falls on it, for 5 seconds. All bits of all places have to be those of the browser.
    static void Fall(Module module)
    {
        var physics = new Physics(module, 0, -9.81f);
        physics.Add(0, -0.5f, 100, 1, isFixed: true);
        var all = new long[21];
        for (int i = 0; i < 20; i++)
            all[i] = physics.Add(i % 4 * 1.1f, i / 4 * 1.05f + 0.6f, 1, 1);
        all[20] = physics.Add(1.7f, 12, 1.5f, bounce: 0.5f);
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 300; i++)
            physics.Step();
        Console.WriteLine("a step with 21 bodies " + (watch.Elapsed.TotalMilliseconds / 300).ToString("0.000") + " ms");
        var b = new StringBuilder();
        foreach (long one in all)
        {
            physics.Place(one, out float x, out float y, out float angle);
            foreach (float f in new[] { x, y, angle })
                b.Append(((uint)Bits.Of(f)).ToString("x8")).Append(' ');
        }
        Is("the places after 5 seconds", b.ToString().TrimEnd(), Expected.Places);
    }

    // A floor with three walls between the two places, and one place that is too high.
    static void Walk(Module module)
    {
        var watch = Stopwatch.StartNew();
        var ways = new Ways(module, Expected.Level, Expected.Triangles);
        double mesh = watch.Elapsed.TotalMilliseconds;
        float[][] all =
        {
            new float[] { 2, 0, 2, 38, 0, 2 },
            new float[] { 2, 0, 2, 36, 3, 36 },
            new float[] { 5, 0, 5, 100, 0, 100 },
            new float[] { 2, 0, 2, 2, 0, 2 },
        };
        for (int i = 0; i < all.Length; i++)
        {
            float[] p = all[i];
            var b = new StringBuilder();
            foreach (float f in ways.Find(p[0], p[1], p[2], p[3], p[4], p[5]))
                b.Append(((uint)Bits.Of(f)).ToString("x8")).Append(' ');
            Is("way " + i, b.ToString().TrimEnd(), Expected.Ways[i]);
        }
        watch.Restart();
        for (int i = 0; i < 1000; i++)
            ways.Find(2, 0, 2, 38, 0, 2);
        Console.WriteLine(
            "a mesh of 40 x 40 in "
                + mesh.ToString("0")
                + " ms, a way around three walls in "
                + (watch.Elapsed.TotalMilliseconds / 1000).ToString("0.000")
                + " ms"
        );
        Is(
            "a level without a place to walk",
            End(() => new Ways(module, new float[] { 0, 0, 0, 0, 1, 0, 1, 0, 0 }, new[] { 0, 1, 2 })),
            "InvalidOperationException"
        );
    }

    // A window with a title, a list that takes what is left, and two buttons at the right.
    static void Place(Module module)
    {
        var layout = new Layout(module);
        long window = layout.New(),
            title = layout.New(),
            list = layout.New(),
            buttons = layout.New(),
            no = layout.New(),
            yes = layout.New();
        layout.Edge(window, "Padding", Layout.All, 16);
        layout.Set(title, "Height", 40);
        layout.Set(list, "FlexGrow", 1);
        layout.Choose(buttons, "FlexDirection", Layout.Row);
        // 2: at the end.
        layout.Choose(buttons, "JustifyContent", 2);
        layout.Set(buttons, "Height", 48);
        foreach (long one in new[] { no, yes })
        {
            layout.Set(one, "Width", 120);
            layout.Edge(one, "Margin", Layout.Left, 8);
            layout.Put(one, buttons);
        }
        foreach (long one in new[] { title, list, buttons })
            layout.Put(one, window);
        var b = new StringBuilder();
        foreach (int width in new[] { 400, 1000 })
        {
            layout.Do(window, width, 300);
            foreach (long one in new[] { window, title, list, buttons, no, yes })
            foreach (string what in new[] { "Left", "Top", "Width", "Height" })
                b.Append(layout.Get(one, what)).Append(what == "Height" ? "; " : " ");
        }
        Is("a window", b.ToString().TrimEnd(), Expected.Window);
        layout.Free(window);
        // Windows that nobody needs leave no memory behind: 60,000 parts would be larger than the limit.
        layout = new Layout(module, new Limits { Bytes = 18 << 20 });
        Is(
            "parts come and go",
            End(() =>
            {
                for (int i = 0; i < 30000; i++)
                {
                    long one = layout.New();
                    layout.Put(layout.New(), one);
                    layout.Free(one);
                }
            }),
            "nothing"
        );
    }

    static void Find(Module module)
    {
        Is(
            "a pattern",
            string.Join(" ", Others.Find(module, "(?<count>\\d+)\\s*(Gold|Größe)", "für 25 größe, 300 Größe")),
            "17 28 17 20 21 28"
        );
        Is("not there", End(() => Others.Find(module, "x+y", "xxxxx").ToString()), "NullReferenceException");
        Is("no pattern", End(() => Others.Find(module, "(", "x")), "FormatException");
        Is(
            "a pattern that takes for ever",
            End(() => Others.Find(module, "^(a|a)*$", new string('a', 40) + "b", new Limits { Fuel = 50000000 })),
            "WasmTrap"
        );
    }

    static void Box(Module module)
    {
        var b = new StringBuilder();
        foreach (float f in Others.Fall(module, 120))
            b.Append(((uint)Bits.Of(f)).ToString("x8")).Append(' ');
        Is("a box of Box2D", b.ToString().TrimEnd(), Expected.Box);
    }

    static void Picture(Module module)
    {
        byte[] pixels = Others.Pixels(
            module,
            Convert.FromBase64String(Expected.Picture),
            out int width,
            out int height
        );
        Is("the size of a picture", width + " " + height, "16 8");
        var same = true;
        for (int i = 0; i < pixels.Length; i++)
            same &= pixels[i] == (byte)(i % 4 == 3 ? 255 : i * 7 % 251);
        Is("its pixels", pixels.Length + " " + same, "512 True");
        Is("no picture", End(() => Others.Pixels(module, new byte[100], out _, out _)), "FormatException");
    }
}
