using System;
using System.Runtime.CompilerServices;

namespace WasmCore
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
    }

    /// <summary>The only exception that a module can cause.</summary>
    public sealed class WasmTrap : Exception
    {
        public TrapKind Kind { get; }
        public int Code { get; }

#if !WASM_NO_EXCEPTIONS
        // The exception of a module that nobody caught yet, and what keeps its values alive.
        internal Thrown Thrown;
#if !WASM_NO_GC
        internal Held Held;
#endif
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

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Limit(string message)
        {
            throw new WasmTrap(TrapKind.Limit, message);
        }
    }
}
