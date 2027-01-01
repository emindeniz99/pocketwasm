// What the stand-in for Unity would show, as an SVG: the canvases with their boxes, pictures and texts. And who gets a touch, and which texts have no room.
// It knows what the sample Event demo uses of Unity UI, and no more. Unity itself draws letters and edges a little differently.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using PocketWasm.Samples.Events;
using UnityEngine;
using UnityEngine.UI;

static class Drawing
{
    // Of Liberation Sans Bold, which Unity's own font is, in thousandths of its size, from the blank on.
    static readonly int[] widths =
        "278 333 474 556 556 889 722 238 333 333 389 584 278 333 278 278 556 556 556 556 556 556 556 556 556 556 333 333 584 584 584 611 975 722 722 722 722 667 611 778 722 278 556 722 611 833 722 778 667 778 722 667 611 722 667 944 667 667 611 333 278 333 584 556 333 556 611 556 611 556 333 611 611 278 278 556 278 889 611 611 611 611 389 556 333 611 556 778 556 556 500 389 280 389 584"
            .Split(' ')
            .Select(int.Parse)
            .ToArray();
    static readonly Dictionary<string, string> files = new Dictionary<string, string>();

    static IEnumerable<Canvas> Canvases()
    {
        return Scene.All.OfType<Canvas>().OrderBy(c => c.sortingOrder).ToArray();
    }

    /// <summary>As the CanvasScaler does it with Expand: all of the size that somebody drew for is there, and more where the screen is wider or higher.</summary>
    public static Vector2 Fit()
    {
        Vector2 size = default;
        foreach (Canvas c in Canvases())
        {
            Vector2 wanted = c.GetComponent<CanvasScaler>().referenceResolution;
            float scale = Math.Min(Screen.width / wanted.x, Screen.height / wanted.y);
            size = new Vector2(Screen.width / scale, Screen.height / scale);
            ((RectTransform)c.transform).sizeDelta = size;
        }
        return size;
    }

    public static string Svg()
    {
        Vector2 size = Fit();
        var b = new StringBuilder();
        b.Append(
            Inv(
                $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"{-size.x / 2} {-size.y / 2} {size.x} {size.y}\" width=\"{Screen.width}\" height=\"{Screen.height}\" font-family=\"Liberation Sans, Arial, sans-serif\" text-anchor=\"middle\">"
            )
        );
        foreach (Canvas c in Canvases())
            for (int i = 0; i < c.transform.childCount; i++)
                Draw(b, c.transform.GetChild(i));
        return b.Append("</svg>").ToString();
    }

    static string Inv(FormattableString s)
    {
        return s.ToString(CultureInfo.InvariantCulture);
    }

    static void Draw(StringBuilder b, Transform t)
    {
        if (!t.gameObject.activeSelf)
            return;
        Vector3 at = t.localPosition,
            size = t.localScale;
        b.Append(Inv($"<g transform=\"translate({at.x:0.##} {-at.y:0.##})"));
        if (t.localEulerAngles.z != 0)
            b.Append(Inv($" rotate({-t.localEulerAngles.z:0.##})"));
        if (size.x != 1 || size.y != 1)
            b.Append(Inv($" scale({size.x:0.###} {size.y:0.###})"));
        b.Append('"');
        if (t.gameObject.GetComponent<CanvasGroup>() is CanvasGroup g && g.alpha < 1)
            b.Append(Inv($" opacity=\"{g.alpha:0.##}\""));
        b.Append('>');
        Rect r = ((RectTransform)t).rect;
        if (t.gameObject.GetComponent<Image>() is Image image && image.enabled)
            Draw(b, image, r);
        if (t.gameObject.GetComponent<Text>() is Text text && !string.IsNullOrEmpty(text.text))
            Draw(b, text, r);
        bool isMask = t.gameObject.GetComponent<RectMask2D>() != null;
        if (isMask)
        {
            string id = "mask" + b.Length;
            b.Append(
                Inv(
                    $"<clipPath id=\"{id}\"><rect x=\"{r.x:0.##}\" y=\"{r.y:0.##}\" width=\"{r.width:0.##}\" height=\"{r.height:0.##}\"/></clipPath><g clip-path=\"url(#{id})\">"
                )
            );
        }
        for (int i = 0; i < t.childCount; i++)
            Draw(b, t.GetChild(i));
        b.Append(isMask ? "</g></g>" : "</g>");
    }

    static string Fill(Color c)
    {
        return Inv(
            $"fill=\"rgb({Math.Round(c.r * 255)} {Math.Round(c.g * 255)} {Math.Round(c.b * 255)})\" fill-opacity=\"{c.a:0.##}\""
        );
    }

    // A button that cannot be pressed: the colour that Unity gives its picture.
    static Color ColorOf(Image image)
    {
        Color c = image.color;
        bool isOff = Scene.All.OfType<Selectable>().Any(s => s.targetGraphic == image && !s.interactable);
        return isOff ? new Color(c.r * 0.78f, c.g * 0.78f, c.b * 0.78f, c.a * 0.5f) : c;
    }

    static void Draw(StringBuilder b, Image image, Rect r)
    {
        Color color = ColorOf(image);
        string box = Inv($"x=\"{r.x:0.##}\" y=\"{r.y:0.##}\" width=\"{r.width:0.##}\" height=\"{r.height:0.##}\"");
        if (image.sprite == null)
            b.Append($"<rect {box} {Fill(color)}/>");
        else if (image.type == Image.Type.Sliced)
        {
            float round = Math.Min(
                image.sprite.border.x / image.pixelsPerUnitMultiplier,
                Math.Min(r.width, r.height) / 2
            );
            b.Append(Inv($"<rect {box} rx=\"{round:0.##}\" ")).Append(Fill(color)).Append("/>");
        }
        else if (image.type == Image.Type.Filled)
        {
            // Of a circle, from the top to the right.
            double turn = Math.Min(0.9999, image.fillAmount) * 2 * Math.PI,
                far = r.width / 2;
            if (turn > 0)
                b.Append(
                        Inv(
                            $"<path d=\"M0 0V{-far}A{far} {far} 0 {(turn > Math.PI ? 1 : 0)} 1 {Math.Sin(turn) * far:0.##} {-Math.Cos(turn) * far:0.##}Z\" "
                        )
                    )
                    .Append(Fill(color))
                    .Append("/>");
        }
        else if (image.sprite.name == "disc")
            b.Append(Inv($"<ellipse rx=\"{r.width / 2:0.##}\" ry=\"{r.height / 2:0.##}\" "))
                .Append(Fill(color))
                .Append("/>");
        else
            b.Append(
                $"<image {box} preserveAspectRatio=\"none\" style=\"image-rendering:{(image.sprite.texture.filterMode == FilterMode.Point ? "pixelated" : "auto")}\" href=\"data:image/png;base64,{File(image.sprite, color)}\"/>"
            );
    }

    static void Draw(StringBuilder b, Text text, Rect r)
    {
        float size = SizeOf(text, r);
        string words = WebUtility.HtmlEncode(text.text),
            place = Inv($"font-size=\"{size:0.#}\" font-weight=\"bold\"");
        if (text.gameObject.GetComponent<Shadow>() is Shadow s)
            b.Append(Inv($"<text x=\"{s.effectDistance.x}\" y=\"{size * 0.35f - s.effectDistance.y:0.##}\" {place} "))
                .Append(Fill(s.effectColor))
                .Append('>')
                .Append(words)
                .Append("</text>");
        b.Append(Inv($"<text y=\"{size * 0.35f:0.##}\" {place} "))
            .Append(Fill(text.color))
            .Append('>')
            .Append(words)
            .Append("</text>");
    }

    static float WidthOf(string text)
    {
        return text.Sum(c => c >= ' ' && c <= '~' ? widths[c - ' '] : 584) / 1000f;
    }

    // As large as it has room, in one line.
    static float SizeOf(Text t, Rect r)
    {
        return (float)
            Math.Floor(Math.Min(t.resizeTextMaxSize, Math.Min(r.width / WidthOf(t.text + " "), r.height / 1.15)));
    }

    /// <summary>The texts on the screen that are much smaller than somebody wanted, or that have no room at all.</summary>
    public static string Cut(double part = 0.6)
    {
        Fit();
        return string.Join(
            ", ",
            Scene
                .All.OfType<Text>()
                .Where(t => t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text))
                .Where(t => SizeOf(t, ((RectTransform)t.transform).rect) < t.resizeTextMaxSize * part)
                .Select(t => t.text)
        );
    }

    /// <summary>What a finger finds at this place, measured from the middle of the screen: the uppermost picture that takes touches, and the button that it belongs to.</summary>
    public static Button At(float x, float y)
    {
        Fit();
        Graphic top = null;
        foreach (Canvas c in Canvases())
            for (int i = 0; i < c.transform.childCount; i++)
                top = Top((RectTransform)c.transform.GetChild(i), x, y) ?? top;
        for (Transform t = top?.transform; t != null; t = t.parent)
            if (t.gameObject.GetComponent<Button>() is Button b)
                return b;
        return null;
    }

    static Graphic Top(RectTransform t, float x, float y)
    {
        if (!t.gameObject.activeSelf)
            return null;
        Vector3 at = t.position;
        float size = t.localScale.x,
            wide = t.rect.width * size / 2,
            high = t.rect.height * size / 2;
        Graphic top = t.gameObject.GetComponent<Graphic>();
        if (
            top != null
            && !(top.raycastTarget && top.enabled && Math.Abs(x - at.x) <= wide && Math.Abs(y - at.y) <= high)
        )
            top = null;
        for (int i = 0; i < t.childCount; i++)
            top = Top((RectTransform)t.GetChild(i), x, y) ?? top;
        return top;
    }

    // ---- a picture as a file

    static string File(Sprite sprite, Color color)
    {
        string key = Inv($"{sprite.name} {color.r} {color.g} {color.b} {color.a}");
        if (files.TryGetValue(key, out string file))
            return file;
        Texture2D t = sprite.texture;
        var rows = new MemoryStream();
        for (int y = t.height - 1; y >= 0; y--)
        {
            rows.WriteByte(0);
            for (int x = 0; x < t.width; x++)
            {
                Color32 c = t.Points[y * t.width + x];
                rows.Write(
                    new[]
                    {
                        (byte)(c.r * color.r),
                        (byte)(c.g * color.g),
                        (byte)(c.b * color.b),
                        (byte)(c.a * color.a),
                    },
                    0,
                    4
                );
            }
        }
        var all = new MemoryStream();
        all.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
        Part(all, "IHDR", Number(t.width).Concat(Number(t.height)).Concat(new byte[] { 8, 6, 0, 0, 0 }).ToArray());
        var small = new MemoryStream();
        using (var z = new ZLibStream(small, CompressionLevel.Optimal, true))
            rows.WriteTo(z);
        Part(all, "IDAT", small.ToArray());
        Part(all, "IEND", new byte[0]);
        return files[key] = Convert.ToBase64String(all.ToArray());
    }

    static byte[] Number(int n)
    {
        return new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n };
    }

    static void Part(Stream to, string name, byte[] bytes)
    {
        byte[] both = Encoding.ASCII.GetBytes(name).Concat(bytes).ToArray();
        uint sum = uint.MaxValue;
        foreach (byte one in both)
        {
            sum ^= one;
            for (int i = 0; i < 8; i++)
                sum = (sum & 1) == 0 ? sum >> 1 : sum >> 1 ^ 0xEDB88320;
        }
        to.Write(Number(bytes.Length), 0, 4);
        to.Write(both, 0, both.Length);
        to.Write(Number((int)~sum), 0, 4);
    }
}
