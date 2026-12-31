using System; using Module = PocketWasm.Module; using System.Collections; using System.Collections.Generic; using System.IO; using System.Net; using System.Net.Http; using System.Reflection; using System.Text; using System.Threading; using PocketWasm;
static partial class P {
  static void Empty(string[] a) {
    foreach (string entry in new[] { "", "http://" }) {
      New(new HttpRules { Hosts = new[] { entry } });
      string scheme = entry == "" ? "https" : "http";
      string r = Try("GET\n" + scheme + "\n\n/evil.example/steal?x=1\n");
      Console.WriteLine("Hosts = { \"" + entry + "\" }: " + r);
      if (sent.Count > 0) Console.WriteLine("   System.Uri: " + Thrown(() => { var u = new Uri(sent[0].Url); Console.Write("Host=" + u.Host + " AbsoluteUri=" + u.AbsoluteUri + " "); }));
      Console.WriteLine("   and a real host is still refused: " + Try("GET\n" + scheme + "\nevil.example\n/\n"));
    }
    // a real connection: the list has one empty line with http://. Transport 1 is .NET's HttpClient, transport 2 is curl 8.5 (libcurl is the network of many engines). Neither follows redirects.
    var listener = new HttpListener(); listener.Prefixes.Add("http://127.0.0.1:18765/"); listener.Start();
    var t = new Thread(() => { try { for (;;) { var c = listener.GetContext(); Console.WriteLine("   the server 127.0.0.1:18765, which is on no list, got: " + c.Request.HttpMethod + " " + c.Request.RawUrl + " Host: " + c.Request.Headers["Host"]);
      byte[] b = Encoding.ASCII.GetBytes("secret of another server"); c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close(); } } catch (Exception) { } });
    t.IsBackground = true; t.Start();
    var client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false });
    for (int transport = 1; transport <= 2; transport++) {
      Console.WriteLine(transport == 1 ? "transport HttpClient:" : "transport curl:");
      sent.Clear();
      http = new WasiHttp(new HttpRules { Hosts = new[] { "http://" } }, (q, answer) => { sent.Add(q);
        try {
          if (transport == 1) { var m = client.Send(new HttpRequestMessage(new HttpMethod(q.Method), q.Url)); var ms = new MemoryStream(); m.Content.ReadAsStream().CopyTo(ms); answer(new HttpAnswer { Status = (int)m.StatusCode, Body = ms.ToArray() }); }
          else { var p = new System.Diagnostics.Process(); p.StartInfo.FileName = "curl"; foreach (string x in new[] { "-s", "--noproxy", "*", "--max-redirs", "0", "-X", q.Method, "--", q.Url }) p.StartInfo.ArgumentList.Add(x);
            p.StartInfo.RedirectStandardOutput = true; p.Start(); string body = p.StandardOutput.ReadToEnd(); p.WaitForExit(); answer(p.ExitCode == 0 ? new HttpAnswer { Status = 200, Body = Encoding.ASCII.GetBytes(body) } : new HttpAnswer { Error = HttpError.Unavailable }); } }
        catch (Exception e) { Console.WriteLine("   transport threw " + e.GetType().Name + ": " + e.Message); answer(new HttpAnswer { Error = HttpError.Unavailable }); } });
      I = new Instance(new Module(File.ReadAllBytes("through.wasm")), http.AddTo(new Imports()), new Store(new Limits { Fuel = 10000000 }));
      long id = I.Call("open");
      Console.WriteLine("   send: " + Send(id, "GET\nhttp\n\n/127.0.0.1:18765/secret\n") + "  url: " + (sent.Count > 0 ? sent[0].Url : "-"));
      http.Update();
      Console.WriteLine("   state: " + I.Call("state", id));
      int n = (int)I.Call("read", id, 1, 0, 1000, 100);
      Console.WriteLine("   the module read: \"" + Encoding.ASCII.GetString(I.Memory.Read(1000, n)) + "\"");
    }
    listener.Stop();
  }
  static void Spam() {
    foreach (long fuel in new long[] { 20000000, 500000000 }) {
      New(new HttpRules { Hosts = new[] { "api.example.com" } }, fuel); int lines = 0; string line = ""; http.Refused = why => { lines++; line = why; };
      long id = I.Call("open");
      Console.WriteLine("fill: " + I.Call("write", id, 0, 16000));
      var w = System.Diagnostics.Stopwatch.StartNew();
      Console.WriteLine("fuel " + fuel + ": " + Thrown(() => I.Call("spam", id, 2000000000)) + "; Refused was called " + lines + " times in one call, " + w.ElapsedMilliseconds + " ms; a line: " + line);
    }
  }
  static void AtOnce() {
    New(new HttpRules { Hosts = new[] { "api.example.com" } }, 100000000);
    byte[] b = L1("GET\nhttps\napi.example.com\n/slow\n"); I.Memory.Write(0, b);
    Console.WriteLine("RequestsAtOnce = 4. sendclose(100): accepted " + I.Call("sendclose", 100, b.Length) + ", the transport holds " + sent.Count + " requests without an answer, none was told to stop");
    New(new HttpRules { Hosts = new[] { "api.example.com" } }, 100000000);
    I.Memory.Write(0, b); int ok = 0; for (int i = 0; i < 10; i++) { long id = I.Call("open"); if (Send(id, "GET\nhttps\napi.example.com\n/slow\n") == 0) ok++; }
    Console.WriteLine("without close: accepted " + ok);
  }
  static void Handles() {
    New(Rules());
    string[] names = { "state 0", "state -1", "state 1", "state 2147483647", "state -2147483648", "close 0", "close 7", "answer 0", "write 0 0 0", "read 0 0 0 0 0", "send 0 0 0 0 0" };
    foreach (string s in names) { string[] p = s.Split(' '); var args = new long[p.Length - 1]; for (int i = 1; i < p.Length; i++) args[i - 1] = long.Parse(p[i]); Console.WriteLine(s.PadRight(28) + Thrown(() => Console.Write(I.Call(p[0], args) + " "))); }
    long id = I.Call("open"); Console.WriteLine("open -> " + id);
    string[] more = { "write I 131000 100", "write I 0 -1", "write I -1 1", "write I 131072 0", "write I 131073 0", "send I 131000 100 0 0", "send I 0 -1 0 0", "send I 0 2147483647 0 0", "read I 0 0 0 0", "read I 1 0 0 0", "read I 5 -1 0 10", "state I", "wait 1000", "wait -1", "wait 0", "answer I", "close I", "close I", "state I", "read I 0 0 0 0", "write I 0 1", "answer I" };
    foreach (string s in more) { string[] p = s.Split(' '); var args = new long[p.Length - 1]; for (int i = 1; i < p.Length; i++) args[i - 1] = p[i] == "I" ? id : long.Parse(p[i]); Console.WriteLine(s.PadRight(28) + Thrown(() => Console.Write(I.Call(p[0], args) + " "))); }
    // what the game's network says
    New(Rules());
    var weird = new Func<HttpAnswer>[] { () => null, () => new HttpAnswer { Status = 200, Body = null, Headers = null }, () => new HttpAnswer { Status = 200, Headers = new[] { "a" } }, () => new HttpAnswer { Status = 200, Headers = new string[] { null, null, "x", null, "ok", "v", "bad name", "v", "n", "v\nInjected: 1", "n2", "\u0416" } },
      () => new HttpAnswer { Status = 0 }, () => new HttpAnswer { Status = 99999 }, () => new HttpAnswer { Error = (HttpError)12345 }, () => new HttpAnswer { Error = (HttpError)(-5) }, () => new HttpAnswer { Status = 200, Body = new byte[1000001] } };
    foreach (var w in weird) { long r = I.Call("open"); Send(r, "GET\nhttps\napi.example.com\n/\n"); answers[answers.Count - 1](w()); answers[answers.Count - 1](new HttpAnswer { Status = 204 });
      string st = Thrown(() => { http.Update(); Console.Write("state " + I.Call("state", r) + " headers " + Show(Encoding.Latin1.GetString(I.Memory.Read(2000, (int)I.Call("read", r, 0, 0, 2000, 500)))) + " "); }); Console.WriteLine(st); I.Call("close", r); }
  }
  static object F(object o, string name) { return o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(o); }
  static void Held() {
    var rules = new HttpRules { Hosts = new[] { "api.example.com" }, RequestsInMinute = int.MaxValue, RequestsAtOnce = 8, BytesHeld = 60000, BytesReceived = 30000 };
    New(rules, 100000000);
    var rnd = new Random(7); var ids = new List<long>(); var waiting = new List<Action<HttpAnswer>>(); int bad = 0; var kinds = new Dictionary<string, int>(); long max = 0;
    for (int step = 0; step < 400000 && bad < 5; step++) {
      int op = rnd.Next(12); long id = ids.Count > 0 && rnd.Next(10) > 0 ? ids[rnd.Next(ids.Count)] : rnd.Next(-2, 1005);
      try {
        switch (op) {
          case 0: { long r = I.Call("open"); if (r > 0) ids.Add(r); break; }
          case 1: case 2: I.Call("write", id, rnd.Next(100000), rnd.Next(4) == 0 ? rnd.Next(20000) : rnd.Next(3000)); break;
          case 3: case 4: { int before = answers.Count; Send(id, rnd.Next(5) == 0 ? "GET\nhttps\nevil.com\n/\n" : "POST\nhttps\napi.example.com\n/\n", rnd.Next(3) == 0 ? 0 : 30000000000, rnd.Next(2)); if (answers.Count > before) waiting.Add(answers[answers.Count - 1]); break; }
          case 5: I.Call("state", id); break;
          case 6: case 7: I.Call("read", id, rnd.Next(2), rnd.Next(3) == 0 ? rnd.Next(-5, 40000) : 0, 1000, rnd.Next(40000)); break;
          case 8: I.Call("close", id); ids.Remove(id); break;
          case 9: if (waiting.Count > 0) { int k = rnd.Next(waiting.Count); waiting[k](rnd.Next(6) == 0 ? new HttpAnswer { Error = HttpError.Refused } : new HttpAnswer { Status = 200, Body = new byte[rnd.Next(4) == 0 ? rnd.Next(40000) : rnd.Next(9000)], Headers = new[] { "a", "b" } }); if (rnd.Next(3) > 0) waiting.RemoveAt(k); } break;
          case 10: http.Update(); break;
          case 11: I.Call("wait", (long)0); break;
        }
      } catch (WasmTrap e) { string k = e.Kind + " " + e.Message.Split('\n')[0]; kinds[k] = kinds.TryGetValue(k, out int c) ? c + 1 : 1; }
      catch (Exception e) { bad++; Console.WriteLine("NOT A TRAP at step " + step + " op " + op + ": " + e); }
      int held = (int)F(http, "held"); long sum = 0;
      foreach (object one in (IEnumerable)F(http, "open")) if (one != null) { sum += (int)F(one, "Length"); var an = (HttpAnswer)F(one, "Answer"); if (an != null) sum += an.Body.Length; }
      max = Math.Max(max, held);
      if (held != sum || held < 0 || held > rules.BytesHeld) { bad++; Console.WriteLine("step " + step + " op " + op + ": held " + held + ", really " + sum); }
    }
    Console.WriteLine("400000 random calls: held was always the sum of the bodies, at most " + max + " of " + rules.BytesHeld + "; wrong: " + bad);
    foreach (var k in kinds) Console.WriteLine("  trap " + k.Value + " x " + k.Key);
  }
  static void Waits() {
    New(Rules());
    Execution x = I.Begin("wait", 3600L * 1000000000);
    Console.WriteLine("first wait(1 h): done " + x.Run(100000) + ", waiting " + x.IsWaiting);
    x.Stop(); Console.WriteLine("the game stops that call (as WasmBehaviour does at a reload of a script, or the game for a window that closed)");
    for (int i = 0; i < 3; i++) { http.Update(); Execution y = I.Begin("wait", 1000L); Console.WriteLine("  a later wait(1 microsecond), after Update: " + Thrown(() => Console.Write("done " + y.Run(100000) + " "))); }
    // answer on a request that the same module closes from a second call
    New(Rules());
    long id = I.Call("open"); Execution z = I.Begin("answer", id); Console.WriteLine("answer on an unsent request: done " + z.Run(1000) + " waiting " + z.IsWaiting);
    Console.WriteLine("close from another call: " + Thrown(() => I.Call("close", id)) + "; then done " + Thrown(() => Console.Write(z.Run(1000))));
    // two calls wait for the same request
    id = I.Call("open"); Send(id, "GET\nhttps\napi.example.com\n/\n"); Execution p = I.Begin("answer", id), q = I.Begin("answer", id);
    Console.WriteLine("two answer(): " + Thrown(() => Console.Write(p.Run(1000) + " " + q.Run(1000) + " ")));
    answers[answers.Count - 1](new HttpAnswer { Status = 200 }); http.Update();
    Console.WriteLine("after the answer: " + Thrown(() => Console.Write("q " + q.Run(1000) + " p " + p.Run(1000) + " pWaiting " + p.IsWaiting)));
  }
  static void UriFuzz() {
    var rules = Rules(); rules.RequestsInMinute = int.MaxValue; rules.LettersInUrl = 2000; New(rules, 1000000000);
    var rnd = new Random(3); int went = 0, threw = 0, other = 0; string chars = "/\\@:%?#[]{}|^`\"<>.~-_=&+;,!$'()*azAZ09\u00e9\u00ff\u0080 ";
    for (int i = 0; i < 300000; i++) {
      var sb = new StringBuilder(); int n = rnd.Next(1, 30); for (int k = 0; k < n; k++) sb.Append(rnd.Next(8) == 0 ? (char)rnd.Next(1, 256) : chars[rnd.Next(chars.Length)]);
      string host = new[] { "api.example.com", "API.example.com:443", "[::1]", "api.example.com:8443", "xn--bcher-kva.example" }[rnd.Next(5)];
      string path = sb.ToString().Replace("\n", ""); long id = I.Call("open"); int before = sent.Count; Send(id, "GET\nhttps\n" + host + "\n" + path + "\n"); I.Call("close", id);
      if (sent.Count == before) continue; went++; string url = sent[before].Url;
      try { var u = new Uri(url); string want = host.ToLowerInvariant().Replace(":443", ""); string got = (u.HostNameType == UriHostNameType.IPv6 ? "[" + u.DnsSafeHost + "]" : u.Host) + (u.IsDefaultPort ? "" : ":" + u.Port);
        if (got != want || u.Scheme != "https" || u.UserInfo != "") { other++; if (other < 10) Console.WriteLine("OTHER SERVER: " + Show(url) + " -> " + got); } }
      catch (Exception e) { threw++; if (threw < 10) Console.WriteLine("Uri throws " + e.GetType().Name + " for " + Show(url)); }
      if (sent.Count > 1000) sent.Clear();
    }
    Console.WriteLine("300000 random paths: " + went + " went out; System.Uri threw for " + threw + "; another server or a user for " + other);
  }
}
