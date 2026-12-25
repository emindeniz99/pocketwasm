#if WASM_WASI
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using WasmCore;

namespace WasmCore.Scripts
{
	/// <summary>A script that scriptc 0.6.0 compiled. While it calls a function of the game, that function cannot call it: scriptc refuses it.</summary>
	public sealed class ScriptcScript : Script
	{
		readonly Instance wasm;
		readonly Function allocate, free;
		// What the last function of the game gave, as code points, until the script has fetched it.
		int[] given = new int[16];
		string panic;
		bool runs, broken;

		/// <param name="limits">Without it, a call may take 100 million steps and the script 64 MB: scriptc takes 17 MB before the first line runs.</param>
		public ScriptcScript(Module module, Dictionary<string, Func<object[], object>> game, Limits limits = null) : base(game)
		{
			var imports = new Imports();
			new Wasi { Now = () => (long)(Now() * 1000000), Write = (stream, bytes) => Log?.Invoke(stream == 1 ? "log" : "error", Encoding.UTF8.GetString(bytes)) }.AddTo(imports, module);
			string[] names = module.ImportNames;
			for (int i = 0; i < names.Length; i += 2)
			{
				string name = names[i + 1];
				if (names[i] != "scriptc") continue;
				if (name == "panic") imports.Add("scriptc", name, "ii:", c => { panic = c.Text(0); throw new WasmTrap(TrapKind.Trap, panic); });
				else if (name == "_char") imports.Add("scriptc", name, "d:d", c => Bits.Of(Two(c.Double(0))));
				else
				{
					// Behind the last _ stands how many arguments the function takes, each a place and a length. A _ in front stands for the $ of Script's own functions, which scriptc does not allow.
					int end = name.LastIndexOf('_'), count = int.Parse(name.Substring(end + 1), CultureInfo.InvariantCulture);
					string function = name[0] == '_' ? "$" + name.Substring(1, end - 1) : name.Substring(0, end);
					Check(function);
					imports.Add("scriptc", name, new string('i', count * 2) + ":d", c => Bits.Of((double)Called(function, count, c)));
				}
			}
			wasm = new Instance(module, imports, new Store(limits ?? new Limits { Fuel = 100000000, Bytes = 64 << 20 }));
			allocate = wasm.Function("scriptc_alloc"); free = wasm.Function("scriptc_free");
			wasm.Call("_initialize");
			wasm.Call("script_init");
		}

		protected override object Run(string name, object[] arguments)
		{
			if (broken) throw new InvalidOperationException("the script reached a limit or broke before: take a new one");
			if (runs) throw new InvalidOperationException("a script of scriptc cannot be called while it calls the game");
			var f = wasm.Export("script_" + name.Replace('$', '_')) as Function;
			if (f == null) throw new ArgumentException("the script exports no function " + name);
			int count = f.Signature.IndexOf(':') / 2 - 1;
			if (arguments.Length > count) throw new ArgumentException(name + " takes " + count + " arguments and got " + arguments.Length);
			var bytes = new byte[count][];
			for (int i = 0; i < count; i++) bytes[i] = Encoding.UTF8.GetBytes(Give(i < arguments.Length ? arguments[i] : null));
			bool ended = false;
			runs = true;
			try
			{
				var a = new long[count * 2 + 2];
				for (int i = 0; i < count; i++)
				{
					a[2 * i] = Allocate(bytes[i].Length); a[2 * i + 1] = bytes[i].Length;
					bytes[i].CopyTo(wasm.Memory.Slice((int)a[2 * i], bytes[i].Length));
				}
				int slots = Allocate(8);
				a[2 * count] = slots; a[2 * count + 1] = slots + 4;
				f.Call(a);
				object r = Take(wasm.Memory.Text(Get(slots), Get(slots + 4)));
				for (int i = 0; i <= count; i++) free.Call(a[2 * i]);
				ended = true;
				return r;
			}
			finally { runs = false; broken = !ended; }
		}

		int Allocate(int size)
		{
			int at = (int)allocate.Call(size);
			if (at == 0) throw new WasmTrap(TrapKind.Limit, "the script has no more memory");
			return at;
		}

		int Get(int at) { Span<byte> b = wasm.Memory.Slice(at, 4); return b[0] | b[1] << 8 | b[2] << 16 | b[3] << 24; }

		// The number of code points, or -1 for an error.
		int Called(string name, int count, Call c)
		{
			var a = new object[count];
			for (int i = 0; i < count; i++) { c.Spend(c.Int(2 * i + 1)); a[i] = Take(c.Text(2 * i)); }
			object r = Host(name, a);
			if (r == Undefined) return -1;
			string s = Give(r);
			if (given.Length < s.Length) given = new int[s.Length];
			c.Spend(s.Length);
			int n = 0;
			for (int i = 0; i < s.Length; i++) given[n++] = char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]) ? char.ConvertToUtf32(s[i], s[++i]) : s[i];
			return n;
		}

		double Two(double at) { int i = (int)at; return (uint)i >= (uint)given.Length ? 0 : given[i] + (i + 1 < given.Length ? given[i + 1] * 2097152.0 : 0); }

		// The forms of glue.mjs.
		static string Give(object value)
		{
			switch (value)
			{
				case null: return "0";
				case bool b: return b ? "T" : "F";
				case string s: return "t" + s;
				case byte[] bytes:
					var c = new char[bytes.Length + 1];
					c[0] = 'b';
					for (int i = 0; i < bytes.Length; i++) c[i + 1] = (char)bytes[i];
					return new string(c);
				default:
					double d = Number(value);
					// The library of Unity's il2cpp loses the sign of -0 in both directions.
					return "n" + (d == 0 && double.IsNegative(d) ? "-0" : double.IsPositiveInfinity(d) ? "Infinity" : double.IsNegativeInfinity(d) ? "-Infinity" : d.ToString("R", CultureInfo.InvariantCulture));
			}
		}

		static object Take(string s)
		{
			if (s.Length > 0)
				switch (s[0])
				{
					case '0': return null;
					case 'T': return true;
					case 'F': return false;
					case 't': return s.Substring(1);
					case 'x': return Undefined;
					case 'n': return s == "n-0" ? -0.0 : s == "nInfinity" ? double.PositiveInfinity : s == "n-Infinity" ? double.NegativeInfinity : double.Parse(s.Substring(1), NumberStyles.Float, CultureInfo.InvariantCulture);
					case 'b':
						var b = new byte[s.Length - 1];
						for (int i = 0; i < b.Length; i++) b[i] = (byte)s[i + 1];
						return b;
				}
			throw new WasmTrap(TrapKind.Trap, "the module is of another version of tools/scripts/scriptc");
		}
	}
}
#endif
