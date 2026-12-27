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
                case "FULL": return isHigh ? 196476 : 203291;
                case "TINY": return isHigh ? 122776 : 131198;
                case "WASM_NO_VALIDATOR": return isHigh ? 11202 : 9231;
                case "WASM_NO_SIMD": return isHigh ? 10577 : 9613;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 223 : 976;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 4603 : 3701;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 415 : 248;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 23588 : 24805;
                case "WASM_NO_GC": return isHigh ? 17886 : 18830;
                case "WASM_NO_MEMORIES": return isHigh ? 2003 : 2101;
                case "WASM_NO_PIECES": return isHigh ? 477 : 1419;
                case "WASM_NO_WASI": return isHigh ? 4562 : 5244;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 6990 : 6259;
                case "WASM_NO_SAVED_START": return isHigh ? 2115 : 2668;
                case "WASM_NO_PAUSE": return isHigh ? 9055 : 8187;
                case "WASM_NO_STACKS": return isHigh ? 6975 : 6879;
                case "WASM_NO_JOIN": return isHigh ? 5891 : 5521;
                case "WASM_NO_SERVICES": return isHigh ? 14197 : 15305;
                case "WASM_NO_FILES": return isHigh ? 8750 : 8182;
                case "WASM_NO_TRACES": return isHigh ? 4763 : 4878;
                case "WASM_NO_SECOND_SWITCH": return isHigh ? 258 : 786;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 26800 : 24711;
                case "WASM_NO_URL": return isHigh ? 5988 : 6286;
                case "WASM_NO_LOADER": return isHigh ? 5361 : 5740;
                case "WASM_LOWERED": return isHigh ? 4093 : 5862;
                case "WASM_ATOMICS": return isHigh ? 2584 : 2587;
                case "WASM_BROWSER": return isHigh ? 332 : 168;
                case "WASM_SIGNATURES": return isHigh ? 8589 : 6915;
                case "WASM_GUESTS": return isHigh ? 42307 : 50008;
                case "WASM_NO_GUEST_PLUGINS": return isHigh ? 11518 : 14983;
                case "WASM_NO_GUEST_SCRIPTS": return isHigh ? 28108 : 29644;
                case "WASM_COMPONENTS": return isHigh ? 94308 : 101697;
                case "WASM_NO_ASYNC": return isHigh ? 19358 : 23261;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
