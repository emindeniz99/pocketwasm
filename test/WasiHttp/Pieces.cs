// The side of a server whose answers come in pieces, for the program pieces.rs: over a connection, in Real.cs and in unity/Trial/Network.cs, or without a network.
using System;
using System.Text;
using System.Threading;
using PocketWasm;

static partial class Program
{
    // GET /go lets the next line out. So a program that has one can only have got it before the next one was sent.
    static readonly SemaphoreSlim go = new SemaphoreSlim(0);

    // How many answers without an end somebody gave up.
    static int ended;

    // Sends the body of this path, each piece as soon as it is there. 0: no such path. 1: the whole body went. 2: it breaks off in the middle. write says whether the other side still listens.
    static int Pieces(string path, Func<byte[], bool> write)
    {
        bool Line(string text)
        {
            return write(Encoding.UTF8.GetBytes(text + "\n"));
        }
        bool Until()
        {
            return go.Wait(5000);
        }
        switch (path)
        {
            // The head goes alone, and then a line for each /go.
            case "/steps":
                write(new byte[0]);
                return Until() && Line("one") && Until() && Line("two") && Until() && Line("three") ? 1 : 2;
            case "/breaks":
                Line("one");
                Until();
                return 2;
            case "/endless":
                while (Line("tick"))
                    Thread.Sleep(5);
                Interlocked.Increment(ref ended);
                return 2;
            // One line and then nothing, as long as somebody listens.
            case "/quiet":
                Line("one");
                while (write(null))
                    Thread.Sleep(5);
                Interlocked.Increment(ref ended);
                return 2;
            case "/fast":
                byte[] all = Server("GET", "/large/3000000", null, null, out int _).Body;
                for (int at = 0; at < all.Length; at += 50000)
                    if (!write(new ReadOnlySpan<byte>(all, at, 50000).ToArray()))
                        return 2;
                return 1;
            default:
                return 0;
        }
    }

    // The same without a network, over the pieces of a request.
    static bool FakePieces(string path, WasiRequest q, Action<WasiResponse> answer)
    {
        if (path != "/steps" && path != "/breaks" && path != "/endless" && path != "/quiet" && path != "/fast")
            return false;
        bool isStopped = false;
        q.Stop = () => Volatile.Write(ref isStopped, true);
        new Thread(() =>
        {
            q.Part(new WasiResponse { Status = 200, Headers = new[] { "X-Way", "pieces" } });
            int how = Pieces(path, bytes =>
            {
                if (bytes != null)
                    q.Part(new WasiResponse { Body = bytes });
                while (!Volatile.Read(ref isStopped) && !q.Part(null))
                    Thread.Sleep(1);
                return !Volatile.Read(ref isStopped);
            });
            answer(how == 1 ? new WasiResponse { Status = 200 } : new WasiResponse { Error = HttpError.Terminated });
        })
        {
            IsBackground = true,
        }.Start();
        return true;
    }

    // Over a connection, as HTTP/1.1 with chunks: then a client knows an end from a connection that died.
    static bool PiecesOver(string path, System.Net.Sockets.TcpClient client)
    {
        bool isBegun = false;
        bool Send(string text)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            return Bytes(bytes);
        }
        bool Bytes(byte[] bytes)
        {
            try
            {
                client.GetStream().Write(bytes, 0, bytes.Length);
                return true;
            }
            catch (System.IO.IOException)
            {
                return false;
            }
        }
        int how = Pieces(path, bytes =>
        {
            if (!isBegun)
                isBegun = Send(
                    "HTTP/1.1 200 X\r\nConnection: close\r\nX-Way: pieces\r\nCache-Control: no-store\r\nTransfer-Encoding: chunked\r\n\r\n"
                );
            // Who only asks looks whether the other side closed: then there is something to read, and it is nothing.
            if (bytes == null)
            {
                try
                {
                    return !(
                        client.Client.Poll(0, System.Net.Sockets.SelectMode.SelectRead) && client.Client.Available == 0
                    );
                }
                catch (System.Net.Sockets.SocketException)
                {
                    return false;
                }
            }
            return bytes.Length == 0 || Send(bytes.Length.ToString("x") + "\r\n") && Bytes(bytes) && Send("\r\n");
        });
        if (how == 1)
            Send("0\r\n\r\n");
        return how != 0;
    }
}
