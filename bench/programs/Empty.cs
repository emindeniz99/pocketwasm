// The names that Size.cs uses, with nothing behind them.
using System;

namespace WasmCore
{
	public enum TrapKind { Trap }
	public sealed class WasmTrap : Exception { public TrapKind Kind; }
	public struct Call { public string Text(int i) { return ""; } }
	public delegate long HostFunction(Call call);
	public sealed class Module { public byte[] Bytes; public Module(byte[] bytes) { Bytes = bytes; } }
	public sealed class Imports { public HostFunction Function; public Imports Add(string module, string name, string signature, HostFunction function) { Function = function; return this; } }
	public sealed class Limits { public long Fuel; }
	public sealed class Store { public Limits Limits; public Store(Limits limits) { Limits = limits; } }
	public sealed class Memory { public int Pages; }
	public sealed class Instance
	{
		public Imports Imports; public Memory Memory = new Memory();
		public Instance(Module module, Imports imports, Store store) { Imports = imports; }
		public long Call(string name, params long[] arguments) { return Imports.Function(new Call()) + arguments.Length; }
	}
}
