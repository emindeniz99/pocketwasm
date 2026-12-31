namespace PocketWasm
{
    /// <summary>What the modules of a <see cref="Store"/> may use. A module that wants more ends in a <see cref="WasmTrap"/>.</summary>
    public sealed class Limits
    {
        /// <summary>Steps for each call from C#. A step is about one instruction, so ten billion are some dozens of seconds.
        /// <para>When a C# function of one module calls a module of another store, that one gets at most what the first one has left, less a 64th, and the first one pays for what it used.</para></summary>
        public long Fuel = 10000000000;

        /// <summary>Bytes for memories, tables, compiled code and what is known of each function, for the whole store.
        /// <para>In a browser a call also ends when C# throws away more than 256 MB beside this: nothing is given back there before the frame ends.</para></summary>
        public long Bytes = 256 << 20;

        /// <summary>The stack for parameters, variables and intermediate values of all running functions, 8 bytes each. It begins with 1,024 and grows when a module needs more, and then counts against <see cref="Bytes"/>.</summary>
        public int Registers = 1 << 17;

        /// <summary>How deep functions may call each other. 12 bytes each, for as many as there were at once.</summary>
        public int Depth = 1 << 13;

        /// <summary>How often a C# function that a module called may call into a module again. Each time takes 600 bytes of the thread's own stack as IL2CPP code, and what the C# function takes; the smallest thread of iOS has 512 KB. Lua needs one for each pcall inside a pcall, and allows 200 itself.
        /// <para>50 in a build that clang did not optimize (Unity's C++ configuration Debug, Xcode's scheme Debug): there each time takes 3 to 7 KB. Stores that call each other on one thread count together, and the smallest limit of them holds.</para>
        /// <para>100 in a browser: Safari on a phone has 1 MB for all calls, and each time takes 2 to 4 KB of it. C# cannot catch the end of that stack, so it ends the page.</para></summary>
#if UNITY_WEBGL && !UNITY_EDITOR
        public int Nesting = 100;
#elif ENABLE_IL2CPP
        public int Nesting = Frame.IsLarge ? 50 : 250;
#else
        public int Nesting = 250;
#endif

        /// <summary>Bytes of the thread's own stack that functions may take which were compiled with the game. Also there without WASM_COMPILED: Unity refuses a player whose fields are others than those of its editor. 512 KB, and 256 in a browser.</summary>
#if UNITY_WEBGL && !UNITY_EDITOR
        public int NativeStack = 1 << 18;
#else
        public int NativeStack = 1 << 19;
#endif
    }
}
