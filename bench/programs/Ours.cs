using System;
using WasmCore;

static partial class Engine
{
	static Instance instance;

	static void Open(byte[] b) { instance = new Instance(new Module(b), new Imports { MissingFunctionsTrap = true }); }
	static void Put(int at, byte[] b) { b.CopyTo(instance.Memory.Bytes.Slice(at)); }

	static double Call(string name, params int[] x)
	{
		var given = new long[x.Length];
		for (int i = 0; i < x.Length; i++) given[i] = x[i];
		Function f = instance.Function(name);
		long r = f.Call(given);
		return f.Signature.EndsWith("d", StringComparison.Ordinal) ? Bits.Double(r) : r;
	}
}
