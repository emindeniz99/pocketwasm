// Our JavaScript engine in C#, which is not public yet, in the place of a WebAssembly engine: it runs the scripts of Loads.cs itself, so only those can be timed.
using System;
using System.Text;

static partial class Engine
{
	static JsEngine.Engine engine;
	static byte[] text;
	static double result;

	static void Open(byte[] b) { }
	static void Put(int at, byte[] b) { text = b; }

	static double Call(string name, params int[] x)
	{
		switch (name)
		{
			case "qjs_init": engine = new JsEngine.Engine(); return 0;
			case "_initialize": case "wasm_malloc": return 0;
			case "qjs_eval":
				var v = engine.Run(Encoding.UTF8.GetString(text, 0, x[1]));
				result = v.Type == JsEngine.JsType.Number ? v.AsNumber() : 0;
				return 0;
			case "qjs_get_float64": return result;
			default: throw new NotSupportedException(name);
		}
	}
}
