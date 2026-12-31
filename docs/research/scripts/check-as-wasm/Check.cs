// check KEY SIGNATURE DATA MODULE.wasm [hash]: how long a signature takes in C# and as WebAssembly on the core. KEY and SIGNATURE are files too.
using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using PocketWasm;

static class Program
{
	static double Best(Func<bool> run) { double best = 1e9; for (int i = 0; i < 7; i++) { var w = Stopwatch.StartNew(); if (!run()) throw new Exception("refused"); best = Math.Min(best, w.Elapsed.TotalMilliseconds); } return best; }

	static void Main(string[] a)
	{
		byte[] key = File.ReadAllBytes(a[0]), signature = File.ReadAllBytes(a[1]), data = File.ReadAllBytes(a[2]), module = File.ReadAllBytes(a[3]);
		Func<byte[], bool> asWasm = sign => {
			var one = new Instance(new Module(module)); int at = (int)one.Call("room", 96 + Math.Max(64, a.Length > 4 ? 0 : data.Length));
			one.Memory.Write(at, sign); one.Memory.Write(at + 64, key);
			if (a.Length > 4)
				using (var sum = SHA512.Create())
				{
					sum.TransformBlock(sign, 0, 32, null, 0); sum.TransformBlock(key, 0, 32, null, 0); sum.TransformFinalBlock(data, 0, data.Length);
					one.Memory.Write(at + 96, sum.Hash);
				}
			else one.Memory.Write(at + 96, data);
			return one.Call("check", data.Length) == 1;
		};
		var wrong = (byte[])signature.Clone(); wrong[3] ^= 1;
		if (asWasm(wrong) || Ed25519.Check(key, wrong, data, data.Length)) throw new Exception("a wrong signature passes");
		Console.WriteLine("| " + data.Length + " bytes | " + Best(() => Ed25519.Check(key, signature, data, data.Length)).ToString("F1") + " | " + Best(() => asWasm(signature)).ToString("F1") + " |");
	}
}
