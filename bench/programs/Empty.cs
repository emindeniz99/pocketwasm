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
	public sealed class Wasi { public string[] Arguments; public Action<int, byte[]> Write; public Imports AddTo(Imports imports, Module module) { Write(1, module.Bytes); return imports; } }
	public sealed class Loader
	{
		readonly byte[] key; readonly string folder;
		public Loader(byte[] key, string folder) { this.key = key; this.folder = folder; }
		public Module Find(string name, int version) { return folder == name ? new Module(key) : null; }
		public Module Keep(string name, byte[] file, int version) { return folder == name ? new Module(file) : null; }
	}
	public sealed class Limits { public long Fuel; }
	public sealed class Store { public Limits Limits; public Store(Limits limits) { Limits = limits; } }
	public sealed class Memory { public int Pages; }
	public sealed class Instance
	{
		public Imports Imports; public Memory Memory = new Memory();
		public byte[] State;
		public Instance(Module module, Imports imports, Store store = null) { Imports = imports; }
		public static Instance Continue(byte[] state, Module module, Imports imports, Store store) { return new Instance(module, imports, store) { State = state }; }
		public byte[] Save() { return State; }
		public long Call(string name, params long[] arguments) { return Imports.Function(new Call()) + arguments.Length; }
	}
}
