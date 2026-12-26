// The names that Size.cs uses, with nothing behind them.
using System;

namespace WasmCore
{
	public enum TrapKind { Trap }
	public sealed class WasmTrap : Exception { public TrapKind Kind; public string Report() { return Message; } }
	public struct Call { public string Text(int i) { return ""; } }
	public delegate long HostFunction(Call call);
	public sealed class Module { public byte[] Bytes; public Module(byte[] bytes) { Bytes = bytes; } }
	public sealed class Imports { public HostFunction Function; public bool MissingFunctionsTrap; public Imports Add(string module, string name, string signature, HostFunction function) { Function = function; return this; } }
	public static class Lowered { public static Imports AddTo(Imports imports) { return imports; } }
	public sealed class Wasi { public string[] Arguments; public Action<int, byte[]> Write; public Imports AddTo(Imports imports, Module module) { Write(1, module.Bytes); return imports; } }
	public delegate bool FileCheck(string name, int version, byte[] file);
	public static class Signature { public static FileCheck Of(byte[] key) { return (name, version, file) => file == key; } }
	public sealed class Loader
	{
		readonly FileCheck check; readonly string folder;
		public Loader(string folder, FileCheck check) { this.check = check; this.folder = folder; }
		public Module Find(string name, int version) { return check(folder, version, null) ? new Module(null) : null; }
		public Module Keep(string name, int version, byte[] file) { return check(name, version, file) ? new Module(file) : null; }
	}
	public sealed class Services { public string[] Arguments; public string Folder; public Action<int, byte[]> Write; public Imports AddTo(Imports imports) { Write(1, null); return imports; } }
	public sealed class Joiner { public Imports AddTo(Imports imports) { return imports.Add("wasm", "join", "", c => 0); } }
	public sealed class Limits { public long Fuel; }
	public sealed class Store { public Limits Limits; public Store(Limits limits) { Limits = limits; } }
	public sealed class Memory { public int Pages; }
	public sealed class SavedStart { readonly string path; public SavedStart(string path, int version) { this.path = path + version; } public Instance Start(Module module, Imports imports, Func<Store> store, Action<Instance> first) { var i = new Instance(module, imports, store()); if (path != null) first(i); return i; } }
	public sealed class Execution { public long Result; public bool IsWaiting { get { return Result > 1; } } public bool RunFor(double milliseconds) { return milliseconds > Result; } }
	public sealed class Stacks { Execution one; public Imports AddTo(Imports imports) { return imports.Add("stacks-1", "new", "", c => 0); } public bool Run(Execution call, long steps) { one = call; return steps > call.Result; } public void Stop() { one = null; } }
	public sealed class ComponentFile { public byte[] Bytes; public ComponentFile(byte[] bytes) { Bytes = bytes; } }
	public sealed class HostCall { public object this[int i] { get { return null; } } }
	public sealed class ComponentImports { public Func<HostCall, object> Function; public ComponentImports Add(string name, string function, Func<HostCall, object> f) { Function = f; return this; } }
	public sealed class ComponentCall { public object Result; public bool IsWaiting { get { return Result != null; } } public bool RunFor(double milliseconds) { return milliseconds > 1; } }
	public sealed class ComponentInstance
	{
		readonly ComponentImports imports;
		public ComponentInstance(ComponentFile component, ComponentImports imports) { this.imports = imports; }
		public static ComponentInstance Start(Services services, ComponentFile program, ComponentFile[] between, ComponentImports imports) { services.Write(between.Length, program.Bytes); return new ComponentInstance(program, imports); }
		public ComponentCall Begin(string name, params object[] arguments) { return new ComponentCall { Result = imports.Function(null) ?? arguments }; }
	}
	public sealed class Instance
	{
		public Imports Imports; public Memory Memory = new Memory();
		public byte[] State;
		public Instance(Module module, Imports imports, Store store = null) { Imports = imports; }
		public static Instance Continue(byte[] state, Module module, Imports imports, Store store) { return new Instance(module, imports, store) { State = state }; }
		public byte[] Save() { return State; }
		public Execution Begin(string name, params long[] arguments) { return new Execution { Result = arguments.Length }; }
		public long Call(string name, params long[] arguments) { return Imports.Function(new Call()) + arguments.Length; }
	}
}
