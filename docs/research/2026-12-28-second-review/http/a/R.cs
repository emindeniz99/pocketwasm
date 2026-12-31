using System; using System.IO; using PocketWasm;
static partial class P {
  // As WasmBehaviour with its defaults and no server in the list: 20 million steps for a frame, Refused writes a warning.
  static void NoServers() {
    New(new HttpRules(), 20000000); int lines = 0; string line = ""; http.Refused = why => { lines++; line = why; };
    Console.WriteLine("Hosts is empty. A request: " + Try("GET\nhttps\napi.example.com\n/\n") + ", sent " + sent.Count + ", last line: " + line);
    long id = I.Call("open"); I.Call("write", id, 0, 16000); lines = 0;
    Execution x = I.Begin("spam", id, 2000000000);
    var w = System.Diagnostics.Stopwatch.StartNew(); bool done = x.Run(20000000);
    Console.WriteLine("one slice of 20,000,000 steps (Million Steps Per Frame = 20): done " + done + ", steps " + x.Steps + ", Refused called " + lines + " times, " + w.ElapsedMilliseconds + " ms with an empty callback; the line: " + line);
    // the dearest way to be refused, for comparison
    New(new HttpRules(), 20000000); lines = 0; http.Refused = why => { lines++; line = why; };
    byte[] b = L1("GET\nhttps\nevil.example\n/\n"); I.Memory.Write(0, b);
    Execution y = I.Begin("sendclose", 2000000000, b.Length); y.Run(20000000);
    Console.WriteLine("with send to a server that is not listed: Refused called " + lines + " times in one slice; the line: " + line);
  }
}
