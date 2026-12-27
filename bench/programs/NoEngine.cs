// The Engine of Loads.cs with nothing behind it, for engine-sizes.sh: what the program takes without an engine.
static partial class Engine
{
	static byte[] file;

	static void Open(byte[] b) { file = b; }
	static void Put(int at, byte[] b) { file = b; }
	static double Call(string name, params int[] x) { return name.Length + x.Length + file.Length; }
}
