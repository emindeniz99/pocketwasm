using System;

namespace WasmCore
{
	/// <summary>A module that runs: with its memory, its variables and what it imported.</summary>
	public sealed class Instance
	{
		public readonly Module Module;
		public readonly Store Store;
		// By the numbers that the module uses. Functions: their addresses in the store.
		internal readonly FuncType[] Types;
		internal readonly int[] Functions;
		internal readonly Table[] Tables;
		internal readonly Memory[] Memories;
		internal readonly Global[] Globals;
#if WASM_EXCEPTIONS
		internal readonly Tag[] Tags;
#endif
		// The memory that instructions mean. Without one, an empty one, so that nobody has to ask.
		internal readonly Memory Main;
		// Segments for memory.init and table.init. Length 0 after they were dropped.
		internal readonly int[] DataLengths;
		internal readonly int[][] Elements;

		/// <summary>Links a module and runs its start function.</summary>
		/// <param name="store">Where it lives. Modules that import from each other share one; without it the instance gets its own.</param>
		public Instance(Module module, Imports imports = null, Store store = null)
		{
			Module = module ?? throw new ArgumentNullException(nameof(module));
			Store = store = store ?? new Store();
			try
			{
				Types = new FuncType[module.Types.Length];
				for (int i = 0; i < Types.Length; i++) Types[i] = store.Intern(module.Types[i]);
				var given = new Extern[module.Imports.Length];
				for (int i = 0; i < given.Length; i++) given[i] = (imports ?? new Imports()).Find(store, module.Imports[i]);
				Functions = new int[module.Items[0].Length];
				Tables = new Table[module.Items[1].Length];
				Memories = new Memory[module.Items[2].Length];
				Globals = new Global[module.Items[3].Length];
				int f = 0, t = 0, m = 0, g = 0;
#if WASM_EXCEPTIONS
				Tags = new Tag[module.Items[4].Length];
				int e = 0;
#endif
				foreach (Extern one in given)
				{
					if (one is Function function) Functions[f++] = function.Address;
					else if (one is Table table) Tables[t++] = table;
					else if (one is Memory memory) Memories[m++] = memory;
					else if (one is Global global) Globals[g++] = global;
#if WASM_EXCEPTIONS
					else if (one is Tag tag) Tags[e++] = tag;
#endif
				}
				for (int i = 0; f < Functions.Length; f++, i += 2)
				{
					FuncType type = store.Intern(module.Items[0][f].Function);
					Functions[f] = new Function(store, type, this, null) { Start = module.Bodies[i], End = module.Bodies[i + 1] }.Address;
				}
				for (; t < Tables.Length; t++) { Item one = module.Items[1][t]; Tables[t] = new Table(store, one.Type, one.Min, one.Max); }
				for (; m < Memories.Length; m++) { Item one = module.Items[2][m]; Memories[m] = new Memory(store, one.Min, one.Max); }
				Main = m > 0 ? Memories[0] : store.NoMemory;
#if WASM_EXCEPTIONS
				for (; e < Tags.Length; e++) Tags[e] = new Tag(store, store.Intern(module.Items[4][e].Function));
#endif
				var r = new Reader(module.Bytes, 0, module.Bytes.Length);
				for (; g < Globals.Length; g++)
				{
					Item one = module.Items[3][g];
					Globals[g] = new Global(store, one.Type, one.Mutable, Constant(r, one.At));
#if WASM_SIMD
					store.GlobalsHigh[Globals[g].Address] = r.High;
#endif
				}
				DataLengths = new int[module.Data.Length];
				Elements = new int[module.Elements.Length][];
				for (int i = 0; i < Elements.Length; i++)
				{
					Segment one = module.Elements[i];
					var items = Elements[i] = new int[one.Declared ? 0 : one.Length];
					store.Take(items.Length * 4L, "elements");
					r.P = one.Start;
					for (int k = 0; k < items.Length; k++) items[k] = one.Constants ? (int)module.Constant(r, this) : Functions[r.U()];
				}
				for (int i = 0; i < Elements.Length; i++)
				{
					Segment one = module.Elements[i];
					if (!one.Active) continue;
					Table table = Tables[one.Target];
					int to = (int)Constant(r, one.Offset);
					store.Within((uint)to, one.Length, table.Items.Length, "out of bounds table access");
					Array.Copy(Elements[i], 0, table.Items, to, one.Length);
					Elements[i] = new int[0];
				}
				for (int i = 0; i < DataLengths.Length; i++)
				{
					Segment one = module.Data[i];
					DataLengths[i] = one.Length;
					if (!one.Active) continue;
					int to = (int)Constant(r, one.Offset), size = Memories[one.Target].Words.Length * 4;
					store.Within((uint)to, one.Length, size, "out of bounds memory access");
					Buffer.BlockCopy(module.Bytes, one.Start, Memories[one.Target].Words, to, one.Length);
					DataLengths[i] = 0;
				}
			}
			catch (Exception e) when (!(e is WasmTrap)) { throw Store.Converted(e); }
			if (module.Start >= 0) Store.Call(store.Functions[Functions[module.Start]], new long[0], null);
		}

		long Constant(Reader r, int at) { r.P = at; return Module.Constant(r, this); }

		// The value of a global for a constant.
		internal long Global(int i, Reader r)
		{
			int at = Globals[i].Address;
#if WASM_SIMD
			r.High = Store.GlobalsHigh[at];
#endif
			return Store.Globals[at];
		}

		internal Extern At(Item export)
		{
			int i = export.At;
			switch (export.Kind)
			{
				case ExternKind.Function: return Store.Functions[Functions[i]];
				case ExternKind.Table: return Tables[i];
				case ExternKind.Memory: return Memories[i];
#if WASM_EXCEPTIONS
				case ExternKind.Tag: return Tags[i];
#endif
				default: return Globals[i];
			}
		}

		/// <summary>An export by its name, or null.</summary>
		public Extern Export(string name) { return Module.ExportsByName.TryGetValue(name, out Item one) ? At(one) : null; }

		/// <summary>A function that the module exports. Keep it when you call it often.</summary>
		public Function Function(string name)
		{
			var f = Export(name) as Function;
			if (f == null) Fail.Unlinkable("the module exports no function " + name);
			return f;
		}

		/// <summary>Calls an exported function, for example <c>Call("add", 2, 3)</c>.</summary>
		public long Call(string name, params long[] arguments) { return Function(name).Call(arguments); }

		/// <summary>The memory of the module, or null.</summary>
		public Memory Memory { get { return Memories.Length > 0 ? Memories[0] : null; } }
	}
}
