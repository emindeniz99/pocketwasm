using System;
using System.Diagnostics;
using System.Text;

namespace WasmCore.Samples
{
	/// <summary>
	/// WASI from a plugin, wasi.wasm, instead of the part WASM_WASI of the core: a game without that part can get it as a file of 1 KB. The plugin answers the calls, and this class is what it needs of the game.
	/// Use it as <c>Wasi</c>, one for each program: <c>new WasiPlugin(plugin) { Write = .. }.AddTo(imports, program)</c>.
	/// </summary>
	public sealed class WasiPlugin
	{
		public string[] Arguments = { "main" };
		/// <summary>As "NAME=value".</summary>
		public string[] Environment = new string[0];
		/// <summary>Gets what the program writes: 1 for standard output, 2 for errors, and the bytes.</summary>
		public Action<int, byte[]> Write;
		/// <summary>Gives what the program reads: at most so many bytes, none at the end.</summary>
		public Func<int, byte[]> Read;
		/// <summary>Fills an array with random bytes.</summary>
		public Action<byte[]> Random = bytes => { for (int i = 0; i < bytes.Length; i += 6) Array.Copy(Guid.NewGuid().ToByteArray(), 0, bytes, i, Math.Min(6, bytes.Length - i)); };
		/// <summary>The time in nanoseconds since 1970.</summary>
		public Func<long> Now = () => (DateTime.UtcNow.Ticks - 621355968000000000) * 100;

		const string Name = "wasi_snapshot_preview1";
		// A program that says another type is not linked. What is not here is not supported.
		static readonly string[] functions = ("args_sizes_get ii:i args_get ii:i environ_sizes_get ii:i environ_get ii:i clock_res_get ii:i clock_time_get ili:i random_get ii:i proc_exit i: sched_yield :i " +
			"fd_write iiii:i fd_read iiii:i fd_fdstat_get ii:i fd_close i:i fd_prestat_get ii:i fd_prestat_dir_name iii:i").Split(' ');
		readonly Module module;
		Instance plugin;

		public WasiPlugin(Module plugin) { module = plugin; }

		public Imports AddTo(Imports imports, Module program)
		{
			string[] names = program.ImportNames;
			for (int i = 0; i < names.Length; i += 2)
			{
				if (names[i] != Name) continue;
				string name = names[i + 1];
				int at = functions.Length - 2;
				while (at >= 0 && functions[at] != name) at -= 2;
				if (at < 0) { imports.Add(Name, name, null, c => 58); continue; }
				string takes = functions[at + 1].Split(':')[0];
				Function answer = null;
				imports.Add(Name, name, functions[at + 1], c =>
				{
					// The plugin needs the memory of the program, which is there when the program calls for the first time.
					if (c.Caller?.Memory == null) throw new WasmTrap(TrapKind.Trap, "out of bounds memory access");
					if (plugin == null) plugin = new Instance(module, Game(c.Caller.Memory), c.Caller.Store);
					if (answer == null) answer = plugin.Function(name);
					var arguments = new long[takes.Length];
					for (int k = 0; k < arguments.Length; k++) arguments[k] = c.Long(k);
					return answer.Call(arguments);
				});
			}
			return imports;
		}

		// What wasi.c calls. Its memory is that of the program.
		Imports Game(Memory memory)
		{
			return new Imports().Add("env", "memory", memory)
				.Add("game", "texts_size", "i:l", c => (long)Texts(c.Int(0)).Length << 32 | (uint)Encoding.UTF8.GetByteCount(string.Concat(Texts(c.Int(0)))))
				.Add("game", "texts", "ii:", c =>
				{
					byte[] all = Encoding.UTF8.GetBytes(string.Concat(Texts(c.Int(0))));
					all.CopyTo(c.Memory.Slice(c.Int(1), all.Length));
					return 0;
				})
				.Add("game", "write", "iii:", c =>
				{
					Span<byte> from = c.Bytes(1);
					c.Spend(from.Length);
					if (from.Length > 0) Write?.Invoke(c.Int(0), from.ToArray());
					return 0;
				})
				.Add("game", "read", "ii:i", c =>
				{
					Span<byte> to = c.Bytes(0);
					c.Spend(to.Length);
					byte[] got = Read?.Invoke(to.Length) ?? new byte[0];
					int size = Math.Min(got.Length, to.Length);
					got.AsSpan(0, size).CopyTo(to);
					return size;
				})
				.Add("game", "random", "ii:", c =>
				{
					Span<byte> to = c.Bytes(0);
					c.Spend(to.Length);
					var bytes = new byte[to.Length];
					Random(bytes);
					bytes.CopyTo(to);
					return 0;
				})
				.Add("game", "clock", "i:l", c => c.Int(0) == 0 ? Now() : (long)(Stopwatch.GetTimestamp() * (1000000000.0 / Stopwatch.Frequency)))
				.Add("game", "exit", "i:", c => throw new WasmTrap(TrapKind.Exit, "the program ended itself", null, c.Int(0)));
		}

		string[] Texts(int which) { return Array.ConvertAll(which == 0 ? Arguments : Environment, one => one + "\0"); }
	}
}
