using System;
using WaaS.Runtime;

static partial class Engine
{
	static Instance instance;
	static ExecutionContext context;

	// The functions that QuickJS imports are functions of its own here (without-imports.py), so nothing is missing.
	static void Open(byte[] b) { instance = new Instance(WaaS.Models.Module.Create(new ReadOnlySpan<byte>(b)), new Imports()); context = new ExecutionContext(null); }
	static void Put(int at, byte[] b) { b.CopyTo(instance.GetMemory(0).Slice(at)); }

	static double Call(string name, params int[] x)
	{
		instance.TryGetExport(name, out IInvocableFunction f);
		var items = new StackValueItem[Math.Max(1, x.Length)];
		for (int i = 0; i < x.Length; i++) items[i] = new StackValueItem(x[i]);
		context.Invoke(f, items.AsSpan(0, x.Length));
		if (name == "_initialize") return 0;
		context.TakeResults(items.AsSpan(0, 1));
		return name == "qjs_get_float64" || name == "run" || name == "planets" || name == "matrix" || name == "particles" ? items[0].ExpectValueF64() : (int)items[0].ExpectValueI32();
	}
}
