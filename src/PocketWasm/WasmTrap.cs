using System;
using System.Runtime.CompilerServices;

namespace PocketWasm
{
    /// <summary>Why a module was refused or stopped.</summary>
    public enum TrapKind
    {
        /// <summary>The bytes are no module.</summary>
        Malformed,

        /// <summary>The module breaks a rule of the standard, such as a wrong type.</summary>
        Invalid,

        /// <summary>An import is missing or is of another type.</summary>
        Unlinkable,

        /// <summary>The program did something that has no result, such as a division by zero.</summary>
        Trap,

        /// <summary>A limit is reached: time, memory, stack.</summary>
        Limit,

        /// <summary>The program threw an exception that it does not catch.</summary>
        Exception,

        /// <summary>The program ended itself; <see cref="WasmTrap.Code"/> is what it said.</summary>
        Exit,

        /// <summary>The core itself made a mistake: please report it. A wrong module that nobody checked does the same: one that was read with check = false, or in a build with WASM_NO_VALIDATOR.</summary>
        Engine,
    }

    /// <summary>The only exception that a module can cause.</summary>
    public sealed class WasmTrap : Exception
    {
        public readonly TrapKind Kind;
        public readonly int Code;

#if !WASM_NO_EXCEPTIONS
        // The exception of a module that nobody caught yet, and what keeps its values alive.
        internal Thrown Thrown;
#if !WASM_NO_GC
        internal Held Held;
#endif
#endif

#if !WASM_NO_TRACES
        internal Trace Way;

        /// <summary>The calls that the trap ended, the innermost first, as browsers print them: "at buy (event:wasm-function[12]:0x1a2)", the last being the offset of the instruction in the file. "" when no function ran.
        /// tools/where.mjs of the repository finds the lines of the source for it. The text is made when you ask for the first time, which takes as long as the first call of these functions did. Ask on the thread of the store.
        /// Until the trap is forgotten, it keeps the instances.</summary>
        public string Calls
        {
            get { return Way == null ? "" : Way.ToString(); }
        }

        /// <summary>What a game can log or send home: the trap, the module, about how many steps it ran, how much memory its store held, and the calls. Nothing of what the module worked with, but the message of an exception is in it: of your own C#, and of a plugin that takes a class with [Guest] in Kotlin.</summary>
        public string Report()
        {
            var r = new System.Text.StringBuilder();
            r.Append(Kind).Append(": ").Append(Message).Append('\n');
            if (Way != null)
            {
                Module module = Way.Outermost?.Module;
                if (module != null && module.Name != null)
                    r.Append("module: ").Append(module.Name).Append('\n');
                if (Way.Steps >= 0)
                    r.Append("steps: ").Append(Way.Steps).Append('\n');
                r.Append("bytes: ").Append(Way.Bytes).Append('\n').Append(Calls);
            }
            return r.ToString();
        }

        public override string ToString()
        {
            return Way == null ? base.ToString() : base.ToString() + "\n" + Calls;
        }
#endif

        public WasmTrap(TrapKind kind, string message, Exception inner = null, int code = 0)
            : base(message, inner)
        {
            Kind = kind;
            Code = code;
        }
    }

    // A call of these is a few bytes of machine code; a throw at each place would be dozens.
    static class Fail
    {
#if !UNITY_5_3_OR_NEWER
        // Not in Unity: the component WasmBehaviour sets Write there, and a game would pay for the class Console.
        public static void Unheard(ref bool isTold)
        {
            if (!isTold)
                Console.Error.WriteLine(
                    "PocketWasm: the program prints, and nobody listens. Set Write, to (stream, bytes) => { } when that is right"
                );
            isTold = true;
        }
#endif

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Malformed(string message)
        {
            throw new WasmTrap(TrapKind.Malformed, message);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Invalid(string message)
        {
            throw new WasmTrap(TrapKind.Invalid, message);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Unlinkable(string message)
        {
            throw new WasmTrap(TrapKind.Unlinkable, message);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Trap(string message)
        {
            throw new WasmTrap(TrapKind.Trap, message);
        }

        // The official tests compare the beginning of a message. What to do next stands behind it.
#if UNITY_5_3_OR_NEWER
        public const string NoFuel =
            "out of fuel: more steps than Limits.Fuel, or than one of the two fields Million Steps of the component. Look for an endless loop, and raise the number if there is none.";
#else
        public const string NoFuel = "out of fuel: more steps than Limits.Fuel. An endless loop?";
#endif
        public const string NoMagic = "magic header not detected: no .wasm file. A web page, zipped, text?";

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Limit(string message)
        {
            throw new WasmTrap(TrapKind.Limit, message);
        }

        // Mistakes of the game, and not of a module.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void State(string message)
        {
            throw new InvalidOperationException(message);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Argument(string message)
        {
            throw new ArgumentException(message);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void IfNull(object given, string name)
        {
            if (given == null)
                throw new ArgumentNullException(name);
        }

        // For what counts against Limits.Bytes.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Memory(string what)
        {
            Limit("too much memory: " + what + ", above Limits.Bytes");
        }
    }
}
