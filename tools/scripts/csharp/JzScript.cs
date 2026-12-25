using System;
using System.Collections.Generic;
using WasmCore;

namespace WasmCore.Scripts
{
	/// <summary>A script that JZ 1.0.3 compiled. JZ says that its form of values can change with each version, so module and class belong together.</summary>
	public sealed class JzScript : Script
	{
		// A value is a double, or a NaN that says in its upper half what it is: 0x7FF8, 4 bits for the type, 15 for details, and a place in the memory.
		const long Box = 0x7FF8L << 48, Mask = 0xFFF8L << 48;
		const int Atom = 0, Typed = 3, Text = 4;
		const long Null = Box | 1L << 32, Missing = Box | 2L << 32, False = Box | 4L << 32, True = Box | 5L << 32;
		// Details of a text: its characters are in the value itself; it is a part of another one.
		const int Short = 0x4000, Part = 0x2000;
		// Details of a typed array: one byte for each element, one that shows a part of another one; and all bits that say the type.
		const int Byte = 1, View = 8, Kind = 0x37;

		readonly Instance wasm;
		readonly Function allocate, drain, compact, mark;
		readonly Global heap, cost;
		readonly long bottom;
		int depth, calls;
		long live;
		bool broken;

		/// <param name="game">What the script can call: the functions of game.d.ts. Each gets its arguments and gives a value; an exception in it is an Error of the script.</param>
		/// <param name="limits">Without it, a call may take 100 million steps, some tenths of a second on a phone, and the script 32 MB.</param>
		public JzScript(Module module, Dictionary<string, Func<object[], object>> game, Limits limits = null) : base(game)
		{
			var imports = new Imports();
			string[] names = module.ImportNames;
			for (int i = 0; i < names.Length; i += 2)
			{
				string from = names[i], name = names[i + 1];
				if (from == "host")
				{
					// Behind the last $ stands how many arguments the function takes. For none, JZ gives one that means nothing.
					int end = name.LastIndexOf('$'), count = int.Parse(name.Substring(end + 1));
					string function = name.Substring(0, end);
					Check(function);
					imports.Add(from, name, new string('l', Math.Max(count, 1)) + ":l", c => Called(function, count, c));
				}
				else imports.Add(from, name, null, Runtime(name));
			}
			wasm = new Instance(module, imports, new Store(limits ?? new Limits { Fuel = 100000000, Bytes = 32 << 20 }));
			allocate = wasm.Export("__jz_alloc") as Function; drain = wasm.Export("__jz_mt_drain") as Function; compact = wasm.Export("__jz_compact") as Function; mark = wasm.Export("__jz_base") as Function;
			heap = wasm.Export("__jz_heap") as Global; cost = wasm.Export("__jz_g_cost") as Global;
			// The code at the top of the script.
			(wasm.Export("_initialize") as Function)?.Call();
			drain?.Call();
			bottom = Top();
		}

		long Top() { return heap == null ? 0 : (uint)heap.Value; }

		protected override object Run(string name, object[] arguments)
		{
			if (broken) throw new InvalidOperationException("the script reached a limit or broke before: take a new one");
			var f = wasm.Export(name) as Function;
			if (f == null) throw new ArgumentException("the script exports no function " + name);
			string signature = f.Signature;
			int count = signature.IndexOf(':');
			if (arguments.Length > count) throw new ArgumentException(name + " takes " + count + " arguments and got " + arguments.Length);
			bool ended = false;
			if (depth++ == 0) mark?.Call(-1);
			try
			{
				var a = new long[count];
				for (int i = 0; i < count; i++)
				{
					a[i] = i < arguments.Length ? Give(arguments[i]) : Null;
					if (signature[i] == 'd' && (a[i] & Mask) == Box && a[i] != Box) throw new ArgumentException("argument " + i + " of " + name + " is a number");
				}
				object r = Take(f.Call(a));
				if (depth == 1) { drain?.Call(); Compact(); }
				ended = true;
				return r;
			}
			catch (Exception e) when (!(e is WasmTrap)) { ended = true; throw; }
			finally { depth--; broken |= !ended; }
		}

		// JZ frees nothing of what calls keep or leave behind until somebody asks: as its own bridge for JavaScript does, after each 16th call, when there is twice as much as was alive the last time.
		// C# holds no place in the memory between two calls, so everything above the start may move.
		void Compact()
		{
			if (compact == null || (++calls & 15) != 0 || Top() - bottom <= 2 * live + 65536) return;
			long to = (uint)compact.Call(bottom);
			live = Math.Max(to - bottom, cost == null ? 0 : (uint)cost.Value);
		}

		long Called(string name, int count, Call c)
		{
			var a = new object[count];
			for (int i = 0; i < count; i++) { a[i] = Take(c.Long(i)); c.Spend(a[i] is string s ? s.Length : a[i] is byte[] b ? b.Length : 1); }
			object r = Host(name, a);
			c.Spend(r is string text ? text.Length : 1);
			return Give(r);
		}

		// What JZ expects of a browser. All but the clock is for objects of a browser, which no script gets: JZ asks for it where it cannot see what a value is.
		HostFunction Runtime(string name)
		{
			switch (name)
			{
				case "now": return c => Bits.Of(c.Int(0) == 1 ? Time : Now());
				case "rngSeed": return c => Guid.NewGuid().GetHashCode();
				case "__ext_method": case "__ext_get": return c => { throw new WasmTrap(TrapKind.Trap, "JZ knows no method or property '" + Take(c.Long(1)) + "' for this value"); };
				default: return c => { throw new WasmTrap(TrapKind.Trap, "JZ cannot do this without a browser: " + name); };
			}
		}

		long Give(object value)
		{
			switch (value)
			{
				case null: return Null;
				case bool b: return b ? True : False;
				case string s: return GiveText(s);
				case byte[] b:
					{
						int at = Allocate(16 + b.Length) + 16;
						Put(at - 16, 0); Put(at - 12, 0); Put(at - 8, b.Length); Put(at - 4, b.Length);
						b.CopyTo(wasm.Memory.Slice(at, b.Length));
						return Box | (long)Typed << 47 | (long)Byte << 32 | (uint)at;
					}
				default:
					if (value == Undefined) return Missing;
					double d = Number(value);
					return double.IsNaN(d) ? Box : Bits.Of(d);
			}
		}

		long GiveText(string s)
		{
			bool small = s.Length <= 6;
			for (int i = 0; small && i < s.Length; i++) small = s[i] < 128;
			if (small)
			{
				long r = (long)s.Length << 42;
				for (int i = 0; i < s.Length; i++) r |= (long)s[i] << i * 7;
				return Box | (long)Text << 47 | (long)Short << 32 | r;
			}
			int at = Allocate(4 + s.Length * 2) + 4;
			Put(at - 4, s.Length);
			Span<byte> to = wasm.Memory.Slice(at, s.Length * 2);
			for (int i = 0; i < s.Length; i++) { to[2 * i] = (byte)s[i]; to[2 * i + 1] = (byte)(s[i] >> 8); }
			return Box | (long)Text << 47 | (uint)at;
		}

		object Take(long value)
		{
			if ((value & Mask) != Box) return Bits.Double(value);
			int type = (int)(value >> 47) & 15, details = (int)(value >> 32) & 0x7FFF, at = (int)value;
			if (type == Atom)
				switch (value)
				{
					case Null: return null;
					case Missing: return Undefined;
					case False: return false;
					case True: return true;
					case Box: return double.NaN;
				}
			if (type == Text)
			{
				if ((details & Short) != 0)
				{
					var few = new char[(details >> 10) & 7];
					for (int i = 0; i < few.Length; i++) few[i] = (char)(value >> i * 7 & 127);
					return new string(few);
				}
				int length = (details & Part) != 0 ? details & 0x1FFF : Get(at - 4);
				if ((uint)length > 1 << 29) throw new WasmTrap(TrapKind.Trap, "a text without an end");
				Span<byte> from = wasm.Memory.Slice(at, length * 2);
				var r = new char[length];
				for (int i = 0; i < length; i++) r[i] = (char)(from[2 * i] | from[2 * i + 1] << 8);
				return new string(r);
			}
			if (type == Typed && (details & Kind) == Byte)
				return (details & View) != 0 ? wasm.Memory.Slice(Get(at + 4), Get(at)).ToArray() : wasm.Memory.Slice(at, Get(at - 8)).ToArray();
			throw new WasmTrap(TrapKind.Trap, "a value came from the script that is no number, text, boolean, null or Uint8Array: give its type in the script, then it comes as JSON");
		}

		int Allocate(int size)
		{
			if (allocate == null) throw new ArgumentException("the script has no memory for a text or bytes");
			return (int)allocate.Call(size);
		}

		int Get(int at) { Span<byte> b = wasm.Memory.Slice(at, 4); return b[0] | b[1] << 8 | b[2] << 16 | b[3] << 24; }
		void Put(int at, int value) { Span<byte> b = wasm.Memory.Slice(at, 4); for (int i = 0; i < 4; i++) b[i] = (byte)(value >> i * 8); }
	}
}
