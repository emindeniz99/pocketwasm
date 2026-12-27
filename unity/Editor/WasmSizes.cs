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
                case "FULL": return isHigh ? 194978 : 201377;
                case "TINY": return isHigh ? 121999 : 130411;
                case "WASM_NO_VALIDATOR": return isHigh ? 11556 : 10607;
                case "WASM_NO_SIMD": return isHigh ? 11228 : 10139;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 519 : 782;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5046 : 3673;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 354 : 568;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24013 : 24747;
                case "WASM_NO_GC": return isHigh ? 19220 : 19663;
                case "WASM_NO_MEMORIES": return isHigh ? 1900 : 2015;
                case "WASM_NO_PIECES": return isHigh ? 1339 : 2064;
                case "WASM_NO_WASI": return isHigh ? 4162 : 4637;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 7131 : 6086;
                case "WASM_NO_SAVED_START": return isHigh ? 2077 : 2698;
                case "WASM_NO_PAUSE": return isHigh ? 6575 : 7079;
                case "WASM_NO_STACKS": return isHigh ? 7121 : 7238;
                case "WASM_NO_JOIN": return isHigh ? 6082 : 4143;
                case "WASM_NO_SERVICES": return isHigh ? 24309 : 24445;
                case "WASM_NO_TRACES": return isHigh ? 3516 : 4812;
                case "WASM_NO_BEHAVIOUR": return isHigh ? 20974 : 17049;
                case "WASM_NO_URL": return isHigh ? 3574 : 3311;
                case "WASM_NO_LOADER": return isHigh ? 2894 : 3725;
                case "WASM_LOWERED": return isHigh ? 5775 : 7809;
                case "WASM_ATOMICS": return isHigh ? 2947 : 3550;
                case "WASM_SIGNATURES": return isHigh ? 9113 : 5396;
                case "WASM_COMPONENTS": return isHigh ? 92933 : 99090;
                case "WASM_NO_ASYNC": return isHigh ? 19963 : 21259;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
