// Written by tools/sizes.py of the repository. Do not edit.
namespace WasmCore.Editor
{
    static class WasmSizes
    {
        /// <summary>What a part adds to the download of a phone, in bytes: with the stripping level High, and with Minimal.</summary>
        public static int Of(string symbol, bool isHigh)
        {
            switch (symbol)
            {
                case "FULL": return isHigh ? 187684 : 192730;
                case "TINY": return isHigh ? 116243 : 125703;
                case "WASM_NO_VALIDATOR": return isHigh ? 12829 : 11595;
                case "WASM_NO_SIMD": return isHigh ? 11887 : 12547;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1385 : 518;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 6871 : 3537;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 963 : 482;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24402 : 22716;
                case "WASM_NO_GC": return isHigh ? 18239 : 17743;
                case "WASM_NO_MEMORIES": return isHigh ? 3384 : 1349;
                case "WASM_NO_PIECES": return isHigh ? 3418 : 1278;
                case "WASM_NO_WASI": return isHigh ? 7122 : 3392;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 9350 : 7339;
                case "WASM_NO_SAVED_START": return isHigh ? 4181 : 1093;
                case "WASM_NO_PAUSE": return isHigh ? 11505 : 11682;
                case "WASM_NO_STACKS": return isHigh ? 4878 : 3107;
                case "WASM_NO_JOIN": return isHigh ? 8206 : 3935;
                case "WASM_NO_SERVICES": return isHigh ? 24845 : 24111;
                case "WASM_NO_TRACES": return isHigh ? 5780 : 4689;
                case "WASM_NO_URL": return isHigh ? 4590 : 2783;
                case "WASM_NO_LOADER": return isHigh ? 4226 : 3333;
                case "WASM_ATOMICS": return isHigh ? 3725 : 4133;
                case "WASM_SIGNATURES": return isHigh ? 8997 : 7942;
                case "WASM_COMPONENTS": return isHigh ? 91932 : 97276;
                case "WASM_NO_ASYNC": return isHigh ? 22015 : 23038;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
