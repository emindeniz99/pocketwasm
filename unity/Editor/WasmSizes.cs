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
                case "FULL": return isHigh ? 194103 : 199667;
                case "TINY": return isHigh ? 121243 : 130183;
                case "WASM_NO_VALIDATOR": return isHigh ? 11700 : 11029;
                case "WASM_NO_SIMD": return isHigh ? 12480 : 10278;
                case "WASM_NO_RELAXED_SIMD": return isHigh ? 1255 : 336;
                case "WASM_NO_EXCEPTIONS": return isHigh ? 5293 : 3542;
                case "WASM_NO_TAIL_CALLS": return isHigh ? 912 : 538;
                case "WASM_NO_FUNCTION_REFERENCES": return isHigh ? 24303 : 24970;
                case "WASM_NO_GC": return isHigh ? 19406 : 20055;
                case "WASM_NO_MEMORIES": return isHigh ? 2137 : 1581;
                case "WASM_NO_PIECES": return isHigh ? 1927 : 2156;
                case "WASM_NO_WASI": return isHigh ? 5290 : 4368;
                case "WASM_NO_SNAPSHOTS": return isHigh ? 8104 : 6256;
                case "WASM_NO_SAVED_START": return isHigh ? 2579 : 3750;
                case "WASM_NO_PAUSE": return isHigh ? 6364 : 6735;
                case "WASM_NO_STACKS": return isHigh ? 7892 : 7065;
                case "WASM_NO_JOIN": return isHigh ? 7141 : 4096;
                case "WASM_NO_SERVICES": return isHigh ? 25022 : 24984;
                case "WASM_NO_TRACES": return isHigh ? 4273 : 4753;
                case "WASM_NO_URL": return isHigh ? 4465 : 3468;
                case "WASM_NO_LOADER": return isHigh ? 4100 : 3727;
                case "WASM_LOWERED": return isHigh ? 1165 : 1717;
                case "WASM_LOWERED_VALUES": return isHigh ? 2019 : 3241;
                case "WASM_ATOMICS": return isHigh ? 2377 : 3498;
                case "WASM_SIGNATURES": return isHigh ? 8763 : 6120;
                case "WASM_COMPONENTS": return isHigh ? 91366 : 96949;
                case "WASM_NO_ASYNC": return isHigh ? 20903 : 20472;
                case "WEB": return isHigh ? 231151 : 135156;
                default: return -1;
            }
        }
    }
}
