namespace WasmCore.Languages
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
