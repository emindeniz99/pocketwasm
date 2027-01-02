// Web.cs: the door for WebSockets in a browser, in frames of 16 ms, for WebSockets do nothing while C# runs. Arguments: door.wasm and the URL.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using PocketWasm;

[AttributeUsage(AttributeTargets.Method)]
sealed class MonoPInvokeCallbackAttribute : Attribute
{
    public MonoPInvokeCallbackAttribute(Type type) { }
}

static class Web
{
    [DllImport("__Internal")]
    static extern void Frames(Action frame);

    static Instance door;
    static long w;
    static int step,
        wrong,
        frames;
    static readonly string[] Say = { null, "günaydın", "die", null, "close" };

    static int Put(int at, byte[] bytes)
    {
        door.Memory.Write(at, bytes);
        return bytes.Length;
    }

    static void Main(string[] a)
    {
        var imports = new Connections.WebSockets().AddTo(new Imports { MissingFunctionsTrap = true });
        door = new Instance(new Module(File.ReadAllBytes(a[0])), imports);
        int n = Put(0, Encoding.UTF8.GetBytes(a[1])),
            p = Put(n, Encoding.UTF8.GetBytes("game.2,game.1"));
        w = door.Call("w.open", 0, n, n, p, 0, 0);
        Frames(Frame);
    }

    // What has to come, one thing after the other, and what goes out then.
    [MonoPInvokeCallback(typeof(Action))]
    static void Frame()
    {
        frames++;
        long r = door.Call("w.next", w, 1 << 20, 900000);
        if (r == 0)
            return;
        int kind = (int)(r >> 32),
            length = (int)r;
        string text =
            kind == 3 ? ""
            : kind == 4
                ? door.Memory[1 << 20] * 256 + door.Memory[(1 << 20) + 1] + door.Memory.Text((1 << 20) + 2, length - 2)
            : door.Memory.Text(1 << 20, length);
        string[] right =
        {
            "1 game.2",
            "2 hello, you",
            "2 günaydın",
            "3 800000",
            "5 lost",
            "1 game.2",
            "2 hello, you",
            "4 4001no more",
        };
        string came = kind + " " + (kind == 3 ? length.ToString() : text);
        bool isRight = came == right[step];
        if (!isRight)
            wrong++;
        Console.WriteLine((isRight ? "right  " : "WRONG  ") + came + ", frame " + frames);
        step++;
        if (step == 2)
            door.Call("w.send", w, 2, 0, Put(0, Encoding.UTF8.GetBytes("günaydın")));
        if (step == 3)
            door.Call("w.send", w, 3, 0, 800000);
        if (step == 4)
            door.Call("w.send", w, 2, 0, Put(0, Encoding.UTF8.GetBytes("die")));
        if (step == 7)
            door.Call("w.send", w, 2, 0, Put(0, Encoding.UTF8.GetBytes("close")));
        if (step == 8 || !isRight)
        {
            step = 0;
            Console.WriteLine("END " + wrong);
        }
    }
}
