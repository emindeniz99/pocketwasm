using System; using System.Collections.Generic; using System.IO; using System.Text; using PocketWasm;
static partial class P {
  static List<HttpRequest> sent = new List<HttpRequest>(); static List<Action<HttpAnswer>> answers = new List<Action<HttpAnswer>>();
  static List<string> log = new List<string>();
  static WasiHttp http; static Instance I;
  static void New(HttpRules rules, long fuel = 10000000) {
    sent.Clear(); answers.Clear(); log.Clear();
    http = new WasiHttp(rules, (q, a) => { sent.Add(q); answers.Add(a); }) { Refused = log.Add };
    I = new Instance(new Module(File.ReadAllBytes("through.wasm")), http.AddTo(new Imports()), new Store(new Limits { Fuel = fuel }));
  }
  static byte[] L1(string s) { var b = new byte[s.Length]; for (int i = 0; i < s.Length; i++) b[i] = (byte)s[i]; return b; }
  static int Send(long id, string head, long ns = 30000000000, int body = 0) { byte[] b = L1(head); I.Memory.Write(0, b); return (int)I.Call("send", id, 0, b.Length, ns, body); }
  static string Try(string head) { long id = I.Call("open"); int before = sent.Count, r = Send(id, head); I.Call("close", id);
    return r < 0 ? ((HttpError)(-r)).ToString() : sent.Count == before + 1 ? sent[before].Method + " " + sent[before].Url + " [" + string.Join("|", sent[before].Headers) + "]" : "nothing"; }
  static string Thrown(Action act) { try { act(); } catch (Exception e) { return e.GetType().Name + ": " + e.Message.Split('\n')[0]; } return "nothing"; }
  static string Show(string s) { var sb = new StringBuilder(); foreach (char c in s) sb.Append(c < 32 || c > 126 ? "\\x" + ((int)c).ToString("x2") : c.ToString()); return sb.ToString(); }
  static int Main(string[] a) {
    string which = a.Length > 0 ? a[0] : "urls";
    if (which == "urls") Urls(); else if (which == "empty") Empty(a); else if (which == "spam") Spam(); else if (which == "atonce") AtOnce();
    else if (which == "handles") Handles(); else if (which == "held") Held(); else if (which == "waits") Waits(); else if (which == "uri") UriFuzz(); else if (which == "noservers") NoServers();
    return 0; }
  static HttpRules Rules() { return new HttpRules { Hosts = new[] { "api.example.com", "http://plain.example.com", "api.example.com:8443", "[::1]", "xn--bcher-kva.example" } }; }
  static void Urls() {
    New(Rules(), 1000000000);
    string[] heads = {
      "GET\nhttps\napi.example.com\n/\n",
      "GET\nhttps\nAPI.Example.COM:443\n/a?b=c\n",
      "GET\nhttps\napi.example.com.\n/\n",
      "GET\nhttps\napi.example.com:443:443\n/\n",
      "GET\nhttps\napi.example.com:80\n/\n",
      "GET\nhttp\napi.example.com\n/\n",
      "GET\nhttp\nplain.example.com:80\n/\n",
      "GET\nhttps\nplain.example.com\n/\n",
      "GET\nhttps\nhttp://plain.example.com\n/\n",
      "GET\nhttps\nevil.com@api.example.com\n/\n",
      "GET\nhttps\napi.example.com@evil.com\n/\n",
      "GET\nhttps\napi.example.com\n@evil.com/\n",
      "GET\nhttps\napi.example.com\n:pw@evil.com/\n",
      "GET\nhttps\napi.example.com\n.evil.com/\n",
      "GET\nhttps\napi.example.com\n//evil.com/x\n",
      "GET\nhttps\napi.example.com\n\\\\evil.com\\x\n",
      "GET\nhttps\napi.example.com\n/\\evil.com\n",
      "GET\nhttps\napi.example.com\n/a b\n",
      "GET\nhttps\napi.example.com\n/a\rb\n",
      "GET\nhttps\napi.example.com\n/a\tb\n",
      "GET\nhttps\napi.example.com\n/a#b\n",
      "GET\nhttps\napi.example.com\n/%0d%0aHost:%20evil\n",
      "GET\nhttps\napi.example.com\n/\u00e9\u00ff\n",
      "GET\nhttps\napi.example.com\n/../../x\n",
      "GET\nhttps\napi.example.com\n\n",
      "GET\nhttps\napi.example.com\n?q\n",
      "GET\nhttps\n\n/evil.com/\n",
      "GET\nhttps\n:443\n/evil.com/\n",
      "GET\nHTTPS\napi.example.com\n/\n",
      "GET\nhttps:\napi.example.com\n/\n",
      "GET\n//\napi.example.com\n/\n",
      "GET\nfile\napi.example.com\n/\n",
      "GET\nws\napi.example.com\n/\n",
      "get\nhttps\napi.example.com\n/\n",
      "GET \nhttps\napi.example.com\n/\n",
      "GET\r\nhttps\napi.example.com\n/\n",
      "CONNECT\nhttps\napi.example.com\n/\n",
      "GET\nhttps\n[::1]\n/\n",
      "GET\nhttps\n[::1]:443\n/\n",
      "GET\nhttps\n[0:0:0:0:0:0:0:1]\n/\n",
      "GET\nhttps\nb\u00fccher.example\n/\n",
      "GET\nhttps\nxn--bcher-kva.example\n/\n",
      "GET\nhttps\napi.example.com\u212a\n/\n",
      "GET\nhttps\napi.example.com:8443\n/\n",
      "GET\nhttps\napi.example.com:08443\n/\n",
      "GET\nhttps\napi.example.com\n/\nHost\nevil.com\n",
      "GET\nhttps\napi.example.com\n/\nhOsT\nevil.com\n",
      "GET\nhttps\napi.example.com\n/\nx\na\r\nHost: evil.com\n",
      "GET\nhttps\napi.example.com\n/\nx\na\rHost: evil.com\n",
      "GET\nhttps\napi.example.com\n/\nx:y\nv\n",
      "GET\nhttps\napi.example.com\n/\nx y\nv\n",
      "GET\nhttps\napi.example.com\n/\nx\n\u00e9\n",
      "GET\nhttps\napi.example.com\n/\nTransfer-Encoding\nchunked\n",
      "GET\nhttps\napi.example.com\n/\nContent-Length\n5\n",
      "GET\nhttps\napi.example.com\n/\nContent-Length\n0\n",
      "GET\nhttps\napi.example.com\n/\nContent-Length\n0\nContent-Length\n0\n",
      "GET\nhttps\napi.example.com\n/\nAuthorization\nBearer x\nCookie\na=b\nX-Forwarded-Host\nevil\nExpect\n100-continue\nVia\nx\nContent-Encoding\ngzip\nRange\nbytes=0-\nUser-Agent\nx\n",
      "GET\nhttps\napi.example.com\n/\nx\n",
      "GET\nhttps\napi.example.com\n/\nx\ny",
      "GET\nhttps\napi.example.com\n/",
      "GET\nhttps\napi.example.com\n/ok\nx\ny\nGET\nhttps\nevil.com\n/\n",
      "GET\nhttps\napi.example.com\n/\n:authority\nevil.com\n",
      "GET\nhttps\napi.example.com\n/\nx\n\n",
      "GET\nhttps\napi.example.com\n/\nx\n\tv \n",
    };
    foreach (string h in heads) Console.WriteLine(Show(h).PadRight(70) + " => " + Show(Try(h)));
    Console.WriteLine("refused log lines: " + log.Count);
  }
}
