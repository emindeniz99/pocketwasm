// Tls.cs: the time of tls.wasm. Arguments: tls.wasm, and the ports of two servers with TLS, one with a key for P-256 and one with RSA.
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using PocketWasm;

static class Tls
{
    static int Main(string[] a)
    {
        byte[] file = File.ReadAllBytes(a[0]);
        int wrong = 0;
        for (int i = 1; i < 3; i++)
        for (int aes = 0; aes < 2; aes++)
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            s.Connect(new IPEndPoint(IPAddress.Loopback, int.Parse(a[i])));
            s.Blocking = false;
            var piece = new byte[65536];
            long asked = 0;
            var imports = new Imports()
                .Add("sockets", "send", "iii:i", c =>
                    s.Send(c.Bytes(1), SocketFlags.None, out SocketError e) is int n && e == SocketError.Success ? n
                    : e == SocketError.WouldBlock ? -1
                    : -(int)e
                )
                .Add("sockets", "receive", "iii:i", c =>
                {
                    asked++;
                    int n = s.Receive(piece, 0, Math.Min(c.Int(2), piece.Length), SocketFlags.None, out SocketError e);
                    if (e != SocketError.Success)
                        return e == SocketError.WouldBlock ? -1 : -(int)e;
                    c.Memory.Write(c.Int(1), new ReadOnlySpan<byte>(piece, 0, n));
                    return n;
                });
            // The C library asks once at its start, for a check of its stack.
            imports.Add("wasi_snapshot_preview1", "random_get", "ii:i", c => 0);
            imports.MissingFunctionsTrap = true;
            var x = new Instance(new Module(file), imports, new Store(new Limits { Fuel = 100000000000 }));
            x.Call("_initialize");
            {
                long before = x.Store.Fuel,
                    from = Stopwatch.GetTimestamp();
                long error = x.Call("open", 1, aes, 1234);
                double open = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
                long steps = before - x.Store.Fuel;
                before = x.Store.Fuel;
                from = Stopwatch.GetTimestamp();
                long differ = error == 0 ? x.Call("echo", 1024) : -1;
                double echo = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
                Console.WriteLine(
                    (i == 1 ? "P-256" : "RSA  ")
                        + (aes == 0 ? " ChaCha20" : " AES-GCM ")
                        + ": error "
                        + error
                        + ", handshake "
                        + open.ToString("0")
                        + " ms, "
                        + steps / 1000000
                        + " million steps; a megabyte there and back "
                        + echo.ToString("0")
                        + " ms, "
                        + (before - x.Store.Fuel) / 1000000
                        + " million steps, wrong "
                        + differ
                );
                if (error != 0 || differ != 0)
                    wrong++;
            }
            s.Close();
        }
        return wrong;
    }
}
