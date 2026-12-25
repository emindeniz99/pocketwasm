using System;
using System.Collections.Generic;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace WasmCore
{
	/// <summary>Where instances live: they share the limits and the stack, and can import from each other. For one thread at a time. What was made in a store lives as long as the store.</summary>
	public sealed partial class Store
	{
		readonly Limits limits;
#if WASM_NO_FUNCTION_REFERENCES
		readonly Dictionary<string, FuncType> types = new Dictionary<string, FuncType>(NameHash.Compare);
#endif
		// The first one stays empty: 0 is null.
		internal Function[] Functions = new Function[16];
		internal long[] Globals = new long[16];
#if !WASM_NO_SIMD
		internal long[] GlobalsHigh = new long[16];
#endif
		Table[] tables = new Table[4];
		int functionCount = 1, globalCount, tableCount;
		long taken;
		internal readonly Memory NoMemory;

		// How many calls from C# are open, whether C# code of the user runs, the first register that nobody uses.
		int nesting, top, depth;
		bool inHost;
		// Registers of all running functions, and where to go on after a call.
		internal readonly long[] Stack;
		// Three for each call: the function, its next instruction, its first register.
		readonly int[] frames;
		// The number of instructions of the longest function.
		internal int Longest;

		public Store(Limits limits = null)
		{
			this.limits = limits = limits ?? new Limits();
			Fuel = limits.Fuel;
			Stack = new long[limits.Registers];
			frames = new int[limits.Depth * 3 + 3];
			NoMemory = new Memory(this, 0L, 0L);
		}

		/// <summary>The steps that are left. Each call from outside starts with <see cref="Limits.Fuel"/>; a function of C# may add or take some.</summary>
		public long Fuel;

		/// <summary>The bytes that count against <see cref="Limits.Bytes"/>.</summary>
		public long BytesUsed { get { return taken; } }

		// So that the place in the code can be added: see Run.
		const long MostFuel = long.MaxValue / 2;

		// What C# starts gets the fuel for a call. What a module starts through C# shares its own.
		internal void Refuel() { if (nesting == 0) Fuel = Math.Min(limits.Fuel, MostFuel); }

		// False when the limit does not allow it.
		internal bool Take(long bytes)
		{
			if (taken + bytes > limits.Bytes) return false;
			taken += bytes;
			return true;
		}

		internal void Take(long bytes, string what) { if (!Take(bytes)) Fail.Limit("too much memory: " + what); }

		// For a list that grows and is counted when it is done.
		internal void Room(long bytes) { if (taken + bytes > limits.Bytes) Fail.Limit("too much memory: code"); }

		internal void Idle() { if (nesting > 0) throw new InvalidOperationException("a module of the store is running"); }

#if WASM_NO_FUNCTION_REFERENCES
		internal FuncType Intern(FuncType type)
		{
			if (!types.TryGetValue(type.Key, out FuncType known))
			{
				known = new FuncType(type.Params, type.Results) { Id = types.Count };
				types.Add(type.Key, known);
			}
			return known;
		}
#endif

		internal void Add(Function f)
		{
			Take(128, "functions");
			if (functionCount == Functions.Length) Array.Resize(ref Functions, functionCount * 2);
			f.Address = functionCount;
			Functions[functionCount++] = f;
		}

		internal int AddGlobal(long value)
		{
			Take(64, "globals");
			if (globalCount == Globals.Length)
			{
				Array.Resize(ref Globals, globalCount * 2);
#if !WASM_NO_SIMD
				Array.Resize(ref GlobalsHigh, globalCount * 2);
#endif
			}
			Globals[globalCount] = value;
			return globalCount++;
		}

		internal int AddTable(Table table)
		{
			Take(64, "tables");
			if (tableCount == tables.Length) Array.Resize(ref tables, tableCount * 2);
			tables[tableCount] = table;
			return tableCount++;
		}

		// Whether size elements from at are inside length.
		internal void Within(long at, long size, long length, string message) { if (at + size > length) Fail.Trap(message); }

		// ---- calls from C#

		internal long Call(Function f, long[] arguments, long[] results)
		{
			ValType[] parameters = f.Type.Params, gives = f.Type.Results;
			int at = top, was = depth;
			bool host = inHost;
			Refuel();
			if (nesting > limits.Nesting) Fail.Limit("C# and the module call each other too deep");
			if (at + Math.Max(parameters.Length, gives.Length) >= Stack.Length) Fail.Limit("call stack exhausted");
			int n = 0;
			for (int i = 0; i < parameters.Length; i++)
			{
#if !WASM_NO_FUNCTION_REFERENCES
				if (n < arguments.Length && Type.IsReference(parameters[i])) Admit(arguments[n], parameters[i]);
#endif
				if (n < arguments.Length) Stack[at + i] = arguments[n];
				n++;
#if !WASM_NO_SIMD
				if (parameters[i] == Type.V128) { if (n < arguments.Length) High()[at + i] = arguments[n]; n++; }
#endif
			}
			if (n != arguments.Length) throw new ArgumentException("the function takes " + n + " arguments and got " + arguments.Length);
#if !WASM_NO_GC
			// C# may have given out many references since the last call. Only now those that it passes on have a place where the collector sees them.
			if (crowded && nesting == 0) Collect(at + n);
#endif
			nesting++; inHost = false;
			bool ended = false;
			try { if (f.Host != null) CallHost(f, at, null); else Run(f, at); ended = true; }
			catch (Exception e) when (!inHost && !(e is WasmTrap)) { throw Converted(e); }
			finally
			{
				// Where it stopped, Fuel may have up to one function too much: see Run.
				if (!ended) Fuel -= Longest;
				nesting--; inHost = host; top = at; depth = was;
			}
			if (results != null)
			{
				n = 0;
				for (int i = 0; i < gives.Length; i++)
				{
					results[n++] = Bits.Clean(Stack[at + i], gives[i]);
#if !WASM_NO_SIMD
					if (gives[i] == Type.V128) results[n++] = High()[at + i];
#endif
				}
			}
			return gives.Length > 0 ? Bits.Clean(Stack[at], gives[0]) : 0;
		}

		// The arguments stand from at on, and the results go there.
		void CallHost(Function f, int at, Instance caller)
		{
			int end = at + Math.Max(f.Type.Params.Length, f.Type.Results.Length);
			if (end >= Stack.Length) Fail.Limit("call stack exhausted");
#if !WASM_NO_GC
			if (crowded) Collect(end);
#endif
			top = end; inHost = true;
			long r = f.Host(new Call(this, caller, f.Type, at));
			inHost = false;
			// It may have caught that a call inside ran out of fuel. Without new fuel this call ends too.
			if (Fuel < 0) Spend(0);
			Fuel = Math.Min(Fuel, MostFuel);
			ValType[] gives = f.Type.Results;
			if (gives.Length > 0) Stack[at] = r;
#if !WASM_NO_FUNCTION_REFERENCES
			for (int i = 0; i < gives.Length; i++) if (Type.IsReference(gives[i])) Admit(Stack[at + i], gives[i]);
#endif
		}

		// What the core or .NET throws because of what a module does. The checks of arrays are the checks of the memory.
		internal static WasmTrap Converted(Exception e)
		{
			if (e is IndexOutOfRangeException) return new WasmTrap(TrapKind.Trap, "out of bounds memory access", e);
			if (e is OutOfMemoryException) return new WasmTrap(TrapKind.Limit, "the device has no more memory", e);
			return new WasmTrap(TrapKind.Trap, e.Message, e);
		}
	}
}
