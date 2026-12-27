using System;
using System.IO;
using Wacs.Core;
using Wacs.Core.Runtime;
using Wacs.Core.Runtime.Types;

static partial class Engine
{
	static WasmRuntime runtime;

	static void Open(byte[] b)
	{
		runtime = new WasmRuntime { UseRegisterInterpreter = true };
		runtime.RegisterModule("m", runtime.InstantiateModule(BinaryModuleParser.ParseWasm(new MemoryStream(b))));
	}

	static void Put(int at, byte[] b) { runtime.TryGetExportedMemory(("m", "memory"), out MemoryInstance m); b.CopyTo(m.AsSpan(at, b.Length)); }

	static double Call(string name, params int[] x)
	{
		runtime.TryGetExportedFunction(("m", name), out FuncAddr f);
		var given = new Value[x.Length];
		for (int i = 0; i < x.Length; i++) given[i] = x[i];
		Value[] r = runtime.CreateStackInvoker(f)(given);
		if (name == "_initialize") return 0;
		return name == "qjs_get_float64" || name == "run" || name == "planets" || name == "matrix" || name == "particles" ? (double)r[0] : (int)r[0];
	}
}
