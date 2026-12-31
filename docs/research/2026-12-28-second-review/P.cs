using System; using System.Collections.Generic; using System.IO; using System.Diagnostics; using PocketWasm;
static partial class P {
  public static byte[] Wat(string text) {
    string dir = Path.Combine(Path.GetTempPath(), "second-review"); Directory.CreateDirectory(dir);
    string name = dir + "/" + Math.Abs(text.GetHashCode()) + "-" + text.Length;
    using (var sha = System.Security.Cryptography.SHA256.Create()) name = dir + "/" + BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Replace("-", "").Substring(0, 16);
    if (!File.Exists(name + ".wasm")) {
      File.WriteAllText(name + ".wat", text);
      var p = Process.Start(new ProcessStartInfo("wasm-tools", "parse " + name + ".wat -o " + name + ".wasm") { RedirectStandardError = true });
      string err = p.StandardError.ReadToEnd(); p.WaitForExit();
      if (p.ExitCode != 0) throw new Exception("wat: " + err);
    }
    return File.ReadAllBytes(name + ".wasm");
  }
  public static string Here = Environment.GetEnvironmentVariable("REVIEW") ?? ".";
  static int Main(string[] a) {
    switch (a.Length > 0 ? a[0] : "") {
      case "pause": return PauseFuzz(a);
      case "kept": return KeptTest(a); case "stk": return StkTest(a); case "meta": return Meta(a); case "stf": return StfFuzz(a);
      default: Console.WriteLine("?"); return 1;
    }
  }
}
