#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Languages
{
    /// <summary>Calls a function that the module chose, so it can have any type.</summary>
    static class Calls
    {
        public static long Call(Function function, params long[] arguments)
        {
            if (function == null)
                throw new WasmTrap(TrapKind.Trap, "no function");
            if (function.Signature.IndexOf(':') != arguments.Length)
                throw new WasmTrap(
                    TrapKind.Trap,
                    "the module has this function with "
                        + function.Signature.IndexOf(':')
                        + " parameters and not with "
                        + arguments.Length
                );
            return function.Call(arguments);
        }
    }
}
