namespace WasmCore
{
	/// <summary>What the modules of a <see cref="Store"/> may use. A module that wants more ends in a <see cref="WasmTrap"/>.</summary>
	public sealed class Limits
	{
		/// <summary>Steps for each call from C#. A step is about one instruction, so ten billion are some dozens of seconds.</summary>
		public long Fuel = 10000000000;
		/// <summary>Bytes for memories, tables, compiled code and what is known of each function, for the whole store.</summary>
		public long Bytes = 256 << 20;
		/// <summary>The stack for parameters, variables and intermediate values of all running functions, 8 bytes each.</summary>
		public int Registers = 1 << 17;
		/// <summary>How deep functions may call each other.</summary>
		public int Depth = 1 << 13;
		/// <summary>How often a C# function that a module called may call into a module again. Each time takes some of the thread's own stack.</summary>
		public int Nesting = 16;
	}
}
