// One call, for count.sh: app MODULE FUNCTION NUMBER.
using System;
using System.IO;
using PocketWasm;

static class Program
{
	static int Main(string[] a)
	{
		if (a.Length < 3) return 1;
		var i = new Instance(new Module(File.ReadAllBytes(a[0])), new Imports { MissingFunctionsTrap = true });
		Console.WriteLine(i.Function(a[1]).Call(int.Parse(a[2])));
		return 0;
	}
}
