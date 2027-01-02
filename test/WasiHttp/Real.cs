// A server on this machine, and the network of a game over HttpClient.
#if NET
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PocketWasm;

static partial class Program
{
    static string Serve(out Action<WasiRequest, Action<WasiResponse>> send)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        _ = Task.Run(async () =>
        {
            for (; ; )
            {
                TcpClient one = await listener.AcceptTcpClientAsync();
                _ = Task.Run(() => Talk(one));
            }
        });
        // Another server is none that the rules chose, and the cookies of the game are not the program's.
        var client = new HttpClient(
            new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                RequestHeaderEncodingSelector = (a, b) => Encoding.Latin1,
            }
        )
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        send = (q, answer) => _ = Ask(client, q, answer);
        return "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    static async Task Ask(HttpClient client, WasiRequest q, Action<WasiResponse> answer)
    {
        try
        {
            var stop = new CancellationTokenSource();
            if (q.Part == null)
                stop.CancelAfter(TimeSpan.FromSeconds(q.Seconds));
            q.Stop = stop.Cancel;
            using var ask = new HttpRequestMessage(new HttpMethod(q.Method), q.Url);
            if (q.Body != null)
                ask.Content = new ByteArrayContent(q.Body);
            for (int i = 0; i < q.Headers.Length; i += 2)
                if (!ask.Headers.TryAddWithoutValidation(q.Headers[i], q.Headers[i + 1]))
                    ask.Content?.Headers.TryAddWithoutValidation(q.Headers[i], q.Headers[i + 1]);
            using HttpResponseMessage got = await client.SendAsync(
                ask,
                HttpCompletionOption.ResponseHeadersRead,
                stop.Token
            );
            var headers = new List<string>();
            foreach (var all in new HttpHeadersOf[] { new(got.Headers), new(got.Content.Headers) })
            foreach (var one in all.All)
            foreach (string value in one.Value)
            {
                headers.Add(one.Key);
                headers.Add(value);
            }
            var body = new MemoryStream();
            var part = new byte[16384];
            using Stream from = await got.Content.ReadAsStreamAsync(stop.Token);
            // The program takes it as it comes. Who does not need that leaves these lines away, and the next ones give it as a whole.
            if (q.Part != null)
            {
                bool hasRoom = q.Part(new WasiResponse { Status = (int)got.StatusCode, Headers = headers.ToArray() });
                for (int n; (n = await from.ReadAsync(part, stop.Token)) > 0; )
                for (hasRoom = q.Part(new WasiResponse { Body = part[..n] }); !hasRoom; hasRoom = q.Part(null))
                    await Task.Delay(5, stop.Token);
            }
            // One byte more than allowed is enough to know.
            for (int n; body.Length <= q.MaxBytes && (n = await from.ReadAsync(part, stop.Token)) > 0; )
                body.Write(part, 0, n);
            answer(
                new WasiResponse
                {
                    Status = (int)got.StatusCode,
                    Headers = headers.ToArray(),
                    Body = body.ToArray(),
                }
            );
        }
        catch (OperationCanceledException)
        {
            answer(new WasiResponse { Error = HttpError.Timeout });
        }
        // The server broke off in the middle.
        catch (IOException)
        {
            answer(new WasiResponse { Error = HttpError.Terminated });
        }
        catch (HttpRequestException e)
        {
            answer(
                new WasiResponse
                {
                    Error = e.HttpRequestError switch
                    {
                        HttpRequestError.NameResolutionError => HttpError.DnsError,
                        HttpRequestError.ConnectionError => HttpError.Refused,
                        HttpRequestError.SecureConnectionError => HttpError.TlsError,
                        _ => HttpError.Terminated,
                    },
                }
            );
        }
    }

    readonly struct HttpHeadersOf
    {
        public readonly System.Net.Http.Headers.HttpHeaders All;

        public HttpHeadersOf(System.Net.Http.Headers.HttpHeaders all)
        {
            All = all;
        }
    }

    // As much of HTTP/1.1 as this needs: one request for each connection.
    static void Talk(TcpClient client)
    {
        using (client)
        using (NetworkStream s = client.GetStream())
        {
            var head = new StringBuilder();
            while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
            {
                int b = s.ReadByte();
                if (b < 0)
                    return;
                head.Append((char)b);
            }
            string[] lines = head.ToString().Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            string[] first = lines[0].Split(' ');
            var headers = new List<string>();
            int length = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                headers.Add(lines[i].Substring(0, colon));
                headers.Add(lines[i].Substring(colon + 1).Trim());
                if (headers[^2].ToLowerInvariant() == "content-length")
                    length = int.Parse(headers[^1]);
            }
            var body = new byte[length];
            s.ReadExactly(body);
            if (PiecesOver(first[1], client))
                return;
            WasiResponse r = Server(first[0], first[1], headers.ToArray(), body, out int milliseconds);
            Thread.Sleep(milliseconds);
            var said = new StringBuilder(
                "HTTP/1.1 " + r.Status + " X\r\nConnection: close\r\nContent-Length: " + r.Body.Length
            );
            for (int i = 0; i < r.Headers.Length; i += 2)
                said.Append("\r\n").Append(r.Headers[i]).Append(": ").Append(r.Headers[i + 1]);
            try
            {
                s.Write(Encoding.Latin1.GetBytes(said.Append("\r\n\r\n").ToString()));
                s.Write(r.Body);
            }
            catch (IOException) { }
        }
    }
}
#endif
