#if WASM_WASI
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace WasmCore
{
	/// <summary>The part of WASI preview 1 that programs of C, Rust and others need to start and to print: arguments, variables of the environment, the clock, random bytes, the standard streams, the end.
	/// No files and no network: a call for them says that it is not supported.</summary>
	public sealed class Wasi
	{
		/// <summary>The arguments of the program, the first one is its name.</summary>
		public string[] Arguments = { "main" };
		/// <summary>Variables of the environment, as "NAME=value".</summary>
		public string[] Environment = new string[0];
		/// <summary>Gets what the program writes: 1 for standard output, 2 for errors, and the bytes.</summary>
		public Action<int, byte[]> Write;
		/// <summary>Gives what the program reads: at most so many bytes, none at the end.</summary>
		public Func<int, byte[]> Read;
		/// <summary>Fills an array with random bytes. Without it they come from new GUIDs, whose bytes the system chooses.</summary>
		public Action<byte[]> Random;
		/// <summary>The time in nanoseconds since 1970. Without it, the clock of the system.</summary>
		public Func<long> Now;

		const string Name = "wasi_snapshot_preview1";
		const int Success = 0, BadFile = 8, Invalid = 28, NotSupported = 58;

		/// <summary>Gives a module what it imports of WASI.</summary>
		public Imports AddTo(Imports imports, Module module)
		{
			string[] names = module.ImportNames;
			for (int i = 0; i < names.Length; i += 2)
			{
				if (names[i] != Name) continue;
				HostFunction f = Find(names[i + 1]);
				imports.Add(Name, names[i + 1], null, f);
			}
			return imports;
		}

		/// <summary>Runs a program: its function _start. Gives the number that it ends with.</summary>
		public static int Run(Instance instance)
		{
			try { instance.Call("_start"); return 0; }
			catch (WasmTrap e) when (e.Kind == TrapKind.Exit) { return e.Code; }
		}

		HostFunction Find(string name)
		{
			switch (name)
			{
				case "args_sizes_get": return c => Sizes(c, Arguments);
				case "args_get": return c => List(c, Arguments);
				case "environ_sizes_get": return c => Sizes(c, Environment);
				case "environ_get": return c => List(c, Environment);
				case "clock_res_get": return c => { Put(c, c.Int(1), 1000L); return Success; };
				case "clock_time_get": return c => { Put(c, c.Int(2), Time(c.Int(0))); return c.Int(0) > 3 ? Invalid : Success; };
				case "random_get":
					return c =>
					{
						c.Spend(c.Int(1));
						Span<byte> to = c.Bytes(0);
						Bytes(to.Length).CopyTo(to);
						return Success;
					};
				case "proc_exit": return c => throw new WasmTrap(TrapKind.Exit, "the program ended itself", null, c.Int(0));
				case "sched_yield": return c => Success;
				case "fd_write": return c => Stream(c, true);
				case "fd_read": return c => Stream(c, false);
				case "fd_close": case "fd_prestat_get": case "fd_prestat_dir_name": return c => BadFile;
				// A stream that is no file: writing is allowed, moving in it is not.
				case "fd_fdstat_get":
					return c =>
					{
						if ((uint)c.Int(0) > 2) return BadFile;
						int at = c.Int(1);
						Put(c, at, 2); Put(c, at + 8, 0x40 | 0x02); Put(c, at + 16, 0);
						return Success;
					};
				default: return c => NotSupported;
			}
		}

		static void Put(Call c, int at, long value) { Span<byte> b = c.Memory.Slice(at, 8); for (int i = 0; i < 8; i++) b[i] = (byte)(value >> i * 8); }
		static void Put(Call c, int at, int value) { Span<byte> b = c.Memory.Slice(at, 4); for (int i = 0; i < 4; i++) b[i] = (byte)(value >> i * 8); }
		static int Get(Call c, int at) { Span<byte> b = c.Memory.Slice(at, 4); return b[0] | b[1] << 8 | b[2] << 16 | b[3] << 24; }

		long Time(int clock)
		{
			if (clock == 0) return Now != null ? Now() : (DateTime.UtcNow.Ticks - 621355968000000000) * 100;
			return (long)(Stopwatch.GetTimestamp() * (1000000000.0 / Stopwatch.Frequency));
		}

		byte[] Bytes(int count)
		{
			var r = new byte[count];
			if (Random != null) { Random(r); return r; }
			// Of the 16 bytes of a GUID, 7 and 8 have fixed bits, so take the first six.
			for (int i = 0; i < count; i += 6) Array.Copy(Guid.NewGuid().ToByteArray(), 0, r, i, Math.Min(6, count - i));
			return r;
		}

		static long Sizes(Call c, string[] texts)
		{
			int size = 0;
			foreach (string one in texts) size += Encoding.UTF8.GetByteCount(one) + 1;
			Put(c, c.Int(0), texts.Length); Put(c, c.Int(1), size);
			return Success;
		}

		static long List(Call c, string[] texts)
		{
			int at = c.Int(1);
			for (int i = 0; i < texts.Length; i++)
			{
				byte[] b = Encoding.UTF8.GetBytes(texts[i] + "\0");
				Put(c, c.Int(0) + i * 4, at);
				b.CopyTo(c.Memory.Slice(at, b.Length));
				at += b.Length;
			}
			return Success;
		}

		// The buffers are a list of places and lengths.
		long Stream(Call c, bool write)
		{
			int stream = c.Int(0), list = c.Int(1), count = c.Int(2), all = 0;
			if (write ? stream != 1 && stream != 2 : stream != 0) return BadFile;
			// A count of more than 2^31 ends at the end of the memory.
			for (int i = 0; i != count; i++)
			{
				int at = Get(c, list + i * 8), size = Get(c, list + i * 8 + 4);
				Span<byte> part = c.Memory.Slice(at, size);
				c.Spend(size + 16);
				if (write) { if (size > 0) Write?.Invoke(stream, part.ToArray()); all += size; continue; }
				byte[] got = Read?.Invoke(size) ?? new byte[0];
				if (got.Length > size) Array.Resize(ref got, size);
				got.CopyTo(part);
				all += got.Length;
				if (got.Length < size) break;
			}
			Put(c, c.Int(3), all);
			return Success;
		}
	}
}
#endif
