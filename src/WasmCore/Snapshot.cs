using System;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace WasmCore
{
	// The state of an instance as bytes: its memory, the globals and tables that are its own or that it imported, and which segments it dropped.
	public sealed partial class Instance
	{
		/// <summary>An instance that goes on where <see cref="Save"/> was called on another one of the same module. Its start function does not run. Where a module has much to do at its start, as QuickJS has, this is faster.</summary>
		public static Instance Continue(byte[] state, Module module, Imports imports = null, Store store = null)
		{
			var instance = new Instance(module, imports, store, false);
			instance.Restore(state);
			return instance;
		}

		// "WCS1"
		const int Magic = 0x31534357;

		/// <summary>Saves the state, for <see cref="Restore"/> or <see cref="Continue"/>. Not while the module runs.</summary>
		/// <exception cref="InvalidOperationException">A table or global refers to a function of another module or of C#, to an exception or, with garbage collection, to an object.</exception>
		public byte[] Save()
		{
			Store.Idle();
			var w = new Writer();
			w.Int(Magic); w.Int(Reader.Sum(Module.Bytes, Module.Bytes.Length));
			foreach (Extern one in Items[3])
			{
				var g = (Global)one;
				long x = Store.Globals[g.Address];
				w.Int(Type.IsReference(g.Type) ? Number(g.Type, (int)x) : (int)x); w.Int((int)(x >> 32));
#if !WASM_NO_SIMD
				if (g.Type == Type.V128) { w.Int((int)Store.GlobalsHigh[g.Address]); w.Int((int)(Store.GlobalsHigh[g.Address] >> 32)); }
#endif
			}
			foreach (Extern one in Items[1])
			{
				var t = (Table)one;
				w.Int(t.Items.Length);
				foreach (int item in t.Items) w.Int(Number(t.Type, item));
			}
			foreach (int length in DataLengths) w.Int(length);
			foreach (int[] items in Elements) w.Int(items.Length);
			// Memory: how many words are 0, how many are not, these words, and so on.
			int[] m = Main.Words;
			w.Int(m.Length);
			for (int i = 0; i < m.Length;)
			{
				int from = i;
				while (i < m.Length && m[i] == 0) i++;
				w.Int(i - from);
				from = i;
				// A single 0 between others is no reason to stop.
				while (i < m.Length && (m[i] != 0 || i + 1 < m.Length && m[i + 1] != 0)) i++;
				w.Int(i - from);
				w.Ints(m, from, i - from);
			}
			return w.Done();
		}

		/// <summary>Brings back a state that <see cref="Save"/> gave, of an instance of the same module. Not while the module runs.</summary>
		/// <exception cref="WasmTrap">The state is damaged or of another module. Part of it may be there already, so make a new instance then.</exception>
		public void Restore(byte[] state)
		{
			Store.Idle();
			try
			{
				var r = new Reader(state, 0, state.Length);
				if ((int)r.Fixed(4) != Magic || (int)r.Fixed(4) != Reader.Sum(Module.Bytes, Module.Bytes.Length)) Fail.Malformed("the state is not one of this module");
				foreach (Extern one in Items[3])
				{
					var g = (Global)one;
					long x = r.Fixed(8);
					Store.Globals[g.Address] = Type.IsReference(g.Type) ? Reference(g.Type, (int)x) : x;
#if !WASM_NO_SIMD
					if (g.Type == Type.V128) Store.GlobalsHigh[g.Address] = r.Fixed(8);
#endif
				}
				foreach (Extern one in Items[1])
				{
					var t = (Table)one;
					int length = (int)r.Fixed(4);
					if ((uint)length > (uint)(state.Length - r.P) / 4) Fail.Malformed("the state is damaged");
					if (length < t.Items.Length) { Store.Take((length - t.Items.Length) * 4L); t.Items = new int[length]; } else if (t.Grow(length - t.Items.Length, 0) < 0) Fail.Limit("table too large");
					for (int i = 0; i < length; i++) t.Items[i] = Reference(t.Type, (int)r.Fixed(4));
				}
				for (int i = 0; i < DataLengths.Length; i++) DataLengths[i] = r.Fixed(4) == 0 ? 0 : Module.Data[i].Length;
				for (int i = 0; i < Elements.Length; i++) if (r.Fixed(4) == 0) Elements[i] = new int[0]; else if (Elements[i].Length == 0) Elements[i] = Segment(Module.Elements[i]);
				int words = (int)r.Fixed(4), pages = words >> 14;
				if (words < 0 || (words & 0x3FFF) != 0) Fail.Malformed("the state is damaged");
				if (words < Main.Words.Length) { Store.Take((words - Main.Words.Length) * 4L); Main.Words = new int[words]; } else if (Main.Grow(pages - Main.Pages) < 0) Fail.Limit("memory too large");
				int[] m = Main.Words;
				for (int i = 0; i < words;)
				{
					int zeros = (int)r.Fixed(4);
					if ((uint)zeros > (uint)(words - i)) Fail.Malformed("the state is damaged");
					Array.Clear(m, i, zeros);
					i += zeros;
					int others = (int)r.Fixed(4);
					if ((uint)others > (uint)(words - i) || zeros + others == 0) Fail.Malformed("the state is damaged");
					Buffer.BlockCopy(state, r.Skip(others * 4), m, i * 4, others * 4);
					i += others;
				}
			}
			catch (Exception e) when (!(e is WasmTrap)) { throw Store.Converted(e); }
		}

		// A reference to a function as the number that the module has for it, plus 1.
		int Number(ValType type, int reference)
		{
#if !WASM_NO_FUNCTION_REFERENCES
			type = Type.Family(type);
#endif
#if !WASM_NO_GC
			// Objects are not saved. A small whole number is its own reference.
			if (reference == 0 || type != Type.Func && (reference & 1) != 0) return reference;
#else
			if (reference == 0 || type == Type.Extern) return reference;
#endif
			if (type == Type.Func)
			{
				// The functions of the module itself have numbers in a row.
				Extern[] all = Items[0];
				int last = all.Length - 1, i = last < 0 ? -1 : last - (all[last].Address - reference);
				if (i >= Module.Imported[0] && i <= last) return i + 1;
				for (i = 0; i < Module.Imported[0]; i++) if (all[i].Address == reference) return i + 1;
			}
			throw new InvalidOperationException("a table or global refers to something outside of the module");
		}

		int Reference(ValType type, int number)
		{
#if !WASM_NO_FUNCTION_REFERENCES
			ValType wanted = type;
			type = Type.Family(type);
			if (number == 0) Store.Admit(0, wanted);
#endif
#if !WASM_NO_GC
			// A whole number is a reference too, but not where only a structure, an array or an exception can stand.
			if (type != Type.Func && (number & 1) != 0) { Store.Admit(number, wanted); return number; }
			if (number == 0) return number;
#else
			if (number == 0 || type == Type.Extern) return number;
#endif
			if (type != Type.Func || (uint)(number - 1) >= (uint)Items[0].Length) Fail.Malformed("the state is damaged");
			int address = Items[0][number - 1].Address;
#if !WASM_NO_FUNCTION_REFERENCES
			Store.Admit(address, wanted);
#endif
			return address;
		}

		sealed class Writer
		{
			byte[] b = new byte[1024];
			int n;

			void Room(int more) { if (n + more > b.Length) Array.Resize(ref b, Math.Max(b.Length * 2, n + more)); }
			public void Int(int x) { Room(4); b[n++] = (byte)x; b[n++] = (byte)(x >> 8); b[n++] = (byte)(x >> 16); b[n++] = (byte)(x >> 24); }
			public void Ints(int[] from, int at, int count) { Room(count * 4); Buffer.BlockCopy(from, at * 4, b, n, count * 4); n += count * 4; }
			public byte[] Done() { Array.Resize(ref b, n); return b; }
		}
	}
}
